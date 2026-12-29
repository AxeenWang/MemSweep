using System.Globalization;

namespace MemSweep.Core;

/// <summary>小面板與「程式」分頁共用排名。差額為空時只按目前 RAM、名稱與歸組鍵排序。</summary>
internal readonly record struct RamRank(long? Delta, long Current, string Name, string Key) : IComparable<RamRank>
{
    public int CompareTo(RamRank other)
    {
        int order = Nullable.Compare(other.Delta, Delta);
        if (order != 0) return order;
        order = other.Current.CompareTo(Current);
        if (order != 0) return order;
        order = StringComparer.Ordinal.Compare(Name, other.Name);
        return order != 0 ? order : StringComparer.OrdinalIgnoreCase.Compare(Key, other.Key);
    }
}

/// <summary>RAM 差額（F-27）。先以位元組相減，顯示時才換算。</summary>
internal static class RamDelta
{
    private const long Kb = 1024;
    private const long Mb = Kb * 1024;

    public static (long? Bytes, bool IsNew) Compare(AppGroup app, RamBaseline? baseline)
    {
        if (baseline is null) return (null, false);
        long? start = baseline.Lookup(app.GroupKey);
        return (app.RamBytes - start.GetValueOrDefault(), !start.HasValue);
    }

    public static string Format(long? bytes)
    {
        if (bytes is null) return "—";
        if (bytes == 0) return "0 MB";

        string sign = bytes > 0 ? "+" : "−";
        long size = Math.Abs(bytes.Value);
        if (size < Kb) return sign + "<1 KB";

        long unit = size >= Mb ? Mb : Kb;
        var rounded = Math.Round(size / (double)unit, MidpointRounding.AwayFromZero);
        return sign + rounded.ToString(CultureInfo.InvariantCulture) + (unit == Mb ? " MB" : " KB");
    }

    public static string Period(TimeSpan elapsed)
    {
        if (elapsed.TotalSeconds < 60)
        {
            return FormattableString.Invariant($"近 {(int)elapsed.TotalSeconds} 秒");
        }
        var minutes = Math.Round(elapsed.TotalMinutes, MidpointRounding.AwayFromZero);
        return FormattableString.Invariant($"近 {minutes} 分鐘");
    }
}
