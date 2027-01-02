using RacingByEar.Data;
namespace RacingByEar.Game;

/// <summary>Everything you hear about the race: the spotter, the crew chief, the beeps and the moving sounds.</summary>
public sealed partial class Race
{
    private void Info(string t) { if (!_mute) _a.Say(t, Say.Info); }
    private void Spot(string t) { if (!_mute) _a.Say(t, Say.Spotter); }
    private void Crew(string t) { if (!_mute) _a.Say(t, Say.Crew); }
    private void Booth(string t) { if (!_mute) _a.Say(t, Say.Booth); }
    public static string Nth(int n) => n + ((n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
    public static string Clock(double t) => t < 60 ? $"{t:0.0} seconds" : $"{(int)(t / 60)} {((int)(t / 60) == 1 ? "minute" : "minutes")} {t % 60:0.0}";
    public string Spot(Car c)
    {
        if (c.State is CarState.Pit or CarState.Box) return "on pit road"; double s = Pos(c); foreach (var t in T.Turns) if (T.Wrap(s - t.Start) < T.Wrap(t.End - t.Start)) return "in " + (t.Name.StartsWith("Turn") ? char.ToLower(t.Name[0]) + t.Name[1..] : "the " + t.Name.ToLower());
        if (!T.Road) return s > L * .25 && s < L * .75 ? "on the back straight" : "on the front straight"; var next = T.Turns.OrderBy(t => T.Wrap(t.Start - s)).First(); return "before " + char.ToLower(next.Name[0]) + next.Name[1..];
    }

    private void Intro()
    {
        if (Opt.Mode == Mode.Qualify) { Crew("Qualifying. You get a running start, then one timed lap by yourself. Hold the gas."); return; }
        if (Opt.Mode == Mode.PitPractice) { Crew("Pit practice. Hold the gas, and steer left to the low lane. The growling tone means slow down for pit road. Then the beeps speed up as you near your stall. Stop when they run together."); return; }
        if (Opt.Mode == Mode.Practice) { Crew($"You have {T.Name} to yourself. Hold Up arrow for gas. Steer toward the beeps. No beeps means you are on line. The rushing sound in your right ear is the wall."); return; }
        if (Opt.Talk > 0) Booth($"Welcome to {T.Full}. {Opt.Laps} laps. {Cars[0].D.Name} and {Cars[1].D.Name} on the front row."); Crew($"You start {Nth(Cars.IndexOf(You) + 1)}. A tank lasts about {TankLaps:0} laps, so plan on {(Opt.Laps / TankLaps <= 2 ? "at least one stop" : $"at least {(int)Math.Ceiling(Opt.Laps / TankLaps) - 1} stops")}. Hold the gas and follow the pace car.");
    }

    private void LapReport(int lap, double t)
    {
        int p = Place(You); int left = Opt.Laps - lap; if (left == 1 || _white && !_mineWhite) { _mineWhite = true; _a.Play("flag"); Spot(left == 1 ? $"White flag! Last lap. You're {Nth(p)}." : $"White flag. You're {Nth(p)}."); return; }
        if (lap == 0) return; int every = T.LapEstimate > 30 ? 1 : T.LapEstimate > 22 ? 3 : 5; if (Opt.Talk == 0) every *= 3;
        if (left == Opt.Laps / 2) Crew($"Halfway. {Nth(p)}, {left} to go."); else if (left is 10 or 5 or 3 or 2) Crew($"{left} to go. You're {Nth(p)}."); else if (lap % every == 0) Crew(Opt.Talk == 2 && Flag == Flag.Green ? $"Lap {lap}. {Nth(p)}. {t:0.0}." : $"Lap {lap}. {Nth(p)}.");
    }
    private bool _mineWhite;

    // ------------------------------------------------------------------ keys
    private void Press(Key k)
    {
        var c = You; switch (k)
        {
            case Key.ShiftUp: if (Opt.Manual) { if (c.State != CarState.Box) Shift(c, 1); } else Info("Your car is an automatic."); break;
            case Key.ShiftDown: if (Opt.Manual) { if (c.State != CarState.Box) Shift(c, -1); } else Info("Your car is an automatic."); break;
            case Key.Pit:
                if (_solo && Opt.Mode != Mode.PitPractice && Opt.Mode != Mode.Practice) { Info("No pit stops in qualifying."); break; } if (c.State != CarState.Run) { Info("You're already on pit road."); break; }
                c.WantsPit = !c.WantsPit; Info(c.WantsPit ? $"Pitting this time by. {PlanText}. Get to the low lane." : "Staying out."); break;
            case Key.Fuel: Plan = Service.FuelOnly; Info("Fuel only."); break; case Key.TwoTires: Plan = Service.TwoTires; Info("Two tires and fuel."); break; case Key.FourTires: Plan = Service.FourTires; Info("Four tires and fuel."); break;
            case Key.Repair: PlanRepair = !PlanRepair; Info(PlanRepair ? "Repairs added to the next stop." : "No repairs."); break;
            case Key.Position: Info(_solo ? $"Lap {Math.Max(0, c.Lap + 1)}." : $"{Nth(Place(c))} of {Cars.Count}. Lap {LapNow(c)} of {Opt.Laps}. {Standing()}"); break;
            case Key.Speed: Info($"{c.V * Mph:0} miles an hour. {Nth(c.Gear)} gear."); break;
            case Key.Tank: Info($"Fuel for {c.Fuel * TankLaps:0.0} laps. Tires {Math.Max(0, 100 - c.Wear * 62):0} percent.{(c.WantsPit ? " Pitting this time by." : "")}"); break;
            case Key.Damage: Info(c.TireDown ? "You have a flat tire." : c.Damage < 1 ? "No damage." : $"{c.Damage:0} percent damage."); break;
            case Key.InFront: Info(NextOnRoad()); break;
            case Key.Ahead: Info(Neighbor(-1)); break; case Key.Behind: Info(Neighbor(1)); break;
            case Key.Times: Info(c.Last == 0 ? "No lap times yet." : $"Last lap {Clock(c.Last)}. Best {(c.Best == 0 ? "not set" : Clock(c.Best))}."); break;
            case Key.Leaders: Info(_solo ? "You're alone on the track." : string.Join(", ", Standings().Take(5).Select((x, i) => $"{i + 1}, {(x == You ? "you" : x.D.Call)}")) + "."); break;
            case Key.Where: Info($"{Lane3[LaneOf(c.X)]} lane, {Spot(c)}. Next, {NextTurn()}"); break;
            case Key.Beeps: Opt.Beeps = (Opt.Beeps + 1) % 3; Info(new[] { "Steering beeps off.", "Steering beeps when you are off line.", "Steering beeps always." }[Opt.Beeps]); break;
            case Key.FlagInfo: Info(Flag switch { Flag.Formation => "Pace laps.", Flag.Yellow => "Yellow flag, behind the pace car.", Flag.Checkered => "Checkered flag.", _ => _white ? "White flag, last lap." : "Green flag." }); break;
        }
    }
    private string PlanText => (Plan switch { Service.FuelOnly => "Fuel only", Service.TwoTires => "Two tires and fuel", _ => "Four tires and fuel" }) + (PlanRepair ? " with repairs" : "");
    private static readonly string[] Lane3 = { "Low", "Middle", "High" };
    private string NextTurn() { double s = Pos(You); var t = T.Turns.OrderBy(t => T.Wrap(t.Start - s)).First(); return $"{t.Name}, {(t.Dir < 0 ? "left" : "right")}{(t.Safe < T.GearTop * .97 ? $", about {Math.Round(t.Safe * Mph / 5) * 5:0} miles an hour" : ", flat out")}."; }
    private string Standing() { int down = LapsDown(You), on = Cars.Count(o => o.Racing && LapsDown(o) == 0); return down > 0 ? $"You're {down} {(down == 1 ? "lap" : "laps")} down." : $"{on} {(on == 1 ? "car" : "cars")} on the lead lap."; }
    /// <summary>The next car up the road, whatever lap it is on.</summary>
    private string NextOnRoad()
    {
        if (_solo) return "You're alone on the track."; Car? o = null; double g = 1e9; foreach (var x in Cars) if (x != You && Solid(x)) { double q = T.Wrap(x.Dist - You.Dist); if (q < g) { g = q; o = x; } } if (o == null) return "Nobody is in front of you.";
        int up = (int)Math.Round((You.Dist + g - o.Dist) / L); string lap = up > 0 ? $"{up} {(up == 1 ? "lap" : "laps")} behind you" : up < 0 ? $"{-up} {(up == -1 ? "lap" : "laps")} ahead of you" : "racing you for position"; return $"Next on the road, {o.D.Name}, {g / Math.Max(20, You.V):0.0} seconds up, {Lane3[LaneOf(o.X)].ToLower()} lane, {lap}.";
    }
    private string Neighbor(int d)
    {
        if (_solo) return "You're alone on the track."; var s = Standings(); int i = s.IndexOf(You) + d; if (i < 0) return "You're the leader."; if (i >= s.Count) return "You're last.";
        var o = s[i]; if (!o.Racing) return $"{o.D.Call} is out of the race."; double g = Math.Abs(o.Dist - You.Dist); int laps = (int)(g / L); return $"{o.D.Name}, number {o.D.Number}, {(laps > 0 ? $"{laps} {(laps == 1 ? "lap" : "laps")}" : $"{g / Math.Max(20, You.V):0.0} seconds")} {(d < 0 ? "ahead" : "behind")}, {Spot(o)}.";
    }

    // ------------------------------------------------------------------ what you hear while driving
    /// <summary>-1 to 1: which way, and how urgently, to steer. This is what the steering beeps play.</summary>
    public double Guide { get; private set; }
    /// <summary>Above 0: too fast for what is coming. This is what the growling tone plays.</summary>
    public double TooFast { get; private set; }
    private int _lane = 1; private double _newLaneT, _guideT, _slowT, _thinkT, _posT, _clearL, _clearR, _hazT, _spotT, _callT; private bool _carL, _carR; private int _place, _turnAt = -1, _turnStep; private bool _shiftCue;
    /// <summary>Above 0: about to run into the car ahead. This is what the knocking plays, faster as you close in.</summary>
    public double Closing { get; private set; }
    private double _knockT, _tailGap, _tailV = -1;
    private double TailLimit() => _tailV < 0 ? 999 : _tailV + Math.Sqrt(2 * 6 * Math.Max(0, _tailGap - CarLen - 1));
    private int LaneOf(double x) => x < -T.Width * .14 ? 0 : x > T.Width * .14 ? 2 : 1;

    private void Listen(double dt)
    {
        var c = You; Live(dt); if (_mute) return; bool run = c.State == CarState.Run && c.SpinT <= 0; Guide = TooFast = Closing = 0; _tailV = -1;
        if (c.State == CarState.Pit && !c.Served)
        {   // parking beeps, faster as the stall gets close, a solid tone in the box
            double d = StallGap(c); if (d > -5 && d < 160 && (_parkT -= dt) <= 0) { _parkT = Math.Clamp(d / 70, .07, .7); _a.Play(d < 5 ? "park_in" : "park", 0, .9, d < 5 ? 1 : .8 + .5 * (1 - d / 160)); }
        }
        if (!run) return;

        // where you will be in a moment if you do nothing new
        double v = c.V, s = Pos(c), help = Opt.Steering switch { Assist.Full => 1, Assist.Some => .65, _ => .3 }, tau = .6, kn = T.Curve(s + v * .45); double yaw = Turning(c.Steer, kn, v, help), g = Reserve * Track.Grip(T.BankAt(s), v, Tires(c)) / Math.Max(v, 5); yaw = Math.Clamp(yaw, -g, g);
        double px = c.X + v * (c.Psi * tau * .75 + .5 * (yaw - kn * v - Snap * c.Psi) * tau * tau * .8), half = T.Width / 2;
        int now = Math.Abs(c.X - Lanes[_lane] * T.Width) > T.Width * .165 ? LaneOf(c.X) : _lane; if (now == _lane) _newLaneT = 0; else if (Math.Sign(now - _lane) * c.Steer < .3 && (_newLaneT += dt) < 1.4) now = _lane; // drifting is not changing lanes
        if (c.WantsPit && T.Wrap(T.PitIn - s) < Math.Max(420, v * 9)) { if (now != _lane) _a.Play("lane", 0, .7, .75 + now * .28); _lane = now; now = 0; } else if (now != _lane) { _lane = now; _a.Play("lane", 0, .7, .75 + now * .28); }
        double off = Lanes[now] * T.Width - px, dead = Math.Min(1.1, T.Width * .075); double e = Math.Abs(off) < dead ? 0 : Math.Sign(off) * Math.Clamp((Math.Abs(off) - dead) / 4.5 + .12, 0, 1); Guide = e;
        if (Opt.Beeps > 0 && (_guideT -= dt) <= 0) { if (e != 0) { _guideT = .34 - .22 * Math.Abs(e); _a.Play("guide", Math.Sign(e) * 1.0, .55 + .45 * Math.Abs(e), 1 + .5 * Math.Abs(e)); } else if (Opt.Beeps == 2) { _guideT = .9; _a.Play("online", 0, .4); } else _guideT = 0; }

        // the car ahead in your path
        foreach (var o in Cars) if (o != c && Solid(o)) { double q = Gap(c, o); if (q > 0 && q < 260 && Math.Abs(o.X - (c.X + c.Vx * .3)) < 2.3 && (_tailV < 0 || q < _tailGap)) { _tailGap = q; _tailV = o.V; } }
        if (_tailV >= 0) { double room = Math.Max(0, _tailGap - CarLen), cl = v - _tailV; if (cl > .4 && room < cl * 1.1 + cl * cl / 14 + .8) Closing = Math.Clamp(1.2 - room / (cl * 1.6 + 1), .1, 1); }
        if ((_knockT -= dt) <= 0 && Closing > 0) { _knockT = .26 - .16 * Closing; _a.Play("knock", 0, 1.1 + .7 * Closing, 1 + .3 * Closing); }

        // corners and speed
        double safe = PlayerSafe(c, .35); TooFast = Math.Max(0, v / safe - 1); if ((_slowT -= dt) <= 0) { if (TooFast > .004 && !Opt.BrakeHelp) { _a.Play("slow", 0, Math.Clamp(.9 + TooFast * 6, 0, 1.8), 1 + Math.Min(.6, TooFast * 3)); _slowT = .17; } }
        if (T.Turns.Count > 0)
        {
            int next = -1; double d = 1e9; for (int i = 0; i < T.Turns.Count; i++) { double q = T.Wrap(T.Turns[i].Start - s); if (q < d) { d = q; next = i; } } var t = T.Turns[next]; if (next != _turnAt) { _turnAt = next; _turnStep = 0; }
            double sec = d / Math.Max(v, 8); if (t.Degrees > (T.Road ? 30 : 60) && _turnStep < 3 && sec < 2.4 - _turnStep * .8) { while (_turnStep < 3 && sec < 2.4 - _turnStep * .8) _turnStep++; double tight = Math.Clamp(t.Safe / T.Terminal, .3, 1); _a.Play("turn", t.Dir * .95, .9, .55 + .65 * tight + _turnStep * .06); if (_turnStep == 1 && Opt.TurnCalls && _callT <= 0 && Flag != Flag.Yellow) { if (T.Road) { Spot($"{(t.Dir < 0 ? "Left" : "Right")}, {(t.Safe < 24 ? "very tight" : t.Safe < 35 ? "tight" : t.Safe < 50 ? "medium" : "fast")}."); } else if (T.LapEstimate > 24 && !_carL && !_carR) Spot(t.Name.Replace("Turns", "Turn").Split(" and")[0] + "."); _callT = 1.2; } }
        }
        _callT -= dt;
        if (Opt.Manual) { bool hi = c.Rpm > 8050 && c.Gear < 4 && c.Throttle > .5; if (hi && !_shiftCue) _a.Play("shift_now", 0, .8); _shiftCue = hi || _shiftCue && c.Rpm > 7700; }
        if (!_solo) Spotter(dt);
    }

    private void Spotter(double dt)
    {
        var c = You; bool l = false, r = false; Car? slow = null; double sg = 0; Car? hazard = null; double hg = 0;
        foreach (var o in Cars) if (o != c && Solid(o))
        {
            double g = Gap(c, o), dx = o.X - c.X; if (Math.Abs(g) < 6.5 && Math.Abs(dx) > 1.2 && Math.Abs(dx) < 9) { if (dx < 0) l = true; else r = true; }
            if (g > 0 && o.V < c.V * .55 && o.V < T.SafeAt(Pos(o)) * .5 && c.V > 18 && g < c.V * 6 && (hazard == null || g < hg)) { hazard = o; hg = g; } else if (g > 4 && Math.Abs(dx) < 2.4 && c.V - o.V > 1 && g < (c.V - o.V) * 3.5 + 12 && (slow == null || g < sg)) { slow = o; sg = g; }
        }
        if (hazard != null && (_hazT -= dt) <= 0) { _hazT = Math.Clamp(hg / 300, .12, .6); _a.Play("hazard", Math.Clamp((hazard.X - c.X) / 4, -1, 1), Math.Clamp(1.1 - hg / 500, .4, 1)); }
        _thinkT -= dt; _posT -= dt; _spotT -= dt; _clearL = l ? .55 : _clearL - dt; _clearR = r ? .55 : _clearR - dt; if (_thinkT > 0) return; _thinkT = .08; bool wasL = _carL, wasR = _carR; _carL = _clearL > 0; _carR = _clearR > 0;
        if (hazard != null && _spotT <= 0) { _spotT = 3.2; double[] room = Lanes.Select(x => Cars.Where(o => o != c && Solid(o) && Gap(c, o) is > 0 and < 330 && o.V < c.V * .55 && Math.Abs(o.X - x * T.Width) < 3).Any() ? -1 : 5 - Math.Abs(x * T.Width - c.X) * .3).ToArray(); int b = Array.IndexOf(room, room.Max()); Spot($"Wreck ahead! {(b == LaneOf(c.X) ? "Hold your lane" : "Go " + Lane3[b].ToLower())}!"); return; }
        if (_carL != wasL || _carR != wasR) { if (Flag != Flag.Formation) Spot(_carL && _carR ? "Three wide, you're in the middle." : _carL && !wasL ? "Car left." : _carR && !wasR ? "Car right." : _carL ? "Clear right." : _carR ? "Clear left." : "Clear."); _spotT = 1.2; return; }
        if (slow != null && _spotT <= 0 && Flag == Flag.Green && Opt.Talk > 0) { _spotT = 6; double rl = Room(c, c.X - T.Width * .28, c.V), rr = Room(c, c.X + T.Width * .28, c.V); bool can = LaneOf(c.X) > 0 && rl > 14, cr = LaneOf(c.X) < 2 && rr > 14; Spot($"{(Lapping(c, slow) ? "Lapped car, " : "Closing on ")}{slow.D.Call}. {(can && (!cr || rl >= rr) ? "Room on the left." : cr ? "Room on the right." : "No room yet.")}"); return; }
        if (Laps()) return;
        if (Flag == Flag.Green && _posT <= 0 && Time - GreenAt > 6) { int p = Place(c); if (_place != 0 && p != _place && Opt.Talk > 0 && _spotT <= 0) { Spot(p == 1 ? "You have the lead!" : p < _place ? $"Up to {Nth(p)}." : $"Back to {Nth(p)}."); _posT = 7; } _place = p; if (_posT <= 0) _posT = 1; }
    }

    /// <summary>Who is coming to lap you, whom you have just lapped, and when you go a lap down or get it back. True if something was said.</summary>
    private bool Laps()
    {
        var c = You; if (Flag != Flag.Green || _spotT > 0) return false; var lead = Leader;
        foreach (var o in Cars) if (o != c && o.State == CarState.Run && Lapping(o, c)) { double q = Gap(o, c); if (q > 6 && q < 18 + Math.Max(0, o.V - c.V) * 4 && o.V > c.V + .5 && Time - o.Called > 25) { o.Called = Time; _spotT = 2.5; Spot(o == lead ? "The leader is right behind you. Hold your line." : $"{o.D.Call} is coming to lap you. Hold your line."); return true; } }
        int down = Math.Max(0, LapsUp(lead, c)); if (lead != c && down > _downs && lead.Dist - c.Dist > (_downs + 1) * L + 15) { _downs = down; _spotT = 2; Spot(down == 1 ? "You're a lap down." : $"You're {down} laps down."); return true; }
        if (_downs > 0 && (lead == c || lead.Dist - c.Dist < _downs * L - 30)) { _downs = down; _spotT = 2; Spot(down == 0 ? "You're back on the lead lap!" : $"You got one back. {down} {(down == 1 ? "lap" : "laps")} down."); return true; }
        Car? just = null; int many = 0; foreach (var o in Cars) if (o != c && o.Racing) { int up = LapsUp(c, o); if (up > o.LapsOnYou && c.Dist - o.Dist > up * L + 6) { o.LapsOnYou = up; if (o.State == CarState.Run) { many++; just = o; } } }
        if (just != null && Opt.Talk > 0) { _spotT = 1.5; Spot(many > 1 ? $"You put {many} cars a lap down." : just.LapsOnYou == 1 ? $"You put {just.D.Call} a lap down." : $"You've lapped {just.D.Call} {(just.LapsOnYou == 2 ? "twice" : just.LapsOnYou + " times")}."); return true; }
        return false;
    }

    private void Live(double dt)
    {
        var c = You; var a = _a.Live; double half = T.Width / 2, s = Pos(c), v = c.V; bool on = c.State is CarState.Run or CarState.Done; a.Engine = c.State is not (CarState.Out or CarState.Wreck) && c.Fuel > 0; a.Rpm = c.Rpm; a.Throttle = c.ShiftT > 0 ? 0 : c.Throttle; a.Speed = v; a.Draft = _draft;
        // the walls: how close you will be in half a second, so a curve is heard coming
        double kn = T.Curve(s + v * .5), help = Opt.Steering switch { Assist.Full => 1, Assist.Some => .65, _ => .3 }; double drift = -.5 * kn * v * v * .3 * (1 - help) - c.Steer * -1 * 1.2, soon = c.X + c.Vx * .5 + (c.State == CarState.Done ? 0 : drift), right = half + T.RightRun - 1, left = -half - (T.Road ? T.Apron : 1) + (T.Road ? 1 : 0);
        double Near(double room) => Math.Pow(Math.Clamp(1 - room / 13, 0, 1), 1.7); a.WallR = on ? Near(Math.Max(0, right - soon)) : 0; a.WallL = on ? Near(Math.Max(0, soon - left)) * (T.Road ? 1 : .75) : 0;
        a.Squeal = on || c.SpinT > 0 ? Math.Clamp((c.Slip - .86) * 4, 0, 1) * Math.Min(1, v / 20) + (c.Brake > .5 && v > 25 ? .12 : 0) : 0; if (c.SpinT > 0) a.Squeal = Math.Min(1, v / 25); a.Scrape = _scrape * Math.Min(1, v / 25); a.ScrapePan = _scrapePan;
        bool offL = c.X < -half, offR = c.X > half; a.Rough = on && (offL || offR) ? Math.Min(1, v / 30) : 0; a.RoughPan = offL ? -.6 : offR ? .6 : 0;
        double stand = Math.Abs(T.Wrap(s + L / 2) - L / 2); a.Crowd = Math.Clamp(1 - stand / Math.Max(150, L * .09), 0, 1); a.CrowdPan = Math.Clamp(.8, -1, 1);
        for (int i = 0; i < Cars.Count && i < a.Others.Length; i++)
        {
            var o = Cars[i]; if (o == c || o.State is CarState.Out or CarState.Wreck || o.Rpm < 100) { a.Others[i].Gain = 0; continue; }
            double g = Gap(c, o); if (Math.Abs(g) > 420) { a.Others[i].Gain = 0; continue; } double side = o.X - c.X + T.Curve(s) * g * Math.Abs(g) * .5 * (g > 0 ? 1 : -1) * .6, dist = Math.Sqrt(g * g + side * side);
            a.Others[i] = new() { Rpm = o.Rpm, Throttle = o.Throttle, Gain = 1 / (1 + Math.Pow(dist / 11, 1.35)), Pan = Math.Clamp(side / Math.Sqrt(side * side + Math.Pow(Math.Abs(g) * .3 + 1.2, 2)), -1, 1), Muffle = g > 0 ? Math.Clamp(1 - g / 500, .3, 1) : Math.Clamp(.42 - -g / 600, .12, .42), Pitch = Math.Clamp(1 + (g > 0 ? 1 : -1) * (v - o.V) * Math.Min(1, Math.Abs(g) / 12) / 340, .75, 1.3) };
        }
    }
}
