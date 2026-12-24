using System.Runtime.InteropServices;

namespace Bloxstrap.Utility
{
    /// <summary>
    /// Waits for a few milliseconds without drifting. Thread.Sleep(1) can take twice as long, which matters when 1 ms is the whole point.
    /// Each thread needs its own.
    /// </summary>
    internal sealed class PreciseClock : IDisposable
    {
        private const uint CREATE_WAITABLE_TIMER_HIGH_RESOLUTION = 2;
        private const uint TIMER_ALL_ACCESS = 0x1F0003;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateWaitableTimerExW(IntPtr attributes, string? name, uint flags, uint access);

        [DllImport("kernel32.dll")]
        private static extern bool SetWaitableTimer(IntPtr timer, ref long dueTime, int period, IntPtr routine, IntPtr argument, bool resume);

        [DllImport("kernel32.dll")]
        private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        // only exists since Windows 10 1803
        private readonly IntPtr _timer = CreateWaitableTimerExW(IntPtr.Zero, null, CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, TIMER_ALL_ACCESS);
        private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
        private double _next = 0;

        public double NowMs => _stopwatch.Elapsed.TotalMilliseconds;

        /// <summary>
        /// Counts from when the last wait was supposed to end, so the time spent on everything else is made up for
        /// </summary>
        public void Wait(int milliseconds)
        {
            double now = NowMs;

            // too far behind to catch up
            if (now - _next > 5)
                _next = now;

            _next += milliseconds;

            double remaining = _next - now;

            if (remaining < 0.1)
                return;

            if (_timer != IntPtr.Zero)
            {
                long dueTime = -(long)(remaining * 10_000);

                if (SetWaitableTimer(_timer, ref dueTime, 0, IntPtr.Zero, IntPtr.Zero, false))
                {
                    WaitForSingleObject(_timer, (uint)milliseconds + 50);
                    return;
                }
            }

            Thread.Sleep((int)Math.Ceiling(remaining));
        }

        public void Dispose()
        {
            if (_timer != IntPtr.Zero)
                CloseHandle(_timer);
        }
    }
}
