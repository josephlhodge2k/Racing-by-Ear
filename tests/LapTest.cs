using RacingByEar.Data; using RacingByEar.Game;
/// <summary>How much lapped traffic races really have: cars a lap down at the finish, and how often the sound-only driver laps someone or is lapped.</summary>
static class LapTest
{
    public static string For(Track t, int laps, Level lv, int seed, int start, Action<RaceOptions>? set = null)
    {
        var au = new Silent(); var bot = new Bot(); int put = 0, room = 0, down = 0; var o = new RaceOptions { Laps = laps, Level = lv, Seed = seed }; set?.Invoke(o); var order = Drivers.All.Select(d => d.Number).Where(n => n != 9).OrderBy(n => (n * 7919 + seed * 31) % 101).ToList(); order.Insert(start, 9); o.Grid = order;
        au.Heard = (s, _) => { bot.Heard += s; if (s.Contains("a lap down") && s.Contains("put")) put++; if (s.Contains("Lapped car")) room++; if (s.Contains("You're a lap down")) down++; }; var r = new Race(t, 9, o, au); var i = new Input(); double first = 0;
        while (!r.Over && r.Time < 7200) { bot.Drive(r, i, 1 / 60.0); r.Tick(1 / 60.0, i); i.Pressed.Clear(); if (first == 0) { var l = r.Leader; if (r.Cars.Any(c => c.Racing && l.Dist - c.Dist >= t.Length)) first = l.Dist / t.Length; } } r.RunOut();
        int gone = r.Cars.Count(c => c.State == CarState.Out), lapped = r.Cars.Count(c => c.State != CarState.Out && Math.Floor((c.Dist + 1) / t.Length) < laps); return $"{t.Name,-13} {lv,-9} {laps,3} laps: {lapped,2} lapped at the finish, {gone} out, first lapping on lap {first:0}, you finish P{r.Place(r.You)}, lapped {put}, calls {room}, went down {down}, damage {r.You.Damage:0}, yellows {r.Yellows}, stops {r.You.Stops}, best {r.You.Best:0.0} vs {r.Cars.Where(c => !c.Player && c.Best > 0).Min(c => c.Best):0.0}";
    }

    /// <summary>A quiet track with just you and the cars a case needs, at racing speed.</summary>
    static (Race R, List<string> Heard, Car[] O) Scene(params (double Ahead, double Lane, double Pace)[] others)
    {
        var heard = new List<string>(); var au = new Silent(); var r = new Race(Tracks.Get("Daytona"), 9, new RaceOptions { Laps = 60, Seed = 3, Yellows = Yellows.Off, Slower = Slower.None, Steering = Assist.Full, Damage = false }, au); var i = new Input { Gas = true };
        while (r.Flag != Flag.Green) r.Tick(1 / 120.0, i); double L = r.T.Length; var you = r.You; you.Dist = L * 12.2; you.Lap = 12; you.X = -.28 * r.T.Width; you.V = 80; you.Gear = 4; you.Psi = 0; var os = r.Cars.Where(c => c != you).ToArray();
        for (int n = 0; n < os.Length; n++) { var o = os[n]; if (n >= others.Length) { o.State = CarState.Out; o.Dist = 0; continue; } var (a, lane, pace) = others[n]; o.Dist = you.Dist + a; o.Lap = (int)Math.Floor(o.Dist / L); o.X = lane * r.T.Width; o.Lane = o.HomeLane = lane; o.Pace = pace; o.V = 80 * pace; o.Fuel = 1; }
        au.Heard = (s, _) => heard.Add(s); return (r, heard, os.Take(others.Length).ToArray());
    }
    static void Go(Race r, double sec, Action<Race>? each = null) { var i = new Input { Gas = true }; for (int n = 0; n < sec * 120; n++) { each?.Invoke(r); r.Tick(1 / 120.0, i); } }
    static string Ask(Race r, List<string> h, Key k) { h.Clear(); var i = new Input { Gas = true }; i.Pressed.Add(k); r.Tick(1 / 120.0, i); return h.FirstOrDefault() ?? ""; }
    public static void Rules(Action<bool, string> check)
    {
        double L = Tracks.Get("Daytona").Length;
        var (r, h, o) = Scene((70 - L, -.28, .86)); string n1 = Ask(r, h, Key.InFront), c1 = Ask(r, h, Key.Position); h.Clear(); double x0 = o[0].X, far = 0, beside = 99; Go(r, 14, q => { double gp = q.Gap(q.You, o[0]); if (gp > -5) far = Math.Max(far, o[0].X - x0); if (Math.Abs(gp) < 5) beside = Math.Min(beside, Math.Abs(o[0].X - q.You.X)); });
        check(far > 4 && beside is > 2.2 and < 90, $"a lapped car in your lane moves over {far:0.0} meters, leaving {beside - 2:0.0} meters between you as you pass"); check(r.Gap(r.You, o[0]) < -8 && r.You.V > 70, "and you go by without lifting"); check(h.Any(s => s.StartsWith("You've lapped") || s.Contains("a lap down")), "the spotter tells you when you have lapped it: " + h.LastOrDefault(s => s.Contains("lap")));
        check(n1.Contains("1 lap behind you"), "N: " + n1); check(c1.Contains("on the lead lap"), "C: " + c1);
        (r, h, o) = Scene((60, -.28, .86)); string n2 = Ask(r, h, Key.InFront); h.Clear(); Go(r, 3); check(n2.Contains("racing you for position") && Math.Abs(o[0].Lane + .28) < .01, "a car on your own lap does not give way: " + n2); check(h.Any(s => s.StartsWith("Closing on")) && !h.Any(s => s.StartsWith("Lapped car")), "and is never called a lapped car: " + h.FirstOrDefault(s => s.StartsWith("Closing")));
        (r, h, o) = Scene((40 - L, -.28, .8)); h.Clear(); Go(r, 3, q => { o[0].Lane = -.28; o[0].X = -.28 * q.T.Width; }); check(h.Any(s => s.StartsWith("Lapped car,")), "one that has not moved yet is called: " + h.FirstOrDefault(s => s.StartsWith("Lapped")));
        (r, h, o) = Scene((L - 60, 0, 1.02)); r.You.Damage = 60; h.Clear(); Go(r, 25); check(h.Any(s => s.StartsWith("The leader is right behind you")), "you hear the leader coming to lap you"); check(h.Any(s => s == "You're a lap down."), "and when you go a lap down"); string c2 = Ask(r, h, Key.Position); check(c2.Contains("You're 1 lap down"), "C: " + c2);
        h.Clear(); o[0].Dist = r.You.Dist + L * .4; o[0].Lap = (int)(o[0].Dist / L); Go(r, 4); check(h.Any(s => s == "You're back on the lead lap!"), "and when you get it back"); check(!h.Any(s => s.StartsWith("You're a lap")), "without repeating itself");
        foreach (Slower s in Enum.GetValues<Slower>()) { var q = new Race(Tracks.Get("Charlotte"), 9, new RaceOptions { Laps = 26, Seed = 5, Slower = s }, new Silent()); var z = q.Cars.Where(c => !c.Player).Select(c => c.Pace).OrderBy(p => p).ToList(); double mid = z[z.Count / 2]; int slow = z.Count(p => p < mid - .03); check(s switch { Slower.None => slow == 0, Slower.Few => slow is 2 or 3, Slower.Normal => slow is >= 4 and <= 6, _ => slow >= 7 }, $"slower cars set to {s}: {slow} well off the pace"); }
    }
}
