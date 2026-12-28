using RacingByEar.Data; using RacingByEar.Game;
/// <summary>Drives only by what a player hears: steer toward the beeps, slow for the growl, go around what the spotter calls. Reacts a quarter second late.</summary>
sealed class Bot
{
    readonly Queue<(double G, bool Slow, bool Near, string Say)> _late = new(); public string Heard = ""; double _dodge, _dodgeT, _pass; public double Delay = .25; public bool Pits = true;
    public void Drive(Race r, Input i, double dt)
    {
        _late.Enqueue((r.Guide, r.TooFast > .004, r.Closing > 0, Heard)); Heard = ""; if (_late.Count < Delay / dt) return; var (g, slow, near, say) = _late.Dequeue(); var c = r.You; i.Gas = !slow && !near; i.Brake = slow;
        if (say.Contains("Go low") || say.Contains("Room on the left")) { _dodge = -1; _dodgeT = .75; } else if (say.Contains("Go high") || say.Contains("Room on the right")) { _dodge = 1; _dodgeT = .75; }
        if (say.Contains("Car left") && _dodge < 0 || say.Contains("Car right") && _dodge > 0) _dodgeT = 0;
        double want = (_dodgeT -= dt) > 0 ? _dodge : g; _pass = say.Contains("Car left") ? -99 : say.Contains("lear") ? 0 : _pass + dt; if (_pass > 3 && c.X > -1.5 && _dodgeT <= 0) { _dodge = -1; _dodgeT = .7; _pass = 0; } if (c.WantsPit) want = g; i.Left = want < 0 && Math.Abs(want) > .0; i.Right = want > 0;
        if (Pits && !c.WantsPit && c.State == CarState.Run && r.Flag != Flag.Formation && r.Opt.Mode == Mode.Race && (say.Contains("Press P") || say.Contains("press P"))) i.Pressed.Add(Key.Pit);
        if (r.Opt.Manual) { if (c.Rpm > 8050 && c.Gear < 4) i.Pressed.Add(Key.ShiftUp); else if (c.Gear > 1 && c.Rpm < 4300 && c.ShiftT <= 0) i.Pressed.Add(Key.ShiftDown); }
        if (r.ToStall is double d) { double v = Math.Sqrt(Math.Max(0, 2 * 4 * (d - 1))); double lim = Math.Min(r.T.PitSpeed * .97, v); i.Gas = c.V < lim - 1; i.Brake = c.V > lim; } else if (c.State == CarState.Pit) { i.Gas = c.V < r.T.PitSpeed * .95; i.Brake = false; }
        if (c.State == CarState.Box) { i.Gas = true; i.Brake = false; }
    }
}
