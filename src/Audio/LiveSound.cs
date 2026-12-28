using RacingByEar.Game;
namespace RacingByEar.Audio;

/// <summary>A V8 built the way a real one makes noise: eight exhaust pulses every two turns of the crank, fired in the
/// uneven left and right bank order that gives an American V8 its rumble, ringing through the pipes.</summary>
internal sealed class V8
{
    private const int Rate = Synth.Rate; private static readonly bool[] LeftBank = { true, false, false, true, false, true, true, false }; // 1 8 4 3 6 5 7 2
    private readonly double[] _cyl = new double[8]; private readonly Random _r; private double _p, _rpm = 1200, _th, _gain, _jit = 1; private int _k; private Res _a1, _a2, _b1, _b2, _c1, _c2, _s1, _s2; private double _scream, _lowL, _lowR, _dcL, _dcR, _lpL, _lpR, _n; private uint _seed; private double _pop; private readonly bool _rich; private double _recPos;
    private struct Res { private double a0, b1, b2, x1, x2, y1, y2; public Res(double f, double q) { this = default; double w = 2 * Math.PI * f / Rate, al = Math.Sin(w) / (2 * q), n = 1 + al; a0 = al / n; b1 = -2 * Math.Cos(w) / n; b2 = (1 - al) / n; } public double Run(double x) { double y = a0 * (x - x2) - b1 * y1 - b2 * y2; x2 = x1; x1 = x; y2 = y1; y1 = y; return y; } }
    public V8(int seed, bool rich)
    {
        _r = new Random(seed); _seed = (uint)(seed * 7919 + 17); _rich = rich; double t = .9 + _r.NextDouble() * .22; for (int i = 0; i < 8; i++) _cyl[i] = .82 + _r.NextDouble() * .36; if (rich) t = 1;
        _a1 = new Res(84 * t, 1.1); _a2 = new Res(93 * t, 1.1); _b1 = new Res(240 * t, 1.8); _b2 = new Res(268 * t, 1.8); _s1 = new Res(2050 * t, 1.5); _s2 = new Res(2420 * t, 1.5); _c1 = new Res(1080 * t, 1.8); _c2 = new Res(1240 * t, 1.8);
    }
    private double Noise() { _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5; return _seed / 2147483648.0 - 1; }

    /// <summary>One sample from each exhaust pipe.</summary>
    public void Next(double rpm, double throttle, double gain, out double l, out double r, float[]? rec = null, double recRpm = 0)
    {
        _rpm += (rpm - _rpm) * .0012; _th += (throttle - _th) * .0015; _gain += (gain - _gain) * .0008; if (_gain < .0005) { l = r = 0; _p = (_p + .001) % 1; return; }
        if (rec != null)
        {
            _recPos = (_recPos + _rpm / recRpm) % rec.Length; int i = (int)_recPos; double f = _recPos - i, s = rec[i] * (1 - f) + rec[(i + 1) % rec.Length] * f; _lpL += (s - _lpL) * (.12 + .88 * _th); l = r = _lpL * _gain * (.45 + .55 * _th) * 1.4; return;
        }
        double inc = _rpm / 120 / Rate; _p += inc; if (_p >= 1) _p -= 1; int k = (int)(_p * 8); double d = _p * 8 - k; if (k != _k) { _k = k; _jit = .9 + _r.NextDouble() * .2; if (_th < .12 && _rpm > 4200 && _r.NextDouble() < .035) _pop = 1; }
        // the scream comes in with high revs and an open throttle, and is gone when you lift
        double hot = Math.Clamp((_rpm - 5200) / 2900, 0, 1); _scream = hot * hot * (3 - 2 * hot) * _th * _th * (_rich ? 1 : .6);
        // the pressure pulse: a fast rise and a slower fall, wider when the throttle is open
        double w = .16 + .10 * _th, x = d / w, e = x * Math.Exp(1 - x) * _cyl[k] * _jit, hiss = Noise(); double pl = LeftBank[k] ? e : e * .22, pr = LeftBank[k] ? e * .22 : e;
        double body = .35 + .65 * _th; _pop *= .9985; double air = hiss * (.10 + .22 * _th) * e + (_pop > .02 ? hiss * _pop * 1.1 : 0);
        l = Pipe(pl * body + air * (LeftBank[k] ? 1 : .4), ref _a1, ref _b1, ref _c1, ref _s1, ref _lowL, ref _dcL, ref _lpL); r = Pipe(pr * body + air * (LeftBank[k] ? .4 : 1), ref _a2, ref _b2, ref _c2, ref _s2, ref _lowR, ref _dcR, ref _lpR);
        if (_rich) { _n += _rpm / 60 * 11.3 / Rate; double whine = Math.Sin(2 * Math.PI * _n) * .018 * _th; l += whine; r += whine; }
        l *= _gain; r *= _gain;
    }
    private double Pipe(double x, ref Res a, ref Res b, ref Res c, ref Res s, ref double low, ref double dc, ref double lp)
    {
        dc += (x - dc) * .004; double y = x - dc; low += (y - low) * .026; double o = y * .5 + low * (.8 + 1.8 * _th) + a.Run(y) * (.9 + 1.2 * _th) + b.Run(y) * 1.2 + c.Run(y) * (.7 + .9 * _scream), high = s.Run(Math.Tanh(y * 5)); o = Math.Tanh(o * (1.1 + 1.5 * _th)) * .60; lp += (o - lp) * (.14 + .40 * _th); return lp * (1 - .12 * _scream) + high * .72 * _scream;
    }
}

/// <summary>Everything that never stops while you drive: engines, wind, walls, tires and the crowd.</summary>
public sealed class LiveSound
{
    private const int Rate = Synth.Rate; public volatile LiveState? State; public double EngineVol = .7, TrafficVol = .7, WallVol = .8, EffectsVol = .8; public float[]? Crowd, Recording; public double RecordingRpm;
    private readonly V8 _you = new(1, true); private readonly V8[] _cars = Enumerable.Range(0, 32).Select(i => new V8(100 + i, false)).ToArray(); private readonly double[] _g = new double[32], _pan = new double[32], _mf = Enumerable.Repeat(.5, 32).ToArray(), _l1 = new double[32], _l2 = new double[32];
    private uint _seed = 12345; private double _speed, _wr, _wl, _sq, _sc, _ro, _cr, _post, _sqP, _on, _crowdP; private F _windL, _windR, _wallR, _wallL, _scr, _rough, _squeal; private double _scPan, _roPan;
    /// <summary>A band of noise whose center can move.</summary>
    private struct F { private double lo, ba; public double Run(double x, double f, double q) { double g = 2 * Math.Sin(Math.PI * Math.Min(f, 7000) / Rate); lo += g * ba; double hi = x - lo - q * ba; ba += g * hi; return ba * q; } }
    private double N() { _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5; return _seed / 2147483648.0 - 1; }

    public void Read(float[] b, int count)
    {
        var s = State; double target = s == null ? 0 : 1; if (s == null && _on < .001) { Array.Clear(b, 0, count); return; } s ??= new LiveState(); int heard = 0; Span<int> who = stackalloc int[32]; for (int i = 0; i < 32; i++) if (s.Others[i].Gain > .012 || _g[i] > .003) who[heard++] = i;
        for (int n = 0; n < count; n += 2)
        {
            _on += (target - _on) * .0004; const double k = .0007; _speed += (s.Speed - _speed) * k; _wr += (s.WallR - _wr) * k; _wl += (s.WallL - _wl) * k; _sq += (s.Squeal - _sq) * k * 2; _sc += (s.Scrape - _sc) * k * 3; _ro += (s.Rough - _ro) * k * 2; _cr += (s.Crowd - _cr) * k * .3; _scPan += (s.ScrapePan - _scPan) * .01; _roPan += (s.RoughPan - _roPan) * .01;
            double sp = Math.Min(1.1, _speed / 85);
            _you.Next(s.Rpm, s.Throttle, s.Engine ? (.30 + .18 * s.Throttle) * EngineVol : 0, out double el, out double er, Recording, RecordingRpm); double l = el * .85 + er * .35, r = er * .85 + el * .35;

            for (int h = 0; h < heard; h++)
            {
                int i = who[h]; ref var o = ref s.Others[i]; _g[i] += (o.Gain - _g[i]) * .0006; _pan[i] += (o.Pan - _pan[i]) * .0009; _mf[i] += ((o.Muffle > 0 ? o.Muffle : .4) - _mf[i]) * .0009;
                _cars[i].Next(o.Rpm * (o.Pitch > 0 ? o.Pitch : 1), .35 + .65 * o.Throttle, 1, out double a, out double c, Recording, RecordingRpm); double m = (a + c) * .5 * _g[i] * TrafficVol * 1.25, near = 1 - Math.Abs(_pan[i]) * .72, pl = Math.Sqrt((1 - _pan[i]) * .5), pr = Math.Sqrt((1 + _pan[i]) * .5), cut = _mf[i] * .8 + .03;
                _l1[i] += (m - _l1[i]) * cut * (_pan[i] > 0 ? near : 1); _l2[i] += (m - _l2[i]) * cut * (_pan[i] < 0 ? near : 1); l += _l1[i] * pl * 1.4; r += _l2[i] * pr * 1.4;
            }

            double n1 = N(), n2 = N(); double wind = sp * sp * (1 - .55 * s.Draft) * .30 * EffectsVol; l += _windL.Run(n1, 260 + 520 * sp, .9) * wind; r += _windR.Run(n2, 260 + 520 * sp, .9) * wind;
            // the wall: your own noise thrown back at you, chopped by the posts going by
            _post += Math.Max(2, _speed) / 5.5 / Rate; if (_post > 1) _post -= 1; double chop = .55 + .45 * Math.Cos(2 * Math.PI * _post), move = Math.Min(1, _speed / 25);
            if (_wr > .002) { double x = _wallR.Run(n1 * .8 + er * 1.2, 420 + 2100 * _wr, .55) * chop * _wr * move * WallVol * 4.2; r += x; l += x * .06; }
            if (_wl > .002) { double x = _wallL.Run(n2 * .8 + el * 1.0, 190 + 900 * _wl, .5) * (.7 + .3 * chop) * _wl * move * WallVol * 4.2; l += x; r += x * .06; }
            if (_sq > .003) { _sqP += (740 + 130 * _sq + n1 * 260) / Rate; double t = _sqP % 1 * 2 - 1, x = _squeal.Run(t * .7 + n2 * .35, 1150, .35) * _sq * .34 * EffectsVol; l += x; r += x; }
            if (_sc > .003) { double x = _scr.Run(Math.Tanh(n1 * 3) * (.6 + .4 * chop), 2300, .5) * _sc * .8 * EffectsVol; l += x * (1 - _scPan) * .6; r += x * (1 + _scPan) * .6; }
            if (_ro > .003) { double x = Math.Tanh(_rough.Run(n2 * 3, 75, .4) * 2) * _ro * .55 * EffectsVol; l += x * (1 - _roPan) * .7; r += x * (1 + _roPan) * .7; }
            if (_cr > .003 && Crowd != null) { double x = Crowd[(int)_crowdP] * _cr * .30 * EffectsVol; _crowdP = (_crowdP + 1) % Crowd.Length; r += x; l += x * .35; }
            b[n] = (float)(l * _on); b[n + 1] = (float)(r * _on);
        }
    }
}
