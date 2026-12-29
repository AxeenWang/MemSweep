namespace MemSweep.Core;

public sealed record GrowthRow(string Name, bool IsNew, string DeltaText);

/// <summary>小面板的 RAM 淨增加前三名（F-13～F-15）。畫面只留下標題、提示與入榜列。</summary>
public sealed record PanelGrowth(string Title, string? Message, IReadOnlyList<GrowthRow> Rows)
{
    private const int Limit = 3;

    public static PanelGrowth Build(GroupedSnapshot current, RamBaseline? baseline)
    {
        const string title = "RAM 增加最多";
        if (baseline is null) return new(title, "正在累積紀錄", []);

        var period = RamDelta.Period(current.Snapshot.Timestamp - baseline.Timestamp);
        // 走訪所有歸組。只保留前三名，與目前 RAM 前五名各自計算。
        var top = new (RamRank Rank, bool IsNew)[Limit];
        int count = 0;
        foreach (var app in current.Apps)
        {
            var delta = RamDelta.Compare(app, baseline);
            if (delta.Bytes is not > 0) continue;

            var rank = new RamRank(delta.Bytes, app.RamBytes, app.Name, app.GroupKey);
            int index = 0;
            while (index < count && rank.CompareTo(top[index].Rank) >= 0) index++;
            if (index == Limit) continue;

            if (count < Limit) count++;
            for (int i = count - 1; i > index; i--)
            {
                top[i] = top[i - 1];
            }
            top[index] = (rank, delta.IsNew);
        }

        var rows = new GrowthRow[count];
        for (int i = 0; i < count; i++)
        {
            var (rank, isNew) = top[i];
            rows[i] = new GrowthRow(rank.Name, isNew, RamDelta.Format(rank.Delta));
        }
        return new(period + " " + title, count == 0 ? "這段期間沒有程式增加 RAM" : null, rows);
    }
}
