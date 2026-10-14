using System;

namespace ArrowCanvas.Core
{
    public interface IClock
    {
        DateTime LocalNow { get; }
        long UnixNow { get; }
    }

    /// <summary>Device clock. Daily challenges use the local calendar date by design.</summary>
    public sealed class SystemClock : IClock
    {
        public DateTime LocalNow => DateTime.Now;
        public long UnixNow => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    }

    /// <summary>Controllable clock for tests and QA (date travel without changing the device clock).</summary>
    public sealed class ManualClock : IClock
    {
        public DateTime LocalNow { get; set; }
        public long UnixNow { get; set; }

        public ManualClock(DateTime local, long unix)
        {
            LocalNow = local;
            UnixNow = unix;
        }
    }
}
