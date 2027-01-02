using System.Text.Json;
namespace RacingByEar.Data;

public enum Level { Rookie, Contender, Champion }
public enum Assist { Full, Some, Least }
public enum Yellows { Off, Few, Normal, Many }
public enum Slower { None, Few, Normal, Many }

public sealed class Settings
{
    // the race setup screen remembers your last choices
    public int Car { get; set; } = 9;
    public string Track { get; set; } = "Daytona";
    public int LapChoice { get; set; } = 1;
    public bool Manual { get; set; }
    public int Gearing { get; set; }              // -1 short, 0 normal, 1 tall
    public int Spoiler { get; set; }              // -1 low, 0 normal, 1 high
    public int Start { get; set; } = 2;           // 0 qualify, 1 front, 2 middle, 3 back, 4 random

    public Level Level { get; set; } = Level.Rookie;
    public Assist Steering { get; set; } = Assist.Some;
    public bool BrakeHelp { get; set; }
    public bool Damage { get; set; } = true;
    public Yellows Yellows { get; set; } = Yellows.Normal;
    public Slower Slower { get; set; } = Slower.Normal;      // cars off the pace, to catch and lap
    public int Beeps { get; set; } = 1;           // 0 off, 1 when off line, 2 always
    public bool TurnCalls { get; set; } = true;
    public int Talk { get; set; } = 2;            // 0 essentials, 1 short, 2 full
    public bool Radio { get; set; } = true;
    public int EngineVolume { get; set; } = 7;
    public int TrafficVolume { get; set; } = 7;
    public int WallVolume { get; set; } = 8;
    public int CueVolume { get; set; } = 8;
    public int EffectsVolume { get; set; } = 8;
    public int VoiceVolume { get; set; } = 9;
    public int VoiceRate { get; set; } = 4;
    public bool SelfVoice { get; set; }
    public string MainVoice { get; set; } = "";
    public string CrewVoice { get; set; } = "";
    public bool Played { get; set; }
}
/// <summary>Saved games and settings, as plain JSON in Documents\Racing by Ear.</summary>
public static class Store
{
    public static string Folder { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Racing by Ear");
    private static readonly JsonSerializerOptions Opt = new() { WriteIndented = true };

    public static T? Load<T>(string name) where T : class
    {
        string f = Path.Combine(Folder, name + ".json");
        try { return File.Exists(f) ? JsonSerializer.Deserialize<T>(File.ReadAllText(f)) : null; }
        catch
        {
            // keep the unreadable file so nothing is lost, but let the game start
            try { File.Move(f, f + ".damaged", true); } catch { }
            return null;
        }
    }

    public static void Save<T>(string name, T value)
    {
        Directory.CreateDirectory(Folder);
        string f = Path.Combine(Folder, name + ".json"), tmp = f + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, Opt));
        File.Move(tmp, f, true);
    }

    public static void Delete(string name)
    {
        string f = Path.Combine(Folder, name + ".json");
        if (File.Exists(f)) File.Delete(f);
    }
}
