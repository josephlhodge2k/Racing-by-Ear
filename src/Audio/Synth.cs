namespace RacingByEar.Audio;

/// <summary>Builds every one-shot sound from scratch, so there is nothing to download or license.
/// Any of them can be replaced by a WAV of the same name in Documents\Racing by Ear\sounds.</summary>
public static class Synth
{
    public const int Rate = 44100;
    private static int S(double sec) => (int)(sec * Rate);

    private struct Band            // a resonant band pass filter
    {
        private double a0, b1, b2, x1, x2, y1, y2;
        public Band(double f, double q) { this = default; Set(f, q); }
        public void Set(double f, double q)
        {
            double w = 2 * Math.PI * Math.Min(f, Rate * .45) / Rate, al = Math.Sin(w) / (2 * q), n = 1 + al;
            a0 = al / n; b1 = -2 * Math.Cos(w) / n; b2 = (1 - al) / n;
        }
        public double Run(double x) { double y = a0 * (x - x2) - b1 * y1 - b2 * y2; x2 = x1; x1 = x; y2 = y1; y1 = y; return y; }
    }

    private static float[] Make(double sec, Func<double, double> f) { var b = new float[S(sec)]; for (int i = 0; i < b.Length; i++) b[i] = (float)f(i / (double)Rate); return b; }
    private static void Add(float[] to, float[] from, double at, double gain = 1, double pitch = 1)
    {
        int o = S(at); int n = (int)(from.Length / pitch) - 1;
        for (int i = 0; i < n && o + i < to.Length; i++) { double p = i * pitch; int k = (int)p; double fr = p - k; if (o + i >= 0 && k + 1 < from.Length) to[o + i] += (float)((from[k] * (1 - fr) + from[k + 1] * fr) * gain); }
    }
    public static float[] Norm(float[] b, double peak = .8) { float m = 1e-6f; foreach (var v in b) m = Math.Max(m, Math.Abs(v)); float g = (float)(peak / m); for (int i = 0; i < b.Length; i++) b[i] *= g; return b; }
    private static double Sin(double f, double t) => Math.Sin(2 * Math.PI * f * t);

    /// <summary>A gymnasium: early slaps off the walls and a short diffuse tail.</summary>
    public static float[] Hall(float[] dry, double wet = .25, double tail = .6)
    {
        var o = new float[dry.Length + S(tail)]; Array.Copy(dry, o, dry.Length);
        double[] d = { .0297, .0371, .0411, .0437, .0531, .0613 };
        var sum = new float[o.Length];
        foreach (double t in d)
        {
            int n = S(t); var line = new float[n]; double fb = Math.Pow(.001, t / (tail * 1.3)), lp = 0;
            for (int i = 0; i < o.Length; i++) { double y = line[i % n]; lp += (y - lp) * .35; line[i % n] = (float)((i < dry.Length ? dry[i] : 0) + lp * fb); sum[i] += (float)y; }
        }
        for (int i = 0; i < o.Length; i++) o[i] += (float)(sum[i] * wet / d.Length * 2);
        int fade = Math.Min(o.Length, S(.05)); for (int i = 0; i < fade; i++) o[^(i + 1)] *= i / (float)fade;
        return o;
    }

    private static float[] Noise(double sec, double f, double q, Func<double, double> env, Random r, Func<double, double>? sweep = null)
    {
        var b = new Band(f, q); int n = 0;
        return Make(sec, t => { if (sweep != null && n++ % 32 == 0) b.Set(sweep(t), q); return b.Run(r.NextDouble() * 2 - 1) * env(t); });
    }
    private static float[] Mix(params (float[] b, double at, double g)[] parts)
    {
        var o = new float[parts.Max(p => p.b.Length + S(p.at))]; foreach (var p in parts) Add(o, p.b, p.at, p.g); return o;
    }
    private static double Hit(double t, double decay, double attack = .002) => Math.Min(1, t / attack) * Math.Exp(-t / decay);
    private static readonly double[][] Vowels = { new double[] { 730, 1090, 2440 }, new double[] { 530, 1840, 2480 }, new double[] { 570, 840, 2410 }, new double[] { 300, 870, 2240 }, new double[] { 660, 1720, 2410 }, new double[] { 440, 1020, 2240 } };

    /// <summary>One person's voice holding or sliding between vowels.</summary>
    private static void Voice(float[] to, Random r, double at, double len, double f0, double f1, int vowel, double gain, double attack = .05, double shape = 1)
    {
        var v = Vowels[vowel]; double sc = f0 > 190 ? 1.15 : 1;
        var a = new Band(v[0] * sc, 6); var b = new Band(v[1] * sc, 9); var c = new Band(v[2] * sc, 9);
        double ph = r.NextDouble(), vib = 4.5 + r.NextDouble() * 2; int n = S(len), o = S(at); double jit = 0;
        for (int i = 0; i < n; i++)
        {
            double k = i / (double)n, t = i / (double)Rate;
            if (i % 200 == 0) jit = jit * .9 + (r.NextDouble() - .5) * .02;
            ph += f0 * Math.Pow(f1 / f0, k) * (1 + .012 * Sin(vib, t) + jit) / Rate;
            double src = (ph % 1) * 2 - 1 + (r.NextDouble() - .5) * .5;
            double env = Math.Min(1, t / attack) * Math.Pow(1 - k, shape);
            to[(o + i) % to.Length] += (float)((a.Run(src) * 1.0 + b.Run(src) * .6 + c.Run(src) * .3) * env * gain);
        }
    }

    /// <summary>A seamless loop of a few thousand people talking at once.</summary>
    public static float[] CrowdBed(Random r, double sec)
    {
        var b = new float[S(sec)];
        for (int i = 0; i < sec * 95; i++)
        {
            double f = r.NextDouble() < .6 ? 95 + r.NextDouble() * 60 : 180 + r.NextDouble() * 80;
            Voice(b, r, r.NextDouble() * sec, .12 + r.NextDouble() * .3, f, f * (.8 + r.NextDouble() * .4), r.Next(6), .3 + r.NextDouble() * r.NextDouble(), .04);
        }
        Norm(b, .5);
        var lo = new Band(420, .5); var hi = new Band(1500, .6); int fade = S(.5); var n = new float[b.Length + fade];
        for (int i = 0; i < n.Length; i++) { double x = r.NextDouble() * 2 - 1; n[i] = (float)(lo.Run(x) * .20 + hi.Run(x) * .10); }
        for (int i = 0; i < b.Length; i++) b[i] += i < fade ? n[i] * (i / (float)fade) + n[b.Length + i] * (1 - i / (float)fade) : n[i];
        return Norm(b, .6);
    }

    private static float[] Claps(Random r, double sec, double density, Func<double, double> env)
    {
        var o = new float[S(sec)];
        var kinds = Enumerable.Range(0, 6).Select(_ => Norm(Noise(.035, 900 + r.NextDouble() * 1500, 1.4, t => Hit(t, .006, .0004), r))).ToArray();
        for (int i = 0; i < sec * density; i++) { double t = r.NextDouble() * (sec - .05); Add(o, kinds[r.Next(6)], t, env(t / sec) * (.2 + r.NextDouble() * .8), .8 + r.NextDouble() * .5); }
        return o;
    }

    private static float[] Cheer(Random r, double sec, int people, bool big)
    {
        var o = new float[S(sec)];
        for (int i = 0; i < people; i++)
        {
            double at = Math.Pow(r.NextDouble(), 2) * sec * .35, len = Math.Min(sec - at - .02, .6 + r.NextDouble() * sec * .7);
            bool woman = r.NextDouble() < .45; double f = woman ? 300 + r.NextDouble() * 220 : 170 + r.NextDouble() * 130;
            bool woo = r.NextDouble() < .35;
            Voice(o, r, at, len, f * (woo ? .8 : 1), f * (woo ? 1.35 : .82), woo ? 3 : r.NextDouble() < .7 ? 0 : 4, .4 + r.NextDouble() * .6, .09, 1.1);
        }
        Norm(o, .75);
        Func<double, double> e = k => Math.Min(1, k / .06) * Math.Pow(1 - k, 1.3);
        Add(o, Norm(Noise(sec, 1300, .5, t => e(t / sec), r)), 0, .32);
        Add(o, Norm(Claps(r, sec, big ? 420 : 220, k => Math.Min(1, k / .12) * Math.Pow(1 - k, .8))), 0, .5);
        if (big) for (int i = 0; i < 3; i++)          // somebody always whistles
            { double at = .3 + r.NextDouble() * 1.2, f = 1900 + r.NextDouble() * 700, ph = 0; Add(o, Make(.5, t => { ph += f * (1 + .25 * Math.Sin(t * 9)) / Rate; return Math.Sin(2 * Math.PI * ph) * Math.Sin(Math.PI * t / .5); }), at, .10); }
        return Norm(Hall(o, .25, .8), .9);
    }

    private static float[] Tone(double len, double f, double decay, params double[] harm) => Norm(Make(len, t => { double s = Sin(f, t); for (int i = 0; i < harm.Length; i++) s += Sin(f * (i + 2), t) * harm[i]; return s * Hit(t, decay, .003); }), .7);
    /// <summary>Sheet metal: a thud, a crunch of many small impacts and ringing panels.</summary>
    private static float[] Crash(Random r, double sec, double weight, double glass)
    {
        var o = new float[S(sec)]; double ph = 0; Add(o, Make(.4, t => { ph += (48 + 70 * Math.Exp(-t / .03)) / Rate; return Math.Sin(2 * Math.PI * ph) * Hit(t, .11, .001); }), 0, 1.1 * weight);
        for (int i = 0; i < 46 * sec; i++) { double at = Math.Pow(r.NextDouble(), 2.2) * sec * .7, f = 260 + r.NextDouble() * 2600; Add(o, Norm(Noise(.12, f, 1.5 + r.NextDouble() * 5, t => Hit(t, .012 + r.NextDouble() * .02, .0005), r)), at, (.2 + r.NextDouble() * .7) * Math.Exp(-at * 2.2)); }
        foreach (double f in new[] { 173.0, 311, 507, 842, 1290 }) Add(o, Make(sec * .8, t => Sin(f * (1 + .01 * Sin(9, t)), t) * Math.Exp(-t * (5 + f / 250))), .01, .22);
        if (glass > 0) for (int i = 0; i < 40; i++) { double f = 3000 + r.NextDouble() * 5000; Add(o, Make(.08, t => Sin(f, t) * Hit(t, .015, .0005)), .1 + r.NextDouble() * sec * .6, glass * r.NextDouble() * .2); }
        return Norm(Hall(o, .12, .5), .95);
    }
    private static float[] Skid(Random r, double sec) { double ph = 0; var body = Make(sec, t => { ph += (820 - 260 * t / sec + 60 * Sin(7, t) + (r.NextDouble() - .5) * 420) / Rate; return (ph % 1 * 2 - 1) * Math.Min(1, t / .05) * Math.Pow(1 - t / sec, .6); }); return Norm(Mix((body, 0, .6), (Norm(Noise(sec, 1500, .7, t => Math.Min(1, t / .05) * (1 - t / sec), r)), 0, .6)), .8); }
    private static float[] AirGun(Random r) { double ph = 0; return Norm(Mix((Make(.42, t => { double f = 95 + 260 * Math.Min(1, t / .12) - (t > .3 ? (t - .3) * 1400 : 0); ph += f / Rate; double x = ph % 1 * 2 - 1; return Math.Tanh(x * 3) * Math.Min(1, t / .01) * (t > .34 ? (.42 - t) / .08 : 1); }), 0, .55), (Norm(Noise(.42, 3200, .7, t => .5 + .5 * Sin(70, t), r)), 0, .5)), .8); }
    private static float[] Clunk(Random r, double f, double d) => Norm(Mix((Make(.18, t => (Sin(f, t) + Sin(f * 2.7, t) * .5) * Hit(t, d, .0008)), 0, 1), (Norm(Noise(.05, 1700, 1, t => Hit(t, .008, .0005), r)), 0, .5)), .8);

    public static Dictionary<string, float[]> BuildAll()
    {
        var jobs = new Dictionary<string, Func<Random, float[]>>
        {
            ["crowd"] = r => CrowdBed(r, 7), ["cheer"] = r => Cheer(r, 2.6, 45, false), ["cheer_big"] = r => Cheer(r, 5, 95, true),
            // steering and place
            ["guide"] = _ => Norm(Make(.07, t => (Sin(880, t) + .35 * Sin(1760, t) + .15 * Sin(2640, t)) * Math.Sin(Math.PI * t / .07)), .8), ["online"] = _ => Tone(.05, 420, .012),
            ["lane"] = _ => Norm(Make(.16, t => (Sin(600, t) + .4 * Sin(1200, t) + .2 * Sin(2400, t)) * Hit(t, .03, .001)), .75),
            ["turn"] = _ => Norm(Make(.17, t => Math.Tanh(1.6 * (Sin(560, t) + .5 * Sin(840, t))) * Math.Min(1, t / .004) * Math.Pow(1 - t / .17, .8)), .8),
            ["slow"] = _ => Norm(Make(.13, t => Math.Tanh(Sin(155, t) * 3 + Sin(310, t)) * (.6 + .4 * Sin(42, t)) * Math.Sin(Math.PI * t / .13)), .75),
            ["shift_now"] = _ => Norm(Mix((Tone(.09, 1500, .03, .3), 0, 1), (Tone(.09, 1900, .03, .3), .06, 1)), .7),
            ["knock"] = r => Norm(Mix((Make(.07, t => (Sin(330, t) + .6 * Sin(905, t) + .3 * Sin(1730, t)) * Hit(t, .012, .0005)), 0, 1)), .9), ["hazard"] = _ => Norm(Make(.1, t => Math.Tanh(4 * Sin(t < .05 ? 1250 : 940, t)) * Math.Sin(Math.PI * t / .1)), .75),
            ["park"] = _ => Tone(.07, 990, .03, .2), ["park_in"] = _ => Norm(Make(.1, t => Sin(1400, t) + .3 * Sin(2800, t)), .6),
            // the car
            ["shift_up"] = r => Clunk(r, 150, .022), ["shift_down"] = r => Norm(Mix((Clunk(r, 120, .025), 0, 1), (Clunk(r, 190, .015), .05, .6)), .8), ["nogear"] = r => Clunk(r, 85, .03),
            ["grind"] = r => { double ph = 0; return Norm(Make(.45, t => { ph += (210 + r.NextDouble() * 160) / Rate; return Math.Tanh((ph % 1 * 2 - 1) * 4) * (.6 + .4 * r.NextDouble()) * Math.Sin(Math.PI * t / .45); }), .7); },
            ["bump"] = r => Crash(r, .35, 1, 0), ["crash"] = r => Crash(r, 1.6, 1.2, 1), ["crash_far"] = r => Norm(Mix((Skid(r, 1.3), 0, .6), (Crash(r, 1.8, 1, .6), .8, 1)), .9), ["skid"] = r => Skid(r, 2.4),
            ["blowout"] = r => Norm(Mix((Norm(Noise(.25, 500, .5, t => Hit(t, .04, .0004), r)), 0, 1), (Make(1.1, t => Math.Tanh(3 * Sin(16, t)) * (r.NextDouble() * 2 - 1) * Math.Exp(-t * 1.5)), .15, .5)), .95),
            ["sputter"] = r => { var o = new float[S(1.6)]; foreach (double at in new[] { 0, .12, .22, .42, .55, .85, 1.2 }) Add(o, Norm(Noise(.12, 190, .8, t => Hit(t, .03, .001), r)), at, 1 - at * .5); return Norm(o, .8); },
            // the pits
            ["pit_in"] = _ => Norm(Mix((Tone(.3, 784, .09, .3), 0, 1), (Tone(.35, 523, .11, .3), .13, 1)), .6), ["pit_out"] = _ => Norm(Mix((Tone(.3, 523, .09, .3), 0, 1), (Tone(.35, 784, .11, .3), .13, 1)), .6), ["pit_go"] = _ => Norm(Mix((Tone(.5, 1047, .12, .4), 0, 1), (Tone(.5, 1047, .12, .4), .14, 1)), .7),
            ["stop"] = r => Skid(r, .35), ["airgun"] = AirGun, ["jack"] = r => { var o = new float[S(.9)]; for (int i = 0; i < 3; i++) Add(o, Clunk(r, 240 + i * 45, .03), i * .24, 1); return Norm(o, .7); }, ["jack_down"] = r => Norm(Mix((Norm(Noise(.3, 2600, .8, t => 1 - t / .3, r)), 0, .4), (Crash(r, .3, 1, 0), .24, 1)), .8), ["hammer"] = r => Clunk(r, 410, .05),
            ["fuel"] = r => { var b = new Band(400, 4); int n = 0; return Norm(Make(2.4, t => { if (n++ % 64 == 0) b.Set(300 + 130 * Sin(6.5, t) + 90 * t, 4); return b.Run(r.NextDouble() * 2 - 1) * (.6 + .4 * Sin(6.5, t)) * Math.Min(1, t * 8) * Math.Min(1, (2.4 - t) * 5); }), .6); },
            // flags
            ["green"] = _ => Norm(Mix((Tone(.4, 659, .12, .4, .2), 0, 1), (Tone(.4, 880, .12, .4, .2), .13, 1), (Tone(.7, 1319, .2, .4, .2), .26, 1)), .7),
            ["yellow"] = _ => Norm(Mix((Tone(.45, 740, .2, .5, .3), 0, 1), (Tone(.45, 554, .2, .5, .3), .3, 1), (Tone(.45, 740, .2, .5, .3), .6, 1), (Tone(.6, 554, .2, .5, .3), .9, 1)), .75),
            ["ready"] = _ => Norm(Mix((Tone(.3, 659, .1, .4), 0, 1), (Tone(.3, 659, .1, .4), .25, 1)), .6), ["flag"] = _ => Norm(Mix((Tone(.5, 784, .14, .4), 0, 1), (Tone(.5, 988, .14, .4), .12, 1), (Tone(.5, 1175, .14, .4), .24, 1), (Tone(.9, 1568, .25, .4), .36, 1)), .7),
            ["radio_on"] = r => Norm(Noise(.05, 2200, .7, t => 1 - t / .05, r), .25), ["start_engines"] = r => { var e = new V8(1, true); var o = new float[S(4)]; for (int i = 0; i < 3; i++) Add(o, Norm(Noise(.14, 210, 1.2, t => Math.Sin(Math.PI * t / .14), r)), i * .2, .35); int n0 = S(.62); for (int i = n0; i < o.Length; i++) { double t = (i - n0) / (double)Rate; double rev = Math.Max(0, Math.Sin(Math.Min(t, 3.2) * 2.6)) * (t > .3 ? 1 : 0); e.Next(1300 + 5200 * rev, .15 + .85 * rev, .8 * Math.Min(1, (3.38 - t) * 3), out double l, out double q); o[i] += (float)((l + q) * .5); } return Norm(o, .8); },
        };
        var result = new Dictionary<string, float[]>(); int seed = 7;
        Parallel.ForEach(jobs.Select(j => (j.Key, j.Value, Seed: seed++)).ToList(), j => { var b = j.Value(new Random(j.Seed)); lock (result) result[j.Key] = b; });
        return result;
    }
}
