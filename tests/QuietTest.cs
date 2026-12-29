using System.Drawing.Imaging; using System.Reflection; using RacingByEar.Audio; using RacingByEar.Data; using RacingByEar.Game; using RacingByEar.UI;
/// <summary>JAWS speaks any text a focused window draws, every time it changes. This records the driving picture and looks for text in it.</summary>
static class QuietTest
{
    public static void Run(Action<bool, string> check)
    {
        using var snd = new Sound(new Settings(), false); var race = new Race(Tracks.Get("Daytona"), 9, new RaceOptions { Seed = 1 }, new Silent()); var i = new Input { Gas = true }; for (int n = 0; n < 1200; n++) race.Tick(1 / 120.0, i);
        using var v = new TrackView(race, snd) { Dock = DockStyle.None, Size = new Size(884, 636) }; int text = 0, shapes = 0; using var screen = new Bitmap(884, 636);
        using (var bg = Graphics.FromImage(screen))
        {
            var dc = bg.GetHdc(); var file = new Metafile(new MemoryStream(), dc, EmfType.EmfPlusDual); bg.ReleaseHdc(dc); using (var g = Graphics.FromImage(file)) typeof(TrackView).GetMethod("OnPaint", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(v, new object[] { new PaintEventArgs(g, new Rectangle(0, 0, 884, 636)) });
            bg.EnumerateMetafile(file, new Point(0, 0), (type, _, _, _, _) => { string t = type.ToString(); if (t.Contains("String") || t.Contains("TextOut")) text++; else if (t.Contains("Fill") || t.Contains("Draw")) shapes++; return true; }); file.Dispose();
        }
        check(shapes > 5 && text == 0, $"the driving picture has {shapes} shapes and {text} pieces of text for a screen reader to speak"); check(v.Text == "" && v.AccessibilityObject.Name == "Driving" && string.IsNullOrEmpty(v.AccessibilityObject.Value), "the driving screen itself only ever says Driving");
    }
}
