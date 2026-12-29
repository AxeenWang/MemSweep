using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using MemSweep.Core;
using MemSweep.Desktop;

namespace MemSweep.Core.Tests;

// 多個 STA 執行緒同時初始化 WPF 介面元件時會互相鎖死，介面測試一律依序執行
[TestClass]
[DoNotParallelize]
public sealed class FlyoutTests
{
    private static FlyoutPanel LaidOutPanel(PanelModel model) => WpfLayout.LaidOut(new FlyoutPanel { DataContext = model });

    [STATestMethod]
    public void ReplacingTheModelReplacesTheGrowthListAndHintTogether()
    {
        var summary = PanelModel.Build(ReportSamples.Typical(), null, UsageThresholds.Default);
        var panel = LaidOutPanel(summary);
        var baseline = WpfLayout.Texts(panel.Summary);
        var initial = new PanelGrowth("RAM 增加最多", "正在累積紀錄", []);
        panel.DataContext = summary with { Growth = initial };
        WpfLayout.LaidOut(panel);
        CollectionAssert.Contains(WpfLayout.Texts(panel), "正在累積紀錄");

        var growth = new PanelGrowth("近 3 分鐘 RAM 增加最多", null,
            [new GrowthRow("排名測試", true, "+45 MB"), new GrowthRow("其他組別", false, "+1 KB")]);
        panel.DataContext = summary with { Growth = growth };
        WpfLayout.LaidOut(panel);
        var texts = WpfLayout.Texts(panel);
        CollectionAssert.IsSubsetOf(new[] { growth.Title, "排名測試", "新出現", "+45 MB", "+1 KB" }, texts);
        CollectionAssert.DoesNotContain(texts, "正在累積紀錄");
        Assert.HasCount(2, WpfLayout.Descendants(panel).OfType<ContentPresenter>().Where(c => c.Content is GrowthRow).ToArray());
        CollectionAssert.AreEqual(baseline, WpfLayout.Texts(panel.Summary));

        panel.DataContext = summary with { Growth = new PanelGrowth(growth.Title, "這段期間沒有程式增加 RAM", []) };
        WpfLayout.LaidOut(panel);
        CollectionAssert.Contains(WpfLayout.Texts(panel), "這段期間沒有程式增加 RAM");
        CollectionAssert.DoesNotContain(WpfLayout.Texts(panel), "排名測試");
        panel.DataContext = summary with { Growth = initial };
        WpfLayout.LaidOut(panel);
        CollectionAssert.DoesNotContain(WpfLayout.Texts(panel), growth.Title);
        panel.DataContext = null;
        WpfLayout.LaidOut(panel);
        CollectionAssert.DoesNotContain(WpfLayout.Texts(panel), "正在累積紀錄");
    }

    [STATestMethod]
    [DataRow("Light", 1.0)]
    [DataRow("Light", 1.5)]
    [DataRow("Dark", 1.0)]
    [DataRow("Dark", 1.5)]
    public void SmallWorkAreaScrollsOnlyTheContentAndKeepsDeltaAndActionsReadable(string theme, double scale)
    {
        string name = new('測', 120);
        var growth = new PanelGrowth("近 10 分鐘 RAM 增加最多", null,
            [new GrowthRow(name, true, "+12345 MB"), new GrowthRow("乙", false, "+900 KB"), new GrowthRow("丙", false, "+<1 KB")]);
        var model = PanelModel.Build(ReportSamples.Typical(), null, UsageThresholds.Default, "尖峰警告", growth);
        var panel = new FlyoutPanel { DataContext = model };
        panel.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/MemSweep;component/Themes/{theme}.xaml"),
        });
        System.Windows.Media.VisualTreeHelper.SetRootDpi(panel, new System.Windows.DpiScale(scale, scale));
        WpfLayout.Sized(panel, 330, 315);
        var elements = WpfLayout.Descendants(panel).ToArray();
        var scroll = elements.OfType<ScrollViewer>().Single(s => s.Content is StackPanel);
        Assert.IsTrue(scroll.ScrollableHeight > 0);
        foreach (var button in elements.OfType<Button>().Where(b => b.Content is string))
        {
            Assert.IsFalse(scroll.IsAncestorOf(button));
            Assert.IsTrue(button.TranslatePoint(new Point(), panel).Y + button.ActualHeight <= panel.ActualHeight);
        }
        var blocks = elements.OfType<TextBlock>().ToArray();
        var label = blocks.First(t => t.Text == name);
        Assert.AreEqual(TextTrimming.CharacterEllipsis, label.TextTrimming);
        Assert.AreEqual(name, label.ToolTip);
        Assert.IsTrue(label.ActualWidth > 0);
        var value = blocks.Single(t => t.Text == "+12345 MB");
        Assert.IsTrue(value.TranslatePoint(new Point(), panel).X + value.ActualWidth <= panel.ActualWidth);
        CollectionAssert.Contains(WpfLayout.Texts(panel), "尖峰警告");
    }

    [STATestMethod]
    public void HidingTheFlyoutDetachesItsModel()
    {
        var window = new FlyoutWindow();
        try
        {
            window.PanelView.DataContext = PanelModel.Build(ReportSamples.Typical(), null, UsageThresholds.Default);
            window.HidePanel();
            Assert.IsNull(window.PanelView.DataContext);
        }
        finally
        {
            window.Close();
        }
    }

    [TestMethod]
    public void PlacesTheFlyoutAtTheBottomRightOfTheWorkArea()
    {
        var (left, top) = FlyoutPlacement.Place(areaRight: 1920, areaBottom: 1032, width: 330, height: 400);

        Assert.AreEqual(1578.0, left);
        Assert.AreEqual(620.0, top);
    }

    [TestMethod]
    public void AnInactivePanelHidesWhenTheForegroundWindowChanges()
    {
        Assert.AreEqual(InactiveCheck.KeepWatching, FlyoutPlacement.Next(isActive: false, foregroundAtShow: 100, foregroundNow: 100));
        Assert.AreEqual(InactiveCheck.Hide, FlyoutPlacement.Next(isActive: false, foregroundAtShow: 100, foregroundNow: 200));
        Assert.AreEqual(InactiveCheck.StopWatching, FlyoutPlacement.Next(isActive: true, foregroundAtShow: 100, foregroundNow: 200));
    }

    [TestMethod]
    public void ThemeFollowsAppsUseLightTheme()
    {
        Assert.AreEqual(ThemeKind.Dark, ThemeReader.FromRegistryValue(0));
        Assert.AreEqual(ThemeKind.Light, ThemeReader.FromRegistryValue(1));
    }

    [TestMethod]
    public void MissingOrUnexpectedThemeValueIsLight()
    {
        Assert.AreEqual(ThemeKind.Light, ThemeReader.FromRegistryValue(null));
        Assert.AreEqual(ThemeKind.Light, ThemeReader.FromRegistryValue("0"));
    }

    [STATestMethod]
    public void PanelShowsGaugesPeakRowsAndButtons()
    {
        var peak = new BootPeak(
            new DateTime(2026, 10, 26, 0, 30, 0, DateTimeKind.Utc),
            MemoryMath.FromGigabytes(36.8),
            MemoryMath.FromGigabytes(39.4),
            new DateTimeOffset(2026, 10, 26, 12, 10, 0, TimeSpan.FromHours(8)),
            [new PeakApp("Claude", 1)]);
        var panel = LaidOutPanel(PanelModel.Build(ReportSamples.Typical(), peak, UsageThresholds.Default));

        var texts = WpfLayout.Descendants(panel).OfType<TextBlock>().Select(t => t.Text).ToList();
        CollectionAssert.IsSubsetOf(
            new[]
            {
                "實體 RAM",
                "20.5 / 31.4 GB（65%）",
                "Commit",
                "31.4 / 39.4 GB（80%）",
                "開機以來 commit 尖峰：36.8 GB（12:10）",
                "Claude",
                "36",
                "1.6 GB",
                "系統（不屬於任何程式）",
                "12.3 GB",
            },
            texts);
        var buttons = WpfLayout.Descendants(panel).OfType<Button>().Select(b => b.Content as string).ToList();
        CollectionAssert.AreEqual(new[] { "完整清單…", "複製報告", "結束 MemSweep" }, buttons);
    }

    [STATestMethod]
    public void PanelShowsTheStorageWarningOnlyWhenThereIsOne()
    {
        const string warning = "peaks-daily.csv 無法讀取，尖峰紀錄已停用";
        var withWarning = LaidOutPanel(PanelModel.Build(ReportSamples.Typical(), null, UsageThresholds.Default, warning));
        var withoutWarning = LaidOutPanel(PanelModel.Build(ReportSamples.Typical(), null, UsageThresholds.Default));

        Assert.AreEqual(Visibility.Visible, withWarning.Summary.WarningText.Visibility);
        Assert.AreEqual(warning, withWarning.Summary.WarningText.Text);
        Assert.AreEqual(Visibility.Collapsed, withoutWarning.Summary.WarningText.Visibility);
    }

    [STATestMethod]
    public void PanelListsTopFivePlusUnattributed()
    {
        var panel = LaidOutPanel(PanelModel.Build(ReportSamples.Typical(), null, UsageThresholds.Default));

        var rows = WpfLayout.Descendants(panel).OfType<ContentPresenter>().Where(c => c.Content is PanelRow).ToList();

        Assert.HasCount(6, rows);
    }

    [STATestMethod]
    public void TheRamGaugeComesFirstAndIsTheOneColoredByTheThresholds()
    {
        var panel = LaidOutPanel(PanelModel.Build(ReportSamples.Typical(), null, UsageThresholds.Default));

        var texts = WpfLayout.Texts(panel.Summary);
        Assert.IsLessThan(texts.IndexOf("Commit"), texts.IndexOf("實體 RAM"));
        // 只有一個量表依門檻變色，而且看的是 RAM
        var colored = WpfLayout.Descendants(panel.Summary).OfType<Border>().Single(b => b.Style is { Triggers.Count: > 0 });
        var paths = colored.Style.Triggers.OfType<DataTrigger>().Select(t => ((Binding)t.Binding).Path.Path).Distinct().ToArray();
        CollectionAssert.AreEqual(new[] { "Ram.Level" }, paths);
    }
}
