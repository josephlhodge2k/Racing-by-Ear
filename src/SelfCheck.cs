using RacingByEar.Audio; using RacingByEar.Data; using RacingByEar.Game;
namespace RacingByEar;
/// <summary>"RacingByEar.exe --check report.txt" silently tests every voice in the finished program and writes what it found.</summary>
internal static class SelfCheck
{
    public static int Run(string file)
    {
        var log = new List<string>(); int bad = 0;
        try
        {
            var s = new Sound(new Settings(), false); s.Ready.Wait(30000); log.Add($"voices: {string.Join(", ", s.Voices)}"); log.Add($"sounds: {s.Names.Count()}"); log.Add($"startup problem: {s.Problem ?? "none"}"); if (s.Problem != null) bad++;
            foreach (var k in Enum.GetValues<Say>()) { s.Say($"Testing the {k} voice.", k); var w = System.Diagnostics.Stopwatch.StartNew(); double peak = 0; while (peak < .05 && w.Elapsed.TotalSeconds < 5) { peak = s.Pull(.01).Max(Math.Abs); Thread.Sleep(5); } if (peak < .05) bad++; log.Add($"{k}: {(peak >= .05 ? "heard" : "SILENT")} after {w.ElapsedMilliseconds} ms."); s.Pull(5); }
            if (s.Trouble != null) log.Add(s.Trouble); s.Dispose();
        }
        catch (Exception e) { bad++; log.Add(e.ToString()); }
        File.WriteAllLines(file, log); return bad;
    }
}
