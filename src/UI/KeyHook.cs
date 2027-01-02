using System.Collections.Concurrent;
using System.Runtime.InteropServices;
namespace RacingByEar.UI;

/// <summary>Hears the keyboard before a screen reader does, while the game is the window in front. JAWS keeps the arrow keys for its own
/// reading commands and hands a program only quick taps, so a held gas pedal would never stay down. While you drive, the driving keys go
/// straight to the car. Every other key, and any combination with Insert, Caps Lock, Control, Alt or Windows, still reaches the screen reader.</summary>
internal sealed class KeyHook : IDisposable
{
    private delegate IntPtr Proc(int code, IntPtr msg, IntPtr data);
    [StructLayout(LayoutKind.Sequential)] private struct Info { public uint Vk, Scan, Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] private struct Msg { public IntPtr Hwnd; public uint Id; public IntPtr W, L; public uint Time; public int X, Y; }
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr mod, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr msg, IntPtr data);
    [DllImport("user32.dll")] private static extern int GetMessage(out Msg m, IntPtr h, uint a, uint b);
    [DllImport("user32.dll")] private static extern bool PostThreadMessage(uint thread, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] private static extern UIntPtr SetTimer(IntPtr h, UIntPtr id, uint ms, IntPtr proc);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll")] private static extern IntPtr GetModuleHandle(string? name);

    /// <summary>Every key the car answers to.</summary>
    public static readonly HashSet<Keys> CarKeys = new() { Keys.Up, Keys.Down, Keys.Left, Keys.Right, Keys.ShiftKey, Keys.Enter, Keys.Space, Keys.Escape, Keys.F1, Keys.P, Keys.C, Keys.S, Keys.F, Keys.D, Keys.A, Keys.B, Keys.T, Keys.L, Keys.W, Keys.Y, Keys.N, Keys.G, Keys.R, Keys.D1, Keys.D2, Keys.D3, Keys.D4, Keys.NumPad1, Keys.NumPad2, Keys.NumPad3, Keys.NumPad4 };
    private readonly HashSet<Keys> _wanted; private readonly Func<bool> _inFront; private readonly object _k = new(); private readonly HashSet<uint> _down = new(), _owned = new(), _sent = new(); private readonly HashSet<Keys> _held = new(); private readonly ConcurrentQueue<Keys> _hits = new();
    private readonly Proc _proc; private Thread? _thread; private uint _id; private volatile bool _driving; private readonly ManualResetEventSlim _up = new(false);
    public bool Working { get; private set; }

    public KeyHook(Func<bool> inFront, HashSet<Keys>? wanted = null) { _inFront = inFront; _wanted = wanted ?? CarKeys; _proc = Hook; }

    /// <summary>On while you are in the car, off in menus so your screen reader can use the arrows there.</summary>
    public bool Driving { get => _driving; set { lock (_k) { _driving = value; if (!value) _hits.Clear(); } } }
    public bool IsDown(Keys k) { lock (_k) return _driving && _held.Contains(k); }
    public bool TryTake(out Keys k) => _hits.TryDequeue(out k);

    /// <summary>Called when the game comes to the front.</summary>
    public void Start()
    {
        if (_thread != null) return; _up.Reset(); lock (_k) { _down.Clear(); _owned.Clear(); _sent.Clear(); _held.Clear(); }
        _thread = new Thread(Loop) { IsBackground = true, Name = "Keyboard", Priority = ThreadPriority.AboveNormal }; _thread.Start(); _up.Wait(1000);
    }
    /// <summary>Called when another program comes to the front: the game then hears nothing you type.</summary>
    public void Stop() { var t = _thread; if (t == null) return; _thread = null; PostThreadMessage(_id, 0x12, IntPtr.Zero, IntPtr.Zero); t.Join(500); lock (_k) { _down.Clear(); _owned.Clear(); _sent.Clear(); _held.Clear(); } _hits.Clear(); Working = false; }
    public void Dispose() => Stop();

    private void Loop()
    {
        _id = GetCurrentThreadId(); IntPtr mod = GetModuleHandle(null), h = SetWindowsHookEx(13, _proc, mod, 0); Working = h != IntPtr.Zero; SetTimer(IntPtr.Zero, UIntPtr.Zero, 5000, IntPtr.Zero); _up.Set();
        // The newest listener hears a key first. Step back to the front when a screen reader has got ahead, which shows as keys it passes on, and now and
        // then in case Windows dropped us. Never do the routine step while keys are in use: a key landing at that instant could slip past.
        while (GetMessage(out var m, IntPtr.Zero, 0, 0) > 0) if (m.Id == Front || m.Id == 0x113 && Quiet()) { var n = SetWindowsHookEx(13, _proc, mod, 0); if (n != IntPtr.Zero) { if (h != IntPtr.Zero) UnhookWindowsHookEx(h); h = n; Working = true; } }
        if (h != IntPtr.Zero) UnhookWindowsHookEx(h);
    }

    private const uint Front = 0x8001; private long _last; private bool Quiet() { lock (_k) return _down.Count == 0 && Environment.TickCount64 - _last > 1000; }
    /// <summary>Tests mark their own presses with this, so they count as a finger and not as something a program sent.</summary>
    internal static IntPtr TestFinger;

    private IntPtr Hook(int code, IntPtr msg, IntPtr data)
    {
        if (code == 0) { var i = Marshal.PtrToStructure<Info>(data); bool sent = (i.Flags & 0x10) != 0 && (TestFinger == IntPtr.Zero || i.Extra != TestFinger); _last = Environment.TickCount64;
            bool take = Take(i.Vk, (i.Flags & 0x80) != 0, (i.Flags & 1) != 0, sent); if (take && sent) PostThreadMessage(_id, Front, IntPtr.Zero, IntPtr.Zero); if (take) return (IntPtr)1; }
        return CallNextHookEx(IntPtr.Zero, code, msg, data);
    }

    /// <summary>True to keep the key for the game. Separate from Windows so it can be tested on its own.</summary>
    internal bool Take(uint vk, bool up, bool extended, bool injected)
    {
        var key = (Keys)vk is Keys.LShiftKey or Keys.RShiftKey ? Keys.ShiftKey : (Keys)vk;
        lock (_k)
        {
            if (up)
            {   // a tap sent by another program must not lift a key your finger is still on
                if (injected && _down.Contains(vk) && !_sent.Contains(vk)) return _owned.Contains(vk);
                _down.Remove(vk); _sent.Remove(vk); if (!(key == Keys.ShiftKey && (_down.Contains(0xA0) || _down.Contains(0xA1)))) _held.Remove(key); return _owned.Remove(vk);
            }
            bool first = !_down.Contains(vk); if (!injected) _sent.Remove(vk); if (!first && _owned.Contains(vk)) return true;       // still held: one press, not many
            if (!_inFront()) return false;
            if (!_driving)
            {
                if (injected) return false; _down.Add(vk); return !first && key is Keys.Enter or Keys.Escape or Keys.Back && !first;
            }
            bool arrow = key is Keys.Up or Keys.Down or Keys.Left or Keys.Right; bool chord = Any(0x2D, 0x14, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C);
            if (injected) { if (!first) return true; } else _down.Add(vk);
            if (!_wanted.Contains(key) || chord || arrow && !extended) return false;                // the number pad arrows stay with the screen reader
            if (!first) { if (arrow) _held.Add(key); return true; }                                // held since the menu: it drives, but is not a new press
            _down.Add(vk); _owned.Add(vk); if (injected) _sent.Add(vk); if (_held.Add(key)) _hits.Enqueue(key); return true;
        }
    }
    private bool Any(params uint[] v) { foreach (uint x in v) if (_down.Contains(x)) return true; return false; }
}
