using System.Runtime.InteropServices;
using System.Windows.Forms.Automation;
using RacingByEar.Audio;
using RacingByEar.Data;
using RacingByEar.Game;
using RacingByEar.Modes;
namespace RacingByEar.UI;

/// <summary>Every screen is one ordinary Windows list, which screen readers handle natively:
/// arrows to read, letters to jump, Enter to choose, Escape to go back.</summary>
internal sealed class MainForm : Form
{
    private sealed class Item { public Func<string> Text = null!; public Action? Do; public Action<int>? Adjust; public override string ToString() => Text(); }
    internal Sound SoundForTests => _snd;
    private readonly Settings _set; private readonly Sound _snd; private readonly Random _r = new();
    private Label _title = null!; private Control? _content; private Action? _back;
    private Race? _race; private TrackView? _view; private readonly KeyHook _keys;

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow(); private volatile IntPtr _hwnd;
    [DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint a, uint b, ref bool c, uint d);
    private static bool ScreenReader { get { bool on = false; SystemParametersInfo(0x46, 0, ref on, 0); return on; } }
    private bool SelfVoice => _set.SelfVoice || !ScreenReader;

    /// <summary>Off in tests, so a test window neither takes the focus nor minds losing it.</summary>
    internal static bool Mute; internal static bool PauseWhenAway = true; protected override bool ShowWithoutActivation => !PauseWhenAway;
    protected override CreateParams CreateParams { get { var p = base.CreateParams; if (!PauseWhenAway) p.ExStyle |= 0x08000000; return p; } }

    public MainForm()
    {
        Text = "Racing by Ear"; ClientSize = new Size(900, 700); StartPosition = FormStartPosition.CenterScreen; BackColor = Color.Black; ForeColor = Color.White; KeyPreview = false;
        _title = new Label { Dock = DockStyle.Top, Height = 64, Font = new Font("Segoe UI", 20, FontStyle.Bold), ForeColor = Color.Yellow, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(12, 0, 0, 0) }; Controls.Add(_title);
        _set = Store.Load<Settings>("settings") ?? new Settings(); _snd = new Sound(_set, !Mute);
        Shown += (_, _) => { Task.Run(() => { _snd.Ready.Wait(); if (_race == null) _snd.Play("start_engines", 0, .45); _snd.Rehearse(); }); Main(); if (_snd.Problem != null) Announce(_snd.Problem); };
        // only while this window is in front: the game never listens to what you type anywhere else
        _keys = new KeyHook(() => GetForegroundWindow() == _hwnd); Activated += (_, _) => { if (PauseWhenAway) { _hwnd = Handle; _keys.Start(); } }; Deactivate += (_, _) => _keys.Stop();
        Deactivate += (_, _) => { if (PauseWhenAway && _view is { Running: true }) Pause(); }; FormClosing += (_, _) => { if (_view != null) _view.Running = false; _keys.Dispose(); _snd.Dispose(); };
    }

    // ------------------------------------------------------------------ the menu system
    private static Item I(string t, Action? a = null) => new() { Text = () => t, Do = a };
    private void Swap(Control c, string title)
    {
        var old = _content; _content = c; _title.Text = title; Text = title + " - Racing by Ear"; Controls.Add(c); c.BringToFront(); if (PauseWhenAway) c.Focus();
        if (old != null && old != _view) { Controls.Remove(old); old.Dispose(); } else if (old != null) old.Visible = false;
    }
    private void Menu(string title, IEnumerable<Item> items, Action? back, int select = 0)
    {
        _back = back;
        var l = new SafeList { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 16), BackColor = Color.Black, ForeColor = Color.White, BorderStyle = BorderStyle.None, IntegralHeight = false, AccessibleName = title, HorizontalScrollbar = true };
        foreach (var i in items) l.Items.Add(i); if (l.Items.Count > 0) l.SelectedIndex = Math.Clamp(select, 0, l.Items.Count - 1);
        l.KeyDown += (_, e) =>
        {
            var it = l.SelectedItem as Item;
            if (e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; if (it?.Do != null) it.Do(); else if (it?.Adjust != null) Change(1); else if (it != null) Announce(it.Text()); }
            else if (e.KeyCode is Keys.Escape or Keys.Back) { e.Handled = e.SuppressKeyPress = true; back?.Invoke(); }
            else if (e.KeyCode is Keys.Left or Keys.Right) { e.Handled = true; if (it?.Adjust != null) Change(e.KeyCode == Keys.Right ? 1 : -1); }
            void Change(int d) { it!.Adjust!(d); int n = l.SelectedIndex; _quiet = true; l.Items[n] = it; l.SelectedIndex = n; _quiet = false; Announce(it.Text()); }
        };
        l.SelectedIndexChanged += (_, _) => { if (!_quiet && SelfVoice && l.SelectedItem != null && l.Focused) SelfSay(l.SelectedItem.ToString()!); };
        Swap(l, title); if (SelfVoice && l.SelectedItem != null) SelfSay($"{title}. {l.SelectedItem}");
    }
    private bool _quiet;
    private void SelfSay(string t) { _snd.Hush(); _snd.MenuTalk = true; _snd.Say(t, Say.Info); }
    private void Announce(string t)
    {
        if (SelfVoice) { SelfSay(t); return; }
        (_content ?? this).AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, t);
    }
    private void Page(string title, IEnumerable<string> lines, Action back) => Menu(title, lines.Select(x => I(x)).Append(I("Back", back)), back);

    // ------------------------------------------------------------------ main menu
    private void Main() => Main(0);
    private void Main(int at)
    {
        var sea = Store.Load<Season>("season"); var l = new List<Item> { I("Race", () => Setup()) };
        if (sea != null) l.Add(I(sea.Over ? "See your finished season" : $"Continue season with {Drivers.Get(sea.You).Name}", () => SeasonHub(sea)));
        l.Add(I("New season, ten races for the championship", () => { if (sea is { Over: false }) Confirm("This replaces your saved season. Start a new one?", NewSeason, Main); else NewSeason(); }));
        l.Add(I("Practice", Practice)); l.Add(I("Learn the sounds", Learn)); l.Add(I("How to play", () => Page("How to play", Guide.HowTo, Main))); l.Add(I("Keys", () => Page("Keys", Guide.Keys, Main))); l.Add(I("Drivers and tracks", Reading)); l.Add(I("Settings", Options)); l.Add(I("Quit", Close));
        Menu(_set.Played ? "Main menu" : "Welcome to Racing by Ear. Main menu. If this is your first time, start with Practice", l, () => Confirm("Quit Racing by Ear?", Close, Main), at);
    }
    private void Confirm(string q, Action yes, Action no) => Menu(q, new[] { I("No", no), I("Yes", yes) }, no);
    private static string Describe(Driver d) => $"{d.Name}, number {d.Number}, {d.Make}";
    private static string Rate(int r) => r switch { >= 95 => "outstanding", >= 91 => "very good", >= 87 => "good", >= 83 => "fair", _ => "struggling" };

    // ------------------------------------------------------------------ setting up a race
    private static readonly string[] LapNames = { "Sprint", "Short", "Medium", "Long", "Half distance", "Full distance" };
    /// <summary>About 4, 8, 15 and 30 minutes of green flag racing, then the real thing.</summary>
    internal static int Laps(Track t, int choice) => choice switch { 4 => t.RaceLaps / 2, 5 => t.RaceLaps, _ => Math.Max(4, (int)Math.Round(new[] { 240, 480, 900, 1800 }[choice] / t.LapEstimate)) };
    private static string LapText(Track t, int c) { int n = Laps(t, c); double min = n * t.LapEstimate / 60 * 1.12 + 2; return $"{LapNames[c]}, {n} laps, about {(min < 90 ? $"{min:0} minutes" : $"{min / 60:0.0} hours")}"; }
    private Item Cycle<T>(string name, IList<T> v, Func<T> get, Action<T> set, Func<T, string> say, Action? after = null, Action? open = null) => new() { Text = () => $"{name}: {say(get())}", Do = open, Adjust = d => { int i = v.IndexOf(get()); set(v[((i < 0 ? 0 : i) + d + v.Count) % v.Count]); after?.Invoke(); SaveSettings(); } };
    private void PickDriver(string title, Action<Driver> done, Action back) => Menu(title, Drivers.All.Select(d => I(Describe(d), () => done(d))), back, Array.FindIndex(Drivers.All, d => d.Number == _set.Car));
    private IEnumerable<Item> CarItems(Action again) => new[]
    {
        Cycle("Transmission", new[] { false, true }, () => _set.Manual, x => _set.Manual = x, x => x ? "manual. Shift goes up a gear, Enter goes down" : "automatic"),
        Cycle("Gearing", new[] { -1, 0, 1 }, () => _set.Gearing, x => _set.Gearing = x, x => x switch { < 0 => "short, quicker off the turns but a lower top speed", > 0 => "tall, slower off the turns but more top speed in the draft", _ => "normal" }),
        Cycle("Spoiler", new[] { -1, 0, 1 }, () => _set.Spoiler, x => _set.Spoiler = x, x => x switch { < 0 => "low, faster on the straights, less grip", > 0 => "high, more grip, slower on the straights", _ => "normal" }),
        Cycle("Difficulty", Enum.GetValues<Level>(), () => _set.Level, x => _set.Level = x, x => x.ToString()),
        Cycle("Steering help", Enum.GetValues<Assist>(), () => _set.Steering, x => _set.Steering = x, AssistText), Flag("Braking help", () => _set.BrakeHelp, x => _set.BrakeHelp = x),
    };
    private static string AssistText(Assist a) => a switch { Assist.Full => "full, the car follows the turns and you change lanes", Assist.Some => "some, you steer through the turns with a little help", _ => "least, it is nearly all you" };
    private Item Flag(string name, Func<bool> get, Action<bool> set) => Cycle(name, new[] { false, true }, get, set, b => b ? "on" : "off");

    private void Setup(int at = 0)
    {
        var tracks = Tracks.All.Select(t => t.Name).ToList(); int here = 0; void Back() => Setup(here);
        var l = new List<Item>
        {
            I("Start your engines", () => { if (_set.Start == 0) Qualify(Tracks.Get(_set.Track), g => Go(g), Back); else Go(Grid(_set.Start)); }),
            Cycle("Driver", Drivers.All.Select(d => d.Number).ToList(), () => _set.Car, x => _set.Car = x, x => Describe(Drivers.Get(x)), null, () => { here = 1; PickDriver("Choose your driver", d => { _set.Car = d.Number; SaveSettings(); Back(); }, Back); }),
            Cycle("Track", tracks, () => _set.Track, x => _set.Track = x, x => { var t = Tracks.Get(x); return $"{t.Name}, {t.Miles:0.0##} miles{(t.Road ? ", road course" : "")}"; }, null, () => { here = 2; Menu("Choose a track", Tracks.All.Select(t => I($"{t.Name}. {t.About}", () => { _set.Track = t.Name; SaveSettings(); Back(); })), Back, tracks.IndexOf(_set.Track)); }),
            Cycle("Race length", Enumerable.Range(0, 6).ToList(), () => _set.LapChoice, x => _set.LapChoice = x, x => LapText(Tracks.Get(_set.Track), x)),
            Cycle("Starting spot", Enumerable.Range(0, 5).ToList(), () => _set.Start, x => _set.Start = x, x => new[] { "qualify for it with one timed lap", "front row", "middle of the pack", "last", "random" }[x]),
        };
        l.AddRange(CarItems(Back)); l.Add(I("Back", Main)); Menu("Race setup. Left and Right arrow change a line, Enter on driver or track opens a list", l, Main, at);
        void Go(List<int> grid) => Play(Tracks.Get(_set.Track), Laps(Tracks.Get(_set.Track), _set.LapChoice), Mode.Race, grid, _set.Car, r => Results(r, new[] { I("Race again", () => Setup()), I("Main menu", Main) }, Main), Main);
    }
    private List<int> Grid(int start, int? car = null)
    {
        var o = Drivers.All.Select(d => d.Number).Where(n => n != (car ?? _set.Car)).OrderBy(_ => _r.Next()).ToList(); o.Insert(start switch { 1 => _r.Next(2), 2 => 9 + _r.Next(4), 3 => o.Count, _ => _r.Next(o.Count + 1) }, car ?? _set.Car); return o;
    }
    private void Qualify(Track t, Action<List<int>> go, Action back, int? car = null) => Play(t, 1, Mode.Qualify, new(), car ?? _set.Car, r =>
    {
        double slack = _set.Level switch { Level.Rookie => .09, Level.Contender => .042, _ => .008 }; int you = car ?? _set.Car;
        var times = Drivers.All.Where(d => d.Number != you).Select(d => (d.Number, T: t.LapEstimate * 1.012 / (1 - slack * .8 - (98 - d.For(t)) * .0011 + (_r.NextDouble() - .5) * .012))).Append((you, r.QualifyTime)).OrderBy(x => x.Item2).ToList(); int p = times.FindIndex(x => x.Item1 == you) + 1; var grid = times.Select(x => x.Item1).ToList();
        void Show() => Menu($"You qualified {Race.Nth(p)} of {times.Count}, with {Race.Clock(r.QualifyTime)}", new[] { I("Go to the race", () => go(grid)), I("See all the times", () => Page("Qualifying", times.Select((x, i) => $"{i + 1}. {Drivers.Get(x.Item1).Name}, {Race.Clock(x.Item2)}"), Show)), I("Back", back) }, back); Show();
    }, back);

    // ------------------------------------------------------------------ driving
    private Action _quit = () => { };
    private void Play(Track t, int laps, Mode mode, List<int> grid, int car, Action<Race> done, Action quit)
    {
        EndRace(); _set.Played = true; SaveSettings(); Announce("Loading."); _snd.Ready.Wait(15000); _snd.Hush(); _snd.StopSounds(); _snd.Rehearse();
        var opt = new RaceOptions { Mode = mode, Laps = laps, Manual = _set.Manual, Gearing = _set.Gearing, Spoiler = _set.Spoiler, Level = _set.Level, Steering = _set.Steering, BrakeHelp = _set.BrakeHelp, Damage = _set.Damage, Yellows = _set.Yellows, Slower = _set.Slower, Beeps = _set.Beeps, TurnCalls = _set.TurnCalls, Talk = _set.Talk, Grid = grid, Seed = _r.Next() };
        var g = _race = new Race(t, car, opt, _snd); _quit = quit; _view = new TrackView(g, _snd, _keys); _view.PauseAsked += Pause; _view.KeysAsked += () => { _view!.Running = false; Menu("Keys", Guide.Keys.Select(x => I(x)).Append(I("Back to the car", Resume)), Resume); };
        g.Ended += () => { if (!IsDisposed) BeginInvoke(() => { if (_race != g) return; EndRace(); if (mode == Mode.Race) g.RunOut(); done(g); }); }; Swap(_view, Title(g)); if (mode == Mode.Race) _view.FireUp(); _view.Running = true;
    }
    private static string Title(Race g) => g.Opt.Mode switch { Mode.Race => $"Racing at {g.T.Name}", Mode.Qualify => $"Qualifying at {g.T.Name}", _ => $"Practice at {g.T.Name}" };
    private void EndRace() { _snd.Hush(); _race = null; if (_view == null) return; var v = _view; _view = null; v.Running = false; _snd.Paused = false; _snd.StopSounds(); if (_content == v) _content = null; Controls.Remove(v); v.Dispose(); }
    private void Resume() { if (_view == null) return; _view.Visible = true; Swap(_view, Title(_race!)); _view.Running = true; }
    private void Pause()
    {
        var g = _race; if (g == null || _view == null) return; _view.Running = false; var l = new List<Item> { I("Back to the car", Resume) };
        if (g.Opt.Mode == Mode.Race) { l.Add(I("Running order", () => Page("Running order", Order(g), Pause))); l.Add(new Item { Text = () => "Next stop: " + new[] { "fuel only", "two tires and fuel", "four tires and fuel" }[(int)g.Plan], Adjust = d => g.Plan = (Race.Service)(((int)g.Plan + d + 3) % 3) }); l.Add(new Item { Text = () => $"Repairs at the next stop: {(g.PlanRepair ? "yes" : "no")}", Adjust = _ => g.PlanRepair = !g.PlanRepair }); }
        l.Add(new Item { Text = () => $"Steering help: {AssistText(g.Opt.Steering)}", Adjust = d => { g.Opt.Steering = _set.Steering = (Assist)(((int)g.Opt.Steering + d + 3) % 3); SaveSettings(); } }); l.Add(new Item { Text = () => $"Braking help: {(g.Opt.BrakeHelp ? "on" : "off")}", Adjust = _ => { g.Opt.BrakeHelp = _set.BrakeHelp = !g.Opt.BrakeHelp; SaveSettings(); } });
        l.AddRange(Volumes()); l.Add(I("How to play", () => Page("How to play", Guide.HowTo, Pause))); l.Add(I("Keys", () => Page("Keys", Guide.Keys, Pause)));
        l.Add(I(g.Opt.Mode == Mode.Race ? "Quit this race" : "End practice", () => { if (g.Opt.Mode != Mode.Race) { EndRace(); _quit(); } else Confirm("Quit this race? It will not count.", () => { EndRace(); _quit(); }, Pause); })); Menu("Paused", l, Resume);
    }
    private static IEnumerable<string> Order(Race g) { var s = g.Standings(); var a = s[0]; return s.Select((c, i) => $"{i + 1}. {(c == g.You ? "You, " : "")}{c.D.Name}, number {c.D.Number}{(!c.Racing && c.State != CarState.Done ? $", out, {c.WhyOut}" : i == 0 ? "" : g.LapsDown(c) is var d && d > 0 ? $", {d} {(d == 1 ? "lap" : "laps")} down" : "")}, {c.Stops} {(c.Stops == 1 ? "stop" : "stops")}"); }

    private void Results(Race g, IEnumerable<Item> next, Action back)
    {
        var s = g.Standings(); int p = s.IndexOf(g.You) + 1; var y = g.You; void Again() => Results(g, next, back); string t = y.State == CarState.Out ? $"You crashed out and are scored {Race.Nth(p)}" : p == 1 ? $"You win at {g.T.Name}!" : $"You finished {Race.Nth(p)} of {s.Count} at {g.T.Name}. {s[0].D.Name} won";
        var order = s.Select((c, i) => $"{i + 1}. {(c == y ? "You, " : "")}{c.D.Name}, number {c.D.Number}, {c.D.Make}{(c.State == CarState.Out ? $", out, {c.WhyOut}" : g.LapsDown(c) is var d && d > 0 ? $", {d} {(d == 1 ? "lap" : "laps")} down" : "")}{(c.Led > 0 ? $", led {c.Led} {(c.Led == 1 ? "lap" : "laps")}" : "")}");
        Menu(t, next.Concat(new[] { I("Finishing order", () => Page("Finishing order", order, Again)), I("Your race", () => Page("Your race", new[] { $"Started {Race.Nth(g.Cars.IndexOf(y) + 1)}, finished {Race.Nth(p)}.", $"Best lap {(y.Best > 0 ? $"{Race.Clock(y.Best)}, {g.T.Length / y.Best * Race.Mph:0} miles an hour" : "none")}.", $"Fastest lap of the race: {(s.Any(c => c.Best > 0) ? s.Where(c => c.Best > 0).OrderBy(c => c.Best).Select(c => $"{(c == y ? "you" : c.D.Name)}, {Race.Clock(c.Best)}").First() : "none")}.", $"Laps led: {y.Led}. Pit stops: {y.Stops}. Damage: {y.Damage:0} percent.", $"Cars you finished a lap or more ahead of: {s.Count(c => c != y && c.State != CarState.Out && g.LapsDown(c) > g.LapsDown(y))}.{(g.LapsDown(y) is var dn && dn > 0 ? $" You finished {dn} {(dn == 1 ? "lap" : "laps")} down." : "")}", $"Yellow flags: {g.Yellows}." }, Again)) }), back);
    }

    // ------------------------------------------------------------------ practice and learning
    private void Practice()
    {
        void At(Mode m) => Menu("Choose a track", Tracks.All.Select(t => I($"{t.Name}. {t.About}", () => Play(t, 999, m, new(), _set.Car, _ => Practice(), Practice))), Practice);
        var l = new List<Item> { I("Drive alone. Learn the beeps and the wall", () => At(Mode.Practice)), I("Pit stop practice", () => At(Mode.PitPractice)) }; l.AddRange(CarItems(Practice).Where(x => !x.Text().StartsWith("Difficulty"))); l.Add(I("Back", Main)); Menu("Practice", l, Main);
    }
    private void Learn()
    {
        var l = Guide.Sounds.Select(s => I(s.Name, () => { Quiet(); _snd.Play(s.Sound, s.Pan, .9, s.Pitch); })).ToList();
        void Live(string name, Action<LiveState> f) => l.Add(I(name, () => { Quiet(); var a = _snd.Live; Blank(a); f(a); _snd.OnTrack = true; int me = ++_demo; Task.Delay(3200).ContinueWith(_ => { if (_demo == me && _race == null) { _snd.OnTrack = false; Blank(a); } }); }));
        Live("Your engine, flat out", a => { a.Engine = true; a.Rpm = 7800; a.Throttle = 1; }); Live("Your engine, off the gas", a => { a.Engine = true; a.Rpm = 5200; a.Throttle = 0; }); Live("The outside wall, far away", a => { a.Speed = 75; a.WallR = .25; }); Live("The outside wall, very close", a => { a.Speed = 75; a.WallR = 1; }); Live("The inside edge, close, on your left", a => { a.Speed = 75; a.WallL = .8; }); Live("Scraping the wall", a => { a.Speed = 70; a.WallR = 1; a.Scrape = 1; a.ScrapePan = .9; }); Live("Tires at the limit", a => { a.Speed = 60; a.Squeal = .9; }); Live("Off the road, on the left", a => { a.Speed = 40; a.Rough = 1; a.RoughPan = -.6; });
        Live("Another car beside you, on the left", a => a.Others[1] = new() { Rpm = 7700, Throttle = 1, Gain = .8, Pan = -.95, Muffle = .9, Pitch = 1 }); Live("Another car ahead of you", a => a.Others[2] = new() { Rpm = 7700, Throttle = 1, Gain = .45, Pan = 0, Muffle = .95, Pitch = 1 }); Live("Another car behind you", a => a.Others[3] = new() { Rpm = 7700, Throttle = 1, Gain = .55, Pan = 0, Muffle = .22, Pitch = 1 });
        void Quiet() { _demo++; _snd.OnTrack = false; _snd.StopSounds(); } void Leave() { Quiet(); Main(); } l.Add(I("Back", Leave)); Menu("Learn the sounds. Press Enter to hear each one", l, Leave);
    }
    private int _demo; private static void Blank(LiveState a) { a.Engine = false; a.Rpm = 1200; a.Throttle = a.Speed = a.WallR = a.WallL = a.Squeal = a.Scrape = a.Rough = a.Crowd = a.Draft = 0; Array.Clear(a.Others); }
    private void Reading() => Menu("Drivers and tracks", new[]
    {
        I("Drivers", () => Page("Drivers", Drivers.All.Select(d => $"{Describe(d)}, {d.Team}. Speedways {Rate(d.Speedway)}, short tracks {Rate(d.Short)}, road courses {Rate(d.Road)}."), Reading)),
        I("Tracks", () => Page("Tracks", Tracks.All.Select(t => $"{t.Full}, {t.Miles:0.0##} miles. {t.About} A fast lap is about {Race.Clock(t.LapEstimate)}, topping out near {t.GearTop / 1.03 * Race.Mph:0} miles an hour. The real race is {t.RaceLaps} laps."), Reading)), I("Back", Main)
    }, Main);

    // ------------------------------------------------------------------ settings
    private void SaveSettings() { try { Store.Save("settings", _set); } catch { Announce("Your settings could not be saved."); } }
    private Item Num(string name, int lo, int hi, Func<int> get, Action<int> set, Action after) => new() { Text = () => $"{name}: {get()}", Adjust = d => { set(Math.Clamp(get() + d, lo, hi)); after(); SaveSettings(); } };
    private IEnumerable<Item> Volumes()
    {
        void V(string play) { _snd.ApplyVolumes(); if (_race == null) _snd.Play(play); }
        return new[] { Num("Your engine volume", 0, 10, () => _set.EngineVolume, x => _set.EngineVolume = x, _snd.ApplyVolumes), Num("Other cars volume", 0, 10, () => _set.TrafficVolume, x => _set.TrafficVolume = x, _snd.ApplyVolumes), Num("Wall volume", 0, 10, () => _set.WallVolume, x => _set.WallVolume = x, _snd.ApplyVolumes), Num("Beeps volume", 1, 10, () => _set.CueVolume, x => _set.CueVolume = x, () => V("guide")), Num("Effects volume", 1, 10, () => _set.EffectsVolume, x => _set.EffectsVolume = x, () => V("bump")), Num("Voice volume", 1, 10, () => _set.VoiceVolume, x => _set.VoiceVolume = x, () => _snd.ApplyVolumes()) };
    }
    private void Options()
    {
        void Sample(Say k, string t) { _snd.ClearVoiceCache(); _snd.Hush(); _snd.Say(t, k); } var voices = _snd.Voices.Prepend("").ToArray(); string Auto(string x) => x == "" ? "automatic" : x;
        var l = CarItems(Options).ToList();
        l.AddRange(new[]
        {
            Cycle("Slower cars to lap", Enum.GetValues<Slower>(), () => _set.Slower, x => _set.Slower = x, x => x switch { Slower.None => "none, everyone is close", Slower.Few => "a few", Slower.Many => "many", _ => "normal" }),
            Cycle("Yellow flags", Enum.GetValues<Yellows>(), () => _set.Yellows, x => _set.Yellows = x, x => x.ToString().ToLower()), Flag("Damage", () => _set.Damage, x => _set.Damage = x),
            Cycle("Steering beeps", new[] { 0, 1, 2 }, () => _set.Beeps, x => _set.Beeps = x, x => new[] { "off", "when you are off line", "always, with a soft tick when you are on line" }[x]), Flag("Spotter calls the turns", () => _set.TurnCalls, x => _set.TurnCalls = x), Cycle("Radio talk", new[] { 0, 1, 2 }, () => _set.Talk, x => _set.Talk = x, x => new[] { "essentials only", "shorter", "full" }[x]),
        });
        l.AddRange(Volumes()); l.Add(Num("Voice speed", -2, 9, () => _set.VoiceRate, x => _set.VoiceRate = x, () => Sample(Say.Spotter, "Car left. Clear."))); l.Add(Flag("Radio effect on voices", () => _set.Radio, x => { _set.Radio = x; Sample(Say.Crew, "Four tires and fuel."); }));
        l.Add(Cycle("Spotter voice", voices, () => _set.MainVoice, x => _set.MainVoice = x, Auto, () => Sample(Say.Spotter, "Car right. Clear."))); l.Add(Cycle("Crew chief voice", voices, () => _set.CrewVoice, x => _set.CrewVoice = x, Auto, () => Sample(Say.Crew, "Pit this time by."))); l.Add(Flag("Read menus with the game's own voice too", () => _set.SelfVoice, x => _set.SelfVoice = x)); l.Add(I("Back", Main)); Menu("Settings. Left and Right arrow change a setting", l, Main);
    }

    // ------------------------------------------------------------------ season
    private void NewSeason() => PickDriver("Choose your driver for the season", d => Menu("How long should each race be?", Enumerable.Range(0, 6).Select(c => I(LapNames[c] + (c < 4 ? $", about {new[] { 6, 11, 19, 36 }[c]} minutes a race" : c == 4 ? ", an hour or two a race" : ", two to four hours a race"), () => { var s = Season.Create(d.Number, c); Store.Save("season", s); SeasonHub(s); })), NewSeason, 1), Main);
    private void SeasonHub(Season s)
    {
        void Again() => SeasonHub(s); var st = s.Standings(); int p = st.FindIndex(r => r.Car == s.You) + 1; var l = new List<Item>(); string title;
        if (s.Over) title = p == 1 ? $"You are the {(st[0].Wins > 0 ? $"champion, with {st[0].Wins} {(st[0].Wins == 1 ? "win" : "wins")}" : "champion")}!" : $"Season over. {Drivers.Get(st[0].Car).Name} is the champion. You finished {Race.Nth(p)}";
        else
        {
            var t = Tracks.Get(Season.Schedule[s.Next]); title = $"Race {s.Next + 1} of {Season.Schedule.Length}, {t.Name}. {LapText(t, s.LapChoice)}{(s.Next > 0 ? $". You are {Race.Nth(p)} in points" : "")}";
            void Go(List<int> grid) => Play(t, Laps(t, s.LapChoice), Mode.Race, grid, s.You, r => { s.Score(r.Standings().Select(c => (c.D.Number, c.Led)).ToList()); Store.Save("season", s); Results(r, new[] { I("Continue season", Again) }, Again); }, Again);
            l.Add(I("Qualify, then race", () => Qualify(t, Go, Again, s.You))); l.Add(I("Skip qualifying and start mid pack", () => Go(Grid(2, s.You)))); l.AddRange(CarItems(Again));
        }
        l.Add(I("Points standings", () => Page("Points standings", st.Select((r, i) => $"{i + 1}. {(r.Car == s.You ? "You, " : "")}{Drivers.Get(r.Car).Name}, {r.Points} points{(r.Wins > 0 ? $", {r.Wins} {(r.Wins == 1 ? "win" : "wins")}" : "")}{(i > 0 ? $", {st[0].Points - r.Points} back" : "")}"), Again)));
        l.Add(I("Results so far", () => Page("Results", s.Results.DefaultIfEmpty("No races yet."), Again))); l.Add(I("Schedule", () => Page("Schedule", Season.Schedule.Select((n, i) => $"{i + 1}. {Tracks.Get(n).Full}{(i < s.Next ? ", done" : i == s.Next ? ", next" : "")}"), Again))); l.Add(I("Back", Main)); Menu(title, l, Main);
    }
}
