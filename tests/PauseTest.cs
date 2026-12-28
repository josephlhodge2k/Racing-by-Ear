using System.Reflection; using RacingByEar.Audio; using RacingByEar.Data; using RacingByEar.Game; using RacingByEar.UI;
/// <summary>Pauses a real race, with and without the game's own menu voice, and measures what the mixer still puts out.</summary>
static class PauseTest
{
    public static void Run(Action<bool, string> check)
    {
        foreach (bool self in new[] { false, true }) foreach (bool firing in new[] { true, false })
        {
            Store.Folder = Path.Combine(Path.GetTempPath(), "racing-by-ear-tests-pause"); Store.Save("settings", new Settings { SelfVoice = self, Track = "Daytona", LapChoice = 0 });
            MainForm.PauseWhenAway = false; MainForm.Mute = true; var f = new MainForm { StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ShowInTaskbar = false }; f.Show(); void Pump(int ms) { var w = System.Diagnostics.Stopwatch.StartNew(); do { Application.DoEvents(); Thread.Sleep(2); } while (w.ElapsedMilliseconds < ms); }
            var snd = f.SoundForTests; snd.Ready.Wait(20000); Pump(300); const BindingFlags B = BindingFlags.NonPublic | BindingFlags.Instance; typeof(MainForm).GetMethod("Play", B)!.Invoke(f, new object[] { Tracks.Get("Daytona"), 5, Mode.Race, new List<int>(), 9, (Action<Race>)(_ => { }), (Action)(() => { }) }); var v = (TrackView)typeof(MainForm).GetField("_view", B)!.GetValue(f)!;
            if (!firing) typeof(TrackView).GetMethod("Go", B)!.Invoke(v, null); double Level(double sec, out double pk) { var b = snd.Pull(sec); pk = b.Max(x => Math.Abs(x)); return Math.Sqrt(b.Average(x => (double)x * x)); }
            Pump(500); double before = Level(.4, out _); typeof(MainForm).GetMethod("Pause", B)!.Invoke(f, null); Pump(200); Level(.1, out double now); if (self) { double said = 0; var w = System.Diagnostics.Stopwatch.StartNew(); while ((said < .05 || snd.Talking) && w.Elapsed.TotalSeconds < 20) { Level(.1, out double p); said = Math.Max(said, p); Pump(10); } check(said > .05, "the menu voice is still heard"); } else check(now < .002, "silent at once"); var parts = new List<double>(); for (int i = 0; i < 5; i++) { Level(.5, out double p); parts.Add(p); Pump(20); }
            check(parts.Max() < .002, $"paused {(firing ? "while the engine starts" : "while driving")}, menu voice {(self ? "on" : "off")}: was {before:0.000}, still {string.Join(" ", parts.Select(p => p.ToString("0.000")))}"); f.Close(); f.Dispose();
        }
    }
}
