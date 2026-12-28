namespace RacingByEar.Data;

/// <summary>One corner. Dir is -1 for a left and 1 for a right.</summary>
public sealed record Turn(string Name, double Start, double End, int Dir, double Degrees, double Safe);

/// <summary>A track as a ribbon: how sharply it bends and how steeply it is banked, every two meters.
/// Distances are meters from the start and finish line. Across the track, 0 is the middle and right is positive.</summary>
public sealed class Track
{
    public const double Step = 2, G = 9.81, Mass = 1600;
    public string Name = "", Full = "", About = ""; public double Length, Width, Apron, RightRun, Hp, Terminal; public bool Road; public int RaceLaps;
    public double[] K = null!, Bank = null!, Safe = null!; public List<Turn> Turns = new();
    public double Drag => Hp * 746 / Math.Pow(Terminal, 3);
    public double GearTop, LapEstimate, PaceSpeed, PitSpeed, PitIn, PitOut;
    public double Miles => Length / 1609.344;

    public double Wrap(double s) { s %= Length; return s < 0 ? s + Length : s; }
    private double At(double[] a, double s) { double p = Wrap(s) / Length * a.Length; int i = (int)p; double f = p - i; i %= a.Length; return a[i] * (1 - f) + a[(i + 1) % a.Length] * f; }
    public double Curve(double s) => At(K, s);
    public double SafeAt(double s) => At(Safe, s);
    public double BankAt(double s) => At(Bank, s);

    /// <summary>The most sideways acceleration the tires can give, helped by banking and by air pressing on the car.</summary>
    public static double Grip(double bank, double v, double scale, double spoiler = 0)
    {
        double mu = scale * (.97 + (2.6e-5 + spoiler * .8e-5) * v * v), t = Math.Tan(bank * Math.PI / 180);
        return G * (mu + t) / Math.Max(.25, 1 - mu * t);
    }

    internal static Track Build(string name, string full, double miles, double width, double hp, double terminal, bool road, int raceLaps, string about, (string Name, double Len, double Deg, double Bank)[] parts)
    {
        var t = new Track { Name = name, Full = full, About = about, Length = miles * 1609.344, Width = width, Hp = hp, Terminal = terminal, Road = road, RaceLaps = raceLaps, Apron = road ? 9 : 10, RightRun = road ? 9 : 0 };
        // corners keep their real size; the straights stretch so the lap is the right length
        double arcs = parts.Where(p => p.Deg != 0).Sum(p => p.Len), straights = parts.Where(p => p.Deg == 0).Sum(p => p.Len), f = (t.Length - arcs) / straights;
        int n = (int)Math.Round(t.Length / Step); t.K = new double[n]; t.Bank = new double[n]; double at = 0; var spans = new List<(string N, double A, double B, double Deg)>();
        foreach (var p in parts)
        {
            double len = p.Deg == 0 ? p.Len * f : p.Len; if (p.Deg != 0) spans.Add((p.Name, at, at + len, p.Deg));
            for (int i = (int)Math.Ceiling(at / t.Length * n); i < n && i < (at + len) / t.Length * n; i++) { t.K[i] = p.Deg * Math.PI / 180 / len; t.Bank[i] = p.Bank; }
            at += len;
        }
        int w = (int)(Math.Clamp(t.Length / 90, 6, 30) / Step); for (int k = 0; k < 2; k++) { t.K = Blur(t.K, w); t.Bank = Blur(t.Bank, w); }

        // the fastest each spot can be taken, then worked backward so there is always room to brake
        t.Safe = new double[n]; double ds = t.Length / n;
        for (int i = 0; i < n; i++) { double v = terminal * 1.2; for (int k = 0; k < 40; k++) { double c = Math.Abs(t.K[i]); double lim = c < 1e-6 ? 999 : Math.Sqrt(Grip(t.Bank[i], v, .95) / c); v = Math.Min(terminal * 1.2, (v + lim) / 2); } t.Safe[i] = v; }
        for (int k = 0; k < 2; k++) for (int i = n - 1; i >= 0; i--) t.Safe[i] = Math.Min(t.Safe[i], Math.Sqrt(t.Safe[(i + 1) % n] * t.Safe[(i + 1) % n] + 2 * 6.5 * ds));
        double vv = 30, time = 0, top = 0;
        for (int k = 0; k < 4 * n; k++)
        {
            int i = k % n; double a = Math.Min(5.5, hp * 746 * .97 / Math.Max(vv, 5) / Mass) - t.Drag * vv * vv / Mass; vv = Math.Min(t.Safe[i], Math.Sqrt(Math.Max(1, vv * vv + 2 * a * ds)));
            if (k >= 3 * n) { time += ds / vv; top = Math.Max(top, vv); }
        }
        t.LapEstimate = time; t.GearTop = top * 1.03;
        foreach (var g in spans)
        {
            var last = t.Turns.LastOrDefault(); double safe = Enumerable.Range((int)(g.A / ds), Math.Max(1, (int)((g.B - g.A) / ds))).Min(i => t.Safe[i % n]);
            if (last != null && last.Name == g.N) { t.Turns[^1] = last with { End = g.B, Degrees = last.Degrees + Math.Abs(g.Deg), Safe = Math.Min(last.Safe, safe) }; continue; }
            t.Turns.Add(new(g.N, g.A, g.B, Math.Sign(g.Deg), Math.Abs(g.Deg), safe));
        }
        if (t.Turns.Count > 1 && t.Turns[0].Name == t.Turns[^1].Name) { var a = t.Turns[0]; var b = t.Turns[^1]; t.Turns[^1] = b with { End = a.End, Degrees = a.Degrees + b.Degrees }; t.Turns.RemoveAt(0); }
        t.PaceSpeed = road ? 26 : Math.Min(Math.Clamp(t.Length / 92, 25, 41), t.Safe.Min() * .85);
        t.PitSpeed = t.Length > 2000 ? 24.6 : 15.7; double pit = Math.Clamp(t.Length * .24, 180, 620); t.PitIn = t.Length - pit * .55; t.PitOut = pit * .45;
        return t;
    }
    private static double[] Blur(double[] a, int w) { int n = a.Length; var o = new double[n]; for (int i = 0; i < n; i++) { double s = 0; for (int j = -w; j <= w; j++) s += a[((i + j) % n + n) % n]; o[i] = s / (2 * w + 1); } return o; }
}

public static class Tracks
{
    private static (string, double, double, double) S(double len) => ("", len, 0, 0);
    private static (string, double, double, double) T(string name, double degrees, double radius, double bank) => (name, Math.Abs(degrees) * Math.PI / 180 * radius, degrees, bank);

    public static readonly Track[] All =
    {
        Track.Build("Daytona", "Daytona International Speedway", 2.5, 14, 430, 88, false, 200, "Two and a half miles, steeply banked. Flat out all the way around, in a big drafting pack. A good first track.",
            new[] { T("Tri-oval", -15, 420, 18), S(500), T("Turns 1 and 2", -165, 320, 31), S(910), T("Turns 3 and 4", -165, 320, 31), S(500), T("Tri-oval", -15, 420, 18) }),
        Track.Build("Talladega", "Talladega Superspeedway", 2.66, 15, 430, 89, false, 188, "The biggest and fastest oval. Flat out, wide, and always one mistake from a big wreck.",
            new[] { T("Tri-oval", -15, 420, 16), S(500), T("Turns 1 and 2", -165, 335, 33), S(1219), T("Turns 3 and 4", -165, 335, 33), S(500), T("Tri-oval", -15, 420, 16) }),
        Track.Build("Charlotte", "Charlotte Motor Speedway", 1.5, 16, 640, 91, false, 334, "A mile and a half with a bent front straight. A short lift gets you into each end.",
            new[] { S(150), T("Dogleg", -20, 260, 10), S(120), T("Turns 1 and 2", -160, 209, 24), S(457), T("Turns 3 and 4", -160, 209, 24), S(120), T("Dogleg", -20, 260, 10), S(150) }),
        Track.Build("Atlanta", "Atlanta Motor Speedway", 1.522, 16, 640, 91, false, 328, "Two long sweeping ends and short straights. You are turning most of the way around.",
            new[] { S(201), T("Turns 1 and 2", -180, 262, 18), S(402), T("Turns 3 and 4", -180, 262, 18), S(201) }),
        Track.Build("Michigan", "Michigan International Speedway", 2.0, 20, 640, 92, false, 200, "Two miles and very wide, with room to pass high or low.",
            new[] { T("Front bend", -20, 700, 12), S(166), T("Turns 1 and 2", -160, 305, 18), S(683), T("Turns 3 and 4", -160, 305, 18), S(166), T("Front bend", -20, 700, 12) }),
        Track.Build("Darlington", "Darlington Raceway", 1.366, 14, 640, 86, false, 367, "Egg shaped and narrow. One end is tighter than the other, and the wall is always close.",
            new[] { S(280), T("Turns 1 and 2", -180, 183, 25), S(560), T("Turns 3 and 4", -180, 160, 23), S(280) }),
        Track.Build("Bristol", "Bristol International Raceway", .533, 13, 640, 76, false, 500, "Half a mile, steeply banked, with a lap about every seventeen seconds. Traffic never ends.",
            new[] { S(99), T("Turns 1 and 2", -180, 73.5, 27), S(198), T("Turns 3 and 4", -180, 73.5, 27), S(99) }),
        Track.Build("Martinsville", "Martinsville Speedway", .526, 15, 640, 72, false, 500, "Two straights and two tight, nearly flat turns. Brake hard, turn, and get back on the gas.",
            new[] { S(114), T("Turns 1 and 2", -180, 62, 12), S(228), T("Turns 3 and 4", -180, 62, 12), S(114) }),
        Track.Build("Sears Point", "Sears Point Raceway", 2.52, 13, 640, 80, true, 74, "A twisting road course with lefts and rights, and a hairpin at the end. Lots of braking and shifting.",
            new[] { S(200), T("Turn 1", -35, 150, 3), S(130), T("Turn 2", 95, 48, 4), S(150), T("Turn 3", -70, 48, 2), S(70), T("Turn 3 A", 65, 52, 2), S(150), T("Turn 4", 85, 48, 2), S(170), T("Turn 5", -40, 150, 2), S(120), T("Turn 6, the carousel", -170, 72, 4), S(330),
                T("Turn 7", 180, 38, 2), S(120), T("Turn 8", -45, 95, 2), S(70), T("Turn 8 A", 50, 95, 2), S(70), T("Turn 9", -40, 115, 2), S(80), T("Turn 9 A", 45, 115, 2), S(120), T("Turn 10", 65, 140, 2), S(260), T("Turn 11, the hairpin", 175, 28, 2), S(200) }),
        Track.Build("Watkins Glen", "Watkins Glen International", 2.428, 13, 640, 84, true, 90, "A fast road course. Mostly rights, long straights, and hard braking for turn 1.",
            new[] { S(250), T("Turn 1", 90, 50, 5), S(170), T("Turn 2", 45, 135, 4), S(60), T("Turn 3", -60, 135, 4), S(60), T("Turn 4", 50, 150, 4), S(800), T("Turn 5, the loop", 170, 110, 6), S(130), T("Turn 6", -85, 80, 4), S(380), T("Turn 7", 90, 70, 4), S(230), T("Turn 8", -50, 100, 3), S(230), T("Turn 9", 110, 75, 4), S(200) }),
    };
    public static Track Get(string name) => All.FirstOrDefault(t => t.Name == name) ?? All[0];
}
