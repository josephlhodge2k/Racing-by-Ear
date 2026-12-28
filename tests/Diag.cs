using RacingByEar.Data; using RacingByEar.Game;
/// <summary>Where the time goes: green flag speed, pit time and what held you up, against the field's average.</summary>
static class Diag
{
    public static string For(Track t, int laps, Level lv, int seed)
    {
        var au = new Silent(); var bot = new Bot(); int bumps = 0, spins = 0; au.Heard = (s, _) => { bot.Heard += s; if (s.Contains("Hang on")) spins++; }; au.Sounded = (n, _) => { if (n is "bump" or "crash") bumps++; }; var r = new Race(t, 9, new RaceOptions { Laps = laps, Level = lv, Seed = seed }, au); var i = new Input();
        double pit = 0, aiPit = 0, green = 0, knock = 0, slow = 0, mine = 0, ai = 0, aiN = 0; var d0 = r.Cars.ToDictionary(c => c, c => c.Dist);
        while (!r.Over && r.Time < 7200) { bot.Drive(r, i, 1 / 60.0); foreach (var c in r.Cars) d0[c] = c.Dist; r.Tick(1 / 60.0, i); i.Pressed.Clear(); foreach (var c in r.Cars) if (c.State is CarState.Pit or CarState.Box) { if (c.Player) pit += 1 / 60.0; else aiPit += 1 / 60.0; } if (r.Flag != Flag.Green) continue; green += 1 / 60.0; if (r.Closing > 0) knock += 1 / 60.0; if (r.TooFast > .004) slow += 1 / 60.0; foreach (var c in r.Cars) if (c.State == CarState.Run) { if (c.Player) mine += c.Dist - d0[c]; else { ai += c.Dist - d0[c]; aiN += 1 / 60.0; } } }
        double me = mine / Math.Max(1, green) * 2.237, they = ai / aiN * 2.237; return $"{t.Name,-13} {lv} P{r.Place(r.You),-2} green speed {me:0} vs {they:0} mph, pit time {pit:0}s ({r.You.Stops} stops) vs {aiPit / 21:0}s, knocking {knock / green:P0}, braking tone {slow / green:P0}, touches {bumps}, spins {spins}, yellows {r.Yellows}";
    }
}
