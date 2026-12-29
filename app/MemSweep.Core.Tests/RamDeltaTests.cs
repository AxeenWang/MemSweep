using MemSweep.Core;

namespace MemSweep.Core.Tests;

[TestClass]
public sealed class RamDeltaTests
{
    private const long Mb = 1024 * 1024;
    private static readonly PeakState NoPeaks = new(null, PeakHistory.Empty, null);
    private static FullWindowModel Model() => new(UsageThresholds.Default, TimeZoneInfo.Utc);

    private static AppGroup App(string name, long mb) => ReportSamples.Typical().Apps[0] with
    {
        Name = name, GroupKey = name, RamBytes = mb * Mb,
    };

    [TestMethod]
    public void SortsImmediatelyAndPreservesExpansionAcrossUpdates()
    {
        var model = Model();
        var history = new RamHistory();
        history.Record(RamHistoryTests.At(0, App("甲", 300), App("乙", 6000)));
        var current = RamHistoryTests.At(600, App("甲", 1500), App("乙", 5800));
        model.Update(current, NoPeaks, history.Record(current));
        var b = model.Apps[0];
        b.IsExpanded = true;
        Assert.AreEqual("乙", b.Name);
        Assert.AreEqual("近 10 分鐘", model.DeltaPeriod);
        Assert.AreEqual("−200 MB", b.DeltaText);

        model.SortApps(true);
        Assert.AreEqual("甲", model.Apps[0].Name);
        Assert.AreEqual("+1200 MB", model.Apps[0].DeltaText);
        Assert.AreSame(b, model.Apps[1]);
        Assert.IsTrue(b.IsExpanded);
        model.Update(current, NoPeaks, history.Record(current));
        Assert.AreEqual("甲", model.Apps[0].Name);
        model.SortApps(false);
        Assert.AreSame(b, model.Apps[0]);
        Assert.IsTrue(b.IsExpanded);
    }

    [TestMethod]
    public void DistinguishesNoHistoryFromNewAndZeroAndComparesSystemSeparately()
    {
        var history = new RamHistory();
        var model = Model();
        var first = RamHistoryTests.At(0, App("零", 0), App("結束", 400)) with { UnattributedRamBytes = 900 * Mb };
        model.Update(first, NoPeaks, history.Record(first));
        Assert.IsTrue(model.Apps.All(r => r.DeltaText == "—" && !r.IsNew));
        Assert.AreEqual(string.Empty, model.DeltaPeriod);
        var now = RamHistoryTests.At(2, App("零", 512), App("新程式", 300)) with { UnattributedRamBytes = 860 * Mb };
        model.Update(now, NoPeaks, history.Record(now));
        Assert.AreEqual("近 2 秒", model.DeltaPeriod);
        Assert.HasCount(3, model.Apps);
        Assert.AreEqual("+512 MB", model.Apps[0].DeltaText);
        Assert.IsFalse(model.Apps[0].IsNew);
        Assert.IsTrue(model.Apps[1].IsNew);
        Assert.AreEqual("+300 MB", model.Apps[1].DeltaText);
        Assert.AreEqual("−40 MB", model.Apps[^1].DeltaText);
        now = RamHistoryTests.At(603, App("新程式", 300));
        model.Update(now, NoPeaks, history.Record(now));
        Assert.IsTrue(model.Apps.All(r => r.DeltaText == "—" && !r.IsNew));
        Assert.AreEqual(string.Empty, model.DeltaPeriod);
    }

    [TestMethod]
    public void OrdersByBytesBeforeRoundingAndKeepsTheSystemLast()
    {
        var a = App("甲", 100);
        var b = App("乙", 200);
        var history = new RamHistory();
        history.Record(RamHistoryTests.At(0, a, b, App("減", 51), App("平", 10), App("降", 11)));
        var model = Model();
        model.SortApps(true);
        model.Update(RamHistoryTests.At(2,
            a with { RamBytes = a.RamBytes + 1025 }, b with { RamBytes = b.RamBytes + 1024 },
            App("減", 40), App("平", 10), App("降", 10)) with { UnattributedRamBytes = 16000 * Mb },
            NoPeaks, history.Record(RamHistoryTests.At(2)));
        CollectionAssert.AreEqual(new[] { "甲", "乙", "平", "降", "減", GroupedSnapshot.UnattributedName },
            model.Apps.Select(r => r.Name).ToArray());
        Assert.AreEqual("+1 KB", model.Apps[0].DeltaText);
        Assert.AreEqual("+1 KB", model.Apps[1].DeltaText);
        Assert.AreEqual("0 MB", model.Apps[2].DeltaText);
    }

    [TestMethod]
    public void SameNamePathsAndChangingComponentsUseGroupTotals()
    {
        var a = App("同名", 300) with { GroupKey = @"C:\one\app.exe" };
        var b = App("同名", 650) with { GroupKey = @"D:\two\app.exe" };
        var history = new RamHistory();
        history.Record(RamHistoryTests.At(0, a, b));
        var current = RamHistoryTests.At(20, a with
        {
            GroupKey = a.GroupKey.ToUpperInvariant(), RamBytes = 450 * Mb,
            Components = [new AppComponent("a", 1, 0, 400 * Mb), new AppComponent("b", 1, 0, 50 * Mb)],
        }, b with { RamBytes = 600 * Mb });
        var model = Model();
        model.SortApps(true);
        model.Update(current, NoPeaks, history.Record(current));
        Assert.AreEqual("+150 MB", model.Apps[0].DeltaText);
        Assert.AreEqual("−50 MB", model.Apps[1].DeltaText);
        Assert.HasCount(2, model.Apps[0].Components);
        Assert.IsFalse(model.Apps[0].IsNew);
    }

    [TestMethod]
    public void EqualDeltasUseRamThenNameThenKeyAndResetNewFlag()
    {
        var a = App("同名", 10) with { GroupKey = "a.exe" };
        var b = App("同名", 10) with { GroupKey = "b.exe" };
        var history = new RamHistory();
        history.Record(RamHistoryTests.At(0));
        var model = Model();
        model.SortApps(true);
        var now = RamHistoryTests.At(10, b, a, App("Z", 10), App("A", 10));
        model.Update(now, NoPeaks, history.Record(now));
        Assert.IsTrue(model.Apps[0].IsNew);
        CollectionAssert.AreEqual(new[] { "A", "Z", "a.exe", "b.exe" }, model.Apps.Take(4).Select(r => r.Key).ToArray());
        now = RamHistoryTests.At(602, b, a, App("Z", 11), App("A", 10));
        model.Update(now, NoPeaks, history.Record(now));
        Assert.IsFalse(model.Apps[0].IsNew);
        Assert.AreEqual("Z", model.Apps[0].Name);
        Assert.AreEqual("+1 MB", model.Apps[0].DeltaText);
    }

    [TestMethod]
    public void UsesGroupIdentityAndRawBytesForCloseRanks()
    {
        var first = App("同名", 0) with { GroupKey = @"D:\a" };
        var second = App("同名", 0) with { GroupKey = @"D:\b" };
        var start = new RamBaseline(RamHistoryTests.At(0, first, second));
        var a = first with { RamBytes = 8 * Mb, GroupKey = @"d:\A" };
        var b = second with { RamBytes = 8 * Mb + 1 };
        Assert.AreEqual((8 * Mb, false), RamDelta.Compare(a, start));
        Assert.AreEqual((8 * Mb, true), RamDelta.Compare(a with { GroupKey = "new" }, start));
        Assert.IsNull(RamDelta.Compare(a, null).Bytes);

        var model = Model();
        model.SortApps(true);
        model.Update(RamHistoryTests.At(2, a, b), NoPeaks, start);
        Assert.AreEqual("+8 MB", model.Apps[0].DeltaText);
        Assert.AreEqual("+8 MB", model.Apps[1].DeltaText);
        Assert.AreEqual(second.GroupKey, model.Apps[0].Key);
        model.Update(RamHistoryTests.At(4, b with { RamBytes = a.RamBytes }, a), NoPeaks, start);
        Assert.AreEqual(a.GroupKey, model.Apps[0].Key, ignoreCase: true);
    }

    [TestMethod]
    public void FormatsSizesAtBothUnitBoundaries()
    {
        Assert.AreEqual("—", RamDelta.Format(null));
        Assert.AreEqual("0 MB", RamDelta.Format(0));
        foreach (var (bytes, text) in new (long, string)[]
        {
            (1, "<1 KB"), (1023, "<1 KB"), (1024, "1 KB"), (1536, "2 KB"),
            (Mb - 1, "1024 KB"), (Mb, "1 MB"), (Mb + Mb / 2, "2 MB"),
        })
        {
            Assert.AreEqual("+" + text, RamDelta.Format(bytes));
            Assert.AreEqual("−" + text, RamDelta.Format(-bytes));
        }
    }

    [TestMethod]
    public void FormatsActualDurationAndExplainsLocalTimes()
    {
        foreach (var (seconds, text) in new (int, string)[]
        {
            (59, "近 59 秒"), (60, "近 1 分鐘"), (89, "近 1 分鐘"), (90, "近 2 分鐘"),
            (180, "近 3 分鐘"), (592, "近 10 分鐘"), (600, "近 10 分鐘"),
        })
        {
            var model = Model();
            var history = new RamHistory();
            var first = RamHistoryTests.At(0);
            history.Record(first);
            var current = RamHistoryTests.At(seconds);
            model.Update(current, NoPeaks, history.Record(current));
            Assert.AreEqual(text, model.DeltaPeriod);
            StringAssert.Contains(model.DeltaHint, first.Snapshot.Timestamp.UtcDateTime.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture));
            StringAssert.Contains(model.DeltaHint, current.Snapshot.Timestamp.UtcDateTime.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture));
        }
    }


    [TestMethod]
    public void RollingBaselineChangesWhichAppGrewTheMost()
    {
        var model = Model();
        var history = new RamHistory();
        history.Record(RamHistoryTests.At(0, App("甲", 300), App("乙", 6000)));
        history.Record(RamHistoryTests.At(10, App("甲", 1499), App("乙", 5000)));
        var now = RamHistoryTests.At(600, App("甲", 1500), App("乙", 5800));

        model.SortApps(true);
        model.Update(now, NoPeaks, history.Record(now));
        Assert.AreEqual("甲", model.Apps[0].Name);
        var expanded = model.Apps[0];
        expanded.IsExpanded = true;

        var later = RamHistoryTests.At(602, App("甲", 1500), App("乙", 5800));
        model.Update(later, NoPeaks, history.Record(later));
        Assert.AreEqual("乙", model.Apps[0].Name);
        Assert.AreEqual("+800 MB", model.Apps[0].DeltaText);
        Assert.AreEqual("+1 MB", expanded.DeltaText);
        Assert.AreSame(expanded, model.Apps[1]);
        Assert.IsTrue(expanded.IsExpanded);

        var resumed = RamHistoryTests.At(1210, App("甲", 50), App("乙", 60));
        model.Update(resumed, NoPeaks, history.Record(resumed));
        Assert.IsTrue(model.ByDelta);
        Assert.IsTrue(model.Apps.All(a => a.DeltaText == "—" && !a.IsNew));
        var next = RamHistoryTests.At(1212, App("甲", 80), App("乙", 90));
        model.Update(next, NoPeaks, history.Record(next));
        Assert.AreEqual("乙", model.Apps[0].Name);
        Assert.AreEqual("+30 MB", model.Apps[0].DeltaText);
    }
}
