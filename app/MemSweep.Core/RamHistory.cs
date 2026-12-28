namespace MemSweep.Core;

/// <summary>跨執行緒共用的比較起點。只保留各組的歸組鍵和 RAM，不保留行程明細。</summary>
public sealed class RamBaseline
{
    private readonly record struct Entry(string Key, long Bytes) : IComparable<Entry>
    {
        public int CompareTo(Entry other) => StringComparer.OrdinalIgnoreCase.Compare(Key, other.Key);
    }

    private readonly Entry[] _apps;

    internal RamBaseline(GroupedSnapshot grouped)
    {
        Timestamp = grouped.Snapshot.Timestamp;
        UnattributedRamBytes = grouped.UnattributedRamBytes;
        _apps = new Entry[grouped.Apps.Count];
        for (int i = 0; i < _apps.Length; i++)
        {
            var app = grouped.Apps[i];
            _apps[i] = new Entry(app.GroupKey, app.RamBytes);
        }
        Array.Sort(_apps);
    }

    public DateTimeOffset Timestamp { get; }
    public long UnattributedRamBytes { get; }

    public long? Lookup(string key)
    {
        int index = Array.BinarySearch(_apps, new Entry(key, 0));
        return index < 0 ? null : _apps[index].Bytes;
    }
}

/// <summary>取樣迴圈單獨維護的最近 10 分鐘 RAM 紀錄（Design 3.13）。</summary>
public sealed class RamHistory
{
    private const int IntervalSeconds = 10;
    private const int WindowSeconds = 600;
    // 剛好 600 秒時，第 0 秒和第 600 秒兩端都有效。
    private readonly RamBaseline?[] _samples = new RamBaseline[WindowSeconds / IntervalSeconds + 1];
    private int _head;
    private DateTimeOffset _origin;
    private DateTimeOffset _lastSample;
    private long _lastInterval;

    internal int Count { get; private set; }

    /// <summary>先取本次可比較的起點，再決定是否保留本次資料。</summary>
    public RamBaseline? Record(GroupedSnapshot grouped)
    {
        var now = grouped.Snapshot.Timestamp;
        // 即使上一筆沒有寫入，也要用它來偵測時間倒退。
        if (now < _lastSample)
        {
            Array.Clear(_samples);
            Count = 0;
            _head = 0;
        }
        _lastSample = now;

        while (Count > 0 && now - _samples[_head]!.Timestamp > TimeSpan.FromSeconds(WindowSeconds))
        {
            _samples[_head] = null;
            _head = (_head + 1) % _samples.Length;
            Count--;
        }

        if (Count == 0)
        {
            _origin = now;
        }
        var oldest = _samples[_head];
        long interval = (now - _origin).Ticks / TimeSpan.FromSeconds(IntervalSeconds).Ticks;
        if (Count == 0 || interval != _lastInterval)
        {
            _samples[(_head + Count) % _samples.Length] = new RamBaseline(grouped);
            Count++;
            _lastInterval = interval;
        }
        return oldest?.Timestamp < now ? oldest : null;
    }
}
