using System.Diagnostics;
using System.Runtime.InteropServices;
using RacingByEar.Audio;
using RacingByEar.Data;
using RacingByEar.Game;
using GKey = RacingByEar.Game.Key;
namespace RacingByEar.UI;

/// <summary>The driver's seat: takes the keys, runs the clock, and draws a simple high contrast picture for anyone watching.</summary>
internal sealed class TrackView : Control
{
    private readonly Race _g; private readonly Sound _s; private readonly RacingByEar.Game.Input _in = new(); private readonly HashSet<Keys> _down = new(); private readonly System.Windows.Forms.Timer _timer = new() { Interval = 10 }; private readonly Stopwatch _w = Stopwatch.StartNew(); private double _then, _drawn; private readonly KeyHook? _keys;
    public event Action? PauseAsked, KeysAsked;
    /// <summary>Tests run races faster than real time; the game itself never changes this.</summary>
    internal static double Speed = 1; internal static Action<Race, RacingByEar.Game.Input, double>? Robot = null;
    internal Race Race => _g;

    public TrackView(Race g, Sound s, KeyHook? keys = null)
    {
        _g = g; _s = s; _keys = keys; Dock = DockStyle.Fill; TabStop = true; DoubleBuffered = true; BackColor = Color.Black; ForeColor = Color.White; SetStyle(ControlStyles.Selectable | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true); AccessibleName = "Driving"; AccessibleRole = AccessibleRole.Client; _timer.Tick += (_, _) => Step();
    }
    public bool Running { get => _timer.Enabled; set { if (value) { _then = _w.Elapsed.TotalSeconds; _timer.Start(); } else { _timer.Stop(); Release(); } if (_keys != null) _keys.Driving = value; StickyKeys.Allow(!value); _s.OnTrack = value && _firing <= 0; _s.Paused = !value; } }
    /// <summary>Plays the engine starting, and holds the race until it is done. Space skips it.</summary>
    public void FireUp() { _firing = Math.Min(15, _s.Length("start_engines")); _s.Play("start_engines", 0, .9); }
    internal bool Firing => _firing > 0; private double _firing;
    private void Go() { _firing = 0; _in.Pressed.Clear(); _s.OnTrack = true; }
    private void Release() { _down.Clear(); _in.Left = _in.Right = _in.Gas = _in.Brake = false; _in.Pressed.Clear(); }
    private void Step()
    {
        double now = _w.Elapsed.TotalSeconds, dt = Math.Min(.1, now - _then) * Speed; _then = now;
        if (_keys != null) { while (Running && _keys.TryTake(out var k)) Press(k); if (!Running) return; }
        bool On(Keys k) => _down.Contains(k) || _keys?.IsDown(k) == true; _in.Gas = On(Keys.Up); _in.Brake = On(Keys.Down); _in.Left = On(Keys.Left); _in.Right = On(Keys.Right);
        if (_firing > 0) { if ((_firing -= dt) <= 0) Go(); return; }
        while (dt > 0 && Running) { double d = Math.Min(dt, 1 / 120.0); Robot?.Invoke(_g, _in, d); _g.Tick(d, _in); _in.Pressed.Clear(); dt -= d; } if (now - _drawn > .05) { _drawn = now; Invalidate(); }
    }
    protected override bool IsInputKey(Keys k) => true;
    /// <summary>A key still held down from a menu must not count as a new press here, except the ones you drive with.</summary>
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x100 && ((long)m.LParam & 0x40000000) != 0 && (Keys)(int)m.WParam is not (Keys.Up or Keys.Down or Keys.Left or Keys.Right)) return;
        _alt = m.Msg == 0x104; base.WndProc(ref m); // Windows marks real Alt combinations itself; asking whether Alt is down can be wrong just after Alt+Tab
    }
    private bool _alt;
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Release(); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_alt) { base.OnKeyDown(e); return; } e.Handled = e.SuppressKeyPress = true; if (_down.Add(e.KeyCode)) Press(e.KeyCode);
    }
    /// <summary>One new key press, from the keyboard hook or, if that is not available, from the window.</summary>
    private void Press(Keys key)
    {
        void P(GKey k) => _in.Pressed.Add(k);
        switch (key)
        {
            case Keys.ShiftKey: P(GKey.ShiftUp); break; case Keys.Enter: P(GKey.ShiftDown); break; case Keys.P: P(GKey.Pit); break;
            case Keys.D1 or Keys.NumPad1: P(GKey.Fuel); break; case Keys.D2 or Keys.NumPad2: P(GKey.TwoTires); break; case Keys.D3 or Keys.NumPad3: P(GKey.FourTires); break; case Keys.D4 or Keys.NumPad4: P(GKey.Repair); break;
            case Keys.C: P(GKey.Position); break; case Keys.S: P(GKey.Speed); break; case Keys.F: P(GKey.Tank); break; case Keys.D: P(GKey.Damage); break; case Keys.A: P(GKey.Ahead); break; case Keys.B: P(GKey.Behind); break; case Keys.T: P(GKey.Times); break; case Keys.L: P(GKey.Leaders); break; case Keys.W: P(GKey.Where); break; case Keys.Y: P(GKey.FlagInfo); break; case Keys.N: P(GKey.InFront); break; case Keys.G: P(GKey.Beeps); break;
            case Keys.R: if (_s.Last != "") _s.Say(_s.Last, Say.Info); break; case Keys.Space: if (Firing) { _s.StopSounds(); Go(); } else _s.Hush(); break; case Keys.Escape: PauseAsked?.Invoke(); break; case Keys.F1: KeysAsked?.Invoke(); break;
        }
    }
    protected override void OnKeyUp(KeyEventArgs e)
    {
        e.Handled = true; _down.Remove(e.KeyCode);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var c = _g.You; var t = _g.T; int w = Width, h = Height; using var big = new Font("Segoe UI", 26, FontStyle.Bold); using var small = new Font("Segoe UI", 15); using var tag = new Font("Segoe UI", 11, FontStyle.Bold);
        // the road, bent to match the curve ahead; you are near the bottom
        float scale = w * .36f / (float)t.Width, baseY = h * .82f; double s = t.Wrap(c.Dist); var bends = new double[32]; for (int dir = -1; dir <= 1; dir += 2) { double turn = 0, side = 0; for (int i = 1; i <= (dir < 0 ? 5 : 26); i++) { turn += t.Curve(s + dir * (i - .5) * 5) * 5; side += Math.Sin(Math.Clamp(turn, -1.2, 1.2)) * 5; bends[5 + dir * i] = side; } }
        PointF At(double ahead, double x) { double p = Math.Clamp(ahead / 5 + 5, 0, 30.99); int b0 = (int)p; double bend = bends[b0] + (bends[b0 + 1] - bends[b0]) * (p - b0); return new((float)(w / 2 + (x + bend) * scale), baseY - (float)ahead * h * .72f / 130); }
        var l = new List<PointF>(); var r = new List<PointF>(); for (int a = -25; a <= 130; a += 5) { l.Add(At(a, -t.Width / 2)); r.Add(At(a, t.Width / 2)); }
        using (var road = new SolidBrush(Color.FromArgb(48, 48, 52))) g.FillPolygon(road, l.Concat(Enumerable.Reverse(r)).ToArray()); using (var wall = new Pen(Color.White, 6)) g.DrawLines(wall, r.ToArray()); using (var line = new Pen(Color.Gold, 3)) g.DrawLines(line, l.ToArray());
        foreach (var o in _g.Cars) { double d = _g.Gap(c, o); if (o.State == CarState.Out || d < -22 || d > 130) continue; var p = At(d, o.X); float cw = scale * 2, ch = Math.Max(18, h * .72f / 130 * 5); using var b = new SolidBrush(o == c ? Color.Yellow : o.State == CarState.Wreck ? Color.OrangeRed : Color.DeepSkyBlue); g.FillRectangle(b, p.X - cw / 2, p.Y - ch / 2, cw, ch); Letters(g, o.D.Number.ToString(), tag, Brushes.Black, p.X - 10, p.Y - 9); }
        string flag = _g.Flag switch { Flag.Yellow => "YELLOW", Flag.Formation => "PACE LAP", Flag.Checkered => "CHECKERED", _ => "GREEN" }; Letters(g, $"{c.V * Race.Mph:0} mph   gear {c.Gear}", big, Brushes.White, 16, 12); Letters(g, _g.Cars.Count > 1 ? $"{Race.Nth(_g.Place(c))} of {_g.Cars.Count}   lap {_g.LapNow(c)} of {_g.Opt.Laps}   fuel {c.Fuel * _g.TankLaps:0.0} laps" : $"Lap {Math.Max(1, c.Lap + 1)}", small, Brushes.White, 20, 64); using var fb = new SolidBrush(_g.Flag == Flag.Yellow ? Color.Yellow : _g.Flag == Flag.Green ? Color.LimeGreen : Color.White); Letters(g, flag, big, fb, w - 270, 12);
    }
    /// <summary>Draws words as plain shapes. JAWS reads aloud any real text drawn here, and the speed changes several times a second.</summary>
    private static void Letters(Graphics g, string text, Font f, Brush b, float x, float y)
    {
        using var p = new System.Drawing.Drawing2D.GraphicsPath(); p.AddString(text, f.FontFamily, (int)f.Style, f.SizeInPoints * g.DpiY / 72, new PointF(x, y), StringFormat.GenericDefault); var was = g.SmoothingMode; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.FillPath(b, p); g.SmoothingMode = was;
    }
    protected override void Dispose(bool d) { if (d) { _timer.Dispose(); StickyKeys.Allow(true); } base.Dispose(d); }
}

/// <summary>Tapping Shift five times normally pops up the Windows Sticky Keys question, which would stop a driver with a manual
/// transmission. The shortcut is switched off only while you drive, never saved, and left alone for anyone who uses Sticky Keys.</summary>
internal static class StickyKeys
{
    [StructLayout(LayoutKind.Sequential)] private struct SK { public uint Size, Flags; }
    [DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint a, uint b, ref SK c, uint d);
    private static uint? _was; private const uint On = 1, HotKey = 4, Confirm = 8;
    public static void Allow(bool yes)
    {
        var k = new SK { Size = 8 }; if (!yes && _was == null) { if (!SystemParametersInfo(0x3A, 8, ref k, 0) || (k.Flags & On) != 0 || (k.Flags & HotKey) == 0) return; _was = k.Flags; k.Flags &= ~(HotKey | Confirm); SystemParametersInfo(0x3B, 8, ref k, 0); }
        else if (yes && _was is uint f) { k.Flags = f; SystemParametersInfo(0x3B, 8, ref k, 0); _was = null; }
    }
}
