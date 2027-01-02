using System.Reflection; using RacingByEar.Data; using RacingByEar.Game; using RacingByEar.UI; using RacingByEar.Modes;
/// <summary>Runs the real window off screen and presses real key messages.</summary>
static class UiDrive
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetKeyboardState(byte[] b); [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetKeyboardState(byte[] b);
    /// <summary>What this window believes about Alt, which can be stale after Alt+Tab. Touches nothing outside the test.</summary>
    static void StaleAlt(bool on) { var b = new byte[256]; GetKeyboardState(b); b[0x12] = b[0xA4] = (byte)(on ? 0x80 : 0); SetKeyboardState(b); }
    static MainForm f = null!; static int fails; static Control C => (Control)typeof(MainForm).GetField("_content", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(f)!; static ListBox L => (ListBox)C; static string Name => C.AccessibleName ?? "";
    static void Check(bool ok, string w) { if (!ok) fails++; Console.WriteLine((ok ? "ok    " : "FAIL  ") + w); }
    static void Pump(int ms) { var w = System.Diagnostics.Stopwatch.StartNew(); do { Application.DoEvents(); Thread.Sleep(2); } while (w.ElapsedMilliseconds < ms); }
    static void Down(Keys k) => SendMessage(C.Handle, 0x100, (IntPtr)(int)k, (IntPtr)1); static void Up(Keys k) => SendMessage(C.Handle, 0x101, (IntPtr)(int)k, (IntPtr)1);
    static void Key(Keys k, int ms = 30) { var c = C; Down(k); Pump(ms); if (C == c) Up(k); Pump(20); }
    static void Go(string starts) { for (int i = 0; i < L.Items.Count; i++) if (L.Items[i].ToString()!.StartsWith(starts)) { L.SelectedIndex = i; Key(Keys.Enter); return; } Check(false, $"no item '{starts}' in {Name}: {string.Join(" | ", L.Items.Cast<object>())}"); }
    static void Shot(string n) { using var b = new Bitmap(f.Width, f.Height); f.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height)); b.Save(Path.Combine(Path.GetTempPath(), "rbe", n + ".png")); }
    static Race R => ((TrackView)C).Race;
    static bool RaceOut(int sec) { var bot = new Bot(); string last = ""; TrackView.Robot = (r, i, d) => { string now = f.SoundForTests.Last; if (now != last) bot.Heard += last = now; bot.Drive(r, i, d); }; TrackView.Speed = 12; var w = System.Diagnostics.Stopwatch.StartNew(); while (C is TrackView && w.Elapsed.TotalSeconds < sec) Pump(50); TrackView.Robot = null; TrackView.Speed = 1; return C is ListBox; }
    public static int Run(string part)
    {
        Store.Folder += "-" + part; if (Directory.Exists(Store.Folder)) Directory.Delete(Store.Folder, true); Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "rbe")); Store.Save("settings", new Settings { EngineVolume = 0, TrafficVolume = 0, WallVolume = 0, CueVolume = 0, EffectsVolume = 0, VoiceVolume = 0, LapChoice = 0, Track = part == "season" ? "Daytona" : "Martinsville", Manual = part == "race", Start = part == "race" ? 0 : 2 });
        Application.ThreadException += (_, e) => { fails++; Console.WriteLine("EXCEPTION " + e.Exception); }; MainForm.PauseWhenAway = false; Application.AddMessageFilter(new NoRealKeys()); f = new MainForm { StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ShowInTaskbar = false }; f.Show(); Pump(2500); Check(Name.Contains("Main menu"), "opens on: " + Name);
        if (part == "menus")
        {
            foreach (var p in new[] { "Race", "Practice", "Learn the sounds", "How to play", "Keys", "Drivers and tracks", "Settings" })
            {
                Go(p); Check(L.Items.Count > 2, $"{p}: {L.Items.Count} lines, first: {L.Items[0]}"); if (p == "Learn the sounds") for (int i = 0; i < L.Items.Count - 1; i++) { L.SelectedIndex = i; Key(Keys.Enter); }
                if (p is "Race" or "Settings" or "Practice") for (int i = 0; i < L.Items.Count; i++) { L.SelectedIndex = i; string was = L.Items[i].ToString()!; Key(Keys.Right); if (L.Items[i].ToString() != was) { Console.WriteLine($"        {was}  ->  {L.Items[i]}"); Key(Keys.Left); if (L.Items[i].ToString() != was && !was.EndsWith(": 0")) Check(false, "left did not undo right: " + was); } }
                Key(Keys.Escape); Check(Name.Contains("ain menu"), "escape returns");
            }
            Go("Race"); Go("Driver"); Check(L.Items.Count == 22 && L.SelectedItem!.ToString()!.Contains("Elliott"), "22 drivers, starting on " + L.SelectedItem); Go("Dale Earnhardt"); Check(L.Items[1].ToString()!.Contains("Earnhardt"), L.Items[1].ToString()!); Go("Track"); Go("Bristol"); Check(L.Items[2].ToString()!.Contains("Bristol"), L.Items[2].ToString()!); Key(Keys.Escape);
        }
        if (part == "race")
        {
            Go("Race"); Go("Start your engines"); Check(C is TrackView && R.Opt.Mode == Mode.Qualify, "qualifying starts"); Pump(300); Check(RaceOut(60), "qualified: " + Name); Go("See all"); Check(L.Items.Count == 23, "times: " + L.Items[0] + " ... " + L.Items[21]); Key(Keys.Escape); Go("Go to the race"); Check(C is TrackView && R.Cars.Count == 22, "race starts");
            var tv = (TrackView)C; Check(tv.Firing && R.Time == 0, "the engine fires up first, with the race on hold"); Key(Keys.Escape); Check(Name == "Paused", "it can be paused"); Go("Back to the car"); Check(tv.Firing && R.Time == 0, "and carries on"); Key(Keys.Space); Pump(100); Check(!tv.Firing && R.Time > 0, "space skips it");
            Down(Keys.Up); Pump(1500); Check(R.You.Throttle > 0 && R.You.V > 5, $"up arrow is gas, {R.You.V * 2.237:0} mph"); double x = R.You.X; int g0 = R.You.Gear; Key(Keys.ShiftKey); Check(R.You.Gear == g0 + 1, $"shift goes up, {g0} to {R.You.Gear}"); Key(Keys.Enter); Check(R.You.Gear == g0, $"enter goes down, to {R.You.Gear}"); Key(Keys.Right, 500); Check(R.You.X > x + .3, $"right arrow moves right {R.You.X - x:0.0} meters"); Pump(500); x = R.You.X; Key(Keys.Left, 700); Check(R.You.X < x, $"left arrow moves left {x - R.You.X:0.0} meters"); double v = R.You.V; Down(Keys.Down); Pump(600); Up(Keys.Down); Check(R.You.V < v, $"down arrow brakes, {v * 2.237:0} to {R.You.V * 2.237:0} mph"); Up(Keys.Up);
            foreach (var k in new[] { Keys.C, Keys.S, Keys.F, Keys.D, Keys.A, Keys.B, Keys.T, Keys.L, Keys.W, Keys.N, Keys.Y, Keys.G, Keys.P, Keys.P, Keys.D1, Keys.D2, Keys.D3, Keys.D4, Keys.D4 }) { Key(k); string said = f.SoundForTests.Last; Console.WriteLine($"        {k}: {said}"); } Pump(800); Check(f.SoundForTests.Spoken > 3 && f.SoundForTests.Trouble == null, "the voices speak");
            StaleAlt(true); bool stale = Control.ModifierKeys.HasFlag(Keys.Alt); Down(Keys.Up); StaleAlt(true); Pump(400); Check(stale && R.You.Throttle > .5, "gas works even if Windows thinks Alt is still down"); Up(Keys.Up); StaleAlt(false); Pump(600);
            var hook = (KeyHook)typeof(MainForm).GetField("_keys", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(f)!; typeof(KeyHook).GetField("_inFront", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(hook, (Func<bool>)(() => true)); void Phys(Keys k, bool up) => hook.Take((uint)k, up, true, false);
            Pump(600); double th = R.You.Throttle; Phys(Keys.Up, false); Pump(500); Check(th < .05 && R.You.Throttle > .5, $"gas held through the key listener reaches the car, {th:0.0} to {R.You.Throttle:0.0}"); int g1 = R.You.Gear; Phys(Keys.LShiftKey, false); Pump(60); Phys(Keys.LShiftKey, true); Check(R.You.Gear == g1 + 1 && R.You.Throttle > .1, "Shift changes up while the gas is held"); Phys(Keys.Enter, false); Pump(60); Phys(Keys.Enter, true); Check(R.You.Gear == g1, "Enter changes down while the gas is held");
            Phys(Keys.Escape, false); Pump(60); Check(Name == "Paused" && !hook.Driving, "Escape pauses through the listener"); for (int i = 0; i < 5; i++) { Check(hook.Take((uint)Keys.Escape, false, false, false), "held Escape stays put"); } Phys(Keys.Escape, true); Phys(Keys.Up, true); Go("Back to the car"); Check(hook.Driving, "the listener is back on in the car");
            Shot("race"); Down(Keys.Escape); for (int i = 0; i < 9; i++) { SendMessage(C.Handle, 0x100, (IntPtr)(int)Keys.Escape, (IntPtr)0x40000001); Pump(30); } Up(Keys.Escape); Check(Name == "Paused", "escape pauses, even when held down"); Go("Running order"); Check(L.Items.Count == 23, L.Items[0].ToString()!); Key(Keys.Escape); Go("Back to the car"); Check(C is TrackView, "back in the car"); Key(Keys.F1); Check(Name == "Keys", "F1 lists the keys"); Key(Keys.Escape);
            Check(RaceOut(110), "race ends: " + Name); Shot("results"); foreach (var p in new[] { "Finishing order", "Your race" }) { Go(p); foreach (var i in L.Items.Cast<object>().Take(8)) Console.WriteLine("        " + i); Key(Keys.Escape); } Go("Main menu"); Check(Name.Contains("Main menu"), "back to the main menu");
        }
        if (part == "season")
        {
            Go("Practice"); Go("Pit stop"); Go("Daytona"); Pump(200); var bot = new Bot(); TrackView.Robot = bot.Drive; TrackView.Speed = 10; var w = System.Diagnostics.Stopwatch.StartNew(); while (w.Elapsed.TotalSeconds < 25 && C is TrackView && R.You.Stops < 1) Pump(50); TrackView.Robot = null; TrackView.Speed = 1; Check(C is TrackView && R.You.Stops == 1, "pit stop practice makes a stop"); Key(Keys.Escape); Go("End practice"); Key(Keys.Escape);
            Go("New season"); Go("Harry Gant"); Go("Sprint"); Console.WriteLine("        " + Name); Go("Skip qualifying"); Check(C is TrackView, "season race starts"); var clock = System.Diagnostics.Stopwatch.StartNew(); while (((TrackView)C).Firing && clock.Elapsed.TotalSeconds < 20) Pump(20); Check(clock.Elapsed.TotalSeconds is > 2 and < 6, $"the race begins by itself after the engine start, {clock.Elapsed.TotalSeconds:0.0} seconds"); Check(RaceOut(110), "season race ends: " + Name); Go("Continue season"); Check(Name.StartsWith("Race 2 of 10"), Name); foreach (var p in new[] { "Points standings", "Results so far", "Schedule" }) { Go(p); Console.WriteLine($"        {p}: {L.Items[0]} | {L.Items[1]}"); Key(Keys.Escape); } Go("Back"); Check(L.Items[1].ToString()!.StartsWith("Continue season with Harry Gant"), "season is saved");
            var s = Store.Load<Season>("season")!; while (!s.Over) s.Score(Drivers.All.OrderBy(_ => Guid.NewGuid()).Select(d => (d.Number, d.Number % 3)).ToList()); Store.Save("season", s); Key(Keys.Escape); Go("No"); Go("See your finished"); Check(Name.Contains("champion"), Name);
        }
        f.Close(); return fails;
    }
}
/// <summary>Test keys are sent straight to a control, so anything in the ordinary queue is a real key from whoever is using the computer. Throw it away.</summary>
sealed class NoRealKeys : IMessageFilter { public bool PreFilterMessage(ref Message m) => m.Msg is >= 0x100 and <= 0x109; }
