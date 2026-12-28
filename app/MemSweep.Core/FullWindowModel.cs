using System.Collections.ObjectModel;
using System.Globalization;

namespace MemSweep.Core;

/// <summary>「尖峰紀錄」分頁的一列（F-24）；開機尖峰的 First 是開機時間，每日尖峰的是日期。</summary>
public sealed record PeakRow(string FirstText, string TimeText, string CommitText, string LimitText, string TopAppsText);

/// <summary>完整視窗的顯示資料（F-20～F-24）：總覽、程式、尖峰紀錄三個分頁。</summary>
public sealed class FullWindowModel : ObservableObject
{
    private const string UnattributedKey = "\0unattributed";

    private readonly TimeZoneInfo _zone;
    private PanelModel? _overview;
    private string _pageFileText = string.Empty;
    private PeakHistory? _history;
    private IReadOnlyList<PeakRow> _bootPeaks = [];
    private IReadOnlyList<PeakRow> _dailyPeaks = [];
    private bool _byDelta;
    private string _deltaPeriod = string.Empty;
    private string _deltaHint = string.Empty;

    public FullWindowModel(UsageThresholds thresholds, TimeZoneInfo zone)
    {
        Thresholds = thresholds;
        _zone = zone;
    }

    /// <summary>RAM 量表的顏色門檻；設定變更後從下一次 Update 開始套用。</summary>
    public UsageThresholds Thresholds { get; set; }

    /// <summary>總覽：小面板的全部資訊（F-22）。</summary>
    public PanelModel? Overview { get => _overview; private set => Set(ref _overview, value); }

    /// <summary>總覽另外顯示的分頁檔大小（F-22）。</summary>
    public string PageFileText { get => _pageFileText; private set => Set(ref _pageFileText, value); }

    /// <summary>程式預設依 RAM 排序，系統列固定在最後（F-23、F-26）。</summary>
    public ObservableCollection<AppListRow> Apps { get; } = [];

    /// <summary>開機尖峰，新的在前。</summary>
    public IReadOnlyList<PeakRow> BootPeaks { get => _bootPeaks; private set => Set(ref _bootPeaks, value); }

    /// <summary>每日尖峰，新的在前。</summary>
    public IReadOnlyList<PeakRow> DailyPeaks { get => _dailyPeaks; private set => Set(ref _dailyPeaks, value); }

    /// <summary>增減排序以原始位元組為準，點 RAM 時恢復目前用量排序。</summary>
    public bool ByDelta { get => _byDelta; private set => Set(ref _byDelta, value); }
    public string DeltaPeriod { get => _deltaPeriod; private set => Set(ref _deltaPeriod, value); }
    public string DeltaHint { get => _deltaHint; private set => Set(ref _deltaHint, value); }

    /// <summary>點欄名時立即重排目前畫面。背景更新也沿用這個順序。</summary>
    public void SortApps(bool byDelta)
    {
        if (ByDelta == byDelta) return;
        ByDelta = byDelta;
        PlaceRows(Apps);
    }

    public void Update(GroupedSnapshot grouped, PeakState peaks, RamBaseline? baseline = null)
    {
        Overview = PanelModel.Build(grouped, peaks.BootPeak, Thresholds, peaks.StorageWarning);
        PageFileText = "分頁檔大小：" + Gigabytes(grouped.Snapshot.PageFileTotalBytes);
        UpdateApps(grouped, baseline);

        // 尖峰紀錄只在有變動時（換成新的 PeakHistory）才重建
        if (!ReferenceEquals(peaks.History, _history))
        {
            _history = peaks.History;
            BootPeaks = peaks.History.Boots.OrderByDescending(b => b.BootTimeUtc).Select(BootRow).ToList();
            DailyPeaks = peaks.History.Days.OrderByDescending(d => d.Date).Select(DayRow).ToList();
        }
    }

    internal static string Gigabytes(long bytes) => MemoryMath.FormatGigabytes(bytes) + " GB";

    private void UpdateApps(GroupedSnapshot grouped, RamBaseline? baseline)
    {
        var now = grouped.Snapshot.Timestamp;
        DeltaPeriod = baseline is null ? string.Empty : RamDelta.Period(now - baseline.Timestamp);
        DeltaHint = baseline is null
            ? "等待下一次成功取樣"
            : FormattableString.Invariant($"{Local(baseline.Timestamp):yyyy-MM-dd HH:mm:ss} ～ {Local(now):yyyy-MM-dd HH:mm:ss}\n目前 RAM 減去起點 RAM");

        // 依歸組鍵重用既有列。同名程式交換排名後，展開狀態仍跟著原程式。
        var existing = Apps.ToDictionary(row => row.Key, StringComparer.OrdinalIgnoreCase);
        var rows = new List<AppListRow>(grouped.Apps.Count + 1);
        foreach (var app in grouped.Apps)
        {
            var row = existing.GetValueOrDefault(app.GroupKey) ?? new AppListRow(app.GroupKey, false);
            row.Update(app, baseline);
            rows.Add(row);
        }
        var system = existing.GetValueOrDefault(UnattributedKey) ?? new AppListRow(UnattributedKey, true);
        system.UpdateUnattributed(grouped.UnattributedRamBytes, grouped.UnattributedCommitBytes, baseline);
        rows.Add(system);
        PlaceRows(rows);
    }

    private void PlaceRows(IEnumerable<AppListRow> rows)
    {
        // 系統列固定最後。差額用未換算的位元組排序，同值時才比較目前用量。
        var ordered = rows.OrderBy(row => row.IsUnattributed)
            .ThenByDescending(row => ByDelta ? row.DeltaBytes : null)
            .ThenByDescending(row => row.RamBytes)
            .ThenBy(row => row.Name, StringComparer.Ordinal)
            .ThenBy(row => row.Key, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        for (int index = 0; index < ordered.Length; index++)
        {
            Place(index, ordered[index]);
        }
        while (Apps.Count > ordered.Length)
        {
            Apps.RemoveAt(Apps.Count - 1);
        }
    }

    private void Place(int index, AppListRow row)
    {
        if (index < Apps.Count && Apps[index] == row) return;
        int previous = Apps.IndexOf(row);
        if (previous < 0)
        {
            Apps.Insert(index, row);
        }
        else
        {
            Apps.Move(previous, index);
        }
    }

    private PeakRow BootRow(BootPeak boot) =>
        new(
            TimeZoneInfo.ConvertTimeFromUtc(boot.BootTimeUtc, _zone).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            boot.Time is { } time ? Local(time).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : PeakCsv.Unknown,
            Gigabytes(boot.CommitBytes),
            Gigabytes(boot.CommitLimitBytes),
            boot.TopApps is { } apps ? TopAppsText(apps) : PeakCsv.Unknown);

    private PeakRow DayRow(DailyPeak day) =>
        new(
            day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Local(day.Time).ToString("HH:mm", CultureInfo.InvariantCulture),
            Gigabytes(day.CommitBytes),
            Gigabytes(day.CommitLimitBytes),
            TopAppsText(day.TopApps));

    private DateTimeOffset Local(DateTimeOffset time) => TimeZoneInfo.ConvertTime(time, _zone);

    private static string TopAppsText(IReadOnlyList<PeakApp> apps) =>
        string.Join("、", apps.Select(a => a.Name + " " + Gigabytes(a.CommitBytes)));
}
