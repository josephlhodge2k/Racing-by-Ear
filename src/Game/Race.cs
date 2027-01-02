using RacingByEar.Data;
namespace RacingByEar.Game;

/// <summary>One live race. Distances are meters and speeds are meters a second; everything spoken is in miles.</summary>
public sealed partial class Race
{
    public const double Mph = 2.23694, CarLen = 5, CarWide = 2;
    private static readonly double[] Ratio = { 0, 2.9, 1.9, 1.35, 1 };
    public readonly Track T; public readonly RaceOptions Opt; public readonly List<Car> Cars = new(); public readonly Car You; private readonly IRaceAudio _a; private readonly Random _r;
    public Flag Flag { get; private set; } = Flag.Formation; public double Time { get; private set; } public int Yellows { get; private set; }
    /// <summary>Laps a full tank lasts in this race. Short races shrink the tank so every race has a stop.</summary>
    public readonly double TankLaps; public bool Over { get; private set; } public event Action? Ended; public double GreenAt { get; private set; }
    private double L => T.Length; private readonly double _gearTop, _drag, _force; private double _flagT, _endT = -1; private int _finishers; private readonly List<Car> _line = new(); private double _lineT; private readonly Queue<double> _trouble = new();
    private double _sickAt = -1; private int _downs; private const double SickCost = .13;
    private bool _solo => Opt.Mode != Mode.Race; public Service Plan = Service.FourTires; public bool PlanRepair; private bool _white, _said3; public double QualifyTime { get; private set; }

    public enum Service { FuelOnly, TwoTires, FourTires }

    public Race(Track t, int you, RaceOptions opt, IRaceAudio audio)
    {
        T = t; Opt = opt; _a = audio; _r = new Random(opt.Seed);
        _gearTop = t.GearTop * (1 + opt.Gearing * .06); _drag = t.Drag * (1 + opt.Spoiler * .05); _force = t.Hp * 746;
        double minutes = opt.Laps * t.LapEstimate / 60; int stops = minutes < 12 ? 1 : minutes < 25 ? 2 : minutes < 50 ? 3 : (int)Math.Max(3, opt.Laps * t.Miles / 85);
        TankLaps = _solo ? 60 : Math.Max(2.2, opt.Laps / (stops + .55));
        var order = opt.Grid.Count > 0 ? opt.Grid.ToList() : Drivers.All.Select(d => d.Number).OrderBy(_ => _r.Next()).ToList(); if (!order.Contains(you)) order.Add(you); if (_solo) order = new() { you };
        double slack = opt.Level switch { Level.Rookie => .09, Level.Contender => .042, _ => .008 };
        for (int i = 0; i < order.Count; i++)
        {
            var d = Drivers.Get(order[i]); bool me = d.Number == you; int row = i / 2;
            var c = new Car { D = d, Player = me, Dist = -Math.Min(L * .34, 420) - row * 14 - (i % 2) * 2, X = (i % 2 == 0 ? -1 : 1) * t.Width * .2, V = t.PaceSpeed, Gear = 2, Pace = me ? 1 : 1 - slack - (98 - d.For(t)) * .0011 + (_r.NextDouble() - .5) * .008 };
            c.Lane = c.HomeLane = i % 2 == 0 ? -.28 : 0; c.PitStall = t.PitIn + (L - t.PitIn + t.PitOut) * (.2 + .6 * i / 22.0); c.Think = _r.NextDouble() * .2; c.Fuel = me ? 1 : .93 + _r.NextDouble() * .07; Cars.Add(c); if (me) You = c;
        }
        You ??= Cars[0];
        if (!_solo && opt.Slower != Data.Slower.None)
        {   // the slower teams come from the back half of the grid. Short races need a bigger difference for anyone to be caught at all
            int n0 = opt.Slower switch { Data.Slower.Few => 3, Data.Slower.Normal => 6, _ => 10 }; double most = Math.Clamp(2.4 / opt.Laps, .03, .10);
            var tail = Cars.Where(c => !c.Player).Reverse().Take(Math.Min(n0 + 4, Cars.Count - 1)).OrderBy(c => c.D.For(t)).Take(n0).ToList(); for (int i = 0; i < tail.Count; i++) tail[i].Pace -= most * (1 - .6 * i / tail.Count);
            if (opt.Slower == Data.Slower.Many || opt.Slower == Data.Slower.Normal && _r.NextDouble() < .6) _sickAt = (.12 + _r.NextDouble() * .4) * opt.Laps * L;
        }
        if (_solo) { You.Dist = opt.Mode == Mode.PitPractice ? -Math.Min(1500, L * .75) : -Math.Min(L * .45, 700); You.X = 0; Flag = Flag.Green; if (opt.Mode == Mode.PitPractice) { You.WantsPit = true; You.V = Math.Min(45, T.SafeAt(You.Dist)); You.Fuel = .2; You.Wear = .9; } }
        int n = opt.Yellows switch { Data.Yellows.Off => 0, Data.Yellows.Few => _r.Next(2), Data.Yellows.Normal => 1 + _r.Next(2), _ => 2 + _r.Next(3) };
        if (!_solo) foreach (double p in Enumerable.Range(0, n).Select(_ => .15 + _r.NextDouble() * .68).OrderBy(x => x)) _trouble.Enqueue(p * opt.Laps * L);
        foreach (var c in Cars) c.Lap = -1; Gearbox(You, 0, true); _lane = LaneOf(You.X);
    }

    // ------------------------------------------------------------------ helpers
    public double Pos(Car c) => T.Wrap(c.Dist);
    /// <summary>How far b is ahead of a on the road, whichever lap either is on.</summary>
    public double Gap(Car a, Car b) { double d = T.Wrap(b.Dist - a.Dist + L / 2) - L / 2; return d; }
    private int LapsKey(Car c) => c.State == CarState.Done ? (int)Math.Floor((c.Dist + 1) / L) : Flag == Flag.Checkered && c.Racing ? (int)Math.Ceiling(c.Dist / L) : (int)Math.Floor(c.Dist / L);
    public List<Car> Standings() => Flag == Flag.Checkered ? Cars.OrderByDescending(LapsKey).ThenBy(c => c.State == CarState.Done ? 0 : 1).ThenBy(c => c.FinishOrder).ThenByDescending(c => c.Dist).ToList() : Cars.OrderByDescending(c => c.Dist).ToList();
    public int Place(Car c) => Standings().IndexOf(c) + 1;
    public Car Leader { get { Car b = Cars[0]; foreach (var c in Cars) if (c.Racing && (!b.Racing || c.Dist > b.Dist)) b = c; return b; } }
    /// <summary>Whole laps one car has on another.</summary>
    public int LapsUp(Car on, Car c) => (int)Math.Floor((on.Dist - c.Dist) / L);
    /// <summary>True if they meet on the road but are racing on different laps.</summary>
    public bool Lapping(Car fast, Car slow) => fast.Dist - slow.Dist > L * .5;
    public int LapsDown(Car c) => c.State == CarState.Out || !c.Finished ? Math.Max(0, LapsUp(Leader, c)) : Math.Max(0, Opt.Laps - (int)Math.Floor((c.Dist + 1) / L));
    public int LapNow(Car c) => Math.Clamp((int)Math.Floor(c.Dist / L) + 1, 1, Math.Max(1, Opt.Laps));
    private double Tires(Car c) => (1 - .11 * Math.Min(c.Wear, 1.6)) * (c.TireDown ? .55 : 1);
    private static double PowerAt(double rpm) { double r = rpm / 8300; return r > 1.075 ? 0 : Math.Clamp(1 - 1.35 * (r - 1) * (r - 1), .15, 1); }
    private double PushAt(Car c) => c.Fuel <= 0 ? 0 : 1 - .3 * Math.Min(1, c.Damage / 100);

    private double DraftOn(Car c)
    {
        double best = 0; foreach (var o in Cars) if (o != c && o.State == CarState.Run) { double g = Gap(c, o), dx = Math.Abs(o.X - c.X); if (g > 2 && g < 50 && dx < 2.6) best = Math.Max(best, (1 - g / 50) * (1 - dx / 5)); else if (g < -4 && g > -14 && dx < 2.2) best = Math.Max(best, .12); }
        return best * Math.Min(1, c.V / 75);
    }

    // ------------------------------------------------------------------ the clock
    public void Tick(double dt, Input input)
    {
        if (Over) return; if (Time == 0) Intro(); Time += dt; foreach (var k in input.Pressed) Press(k);
        SortLine(dt);
        foreach (var c in Cars)
        {
            if (c.State is CarState.Out) continue; double was = c.Dist;
            if (c.State == CarState.Wreck) Wrecked(c, dt); else if (c.State is CarState.Pit or CarState.Box) PitRoad(c, dt, input); else if (c.Player && c.State == CarState.Run) Drive(c, dt, input); else Rival(c, dt);
            Burn(c, c.Dist - was); Crossed(c, was);
            if (c.State == CarState.Run && c.WantsPit && Flag != Flag.Checkered) TryPitEntry(c, was);
        }
        if (!_solo) { Contact(dt); Flags(dt); }
        Listen(dt);
        if (_endT > 0 && (_endT -= dt) <= 0) { Over = true; Ended?.Invoke(); }
    }

    private void Burn(Car c, double moved)
    {
        if (moved <= 0 || c.State is CarState.Done or CarState.Wreck) return; double slow = Flag is Flag.Yellow or Flag.Formation ? .35 : 1; double share = moved / L / TankLaps * slow;
        double before = c.Fuel; c.Fuel = Math.Max(0, c.Fuel - share); c.Wear += share * (1 + (c.Player ? Math.Max(0, c.Slip - .97) * 6 : 0));
        if (!c.Player || c.State != CarState.Run) return;
        double left = c.Fuel * TankLaps, had = before * TankLaps;
        if (!_solo && Opt.Laps - c.Dist / L > left) { if (had > 2 && left <= 2) Crew("You have about two laps of fuel. Press P to pit."); else if (had > 1 && left <= 1) Crew("One lap of fuel left. Pit now, press P."); }
        if (before > 0 && c.Fuel <= 0) { Crew("You're out of gas! Coast to the pits if you can."); _a.Play("sputter"); }
        if (!c.TireDown && c.Wear > 1.45 && _r.NextDouble() < moved / L * .5) { c.TireDown = true; _a.Play("blowout", .4); Spot("Tire down! Tire down! Slow, and get to the pits. Press P."); }
    }

    private void Crossed(Car c, double was)
    {
        int a = (int)Math.Floor(was / L), b = (int)Math.Floor(c.Dist / L); if (b <= a || b <= c.Lap) return; c.Lap = b;
        double t = Time - c.LapStart; c.LapStart = Time; if (b > 0) { c.Last = t; if (Flag == Flag.Green && (c.Best == 0 || t < c.Best)) c.Best = t; }
        if (Opt.Mode == Mode.Qualify && c.Player) { if (b == 0) { Spot("Green flag. This lap counts."); _a.Play("flag"); } else if (b == 1) { QualifyTime = t; c.State = CarState.Done; _a.Play("flag"); Booth($"Your qualifying time is {Clock(t)}, {T.Length / t * Mph:0} miles an hour."); _endT = 4; } return; }
        if (_solo) { if (c.Player && b > 0) Crew($"Lap {b}. {Clock(t)}.{(c.Best == t && b > 1 ? " Your best yet." : "")}"); return; }
        if (b > 0 && c.Dist >= Leader.Dist - .01 && Flag != Flag.Checkered) c.Led++;
        if (Flag != Flag.Checkered && b >= Opt.Laps) { Flag = Flag.Checkered; _a.Play("flag"); if (!c.Player) Booth($"{c.D.Name} takes the checkered flag!"); }
        if (Flag == Flag.Checkered) { Finish(c); return; }
        if (!_white && b == Opt.Laps - 1) { _white = true; if (!c.Player) Spot("White flag for the leader. One lap to go."); }
        if (c.Player) LapReport(b, t);
    }
    private void Finish(Car c)
    {
        c.State = CarState.Done; c.Finished = true; c.FinishOrder = ++_finishers; c.FinishTime = Time; if (!c.Player) return;
        int p = Place(c); _a.Play(p <= 5 ? "cheer_big" : "cheer", .3, .9); if (p == 1) _a.Play("flag"); Booth(p == 1 ? $"{c.D.Name} takes the checkered flag! You win at {T.Name}!" : $"Checkered flag. You finish {Nth(p)}."); _endT = p == 1 ? 9 : 6;
    }
    /// <summary>Runs the rest of the race silently once your own race is over.</summary>
    public void RunOut()
    {
        var quiet = new Input(); _mute = true; for (int i = 0; i < 40 * 3600 * 4 && Cars.Any(c => c.Racing && !c.Player); i++)
        {
            Time += 1 / 40.0; SortLine(1 / 40.0); foreach (var c in Cars) { if (c.Player || !c.Racing) continue; double was = c.Dist; if (c.State == CarState.Wreck) Wrecked(c, 1 / 40.0); else if (c.State is CarState.Pit or CarState.Box) PitRoad(c, 1 / 40.0, quiet); else Rival(c, 1 / 40.0); Burn(c, c.Dist - was); Crossed(c, was); if (c.State == CarState.Run && c.WantsPit && Flag != Flag.Checkered) TryPitEntry(c, was); }
            Flags(1 / 40.0);
        }
    }
    private bool _mute;

    // ------------------------------------------------------------------ your car
    private void Gearbox(Car c, double dt, bool set = false)
    {
        double Rpm(int g) => c.V / _gearTop * Ratio[g] * 8300;
        if (set) { c.Gear = 1; while (c.Gear < 4 && Rpm(c.Gear) > 7000) c.Gear++; }
        c.ShiftT = Math.Max(0, c.ShiftT - dt);
        if (!Opt.Manual && c.ShiftT <= 0) { if (c.Gear < 4 && Rpm(c.Gear) > 8250) Shift(c, 1); else if (c.Gear > 1 && Rpm(c.Gear - 1) < (c.Throttle > .1 ? 7300 : 6000)) Shift(c, -1); }
        double want = Math.Max(Rpm(c.Gear), c.Throttle > .1 ? 1200 + 2400 * c.Throttle : 1100); if (c.ShiftT > 0 && c.Throttle > .1) want = Math.Max(want, c.Rpm - 4000 * dt); c.Rpm += (Math.Min(want, 9100) - c.Rpm) * Math.Min(1, dt * 14);
    }
    private bool Shift(Car c, int d)
    {
        int g = c.Gear + d; if (g < 1 || g > 4) { _a.Play("nogear"); return false; }
        if (d < 0 && c.V / _gearTop * Ratio[g] * 8300 > 9600) { _a.Play("grind"); if (Opt.Manual) Info("Too fast for that gear."); return false; }
        c.Gear = g; c.ShiftT = d > 0 ? .22 : .16; _a.Play(d > 0 ? "shift_up" : "shift_down", .1, .8); return true;
    }

    private void Drive(Car c, double dt, Input i)
    {
        double s = Pos(c), k = T.Curve(s), v = Math.Max(c.V, .1), half = T.Width / 2;
        bool spun = c.SpinT > 0; if (spun) { c.SpinT -= dt; c.V = Math.Max(4, c.V - 15 * dt); c.Psi *= 1 - 2 * dt; if (c.SpinT <= 0) { Gearbox(c, 0, true); Spot("You're pointed the right way. Go!"); } }
        double steer = spun ? 0 : (i.Right ? 1 : 0) - (i.Left ? 1 : 0); c.Steer += Math.Clamp(steer - c.Steer, -dt * (steer == 0 ? 7 : 4.5), dt * (steer == 0 ? 7 : 4.5));

        double governor = Governor(c); bool held = governor < 900;
        double gas = i.Gas && !spun ? 1 : 0, brake = i.Brake && !spun ? 1 : 0;
        if (Opt.BrakeHelp && !spun) { double lim = Math.Min(PlayerSafe(c, .15), TailLimit()); if (v > lim) { gas = 0; brake = Math.Max(brake, Math.Clamp((v - lim) / 3, 0, 1)); } }
        if (held && v > governor) { gas = Math.Min(gas, .1); if (v > governor + .5) brake = Math.Max(brake, Math.Clamp((v - governor) / 5, .1, 1)); }
        c.Throttle += Math.Clamp(gas - c.Throttle, -dt * 8, dt * 5); c.Brake = brake; Gearbox(c, dt);

        // what the tires can hold, and what you are asking of them
        bool apron = c.X < -half || T.Road && c.X > half, grass = c.X < -half - (T.Road ? 0 : 4) || T.Road && c.X > half;
        double grip = Reserve * Track.Grip(T.BankAt(s), v, Tires(c) * (grass ? .5 : apron ? .82 : 1), Opt.Spoiler), help = Opt.Steering switch { Assist.Full => 1, Assist.Some => .65, _ => .3 };
        double yaw = Turning(c.Steer, k, v, help); if (v < 6) yaw = k * v + c.Steer * .1;
        double ask = Math.Abs(yaw) * v / grip; c.Slip = ask; yaw = Math.Clamp(yaw, -grip / v, grip / v);
        c.Psi += (yaw - k * v - Snap * c.Psi) * dt; c.Psi = Math.Clamp(c.Psi, -.6, .6); c.Vx = v * Math.Sin(c.Psi); c.X += c.Vx * dt;

        double push = c.ShiftT > 0 ? 0 : Math.Min(.62 * Track.G * Track.Mass, _force * PowerAt(c.Rpm) * PushAt(c) / Math.Max(v, 4)) * c.Throttle; _draft += (DraftOn(c) - _draft) * Math.Min(1, dt * 3);
        double acc = push / Track.Mass - _drag * (1 - .3 * _draft) * (1 + c.Damage * .003) * v * v / Track.Mass - .12;
        if (c.Throttle < .05) acc -= .5 + c.Rpm / 9000 * Ratio[c.Gear] * .55; acc -= brake * 9.2 * Math.Clamp(1.35 - ask, .35, 1) * (grass ? .5 : 1); acc -= Math.Max(0, ask - .9) * 3.5; if (grass) acc -= 2 + v * .05; if (c.TireDown && v > 28) acc -= 5;
        c.V = Math.Max(0, c.V + acc * dt); c.Dist += c.V * Math.Cos(c.Psi) * dt / Math.Max(.5, 1 - k * c.X);
        if (c.Fuel <= 0 && c.V < 1.5 || c.V < .5 && c.TireDown) { c.Timer += dt; if (c.Timer > 2) Pushed(c); } else c.Timer = 0;
        Walls(c, dt);
    }
    /// <summary>How fast the car turns for a wheel position. Steering into a corner has extra bite; steering out of one is gentle, so a tap cannot throw you at the wall.</summary>
    private static double Turning(double steer, double k, double v, double help) { double own = Snap * 6 / Math.Max(v, 15), bend = Math.Abs(k) * v; return help * k * v + steer * (steer * k >= 0 ? own + 1.1 * bend : own * Math.Max(.4, 1 - 3 * bend)); }
    /// <summary>How quickly the car answers the wheel and then straightens itself.</summary>
    private const double Snap = 2.5;
    /// <summary>Grip left over at the speed where the warning growl starts, so steering into a turn always tightens it.</summary>
    private const double Reserve = 1.3;
    private double _draft;
    /// <summary>The fastest you can go here and still make what is coming, allowing for worn tires, the pits and a moment to react.</summary>
    private double PlayerSafe(Car c, double lead)
    {
        double s = Pos(c) + c.V * lead, v = T.SafeAt(s) * (Opt.Steering == Assist.Full ? 1 : .985) * Math.Sqrt(Tires(c)) * (1 + Opt.Spoiler * .012) * Math.Sqrt(Math.Max(.7, 1 - T.Curve(s) * c.X));
        if (c.WantsPit && Flag != Flag.Checkered) { double to = T.Wrap(T.PitIn + 20 - s); if (to < 900 && (c.Dist > 0 || Opt.Mode == Mode.PitPractice)) v = Math.Min(v, Math.Sqrt(T.PitSpeed * T.PitSpeed + 2 * 6.5 * to)); }
        return v;
    }

    private void Walls(Car c, double dt)
    {
        double right = T.Width / 2 + T.RightRun - CarWide / 2, left = -(T.Width / 2 + T.Apron) + CarWide / 2; _scrape = Math.Max(0, _scrape - dt * 5);
        if (c.X < right && c.X > left) { _onWall = false; return; }
        bool r = c.X >= right; double hit = Math.Abs(c.Vx); c.X = r ? right : left; c.Psi = r ? Math.Min(c.Psi, 0) : Math.Max(c.Psi, 0); _scrape = 1; _scrapePan = r ? .9 : -.9; c.V = Math.Max(2, c.V - 5 * dt);
        if (!_onWall && hit > .8)
        {
            c.V *= 1 - Math.Min(.55, hit * .035); _a.Play(hit > 5 ? "crash" : "bump", _scrapePan, Math.Clamp(.4 + hit / 9, 0, 1)); Hurt(c, hit * hit * .28 + hit * .5);
            if (hit > 11 && c.SpinT <= 0 && c.Racing) Spin(c, "You hit the wall hard!"); else c.Psi = (r ? -1 : 1) * Math.Min(.03, hit * .004);
        }
        _onWall = true;
    }
    private bool _onWall; private double _scrape, _scrapePan;
    private void Hurt(Car c, double amount)
    {
        if (!Opt.Damage || _solo) return; double was = c.Damage; c.Damage = Math.Min(100, c.Damage + Math.Min(65, amount) * (Opt.Level switch { Level.Rookie => .3, Level.Contender => .65, _ => 1 }));
        if (c.Damage >= 100) { c.State = CarState.Out; c.V = 0; c.WhyOut = "crash"; _a.Play("crash"); Booth("That's it. The car is too badly damaged to go on. Your race is over."); _endT = 6; }
        else foreach (int m in new[] { 25, 50, 75 }) if (was < m && c.Damage >= m) { Crew($"The car is hurt, {m} percent damage. {(m == 25 ? "Press 4 to add repairs to your next stop." : "Bring it in and let us fix it.")}"); break; }
    }
    private void Spin(Car c, string why)
    {
        c.SpinT = 2.6; _a.Play("skid", c.X > 0 ? .4 : -.4); Spot(why + " Hang on."); if (!_solo && Flag == Flag.Green && Opt.Yellows != Data.Yellows.Off) CallYellow("for your spin", c);
    }
    /// <summary>Stopped with no gas or a flat: the wrecker pushes you to your pit, which costs a lot of time.</summary>
    private void Pushed(Car c)
    {
        c.Timer = 0; Crew("Sit tight. The wrecker is pushing you to the pits."); double to = T.Wrap(c.PitStall - c.Dist); c.Dist += to; c.State = CarState.Pit; c.WantsPit = false; c.Served = false; c.PitDelay = 25; c.V = 0; Box(c);
    }

    // ------------------------------------------------------------------ cars touching
    private void Contact(double dt)
    {
        for (int i = 0; i < Cars.Count; i++) for (int j = i + 1; j < Cars.Count; j++)
        {
            var a = Cars[i]; var b = Cars[j]; if (!Solid(a) || !Solid(b)) continue; double g = Gap(a, b), dx = b.X - a.X; if (Math.Abs(g) > CarLen || Math.Abs(dx) > CarWide) continue;
            var back = g > 0 ? a : b; var front = g > 0 ? b : a; double close = back.V - front.V; bool you = a.Player || b.Player; double over = CarLen - Math.Abs(g), side = CarWide - Math.Abs(dx);
            if (side < .7 && over > .8)
            {   // rubbing door to door
                double p = side * .5 * Math.Sign(dx == 0 ? 1 : dx); a.X -= p; b.X += p; double rel = Math.Abs(a.Vx - b.Vx); if (!you) continue; var me = a.Player ? a : b; var o = me == a ? b : a; double pan = Math.Sign(o.X - me.X);
                me.Psi -= pan * .004; if (_rubT <= 0) { _a.Play("bump", pan * .9, Math.Clamp(.35 + rel / 8, 0, 1)); Hurt(me, .1 + rel * rel * .12); _rubT = .5; if (rel > 7 && o.State == CarState.Run && Flag == Flag.Green && _r.NextDouble() < .12) Wreck(o, "contact with you"); }
            }
            else
            {   // nose to tail
                back.Dist -= over * .5; front.Dist += over * .5; if (close <= 0) continue; double m = (back.V + front.V) / 2; back.V = Math.Max(0, m - close * .1); front.V = m + close * .1;
                if (!you) continue; bool mine = back.Player; if (_rubT <= 0 && close > .6) { _a.Play(close > 8 ? "crash" : "bump", mine ? dx * .2 : 0, Math.Clamp(.35 + close / 14, 0, 1)); _rubT = .5; }
                // behind the pace car the game sets your speed, so a bump in the pack as everyone slows is not your fault. Hitting a wreck still is
                var other = mine ? front : back; bool packed = Flag == Flag.Yellow && other.State != CarState.Wreck; if (close > 2) Hurt(You, close * close * (packed ? .012 : .07)); if (!packed && close > 14 && You.SpinT <= 0 && You.State == CarState.Run) { Spin(You, mine ? "You ran into the back of a car!" : "You got hit from behind!"); } else if (mine && close > 7 && front.State == CarState.Run && Flag == Flag.Green && _r.NextDouble() < .12) Wreck(front, "contact with you");
            }
        }
        _rubT -= dt;
    }
    private double _rubT;
    private static bool Solid(Car c) => c.State is CarState.Run or CarState.Wreck;
}
