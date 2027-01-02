using RacingByEar.Data; using RacingByEar.Game; using RacingByEar.Audio;
static class P
{
    static int bad; static readonly ThreadLocal<List<string>?> _buf = new();
    static void Check(bool ok, string what) { if (!ok) Interlocked.Increment(ref bad); what = (ok ? "ok    " : "FAIL  ") + what; if (_buf.Value != null) _buf.Value.Add(what); else Console.WriteLine(what); }
    /// <summary>Runs independent cases side by side on half the processors, and prints them in order.</summary>
    static void Many<T>(IEnumerable<T> cases, Action<T> run) { foreach (var o in cases.ToList().AsParallel().AsOrdered().WithDegreeOfParallelism(Math.Max(1, Environment.ProcessorCount / 2)).Select(c => { _buf.Value = new(); run(c); var l = _buf.Value!; _buf.Value = null; return l; })) foreach (var s in o) Console.WriteLine(s); }
    [STAThread] static int Main(string[] a)
    {
        Store.Folder = Path.Combine(Path.GetTempPath(), "racing-by-ear-tests"); if (Directory.Exists(Store.Folder)) Directory.Delete(Store.Folder, true);
        string w = a.FirstOrDefault() ?? "all"; if (w is "tracks" or "all") TracksTest(); if (w is "solo" or "all") Solo(); if (w is "race" or "all") Races(a.Length > 1 ? int.Parse(a[1]) : 2); if (w is "audio" or "all") AudioTest.Run(Check); if (w == "ui") return UiDrive.Run(a.Length > 1 ? a[1] : "menus"); if (w == "keyrules") KeyTest.Rules(Check); if (w is "keys" or "all") KeyTest.Run(Check); if (w is "lapping" or "all") LapTest.Rules(Check); if (w is "quiet" or "all") QuietTest.Run(Check); if (w is "card" or "all") CardTest.Run(Check); if (w is "pause" or "all") PauseTest.Run(Check); if (w == "tone") AudioTest.Tones(); if (w == "one") One(a[1], int.Parse(a[2]), int.Parse(a[3])); if (w == "watch") Watch(a); if (w is "steer" or "all") Steer(); if (w == "wrecks") Wrecks(); if (w == "road") Many(from t in Tracks.All.Where(t => t.Road) from sl in new[] { Slower.None, Slower.Normal } from s in Enumerable.Range(0, 5) select (t, sl, s), q => Check(true, q.sl + " " + LapTest.For(q.t, 5, Level.Rookie, q.s, 2, o => o.Slower = q.sl))); if (w == "laps") Many(from t in Tracks.All from s in Enumerable.Range(0, 2) select (t, s), q => Check(true, LapTest.For(q.t, Laps(q.t) * (q.s + 1), Level.Rookie, q.s, 2))); if (w == "diag") Many(from t in Tracks.All from s in Enumerable.Range(0, 3) select (t, s), q => Check(true, Diag.For(q.t, Laps(q.t), Level.Rookie, q.s)));
        Console.WriteLine(bad == 0 ? "ALL GOOD" : $"{bad} FAILED"); return bad;
    }
    static void TracksTest() { foreach (var t in Tracks.All) Console.WriteLine($"{t.Name,-13} {t.Miles:0.000} mi  ideal {t.LapEstimate:0.0}s = {t.Length / t.LapEstimate * 2.237:0} mph  top {t.GearTop / 1.03 * 2.237:0}  slowest {t.Safe.Min() * 2.237:0}  pit {t.PitIn:0}-{t.PitOut:0} stall limit {t.PitSpeed * 2.237:0}  pace {t.PaceSpeed * 2.237:0}  turn sum {t.K.Sum() * t.Length / t.K.Length * 57.3:0}"); }

    /// <summary>A half second press should move you about a lane, either way, on a straight or in a turn.</summary>
    static void Steer()
    {
        foreach (string n in new[] { "Daytona", "Martinsville", "Bristol" }) foreach (bool turn in new[] { false, true }) foreach (int dir in new[] { -1, 1 })
        {
            var t = Tracks.Get(n); var r = new Race(t, 9, new RaceOptions { Mode = Mode.Practice }, new Silent()); var bot = new Bot(); var i = new Input(); double at = turn ? (t.Turns.First(q => q.Name.StartsWith("Turns 1")).Start + t.Turns.First(q => q.Name.StartsWith("Turns 1")).End) / 2 - 20 : t.Length * .5 - 60;
            while (r.You.Lap < 1 || r.Pos(r.You) < at || r.Pos(r.You) > at + 30) { bot.Drive(r, i, 1 / 120.0); r.Tick(1 / 120.0, i); } r.You.X = 0; r.You.Psi = r.You.Steer = 0; r.You.V = Math.Min(r.You.V, t.SafeAt(r.Pos(r.You)) * .985); double hold = 0; for (int k = 0; k < 60; k++) { i.Gas = r.TooFast <= .004; i.Left = dir < 0; i.Right = dir > 0; r.Tick(1 / 120.0, i); } hold = r.You.X; i.Left = i.Right = false; for (int k = 0; k < 60; k++) { i.Gas = r.TooFast <= .004; r.Tick(1 / 120.0, i); }
            Check(dir * r.You.X > .8 && dir * hold < 5, $"{n,-13} {(turn ? "in a turn " : "on a straight")} at {r.You.V * 2.237:0} mph, half a second {(dir < 0 ? "left" : "right")}: {hold:0.0} m while held, {r.You.X:0.0} m half a second later");
        }
    }
    static void Solo()
    {
        Many(from t in Tracks.All from h in Enum.GetValues<Assist>() select (t, h), q => {  var (t, h) = q;
            var au = new Silent(); var bot = new Bot(); int bumps = 0, crashes = 0, beeps = 0; au.Heard = (s, _) => bot.Heard += s; au.Sounded = (n, _) => { if (n == "bump") bumps++; if (n == "crash") crashes++; if (n == "guide") beeps++; };
            var r = new Race(t, 9, new RaceOptions { Mode = Mode.Practice, Steering = h, Seed = 1 }, au); var i = new Input(); double off = 0, max = 0; while (r.You.Lap < 4 && r.Time < 900) { bot.Drive(r, i, 1 / 120.0); r.Tick(1 / 120.0, i); i.Pressed.Clear(); double x = Math.Abs(r.You.X); max = Math.Max(max, x); if (x > t.Width / 2) off += 1 / 120.0; }
            Check(r.You.Lap == 4 && crashes == 0 && bumps <= (h == Assist.Least ? 6 : 1) && r.You.Best < t.LapEstimate * 1.15, $"{t.Name,-13} by beeps alone, {h,-5} help: best {r.You.Best:0.0}s (ideal {t.LapEstimate:0.0}), {bumps} bumps, {crashes} crashes, {off:0.0}s off the road, {beeps / Math.Max(1, r.Time):0.0} beeps/s");
        });
    }

    record Out(int Place, int Yellows, double Minutes, int Stops, double Damage, int Crashes, int Retired, bool Fin, double Best, double AiBest, int LeadStops, int Bumps);
    static Out Run(Track t, int laps, RaceOptions o, Action<string>? log = null, Action<Race>? each = null)
    {
        var au = new Silent(); var bot = new Bot(); int crash = 0, bump = 0; Race r = null!; au.Heard = (s, k) => { bot.Heard += s; if (r != null) log?.Invoke($"{r.Time,6:0.0} {k,-7} {s}"); }; au.Sounded = (n, _) => { if (n == "crash") crash++; if (n == "bump") bump++; }; o.Laps = laps; r = new Race(t, 9, o, au);
        var i = new Input(); while (!r.Over && r.Time < 7200) { bot.Drive(r, i, 1 / 60.0); r.Tick(1 / 60.0, i); i.Pressed.Clear(); each?.Invoke(r); } double min = r.Time / 60; r.RunOut();
        var ai = r.Cars.Where(c => !c.Player && c.Best > 0).ToList(); return new(r.Place(r.You), r.Yellows, min, r.You.Stops, r.You.Damage, crash, r.Cars.Count(c => c.State == CarState.Out), r.You.Finished, r.You.Best, ai.Min(c => c.Best), r.Standings()[0].Stops, bump);
    }
    static int Laps(Track t) => Math.Max(5, (int)Math.Round(420 / t.LapEstimate));
    static void Races(int n)
    {
        Many(from t in Tracks.All from lv in Enum.GetValues<Level>() from s in Enumerable.Range(0, n) select (t, lv, s), q => { var (t, lv, s) = q; var o = Run(t, Laps(t), new RaceOptions { Level = lv, Seed = s + 10 * (int)lv, Manual = s % 2 == 1 }); Check((o.Fin || o.Damage >= 100) && o.Minutes < 25, $"{t.Name,-13} {lv,-9} {Laps(t),2} laps: P{o.Place,-2} yellows {o.Yellows} {o.Minutes:0.0} min, stops {o.Stops}, winner's {o.LeadStops}, damage {o.Damage:0}, crashes {o.Crashes}, bumps {o.Bumps}, out {o.Retired}, best {o.Best:0.0} vs {o.AiBest:0.0}"); });
    }
    static void Wrecks()
    {
        foreach (Slower sl in new[] { Slower.None, Slower.Normal }) { var lines = new System.Collections.Concurrent.ConcurrentBag<string>(); int outs = 0, n = 0; Parallel.ForEach(from t in Tracks.All from s in Enumerable.Range(0, 12) select (t, s), new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, q => {
            double was = 0; Interlocked.Increment(ref n); var o = Run(q.t, Laps(q.t), new RaceOptions { Level = Level.Champion, Seed = q.s + 20, Slower = sl }, null, r => { double d = r.You.Damage - was; was = r.You.Damage; if (d > 15) { var c = r.Cars.Where(c => c != r.You && c.State != CarState.Out).OrderBy(c => Math.Abs(r.Gap(r.You, c))).First(); double g = r.Gap(r.You, c); lines.Add(Math.Abs(g) > 8 ? "the wall" : $"{(g > 0 ? "ran into" : "hit from behind by")} {(c.State == CarState.Wreck ? "a wrecked car" : c.Sick ? "the sick car" : r.Lapping(r.You, c) ? "a lapped car" : c.WantsPit ? "a car slowing to pit" : "a car")}{(r.Flag == Flag.Yellow ? ", yellow" : "")}"); } }); if (o.Damage >= 100) Interlocked.Increment(ref outs); });
            Console.WriteLine($"slower {sl}: wrecked out {outs} of {n}. Big hits: " + string.Join("; ", lines.GroupBy(x => x).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()} {g.Key}"))); }
    }
    static void One(string t, int laps, int seed) => Console.WriteLine(Run(Tracks.Get(t), laps, new RaceOptions { Seed = seed, Level = Level.Contender }, Console.WriteLine));
    static void Watch(string[] a) { double nx = 0; Run(Tracks.Get(a[1]), int.Parse(a[2]), new RaceOptions { Seed = int.Parse(a[3]) }, null, r => { if (r.Time < nx) return; nx += 5; var c = r.You; Console.WriteLine($"{r.Time,5:0} {r.Flag,-9} P{r.Place(c),-2} lap {c.Dist / r.T.Length,6:0.00} v {c.V * 2.237,4:0} x {c.X,5:0.0} g{c.Gear} {c.State,-4} fuel {c.Fuel:0.00} | lead {r.Leader.D.Last} {r.Leader.Dist / r.T.Length:0.00} v {r.Leader.V * 2.237:0} last {r.Cars.Where(q => q.Racing).Select(q => q.Dist).DefaultIfEmpty().Min() / r.T.Length:0.00} pits {r.Cars.Count(q => q.State is CarState.Pit or CarState.Box)}"); }); }
}
