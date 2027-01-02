using RacingByEar.Data;
namespace RacingByEar.Game;

public enum Flag { Formation, Green, Yellow, Checkered }
public enum Mode { Race, Practice, PitPractice, Qualify }
public enum CarState { Run, Pit, Box, Wreck, Out, Done }
public enum Say { Info, Spotter, Crew, Booth }
public enum Key { ShiftUp, ShiftDown, Pit, Fuel, TwoTires, FourTires, Repair, Position, Speed, Tank, Damage, Ahead, Behind, Times, Leaders, Where, Repeat, Beeps, FlagInfo, InFront }

public sealed class Input { public bool Left, Right, Gas, Brake; public readonly List<Key> Pressed = new(); }

public sealed class RaceOptions
{
    public Mode Mode = Mode.Race; public int Laps = 10; public bool Manual; public int Gearing, Spoiler; public Level Level; public Assist Steering = Assist.Some; public bool BrakeHelp, Damage = true;
    public Yellows Yellows = Yellows.Normal; public Slower Slower = Slower.Normal; public int Beeps = 1, Talk = 2; public bool TurnCalls = true; public int Seed = Environment.TickCount;
    /// <summary>Car numbers from first to last. Empty means a random order.</summary>
    public List<int> Grid = new();
}

public sealed class Car
{
    public Driver D = null!; public bool Player;
    public double Dist, X, Vx, Psi, V, Steer, Throttle, Brake, Slip, Rpm = 1200, Fuel = 1, Wear, Damage, Pace = 1; public int Gear = 1;
    public CarState State; public double Timer, ShiftT, SpinT, PitStall, PitDelay; public bool WantsPit, Served, TireDown, Finished; public string WhyOut = "";
    public bool Sick; public double Fix; public double Yield, Called = -99; public int LapsOnYou; public int Lap, Stops, Led, PitAtLap = -1, FinishOrder; public double LapStart, Last, Best, FinishTime, Lane, LaneT, Think, HomeLane;
    public bool OnTrack => State is CarState.Run or CarState.Wreck; public bool Racing => State is CarState.Run or CarState.Pit or CarState.Box or CarState.Wreck;
}

/// <summary>What the continuous sounds should be doing right now. The race writes it, the sound card reads it.</summary>
public sealed class LiveState
{
    public struct Other { public double Rpm, Throttle, Gain, Pan, Muffle, Pitch; }
    public double Rpm = 1200, Throttle, Speed, WallR, WallL, Squeal, Scrape, ScrapePan, Rough, RoughPan, Crowd, CrowdPan, Draft; public bool Engine;
    public readonly Other[] Others = new Other[32];
}

public interface IRaceAudio { void Say(string text, Say kind); void Play(string name, double pan = 0, double gain = 1, double pitch = 1); LiveState Live { get; } }
public sealed class Silent : IRaceAudio { public LiveState Live { get; } = new(); public Action<string, Say>? Heard; public Action<string, double>? Sounded; public void Say(string t, Say k) => Heard?.Invoke(t, k); public void Play(string n, double p = 0, double g = 1, double pitch = 1) => Sounded?.Invoke(n, p); }
