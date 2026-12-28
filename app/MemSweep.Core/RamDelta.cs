using System.Globalization;

namespace MemSweep.Core;

/// <summary>「程式」分頁的 RAM 差額（F-27）。先以位元組相減，顯示時才換算。</summary>
internal static class RamDelta
{
    private const long Kb = 1024;
    private const long Mb = Kb * 1024;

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
