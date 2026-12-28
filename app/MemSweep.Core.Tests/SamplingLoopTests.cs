using System.ComponentModel;
using MemSweep.Core;

namespace MemSweep.Core.Tests;

[TestClass]
public sealed class SamplingLoopTests
{
    private static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(20);

    [TestMethod]
    public async Task PublishesEverySample()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var published = new List<GroupedSnapshot>();
        var sample = ReportSamples.Typical();
        var loop = new SamplingLoop(
            () => sample,
            g =>
            {
                published.Add(g);
                if (published.Count == 3)
                {
                    cts.Cancel();
                }
            },
            Fast);

        await loop.RunAsync(cts.Token);

        Assert.HasCount(3, published);
        Assert.AreSame(sample, published[0]);
    }

    [TestMethod]
    public async Task SkipsFailedSamplesAndKeepsRunning()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        int calls = 0;
        int published = 0;
        var loop = new SamplingLoop(
            () =>
            {
                calls++;
                return calls switch
                {
                    1 => throw new Win32Exception(5),
                    2 => throw new NtStatusException(unchecked((int)0xC0000017), 5),
                    _ => ReportSamples.Typical(),
                };
            },
            _ =>
            {
                published++;
                if (published == 2)
                {
                    cts.Cancel();
                }
            },
            Fast);

        await loop.RunAsync(cts.Token);

        Assert.AreEqual(4, calls);
        Assert.AreEqual(2, published);
    }

    [TestMethod]
    public async Task OtherExceptionsStopTheLoop()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var loop = new SamplingLoop(() => throw new NullReferenceException(), _ => { }, Fast);

        await Assert.ThrowsExactlyAsync<NullReferenceException>(() => loop.RunAsync(cts.Token));
    }

    [TestMethod]
    public async Task AnInvalidOperationExceptionIsAProgrammingErrorAndStopsTheLoop()
    {
        // 例如 LINQ 的 First() 或 Max() 遇到空集合；當成取樣失敗略過的話，圖示會一直停在舊數字
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var loop = new SamplingLoop(() => throw new InvalidOperationException("Sequence contains no elements"), _ => { }, Fast);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => loop.RunAsync(cts.Token));
    }

    [TestMethod]
    public void DefaultPeriodIsTwoSeconds()
    {
        Assert.AreEqual(TimeSpan.FromSeconds(2), SamplingLoop.DefaultPeriod);
    }


    [TestMethod]
    public async Task OnlySuccessfulSamplesEnterHistoryAndEachPublicationCarriesItsOwnBaseline()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        int calls = 0;
        var history = new RamHistory();
        var delayed = new List<Action>();
        var model = new FullWindowModel(UsageThresholds.Default, TimeZoneInfo.Utc);
        const long mb = 1024 * 1024;
        var app = ReportSamples.Typical().Apps[0];
        var peaks = new PeakState(null, PeakHistory.Empty, null);
        var loop = new SamplingLoop(
            () => (++calls) switch
            {
                1 => RamHistoryTests.At(0, app with { RamBytes = 300 * mb }),
                2 => throw new Win32Exception(5),
                _ => RamHistoryTests.At(12, app with { RamBytes = 550 * mb }),
            },
            current =>
            {
                var start = history.Record(current);
                delayed.Add(() => model.Update(current, peaks, start));
                if (delayed.Count == 2) cts.Cancel();
            },
            Fast);
        await loop.RunAsync(cts.Token);

        Assert.HasCount(2, delayed);
        Assert.AreEqual(2, history.Count);
        history.Record(RamHistoryTests.At(680));
        delayed[0]();
        Assert.AreEqual("—", model.Apps[0].DeltaText);
        delayed[1]();
        Assert.AreEqual("+250 MB", model.Apps[0].DeltaText);
        Assert.AreEqual("近 12 秒", model.DeltaPeriod);
    }
}
