using NAudio.Wave;
namespace RacingByEar.Audio;

public enum Bus { Effects, Cues, Voice }

/// <summary>A small stereo mixer. Panning uses level, a tiny time delay and a duller far ear, the three cues
/// ears really use, so it is much clearer on headphones than plain balance.</summary>
public sealed class Mixer : ISampleProvider
{
    private sealed class V
    {
        public int Id; public float[] Data = null!; public double Pos, Pitch; public double L, R, DL, DR; public double Gain;
        public double Lp, LpL, LpR, MuffL, MuffR; public bool Loop; public Bus Bus; public double Fade = 1, FadeStep;
    }
    private readonly List<V> _v = new(); private readonly object _k = new(); private int _next = 1;
    public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(Synth.Rate, 2);
    public readonly double[] Vol = { .8, .8, .9 }; public readonly LiveSound Live = new();
    private float[] _live = Array.Empty<float>(); private double _duck = 1;
    /// <summary>Paused freezes every sound. MenuTalk lets the menu voice, and nothing else, through a pause.</summary>
    public bool Paused, MenuTalk;

    public int Play(float[] data, double pan = 0, double gain = 1, double pitch = 1, double near = 1, Bus bus = Bus.Effects, bool loop = false)
    {
        pan = Math.Clamp(pan, -1, 1); near = Math.Clamp(near, .1, 1); double a = (pan + 1) * Math.PI / 4;
        var v = new V
        {
            Data = data, Pitch = Math.Clamp(pitch, .3, 3), Gain = gain * (.25 + .75 * near), Loop = loop, Bus = bus,
            L = Math.Cos(a) * 1.25, R = Math.Sin(a) * 1.25, DL = pan > 0 ? pan * 28 : 0, DR = pan < 0 ? -pan * 28 : 0,
            MuffL = 1 - Math.Max(0, pan) * .7, MuffR = 1 - Math.Max(0, -pan) * .7, Lp = .18 + .82 * near
        };
        lock (_k) { v.Id = _next++; if (_v.Count < 64) _v.Add(v); return v.Id; }
    }
    public void Stop(int id) { lock (_k) foreach (var v in _v) if (v.Id == id) v.FadeStep = 1.0 / 500; }
    public void StopBus(Bus b) { lock (_k) foreach (var v in _v) if (v.Bus == b) v.FadeStep = 1.0 / 1500; }
    public void StopAll() { lock (_k) _v.Clear(); }
    /// <summary>Seconds of speech still to play.</summary>
    public double Remaining(Bus b) { lock (_k) { double m = 0; foreach (var v in _v) if (v.Bus == b && !v.Loop && v.FadeStep == 0) m = Math.Max(m, (v.Data.Length - v.Pos) / v.Pitch / Synth.Rate); return m; } }

    public int Read(float[] buf, int offset, int count)
    {
        // NAudio hands over a byte array dressed up as floats, so Array.Clear would wipe only a quarter of it and the rest would repeat as a frozen, loud sound
        for (int i = 0; i < count; i++) buf[offset + i] = 0;
        bool frozen = Paused; if (frozen && !MenuTalk) return count;
        lock (_k)
        {
            bool talk = _v.Any(v => v.Bus == Bus.Voice); if (_live.Length < count) _live = new float[count]; if (frozen) Array.Clear(_live, 0, count); else Live.Read(_live, count);
            for (int n = 0; n < count; n += 2)
            {
                _duck += ((talk ? .5 : 1) - _duck) * .0003; double l = _live[n] * _duck, r = _live[n + 1] * _duck;
                for (int i = 0; i < _v.Count; i++)
                {
                    var v = _v[i]; if (frozen && v.Bus != Bus.Voice || v.Pos < 0 || v.Fade <= 0) continue;
                    double g = v.Gain * Vol[(int)v.Bus] * v.Fade;
                    if (v.FadeStep > 0) v.Fade -= v.FadeStep;
                    double sl = At(v, v.Pos - v.DL), sr = At(v, v.Pos - v.DR);
                    v.LpL += (sl - v.LpL) * v.Lp * v.MuffL; v.LpR += (sr - v.LpR) * v.Lp * v.MuffR;
                    l += v.LpL * v.L * g; r += v.LpR * v.R * g;
                    v.Pos += v.Pitch;
                    if (v.Pos >= v.Data.Length + 30) { if (v.Loop) v.Pos -= v.Data.Length; else v.Fade = 0; }
                }
                buf[offset + n] = Soft(l); buf[offset + n + 1] = Soft(r);
            }
            _v.RemoveAll(v => v.Fade <= 0);
        }
        return count;
    }
    private static float Soft(double x) { x *= .62; return (float)(Math.Abs(x) < .6 ? x : Math.Sign(x) * (.6 + .39 * Math.Tanh((Math.Abs(x) - .6) / .39))); }
    private static double At(V v, double p)
    {
        int n = v.Data.Length; if (v.Loop) { p %= n; if (p < 0) p += n; }
        if (p < 0 || p >= n) return 0; int k = (int)p; double f = p - k, a = v.Data[k], b = k + 1 < n ? v.Data[k + 1] : v.Loop ? v.Data[0] : 0; return a + (b - a) * f;
    }
}
