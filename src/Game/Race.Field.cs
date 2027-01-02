using RacingByEar.Data;
namespace RacingByEar.Game;

/// <summary>The other drivers, the flags and pit road.</summary>
public sealed partial class Race
{
    private static readonly double[] Lanes = { -.28, 0, .24 };

    // ------------------------------------------------------------------ rivals
    private void Rival(Car c, double dt)
    {
        double s = Pos(c), v = Math.Max(c.V, .1); bool racing = Flag is Flag.Green || Flag == Flag.Checkered && c.State == CarState.Run;
        double grip = Math.Sqrt(Tires(c)), target = T.SafeAt(s) * grip * .985 * c.Pace;
        if (c.State == CarState.Done) target = Math.Min(target, T.PaceSpeed * 1.3); else if (!racing) target = Math.Min(target, Follow(c));
        if (c.WantsPit && Flag != Flag.Checkered) { double to = T.Wrap(T.PitIn - s); if (to < 700) { target = Math.Min(target, Math.Sqrt(T.PitSpeed * T.PitSpeed + 2 * 6 * to)); c.Lane = -.28; c.LaneT = 1; } }

        // a lapped car moves over for anyone coming up to lap it: high if the faster car is low, low if it is high
        c.Yield -= dt; if (racing && !c.WantsPit && c.Yield < -.3)
        {
            c.Yield = -.1; Car? fast = null; double fg = 999; foreach (var o in Cars) if (o != c && o.State == CarState.Run) { double q = Gap(o, c); if (q > 4 && q < 20 + Math.Max(0, o.V - v) * 3.5 && q < fg && o.V > v - 1.5 && Lapping(o, c)) { fg = q; fast = o; } }
            if (fast != null) { double side = fast.X > T.Width * .1 ? -.28 : .24; if (Math.Abs(c.Lane - side) > .01 && Room(c, side * T.Width, v) > 12) c.Lane = side; c.LaneT = Math.Max(c.LaneT, 2); c.Yield = 1.5; }
        }

        // look ahead for slower cars, and pick a lane
        Car? block = null; double near = 999; foreach (var o in Cars) if (o != c && Solid(o)) { double g = Gap(c, o); if (g > 0 && g < near && g < 260 && Math.Abs(o.X - c.X) < 2.5) { near = g; block = o; } }
        c.Think -= dt; c.LaneT -= dt;
        if (c.Think <= 0)
        {
            c.Think = .12 + _r.NextDouble() * .06; double closing = block == null ? 0 : v - block.V; bool stopped = block != null && block.V < v * .6;
            bool stuck = block != null && c.Yield < 0 && (near < 11 + Math.Max(0, closing) * (stopped ? 5 : 1.8)) && (closing > .3 || racing && near < 13 && c.Pace > block.Pace + .001);
            if (stuck && (c.LaneT <= 0 || stopped))
            {
                double best = -1e9; int pick = -1; for (int i = 0; i < 3; i++)
                {
                    if (Math.Abs(Lanes[i] - c.Lane) < .01) continue; if (!stopped && Math.Abs(Lanes[i] - c.Lane) > .3) continue; double room = Room(c, Lanes[i] * T.Width, v); if (room < 14) continue;
                    double score = Math.Min(room, 90) - Math.Abs(Lanes[i] - c.HomeLane) * 20 + _r.NextDouble() * 6; if (score > best) { best = score; pick = i; }
                }
                if (pick >= 0 && (stopped || best > near + 6) && (racing || stopped)) { c.Lane = Lanes[pick]; c.LaneT = 2.5 + _r.NextDouble() * 2; }
            }
            else if (c.LaneT <= 0 && c.Lane != c.HomeLane && Room(c, c.HomeLane * T.Width, v) > 45) { c.Lane = c.HomeLane; c.LaneT = 2; }
        }
        if (block != null) { double room = near - CarLen; target = Math.Min(target, Math.Max(0, block.V + (room - (racing ? 1.6 : 6)) * (racing ? .9 : .4))); if (block.V < v - 12) target = Math.Min(target, Math.Sqrt(block.V * block.V + 2 * 8 * Math.Max(0, room - 3))); }
        double want = c.Lane * T.Width, move = Math.Clamp((want - c.X) * 1.2, -3.6, 3.6) * Math.Min(1, v / 20);
        if (move != 0) foreach (var o in Cars) if (o != c && Solid(o) && Math.Abs(Gap(c, o)) < CarLen + 1.2) { double dx = o.X - c.X; if (Math.Sign(dx) == Math.Sign(move) && Math.Abs(dx) < CarWide + .5) move = 0; }
        c.Vx = move; c.X += move * dt; c.X = Math.Clamp(c.X, -T.Width / 2 + 1.1, T.Width / 2 - 1.1);

        double power = _force0 * Math.Pow(c.Pace, 3) * .97 * (c.Fuel <= 0 ? 0 : 1), acc = Math.Min(5.6, power / Math.Max(v, 6) / Track.Mass) - T.Drag * (1 - .3 * (racing ? DraftOn(c) : 0)) * v * v / Track.Mass;
        if (v > target) { acc = Math.Max(-9, (target - v) * 5); c.Throttle = 0; } else { c.Throttle = Math.Clamp((target - v) * .8, .15, 1); acc = Math.Min(acc, (target - v) * 5); }
        c.V = Math.Max(0, c.V + acc * dt); c.Dist += c.V * dt / Math.Max(.5, 1 - T.Curve(s) * c.X * .5);
        double rr = c.V / T.GearTop; int gear = 1; while (gear < 4 && rr * Ratio[gear] > .99) gear++; c.Gear = gear; double rpm = Math.Max(1500, rr * Ratio[gear] * 8300); c.Rpm += (rpm - c.Rpm) * Math.Min(1, dt * 9);
        if (c.Fuel <= 0 && c.V < 3) { c.State = CarState.Out; c.WhyOut = "out of fuel"; }
        if (!c.WantsPit && racing && Flag == Flag.Green && !_solo) { double lapsLeft = Opt.Laps - c.Dist / L; if (lapsLeft > c.Fuel * TankLaps && c.Fuel * TankLaps < 1.6 + c.D.Number % 3 * .45) c.WantsPit = true; }
    }
    private double _force0 => T.Hp * 746;
    /// <summary>Extra seconds in the pits for a broken car, usually enough to put it a lap or two down. It then comes back as lapped traffic.</summary>
    private double Repairs() => Math.Min(95, T.LapEstimate * (.7 + _r.NextDouble() * 1.1));
    /// <summary>Clear road in a lane, or 0 if someone is already there.</summary>
    private double Room(Car c, double x, double v)
    {
        double room = 200; foreach (var o in Cars) if (o != c && Solid(o) && Math.Abs(o.X - x) < 2.6) { double g = Gap(c, o); if (g > -8.5 - Math.Max(0, o.V - v) * 1.2 && g < 8) return 0; if (g > 0) room = Math.Min(room, Math.Max(0, g + (o.V - v) * 3)); }
        return room;
    }

    private void Wrecked(Car c, double dt)
    {
        c.V = Math.Max(0, c.V - 10 * dt); c.X = Math.Clamp(c.X + c.Vx * dt * Math.Min(1, c.V / 15), -T.Width / 2 - 2, T.Width / 2 - 1.1); c.Dist += c.V * dt; c.Throttle = 0; c.Rpm = 1500; c.Timer -= dt;
        if (c.Timer > 0) return; if (c.WhyOut != "") { c.State = CarState.Out; return; } c.State = CarState.Run; c.WantsPit = true; c.Pace -= .006; c.Lane = -.28; if (Opt.Slower != Data.Slower.None) c.Fix = Repairs();
    }
    private void Wreck(Car c, string why)
    {
        if (c.Player || c.State != CarState.Run) return; c.State = CarState.Wreck; c.Timer = 13 + _r.NextDouble() * 4; c.Vx = (_r.NextDouble() < .5 ? -1 : 1) * (1 + _r.NextDouble() * 3); if (_r.NextDouble() < .45) c.WhyOut = "crash"; else c.Damage += 20;
        double g = Gap(You, c); if (Math.Abs(g) < 500 && You.Racing) _a.Play("crash_far", Math.Clamp((c.X - You.X) / 6, -1, 1), Math.Clamp(1.1 - Math.Abs(g) / 500, .15, 1)); CallYellow(why, c);
    }

    // ------------------------------------------------------------------ flags
    /// <summary>The order cars line up in behind the pace car: by where they are on the road behind the leader.</summary>
    private void SortLine(double dt)
    {
        if (Flag is Flag.Green or Flag.Checkered || (_lineT -= dt) > 0) return; _lineT = .2;
        Car? front = null; foreach (var c in Cars) if (c.State == CarState.Run && !(Flag == Flag.Yellow && _flagT > 8 && c.V < T.PaceSpeed * .4) && (front == null || c.Dist > front.Dist)) front = c;
        _line.Clear(); if (front == null) return; foreach (var c in Cars.Where(c => c.State == CarState.Run).OrderBy(c => T.Wrap(front.Dist - c.Dist + .001))) _line.Add(c);
    }
    private double Follow(Car c)
    {
        int i = _line.IndexOf(c); double cap = Math.Max(T.PaceSpeed, T.SafeAt(Pos(c)) * .93); if (i <= 0) return Math.Min(cap, T.PaceSpeed);
        int step = Flag == Flag.Formation ? 2 : 1; if (i < step) { double g0 = T.Wrap(_line[0].Dist - c.Dist); return Math.Clamp(T.PaceSpeed + (g0 - 2) * .4, 5, cap); }
        int k = i - step; while (k > 0 && _line[k].V < T.PaceSpeed * .4) k--; double g = T.Wrap(_line[k].Dist - c.Dist); if (g > L - 20) g -= L; return Math.Clamp(_line[k].V + (g - 14 * (Flag == Flag.Formation ? 1 : i - k)) * .35, T.PaceSpeed * .5, Math.Min(cap, Math.Max(T.PaceSpeed * 2.1, 66)));
    }
    /// <summary>Behind the pace car your speed is matched for you. You steer, hold the gas, and decide about the pits.</summary>
    private double Governor(Car c) => Flag is Flag.Formation or Flag.Yellow ? Math.Min(Follow(c), Math.Max(8, TailLimit())) : 999;

    private void CallYellow(string why, Car who)
    {
        if (Flag != Flag.Green || Opt.Yellows == Data.Yellows.Off) return; Flag = Flag.Yellow; _flagT = 0; _lineT = 0; Yellows++; _said3 = false; _warned = false; _a.Play("yellow"); double g = Gap(You, who);
        string where = who.Player ? "" : g > 0 && g < 700 ? $" {who.D.Call} is wrecking right in front of you!" : $" {who.D.Call}, {Spot(who)}.";
        Spot($"Yellow flag! Caution!{where}"); foreach (var c in Cars) if (!c.Player && c.State == CarState.Run) { double left = Opt.Laps - c.Dist / L; if (left > c.Fuel * TankLaps && c.Fuel < .72 || c.Wear > .45 && left > 3 && _r.NextDouble() < .6) c.WantsPit = true; }
        if (You.State == CarState.Run && !who.Player) { double left = Opt.Laps - You.Dist / L; Crew(left <= 1.2 ? "It may finish under yellow. Hold your spot." : $"We'll follow the pace car. {(You.Fuel * TankLaps >= left + .3 ? "You can make it on fuel. Pitting is up to you." : TankLaps >= left - .5 || You.Fuel < .4 ? "This is a good time to pit. Press P." : "If you pit now you will still need one more stop. I would stay out.")}"); }
    }
    private bool _warned;

    private void Flags(double dt)
    {
        _flagT += dt; var lead = Leader;
        if (Flag == Flag.Formation) { if (!_said3 && lead.Dist > -T.PaceSpeed * 4) { _said3 = true; Spot("Get ready. Hold the gas."); } if (lead.Dist >= -25) GoGreen("Green flag! Green, green, green!"); }
        else if (Flag == Flag.Yellow)
        {
            var front = _line.FirstOrDefault(); if (front == null) return; bool together = true; for (int i = 1; i < _line.Count; i++) { double g = T.Wrap(_line[i - 1].Dist - _line[i].Dist); if (g > 45 && (_flagT < 50 || i < 10 || i <= _line.IndexOf(You))) together = false; }
            bool busy = You.State is CarState.Pit or CarState.Box || _flagT < 50 && Cars.Any(c => c.Fix <= 0 && (c.State is CarState.Pit or CarState.Box or CarState.Wreck || c.State == CarState.Run && c.WantsPit && !c.Player)), late = _flagT > Math.Max(110, 3 * L / T.PaceSpeed);
            if (front.Dist > (Opt.Laps - 1) * L) return; // the race will end under yellow
            double toLine = L - Pos(front); if (_flagT < 32 || !(together && !busy || late)) return;
            if (!_warned) { if (toLine < front.V * 11 && toLine > front.V * 7) { _warned = true; _a.Play("ready"); Spot("Going green this time by. Get ready."); } return; }
            if (toLine < 30) GoGreen("Green flag! Go, go, go!");
        }
        if (_sickAt > 0 && Flag == Flag.Green && lead.Dist > _sickAt)
        {
            _sickAt = -1; var pool = Cars.Where(c => !c.Player && c.State == CarState.Run && !Lapping(lead, c)).OrderBy(Place).Skip(4).ToList(); if (pool.Count > 0) { var c = pool[_r.Next(pool.Count)]; c.Sick = true; c.Pace -= SickCost; c.WantsPit = true; c.Fix = Repairs(); Crew($"{c.D.Name} has engine trouble and is slowing down."); }
        }
        if (Flag == Flag.Green && _trouble.Count > 0 && lead.Dist > _trouble.Peek() && Time - GreenAt > 20)
        {
            _trouble.Dequeue(); if (Opt.Laps - lead.Dist / L < 1.5) return; var pool = Cars.Where(c => !c.Player && c.State == CarState.Run && c.V > 15).ToList(); if (pool.Count == 0) return;
            var ahead = pool.Where(c => Gap(You, c) is > 170 and < 600).ToList(); var pick = ahead.Count > 0 && _r.NextDouble() < .4 ? ahead[_r.Next(ahead.Count)] : pool[_r.Next(pool.Count)]; var mate = _r.NextDouble() < .45 ? pool.Where(c => c != pick && Math.Abs(Gap(pick, c)) < 30).OrderBy(c => Math.Abs(Gap(pick, c))).FirstOrDefault() : null; Wreck(pick, "a wreck"); if (mate != null) Wreck(mate, "a wreck");
        }
    }
    private void GoGreen(string say) { Flag = Flag.Green; GreenAt = Time; _line.Clear(); _lineT = 0; _a.Play("green"); _a.Play("cheer", .5, .6); Spot(say); foreach (var c in Cars) c.LaneT = _r.NextDouble() * 1.5; }

    // ------------------------------------------------------------------ pit road
    private void TryPitEntry(Car c, double was)
    {
        double a = T.Wrap(was - T.PitIn), b = T.Wrap(c.Dist - T.PitIn); if (!(a > L / 2 && b < L / 2)) return;
        if (!c.Player) { c.State = CarState.Pit; c.Served = false; return; }
        if (c.X > -T.Width * .08) { Crew("You were too high and missed the pit entrance. Keep going, and get low next time by."); return; }
        c.State = CarState.Pit; c.Served = false; c.PitDelay = 0; _speeding = 0; _entered = Time; _a.Play("pit_in", -.4); Crew($"You're on pit road. Hold it under {T.PitSpeed * Mph:0}. {(Plan == Service.FourTires ? "Four tires and fuel" : Plan == Service.TwoTires ? "Two tires and fuel" : "Fuel only")}{(PlanRepair ? ", and repairs" : "")}.");
    }
    private double _speeding, _entered, _parkT; private int _boxStep; private bool _shortSaid;
    /// <summary>Meters to your pit stall while on pit road, or null.</summary>
    public double? ToStall => You.State == CarState.Pit && !You.Served ? StallGap(You) : null;
    private double StallGap(Car c) => T.Wrap(c.PitStall - c.Dist + L / 2) - L / 2;

    private void PitRoad(Car c, double dt, Input input)
    {
        c.X = -T.Width / 2 - 7; c.Psi = c.Vx = 0; c.Slip = 0; double d = StallGap(c);
        if (c.State == CarState.Box)
        {
            c.V = 0; double was = c.Timer; c.Timer -= dt; c.Rpm += ((c.Player && input.Gas ? 4200 : 1300) - c.Rpm) * dt * 6; c.Throttle = c.Player && input.Gas ? .4 : 0;
            if (c.Player) { foreach (int n in new[] { 3, 2, 1 }) if (was > n && c.Timer <= n) Crew(n.ToString()); double done = _boxLen - c.Timer; while (_boxStep < _boxWork.Count && done >= _boxWork[_boxStep].At) { var w = _boxWork[_boxStep++]; _a.Play(w.Sound, w.Pan, .8); } }
            if (c.Timer > 0) return; c.State = CarState.Pit; c.Served = true; c.WantsPit = false; c.Stops++; c.Fuel = 1; c.TireDown = false; c.Gear = 1; if (!c.Player) { c.Wear = 0; c.Fix = 0; c.PitAtLap = c.Lap; if (c.Sick) { c.Sick = false; c.Pace += SickCost * .4; } return; }
            if (Plan == Service.FourTires) c.Wear = 0; else if (Plan == Service.TwoTires) c.Wear *= .45; if (PlanRepair) { c.Damage *= .3; PlanRepair = false; } _a.Play("pit_go"); Crew("Go, go, go!"); return;
        }
        if (c.Player)
        {
            c.Throttle = input.Gas ? 1 : 0; c.Brake = input.Brake ? 1 : 0; Gearbox(c, dt); double push = c.ShiftT > 0 ? 0 : Math.Min(.55 * Track.G * Track.Mass, _force * PowerAt(c.Rpm) * (c.Fuel > 0 ? 1 : .2) / Math.Max(c.V, 4)) * c.Throttle, lim = T.PitSpeed;
            double acc = push / Track.Mass - _drag * c.V * c.V / Track.Mass - (c.Throttle < .1 ? 1.2 : .1) - c.Brake * 9; if (c.Fuel <= 0 && c.V < 6 && !c.Brake.Equals(1)) acc = Math.Max(acc, 1);
            if (Opt.BrakeHelp) { double vmax = c.Served ? lim : Math.Min(lim, d > 0 ? Math.Sqrt(2 * 4.5 * d) + 1 : lim); if (c.V > vmax) acc = Math.Min(acc, -Math.Min(9, (c.V - vmax) * 4)); else if (c.V > vmax - 1) acc = Math.Min(acc, 0); }
            c.V = Math.Max(0, c.V + acc * dt);
            if (Time - _entered > 3.5 && c.V > lim * 1.12) { double b4 = _speeding; _speeding += dt; if (b4 < 1 && _speeding >= 1) { c.PitDelay += 8; Spot(c.Served ? "Too fast on pit road! That's a penalty." : "Too fast on pit road! They'll hold you eight extra seconds."); if (c.Served) { c.V = lim * .3; c.PitDelay = 0; } } }
            if (!c.Served)
            {
                if (d < 4.5 && d > -4.5 && c.V < 1.6) { Box(c); return; }
                if (d >= 4.5 && c.V < .4 && !_shortSaid) { _shortSaid = true; Crew($"Roll up about {d * 3.28:0} feet."); } if (c.V > 3) _shortSaid = false;
                if (d <= -4.5) { c.V = Math.Max(0, c.V - 12 * dt); if (c.V < .6) { Crew("Too far. Backing you up."); c.Dist += d; c.PitDelay += 4; Box(c); return; } }
            }
        }
        else
        {
            double vmax = c.Served ? T.PitSpeed : Math.Min(T.PitSpeed, d > 0 ? Math.Sqrt(2 * 4 * d) + .3 : 0); c.V += Math.Clamp(vmax - c.V, -9 * dt, 4 * dt); c.Throttle = c.Served ? .5 : .1; c.Rpm = 2000 + c.V * 120;
            if (!c.Served && d < 1) { c.State = CarState.Box; c.Timer = c.Wear > .4 ? 15.5 + _r.NextDouble() * 6 : 8 + _r.NextDouble() * 3; c.Timer += c.Fix; return; }
        }
        double before = c.Dist; c.Dist += c.V * dt; double past = T.Wrap(c.Dist - T.PitOut); if (past < L / 2 && T.Wrap(before - T.PitOut) > L / 2 || past < 60) Leave(c);
    }
    private void Leave(Car c)
    {
        c.State = CarState.Run; c.X = -T.Width * .3; c.Lane = -.28; c.LaneT = 3; c.WantsPit = false; if (!c.Player) return; _lane = 0; _a.Play("pit_out"); Gearbox(c, 0, !Opt.Manual);
        if (Opt.Mode == Mode.PitPractice) { c.WantsPit = true; c.Fuel = .2; c.Wear = .9; Crew("Good. You're back on the track. Come around and do it again. Escape ends practice."); } else Crew(c.Stops > 0 ? $"You're back on the track, {Nth(Place(c))}. {(Flag == Flag.Yellow ? "Catch the pack." : "Stay low while you get up to speed.")}" : "You're back on the track, but we never got to work on the car. Press P to try again.");
    }
    private double _boxLen; private readonly List<(double At, string Sound, double Pan)> _boxWork = new();
    private void Box(Car c)
    {
        c.State = CarState.Box; c.V = 0; double fuel = 2.5 + 8.5 * (1 - c.Fuel), tires = Plan switch { Service.FourTires => 17.5, Service.TwoTires => 9.5, _ => 0 }, fix = PlanRepair ? 4 + c.Damage * .14 : 0; if (c.TireDown && Plan == Service.FuelOnly) { Plan = Service.TwoTires; tires = 9.5; }
        _boxLen = c.Timer = Math.Max(fuel, tires) + fix + c.PitDelay + _r.NextDouble() * 1.5; double w = c.PitDelay; _boxWork.Clear(); _boxStep = 0; _a.Play("stop", 0, .7);
        _boxWork.Add((w + .4, "fuel", -.6)); if (fuel > 6) _boxWork.Add((w + 6, "fuel", -.6));
        for (int side = 0; side < (Plan == Service.FourTires ? 2 : Plan == Service.TwoTires ? 1 : 0); side++) { double a = w + .8 + side * 8.3, p = side == 0 ? .8 : -.8; _boxWork.AddRange(new[] { (a, "jack", p), (a + 1, "airgun", p), (a + 1.5, "airgun", p * .6), (a + 4.4, "airgun", p), (a + 5, "airgun", p * .6), (a + 7, "jack_down", p) }); }
        if (PlanRepair) for (int i = 0; i < 5; i++) _boxWork.Add((w + Math.Max(fuel, tires) + i * .8, "hammer", .3)); _boxWork.Sort((x, y) => x.At.CompareTo(y.At));
        Crew($"{(c.PitDelay >= 25 ? "Your crew has you. " : "Good stop. ")}About {_boxLen:0} seconds."); c.PitDelay = 0;
    }
}
