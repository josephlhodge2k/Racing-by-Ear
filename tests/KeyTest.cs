using System.Runtime.InteropServices; using RacingByEar.UI;
/// <summary>Holding keys while a screen reader runs. The stand-in screen reader grabs a key first and passes on only a quick tap, which is what JAWS
/// does with the arrows. It uses F23, a key no keyboard here has, and nothing from it ever leaves the test.</summary>
static class KeyTest
{
    delegate IntPtr Proc(int c, IntPtr m, IntPtr d); [StructLayout(LayoutKind.Sequential)] struct Info { public uint Vk, Scan, Flags, Time; public UIntPtr Extra; }
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr mod, uint t); [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h); [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr m, IntPtr d); [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra); [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string? n);
    const byte F23 = 0x86; static readonly UIntPtr Finger = (UIntPtr)777, Reader = (UIntPtr)778;
    static void Pump(int ms) { var w = System.Diagnostics.Stopwatch.StartNew(); do { Application.DoEvents(); Thread.Sleep(2); } while (w.ElapsedMilliseconds < ms); }
    static void Send(bool up) { keybd_event(F23, 0, up ? 2u : 0, Finger); Pump(15); }
    /// <summary>Gives a busy computer up to a second to deliver a key.</summary>
    static bool Soon(Func<bool> f) { var w = System.Diagnostics.Stopwatch.StartNew(); while (!f() && w.ElapsedMilliseconds < 1000) Pump(5); return f(); }
    public static void Run(Action<bool, string> check) { Rules(check); KeyHook.TestFinger = (IntPtr)777; try { Hooks(check); } finally { KeyHook.TestFinger = IntPtr.Zero; } }

    static void Hooks(Action<bool, string> check)
    {
        int grabbed = 0; bool programSees = false; int programPresses = 0; Info I(IntPtr d) => Marshal.PtrToStructure<Info>(d);
        Proc program = (c, m, d) => { if (c == 0 && I(d).Vk == F23) { bool up = (I(d).Flags & 0x80) != 0; if (!up && !programSees) programPresses++; programSees = !up; return (IntPtr)1; } return CallNextHookEx(IntPtr.Zero, c, m, d); };
        Proc reader = (c, m, d) => { if (c == 0 && I(d).Vk == F23 && I(d).Extra != Reader) { if ((I(d).Flags & 0x80) == 0) { grabbed++; keybd_event(F23, 0, 0, Reader); keybd_event(F23, 0, 2, Reader); } return (IntPtr)1; } return CallNextHookEx(IntPtr.Zero, c, m, d); };
        IntPtr mod = GetModuleHandle(null), hp = SetWindowsHookEx(13, program, mod, 0), hr = SetWindowsHookEx(13, reader, mod, 0);
        try
        {
            for (int i = 0; i < 8; i++) Send(false); check(!programSees && programPresses > 3 && grabbed > 3, $"without the fix, a held key reaches the game as {programPresses} taps and never stays down"); Send(true);
            using var k = new KeyHook(() => true, new() { Keys.F23 }); k.Start(); check(k.Working, "the game's key listener starts"); k.Driving = true; grabbed = 0; int kept = 0, hits = 0; for (int i = 0; i < 8; i++) { Send(false); if (k.IsDown(Keys.F23)) kept++; } while (k.TryTake(out _)) hits++;
            check(kept == 8 && hits == 1 && grabbed == 0, $"with the fix, it stays down ({kept} of 8 checks), counts as {hits} press, and the screen reader is not bothered"); Send(true); check(Soon(() => !k.IsDown(Keys.F23)), "letting go lets go");
            UnhookWindowsHookEx(hr); hr = SetWindowsHookEx(13, reader, mod, 0); Pump(50); int late = 0; grabbed = 0; while (late < 20 && !k.IsDown(Keys.F23)) { Send(false); late++; } kept = 0; for (int i = 0; i < 8; i++) { Send(false); if (k.IsDown(Keys.F23)) kept++; } check(kept == 8 && late <= 4 && grabbed <= 4, $"it still works after the screen reader steps back in front (caught on repeat {late}, then {kept} of 8, reader got {grabbed})"); Send(true);
            k.Driving = false; grabbed = 0; Send(false); Send(true); check(Soon(() => grabbed == 1), $"in menus the screen reader gets the key first ({grabbed})"); k.Driving = true; k.Stop(); grabbed = 0; Send(false); Send(true); check(Soon(() => grabbed == 1) && !k.IsDown(Keys.F23), "in another program the game hears nothing");
        }
        finally { keybd_event(F23, 0, 2, Finger); Pump(30); UnhookWindowsHookEx(hr); UnhookWindowsHookEx(hp); GC.KeepAlive(program); GC.KeepAlive(reader); }
    }

    public static void Rules(Action<bool, string> check)
    {
        bool front = true; KeyHook New(bool drive = true) => new(() => front) { Driving = drive }; bool D(KeyHook k, Keys v, bool sent = false, bool pad = false) => k.Take((uint)v, false, !pad && v is Keys.Up or Keys.Down or Keys.Left or Keys.Right && !pad, sent); bool U(KeyHook k, Keys v, bool sent = false) => k.Take((uint)v, true, true, sent); int Hits(KeyHook k) { int n = 0; while (k.TryTake(out _)) n++; return n; }
        var a = New(); check(D(a, Keys.Up) && D(a, Keys.Left) && D(a, Keys.LShiftKey) && a.IsDown(Keys.Up) && a.IsDown(Keys.Left), "gas, steering and a shift all work together"); check(U(a, Keys.LShiftKey) && D(a, Keys.LShiftKey) && Hits(a) == 4 && a.IsDown(Keys.Up), "shifting again never lifts the gas");
        a = New(); D(a, Keys.Up); U(a, Keys.Up, true); check(a.IsDown(Keys.Up), "a tap from the screen reader cannot lift your foot"); U(a, Keys.Up); check(!a.IsDown(Keys.Up), "your own finger can"); D(a, Keys.Up, true); U(a, Keys.Up, true); check(!a.IsDown(Keys.Up), "and a sent tap cannot stick the gas down");
        a = New(); D(a, Keys.Enter); for (int i = 0; i < 9; i++) D(a, Keys.Enter); check(Hits(a) == 1, "holding Enter shifts down once");
        a = New(false); check(!D(a, Keys.Enter) && D(a, Keys.Enter) && D(a, Keys.Enter), "holding Enter in a menu chooses once"); a.Driving = true; check(D(a, Keys.Enter) && Hits(a) == 0, "and does not shift when the race begins"); check(!U(a, Keys.Enter), "Windows still hears it released");
        a = New(false); D(a, Keys.Up); a.Driving = true; D(a, Keys.Up); check(a.IsDown(Keys.Up) && !U(a, Keys.Up) && !a.IsDown(Keys.Up), "gas held on the way in from a menu counts");
        a = New(); D(a, Keys.Up); D(a, Keys.Escape); Hits(a); a.Driving = false; check(D(a, Keys.Escape) && D(a, Keys.Escape), "holding Escape pauses once"); a.Driving = true; check(a.IsDown(Keys.Up), "gas still held after a pause still works"); U(a, Keys.Up); check(!a.IsDown(Keys.Up), "until you let go");
        foreach (var (mod, name) in new[] { (Keys.Insert, "Insert"), (Keys.CapsLock, "Caps Lock"), (Keys.LMenu, "Alt"), (Keys.LControlKey, "Control") }) { a = New(); check(!D(a, mod) && !D(a, Keys.Up) && !D(a, Keys.T) && Hits(a) == 0, $"{name} with a key still goes to the screen reader or Windows"); }
        a = New(); check(!D(a, Keys.Up, pad: true) && !D(a, Keys.LControlKey) && !D(a, Keys.F12), "number pad reading keys, Control and other keys are left alone"); front = false; check(!D(New(), Keys.Up), "nothing is taken when another window is in front"); front = true;
        a = New(); a.Take((uint)Keys.LShiftKey, false, false, false); a.Take((uint)Keys.RShiftKey, false, false, false); check(Hits(a) == 1, "two Shift keys at once are one shift");
    }
}
