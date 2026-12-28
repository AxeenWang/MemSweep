using MemSweep.Core;

namespace MemSweep.Core.Tests;

[TestClass]
public sealed class RamHistoryTests
{
    private static readonly GroupedSnapshot Sample = ReportSamples.Typical();
    private static readonly DateTimeOffset Start = Sample.Snapshot.Timestamp;

    internal static GroupedSnapshot At(double seconds, params AppGroup[] apps) => Sample with
    {
        Snapshot = Sample.Snapshot with { Timestamp = Start.AddSeconds(seconds) },
        Apps = apps,
    };

    [TestMethod]
    public void UsesTheFirstSuccessInEachIntervalAndAnInclusiveCutoff()
    {
        var history = new RamHistory();
        Assert.IsNull(history.Record(At(0)));
        foreach (int t in new[] { 2, 4, 8 })
        {
            Assert.AreEqual(Start, history.Record(At(t))!.Timestamp);
            Assert.AreEqual(1, history.Count);
        }

        history.Record(At(12));
        history.Record(At(14));
        history.Record(At(20));
        Assert.AreEqual(3, history.Count);
        Assert.AreEqual(Start.AddSeconds(12), history.Record(At(611))!.Timestamp);
        Assert.AreEqual(Start.AddSeconds(12), history.Record(At(612))!.Timestamp);
        Assert.AreEqual(Start.AddSeconds(20), history.Record(At(612.001))!.Timestamp);
        Assert.AreEqual(Start.AddSeconds(20), history.Record(At(613))!.Timestamp);
    }

    [TestMethod]
    public void OneDayOfSamplesWrapsWithoutChangingPublishedBaselines()
    {
        var history = new RamHistory();
        var app = Sample.Apps[0];
        var first = At(0, app);
        Assert.IsNull(history.Record(first));
        var published = history.Record(At(2, app))!;
        for (int t = 4; t <= 86400; t += 2)
        {
            var before = history.Record(At(t, app with { RamBytes = t }))!;
            int oldest = Math.Max(0, ((t - 600 + 9) / 10) * 10);
            Assert.AreEqual(Start.AddSeconds(oldest), before.Timestamp);
            Assert.AreEqual(t / 10 - oldest / 10 + 1, history.Count);
        }
        Assert.AreEqual(61, history.Count);
        Assert.AreEqual(app.RamBytes, published.Lookup(app.GroupKey));
        Assert.AreEqual(Start, published.Timestamp);
    }

    [TestMethod]
    public void ExpiredHistoryResetsAndBackwardTimeUsesLastSampleNotLastWrite()
    {
        var history = new RamHistory();
        history.Record(At(0));
        history.Record(At(2));
        Assert.IsNull(history.Record(At(662)));
        Assert.AreEqual(Start.AddSeconds(662), history.Record(At(664))!.Timestamp);
        Assert.AreEqual(1, history.Count);
        history.Record(At(670));
        history.Record(At(678));
        Assert.IsNull(history.Record(At(676)));
        Assert.AreEqual(1, history.Count);
        Assert.AreEqual(Start.AddSeconds(676), history.Record(At(678))!.Timestamp);
        Assert.IsNull(new RamHistory().Record(At(680)));
    }

    [TestMethod]
    public void DuplicateUtcTimeKeepsFirstValueAndCannotCompareWithItself()
    {
        var history = new RamHistory();
        var first = At(0, Sample.Apps[0]);
        history.Record(first);
        var sameUtc = first.Snapshot with { Timestamp = Start.ToUniversalTime() };
        Assert.IsNull(history.Record(At(0) with { Snapshot = sameUtc }));
        var before = history.Record(At(4))!;
        Assert.AreEqual(first.Apps[0].RamBytes, before.Lookup(first.Apps[0].GroupKey));
        Assert.AreEqual(1, history.Count);
    }

    [TestMethod]
    public void SortedKeysDistinguishZeroFromAbsentAndIgnoreCase()
    {
        var history = new RamHistory();
        var app = Sample.Apps[0];
        history.Record(At(0,
            app with { GroupKey = "Zulu", RamBytes = 15 },
            app with { GroupKey = "a", RamBytes = 0 },
            app with { GroupKey = "m", RamBytes = 7 }));
        var before = history.Record(At(2))!;
        Assert.AreEqual(0L, before.Lookup("A"));
        Assert.AreEqual(15L, before.Lookup("zulu"));
        Assert.AreEqual(7L, before.Lookup("M"));
        Assert.IsNull(before.Lookup("absent"));
        Assert.AreEqual(Sample.UnattributedRamBytes, before.UnattributedRamBytes);
    }

    [TestMethod]
    public void RotatingKeysDisappearWhenTheirLastSlotExpires()
    {
        var history = new RamHistory();
        for (int i = 0; i <= 120; i++)
        {
            history.Record(At(i * 10, Sample.Apps[0] with { GroupKey = $"app-{i}" }));
        }
        Assert.AreEqual(61, history.Count);
        var before = history.Record(At(1202))!;
        Assert.IsNull(before.Lookup("app-60"));
        Assert.IsNotNull(before.Lookup("app-61"));
        Assert.AreEqual(60, history.Count);
    }


    [TestMethod]
    public void SparseIntervalsMatchAnIndependentListForADay()
    {
        var history = new RamHistory();
        var expected = new Queue<int>();
        var rng = new Random(137);
        int last = -1;
        var app = Sample.Apps[0];
        for (int t = 0; t <= 86400; t += 2)
        {
            if (t > 0 && rng.Next(4) == 0) continue;

            while (expected.TryPeek(out int old) && old < t - 600)
            {
                expected.Dequeue();
            }

            var before = history.Record(At(t, app with { RamBytes = t }));
            if (expected.TryPeek(out int first))
            {
                Assert.AreEqual((long)first, before!.Lookup(app.GroupKey));
            }
            else
            {
                Assert.IsNull(before);
            }
            if (t / 10 > last)
            {
                last = t / 10;
                expected.Enqueue(t);
            }
            Assert.AreEqual(expected.Count, history.Count);
        }
    }

    [TestMethod]
    public void NoHistorySlotRetainsAnExpiredPath()
    {
        var history = new RamHistory();
        var key = RecordAndExpireKey(history);
        // 只回收測試執行器自己的受控物件，檢查整個環狀陣列（含空格）是否仍保留字串。
        GC.Collect();
        Assert.IsFalse(key.IsAlive);
        GC.KeepAlive(history);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference RecordAndExpireKey(RamHistory history)
    {
        string key = Guid.NewGuid().ToString("N");
        history.Record(At(0, Sample.Apps[0] with { GroupKey = key }));
        // 將最後一次比較的起點也留在這個方法內，避免偵錯組態延長區域變數的壽命。
        history.Record(At(600));
        history.Record(At(602));
        return new WeakReference(key);
    }
}
