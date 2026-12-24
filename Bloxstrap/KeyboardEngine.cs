using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.InteropServices;

using Bloxstrap.Core;

namespace Bloxstrap
{
    /// <summary>
    /// Connects <see cref="KeyboardRules"/> to Windows: low level keyboard and mouse hooks on one side and SendInput on the other.
    /// Nothing is read from or written to the game, and keys are never stored or logged.
    /// </summary>
    public sealed class KeyboardEngine : IDisposable
    {
        private const string LOG_IDENT = "KeyboardEngine";

        private const int WH_KEYBOARD_LL = 13;
        private const int WH_MOUSE_LL = 14;
        private const int WM_QUIT = 0x12;
        private const int WM_MBUTTONDOWN = 0x207;
        private const int WM_MBUTTONUP = 0x208;
        private const int WM_XBUTTONDOWN = 0x20B;
        private const int WM_XBUTTONUP = 0x20C;
        private const uint LLKHF_INJECTED = 0x10;
        private const uint LLKHF_UP = 0x80;
        private const uint LLMHF_INJECTED = 0x1;

        // a wait longer than this gets split, so that leaving the game still stops it right away
        private const int LongestWait = 25;

        // lets us recognise our own key strokes, so that they don't trigger the macros again
        private static readonly IntPtr Marker = new(0x424C5853);

        private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct KeyInfo
        {
            public uint Key;
            public uint ScanCode;
            public uint Flags;
            public uint Time;
            public IntPtr ExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MouseInfo
        {
            public int X;
            public int Y;
            public uint Data;
            public uint Flags;
            public uint Time;
            public IntPtr ExtraInfo;
        }

        // INPUT with its keyboard and mouse parts, as laid out on 64-bit
        [StructLayout(LayoutKind.Explicit, Size = 40)]
        private struct Input
        {
            [FieldOffset(0)] public uint Type;

            [FieldOffset(8)] public ushort Key;
            [FieldOffset(10)] public ushort ScanCode;
            [FieldOffset(12)] public uint Flags;
            [FieldOffset(24)] public IntPtr ExtraInfo;

            [FieldOffset(16)] public uint MouseData;
            [FieldOffset(20)] public uint MouseFlags;
            [FieldOffset(32)] public IntPtr MouseExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Message
        {
            public IntPtr Window;
            public uint Id;
            public IntPtr WParam;
            public IntPtr LParam;
            public uint Time;
            public int X;
            public int Y;
            public uint Private;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookExW(int id, HookProc callback, IntPtr module, uint threadId);

        [DllImport("user32.dll")]
        private static extern bool UnhookWindowsHookEx(IntPtr hook);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern int GetMessageW(out Message message, IntPtr window, uint min, uint max);

        [DllImport("user32.dll")]
        private static extern bool PostThreadMessageW(uint threadId, uint message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint count, Input[] inputs, int size);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKeyW(uint code, uint type);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetModuleHandleW(string? name);

        [DllImport("winmm.dll")]
        private static extern uint timeBeginPeriod(uint milliseconds);

        [DllImport("winmm.dll")]
        private static extern uint timeEndPeriod(uint milliseconds);

        private readonly KeyboardRules _rules;
        private readonly Func<bool> _isActive;
        private readonly object _rulesLock = new();

        private readonly BlockingCollection<KeyStroke[]> _strokes = new();
        private readonly ConcurrentDictionary<int, CancellationTokenSource> _taps = new();
        private readonly ConcurrentDictionary<int, CancellationTokenSource> _combos = new();
        private readonly int _tapMs;

        // two combos mixed together would be neither of them, so each one gets the keyboard just for itself while it runs.
        // keys that are only being repeated can share it with one another.
        private readonly ReaderWriterLockSlim _turn = new();
        private int _waitingOnce;

        private readonly Thread _hookThread;
        private readonly Thread _sendThread;
        private readonly Timer _focusTimer;
        private readonly HookProc _callback;
        private readonly HookProc _mouseCallback;
        private readonly ManualResetEventSlim _started = new();

        private uint _hookThreadId;
        private bool _wasActive;
        private int _disposed;

        /// <summary>
        /// The key and the real interval between its taps, for whoever wants to show it. Comes from another thread.
        /// </summary>
        public event Action<int, double>? Measured;

        public KeyboardEngine(KeyboardConfig config, Func<bool> isActive)
        {
            _rules = new(config);
            _tapMs = config.Sanitize().TapMs;
            _isActive = isActive;
            _callback = OnKey;
            _mouseCallback = OnMouse;

            timeBeginPeriod(1);

            _sendThread = new(SendLoop) { IsBackground = true, Name = "Keyboard sender", Priority = ThreadPriority.AboveNormal };
            _sendThread.Start();

            // the hook gets called on the thread that made it, and Windows drops it if it takes too long to answer
            _hookThread = new(HookLoop) { IsBackground = true, Name = "Keyboard hook", Priority = ThreadPriority.Highest };
            _hookThread.Start();
            _started.Wait(TimeSpan.FromSeconds(3));

            _focusTimer = new(_ => CheckFocus(), null, 50, 50);
        }

        /// <summary>
        /// Whether the window in focus belongs to the given process
        /// </summary>
        public static bool IsProcessFocused(int processId)
        {
            GetWindowThreadProcessId(GetForegroundWindow(), out int focused);
            return focused == processId;
        }

        private void HookLoop()
        {
            _hookThreadId = GetCurrentThreadId();

            IntPtr hook = SetWindowsHookExW(WH_KEYBOARD_LL, _callback, GetModuleHandleW(null), 0);

            if (hook == IntPtr.Zero)
                App.Logger.WriteLine(LOG_IDENT, $"Failed to set the hook: {new Win32Exception(Marshal.GetLastWin32Error()).Message}");
            else
                App.Logger.WriteLine(LOG_IDENT, "Started");

            // every single movement of the mouse goes through this one, so it's only there when it's needed
            IntPtr mouseHook = _rules.UsesMouse ? SetWindowsHookExW(WH_MOUSE_LL, _mouseCallback, GetModuleHandleW(null), 0) : IntPtr.Zero;

            if (_rules.UsesMouse && mouseHook == IntPtr.Zero)
                App.Logger.WriteLine(LOG_IDENT, $"Failed to set the mouse hook: {new Win32Exception(Marshal.GetLastWin32Error()).Message}");

            _started.Set();

            if (hook == IntPtr.Zero && mouseHook == IntPtr.Zero)
                return;

            while (GetMessageW(out _, IntPtr.Zero, 0, 0) > 0)
            {
            }

            if (hook != IntPtr.Zero)
                UnhookWindowsHookEx(hook);

            if (mouseHook != IntPtr.Zero)
                UnhookWindowsHookEx(mouseHook);
        }

        private IntPtr OnKey(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code == 0)
            {
                var info = Marshal.PtrToStructure<KeyInfo>(lParam);

                // strokes made by other programs are left alone too, otherwise two macro programs could feed each other forever
                if (info.ExtraInfo != Marker && (info.Flags & LLKHF_INJECTED) == 0 && Handle((int)info.Key, (info.Flags & LLKHF_UP) == 0))
                    return new IntPtr(1);
            }

            return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }

        private IntPtr OnMouse(int code, IntPtr wParam, IntPtr lParam)
        {
            int message = (int)wParam;

            if (code == 0 && message is WM_MBUTTONDOWN or WM_MBUTTONUP or WM_XBUTTONDOWN or WM_XBUTTONUP)
            {
                var info = Marshal.PtrToStructure<MouseInfo>(lParam);
                int key = message is WM_MBUTTONDOWN or WM_MBUTTONUP ? 4 : info.Data >> 16 == 1 ? 5 : 6;

                if (info.ExtraInfo != Marker && (info.Flags & LLMHF_INJECTED) == 0 && Handle(key, message is WM_MBUTTONDOWN or WM_XBUTTONDOWN))
                    return new IntPtr(1);
            }

            return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }

        /// <returns>Whether the game shouldn't get the original one</returns>
        private bool Handle(int key, bool down)
        {
            bool swallow;
            bool paused;
            bool wasPaused;

            lock (_rulesLock)
            {
                var output = new List<KeyCommand>();

                wasPaused = _rules.Paused;
                swallow = _rules.Process(key, down, _isActive(), IsModifierDown(), output);
                paused = _rules.Paused;

                Execute(output);
            }

            if (paused != wasPaused)
                Task.Run(() => Console.Beep(paused ? 440 : 880, 90));

            return swallow;
        }

        private static bool IsModifierDown()
            => GetAsyncKeyState(0x11) < 0 || GetAsyncKeyState(0x12) < 0 || GetAsyncKeyState(0x5B) < 0 || GetAsyncKeyState(0x5C) < 0;

        private void CheckFocus()
        {
            lock (_rulesLock)
            {
                if (_disposed != 0)
                    return;

                bool active = _isActive();

                if (_wasActive && !active)
                    ReleaseAll();

                _wasActive = active;
            }
        }

        private void ReleaseAll()
        {
            var output = new List<KeyCommand>();
            _rules.ReleaseAll(output);
            Execute(output);
        }

        private void Execute(List<KeyCommand> commands)
        {
            foreach (var command in commands)
            {
                switch (command)
                {
                    // sent from another thread, since the hook has to answer before Windows moves on to the next key
                    case SendStrokes send:
                        _strokes.Add(send.Strokes);
                        break;

                    case StartTaps start:
                        var source = new CancellationTokenSource();

                        if (_taps.TryRemove(start.Key, out var previous))
                            previous.Cancel();

                        _taps[start.Key] = source;
                        new Thread(() => TapLoop(start, source.Token)) { IsBackground = true, Name = "Keyboard taps", Priority = ThreadPriority.AboveNormal }.Start();
                        break;

                    // a boost tap always finishes, only the last tap waits for the finger to leave the key
                    case StopTaps stop:
                        if (_taps.TryRemove(stop.Key, out var running))
                            running.Cancel();

                        break;

                    case StartCombo start:
                        var comboSource = new CancellationTokenSource();

                        // pressed again before the last one got to the end
                        if (start.Combo.Mode == KeyComboMode.Once && _combos.ContainsKey(start.Combo.Trigger))
                            break;

                        _combos[start.Combo.Trigger] = comboSource;
                        new Thread(() => ComboLoop(start.Combo, comboSource)) { IsBackground = true, Name = "Keyboard combo", Priority = ThreadPriority.AboveNormal }.Start();
                        break;

                    case StopCombo stop:
                        if (_combos.TryRemove(stop.Trigger, out var runningCombo))
                            runningCombo.Cancel();

                        break;
                }
            }
        }

        private bool CanSend => _disposed == 0 && _isActive();

        private void TapLoop(StartTaps taps, CancellationToken released)
        {
            using var clock = new PreciseClock();

            var down = new KeyStroke(taps.Key, true);
            var up = new KeyStroke(taps.Key, false);

            if (taps.Count == 0)
            {
                var meter = new IntervalMeter();

                do
                {
                    _turn.EnterReadLock();

                    try
                    {
                        Send(down);
                        Measure(meter, taps.Key, clock);
                        clock.Wait(_tapMs);
                        Send(up);
                    }
                    finally
                    {
                        _turn.ExitReadLock();
                    }
                }
                while (Wait(clock, taps.IntervalMs, released) && CanSend);

                return;
            }

            for (int i = 1; i < taps.Count && CanSend; i++)
            {
                Send(down, up);
                clock.Wait(taps.IntervalMs);
            }

            Send(down);
            released.WaitHandle.WaitOne();
            Send(up);
        }

        private void ComboLoop(KeyCombo combo, CancellationTokenSource source)
        {
            using var clock = new PreciseClock();

            var script = ComboScript.Build(combo, _tapMs);
            var meter = new IntervalMeter();

            // a quick tap still does the whole thing once, and it's only after that that letting go stops it halfway
            var canCancel = combo.Mode == KeyComboMode.Toggle ? source.Token : CancellationToken.None;

            do
            {
                TakeTurn(combo.Mode == KeyComboMode.Once);

                try
                {
                    foreach (var action in script)
                    {
                        // never in between a key going down and coming back up
                        if ((action.Down || action.Key == 0) && (canCancel.IsCancellationRequested || !CanSend))
                            break;

                        if (action.Key != 0)
                            Send(new KeyStroke(action.Key, action.Down));

                        if (action.Down)
                            Measure(meter, combo.Trigger, clock);

                        Wait(clock, action.WaitMs, canCancel);
                    }
                }
                finally
                {
                    _turn.ExitWriteLock();
                }

                canCancel = source.Token;
            }
            while (combo.Mode != KeyComboMode.Once && !source.IsCancellationRequested && CanSend);

            _combos.TryRemove(new KeyValuePair<int, CancellationTokenSource>(combo.Trigger, source));
        }

        /// <summary>
        /// A combo that only runs once goes ahead of the ones that are being repeated
        /// </summary>
        private void TakeTurn(bool once)
        {
            if (once)
            {
                Interlocked.Increment(ref _waitingOnce);
                _turn.EnterWriteLock();
                Interlocked.Decrement(ref _waitingOnce);
                return;
            }

            while (Volatile.Read(ref _waitingOnce) != 0)
                Thread.Sleep(1);

            _turn.EnterWriteLock();
        }

        /// <returns>false if it got cancelled</returns>
        private bool Wait(PreciseClock clock, int milliseconds, CancellationToken cancel)
        {
            for (int left = milliseconds; left > 0; left -= LongestWait)
            {
                clock.Wait(Math.Min(left, LongestWait));

                if (cancel.IsCancellationRequested || milliseconds > LongestWait && !CanSend)
                    return false;
            }

            return !cancel.IsCancellationRequested;
        }

        private void Measure(IntervalMeter meter, int key, PreciseClock clock)
        {
            if (Measured is null)
                return;

            meter.Tap(clock.NowMs);

            if (meter.AverageMs is double average)
                Measured?.Invoke(key, average);
        }

        private void SendLoop()
        {
            foreach (var strokes in _strokes.GetConsumingEnumerable())
                Send(strokes);
        }

        private static void Send(params KeyStroke[] strokes)
        {
            var inputs = Array.ConvertAll(strokes, x => x.Key <= 6 ? CreateMouseInput(x) : CreateKeyInput(x));
            uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());

            if (sent != inputs.Length)
                App.Logger.WriteLine(LOG_IDENT, $"Only {sent} of {inputs.Length} strokes were accepted (error {Marshal.GetLastWin32Error()})");
        }

        private static Input CreateKeyInput(KeyStroke stroke)
        {
            const uint INPUT_KEYBOARD = 1;
            const uint KEYEVENTF_EXTENDEDKEY = 1;
            const uint KEYEVENTF_KEYUP = 2;
            const uint MAPVK_VK_TO_VSC_EX = 4;

            uint scanCode = MapVirtualKeyW((uint)stroke.Key, MAPVK_VK_TO_VSC_EX);
            uint flags = stroke.Down ? 0 : KEYEVENTF_KEYUP;

            if ((scanCode & 0xFF00) != 0)
                flags |= KEYEVENTF_EXTENDEDKEY;

            return new()
            {
                Type = INPUT_KEYBOARD,
                // text boxes use the key code and games tend to use the scan code, so both have to be there
                Key = (ushort)stroke.Key,
                ScanCode = (ushort)(scanCode & 0xFF),
                Flags = flags,
                ExtraInfo = Marker
            };
        }

        private static Input CreateMouseInput(KeyStroke stroke)
        {
            const uint INPUT_MOUSE = 0;

            // MOUSEEVENTF_*, where letting go is always the next bit
            uint pressed = stroke.Key switch
            {
                1 => 0x2,
                2 => 0x8,
                4 => 0x20,
                _ => 0x80
            };

            return new()
            {
                Type = INPUT_MOUSE,
                MouseData = stroke.Key >= 5 ? (uint)stroke.Key - 4 : 0,
                MouseFlags = stroke.Down ? pressed : pressed << 1,
                MouseExtraInfo = Marker
            };
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;

            _focusTimer.Dispose();
            PostThreadMessageW(_hookThreadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            _hookThread.Join(1000);

            lock (_rulesLock)
                ReleaseAll();

            foreach (var source in _taps.Values.Concat(_combos.Values))
                source.Cancel();

            _strokes.CompleteAdding();
            _sendThread.Join(1000);
            timeEndPeriod(1);

            App.Logger.WriteLine(LOG_IDENT, "Stopped");
        }
    }
}
