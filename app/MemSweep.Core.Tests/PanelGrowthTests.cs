using MemSweep.Core;

namespace MemSweep.Core.Tests;

[TestClass]
public sealed class PanelGrowthTests
{
    private const long Mb = 1024 * 1024;
    private static AppGroup App(string name, long mb) => new(name, false, 1, 0, mb * Mb, []);

    private static PanelGrowth Compare(GroupedSnapshot now, RamBaseline? baseline)
    {
        var growth = PanelGrowth.Build(now, baseline);
        var full = new FullWindowModel(UsageThresholds.Default, TimeZoneInfo.Utc);
        full.SortApps(true);
        full.Update(now, new PeakState(null, PeakHistory.Empty, null), baseline);
        Assert.IsNull(full.Overview!.Growth);
        var expected = full.Apps.Where(row => !row.IsUnattributed && row.DeltaBytes > 0).Take(3)
            .Select(row => new GrowthRow(row.Name, row.IsNew, row.DeltaText)).ToArray();
        CollectionAssert.AreEqual(expected, growth.Rows.ToArray());
        return growth;
    }

    [TestMethod]
    public void RanksGrowthIndependentlyFromCurrentUsageAndSystem()
    {
        var start = RamHistoryTests.At(0, App("甲", 6200), App("乙", 300), App("丙", 300), App("丁", 300), App("戊", 300))
            with { UnattributedRamBytes = 0 };
        var now = RamHistoryTests.At(600, App("甲", 6000), App("乙", 1500), App("戊", 400), App("丁", 800), App("丙", 1100))
            with { UnattributedRamBytes = 2000 * Mb };
        var result = Compare(now, new RamBaseline(start));
        Assert.AreEqual("近 10 分鐘 RAM 增加最多", result.Title);
        Assert.IsNull(result.Message);
        CollectionAssert.AreEqual(new[]
        {
            new GrowthRow("乙", false, "+1200 MB"),
            new GrowthRow("丙", false, "+800 MB"),
            new GrowthRow("丁", false, "+500 MB"),
        }, result.Rows.ToArray());
        Assert.AreEqual("甲", PanelModel.Build(now, null, UsageThresholds.Default).Rows[0].Name);
    }

    [TestMethod]
    public void IncludesTheSixthLargestGroupAndUsesTheTotalAcrossProcesses()
    {
        var large = Enumerable.Range(1, 5).Select(i => App($"大型{i}", 5000 + i)).ToArray();
        var start = new RamBaseline(RamHistoryTests.At(0, [.. large, App("小型", 10)]));
        var small = App("小型", 14) with
        {
            ProcessCount = 3,
            Components = [new AppComponent("a.exe", 2, 0, 9 * Mb), new AppComponent("b.exe", 1, 0, 5 * Mb)],
        };
        var now = RamHistoryTests.At(2, [.. large, small]);
        Assert.AreEqual("小型", now.AppsByRam[5].Name);
        Assert.AreEqual(new GrowthRow("小型", false, "+4 MB"), Compare(now, start).Rows.Single());
    }

    [TestMethod]
    public void DistinguishesNewZeroExitedAndDifferentPaths()
    {
        var a = App("同名", 0) with { GroupKey = "a" };
        var b = a with { GroupKey = "b", RamBytes = Mb };
        var start = new RamBaseline(RamHistoryTests.At(0, a, b, App("已離開", 5)));
        var now = RamHistoryTests.At(30, a with { RamBytes = 512 * 1024 }, b with { RamBytes = Mb + 1 },
            App("零", 0), App("新增", 1));
        var rows = Compare(now, start).Rows;
        CollectionAssert.AreEqual(new[]
        {
            new GrowthRow("新增", true, "+1 MB"),
            new GrowthRow("同名", false, "+512 KB"),
            new GrowthRow("同名", false, "+<1 KB"),
        }, rows.ToArray());
        var later = RamHistoryTests.At(32, now.Apps[0], now.Apps[1]);
        Assert.HasCount(2, Compare(later, start).Rows);
    }

    [TestMethod]
    public void ThirdPlaceUsesExactBytesThenCurrentRamNameAndKey()
    {
        var a = App("A", 200);
        var b = App("B", 200);
        var c = App("C", 500);
        var d = App("D", 100);
        var start = new RamBaseline(RamHistoryTests.At(0, a, b, c, d));
        var groups = new[] { App("B", 208), App("A", 208), App("C", 508), App("D", 108) with { RamBytes = 108 * Mb + 1 } };
        foreach (var input in new[] { groups, groups.Reverse().ToArray() })
        {
            var result = Compare(RamHistoryTests.At(2, input), start);
            CollectionAssert.AreEqual(new[] { "D", "C", "A" }, result.Rows.Select(r => r.Name).ToArray());
            Assert.IsTrue(result.Rows.All(row => row.DeltaText == "+8 MB"));
        }
        var third = App("同名", 8) with { GroupKey = "z" };
        var winner = third with { GroupKey = "A" };
        Assert.IsGreaterThan(0, new RamRank(8, 8, third.Name, third.GroupKey)
            .CompareTo(new RamRank(8, 8, winner.Name, winner.GroupKey)));
    }

    [TestMethod]
    public void ReplayingTheLatestSampleAfterHidingDoesNotRecordOrReuseOldWinners()
    {
        var history = new RamHistory();
        var initial = RamHistoryTests.At(0);
        var first = PanelGrowth.Build(initial, history.Record(initial));
        Assert.AreEqual("正在累積紀錄", first.Message);
        var lead = RamHistoryTests.At(2, App("甲", 4), App("乙", 3), App("丙", 2), App("丁", 1));
        Assert.AreEqual("丙", Compare(lead, history.Record(lead)).Rows[2].Name);
        var changed = RamHistoryTests.At(4, App("甲", 4), App("乙", 3), App("丙", 2), App("丁", 5));
        var baseline = history.Record(changed);
        var count = history.Count;
        for (int i = 0; i < 10; i++)
        {
            var panel = PanelModel.Build(changed, null, UsageThresholds.Default, growth: PanelGrowth.Build(changed, baseline));
            CollectionAssert.AreEqual(new[] { "丁", "甲", "乙" }, panel.Growth!.Rows.Select(r => r.Name).ToArray());
        }
        Assert.AreEqual(count, history.Count);
    }

    [TestMethod]
    public void ShowsActualPeriodAndRestartsAfterSleepOrClockRollback()
    {
        var history = new RamHistory();
        for (int t = 0; t <= 600; t += 10)
        {
            var now = RamHistoryTests.At(t, App("甲", t));
            var growth = PanelGrowth.Build(now, history.Record(now));
            if (t is 30 or 180 or 600)
            {
                var period = t switch { 30 => "近 30 秒", 180 => "近 3 分鐘", _ => "近 10 分鐘" };
                Assert.AreEqual(period + " RAM 增加最多", growth.Title);
            }
        }
        var next = RamHistoryTests.At(602, App("甲", 602));
        Assert.AreEqual("+592 MB", Compare(next, history.Record(next)).Rows.Single().DeltaText);
        history = new RamHistory();
        foreach (int t in new[] { 0, 2, 662, 664, 20 })
        {
            var now = RamHistoryTests.At(t, App("甲", t));
            var result = PanelGrowth.Build(now, history.Record(now));
            if (t is 2 or 664)
            {
                Assert.AreEqual("近 2 秒 RAM 增加最多", result.Title);
                Assert.AreEqual("+2 MB", result.Rows.Single().DeltaText);
            }
            else
            {
                Assert.IsEmpty(result.Rows);
                Assert.AreEqual("正在累積紀錄", result.Message);
            }
        }
    }

    [TestMethod]
    public void DistinguishesNoBaselineAndNoIncrease()
    {
        var now = RamHistoryTests.At(30, App("甲", 5));
        var initial = Compare(now, null);
        Assert.AreEqual("RAM 增加最多", initial.Title);
        Assert.AreEqual("正在累積紀錄", initial.Message);
        Assert.IsEmpty(initial.Rows);
        var flat = Compare(now, new RamBaseline(RamHistoryTests.At(0, App("甲", 5))));
        Assert.AreEqual("近 30 秒 RAM 增加最多", flat.Title);
        Assert.AreEqual("這段期間沒有程式增加 RAM", flat.Message);
        Assert.IsEmpty(flat.Rows);
    }
}
