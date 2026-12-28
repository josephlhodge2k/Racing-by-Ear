using RacingByEar.Data;
namespace RacingByEar.Modes;

/// <summary>A championship over all ten tracks, scored with the points system of the time.</summary>
public sealed class Season
{
    public sealed class Row { public int Car { get; set; } public int Points { get; set; } public int Wins { get; set; } public int Top5 { get; set; } public int Last { get; set; } }
    public int You { get; set; } public int LapChoice { get; set; } public int Next { get; set; } public List<Row> Rows { get; set; } = new(); public List<string> Results { get; set; } = new();
    public static readonly string[] Schedule = { "Daytona", "Darlington", "Atlanta", "Bristol", "Martinsville", "Talladega", "Charlotte", "Sears Point", "Watkins Glen", "Michigan" };
    public bool Over => Next >= Schedule.Length;
    public static Season Create(int you, int laps) => new() { You = you, LapChoice = laps, Rows = Drivers.All.Select(d => new Row { Car = d.Number }).ToList() };
    /// <summary>175 for a win, then steps of 5, 4 and 3.</summary>
    public static int Points(int place) => place switch { 1 => 175, <= 6 => 170 - (place - 2) * 5, <= 11 => 146 - (place - 7) * 4, _ => 127 - (place - 12) * 3 };
    /// <summary>Five bonus points for leading a lap and five more for leading the most.</summary>
    public void Score(IReadOnlyList<(int Car, int Led)> order)
    {
        int most = order.Max(o => o.Led); bool given = false; for (int i = 0; i < order.Count; i++) { var r = Rows.First(x => x.Car == order[i].Car); r.Points += Points(i + 1) + (order[i].Led > 0 ? 5 : 0); if (order[i].Led == most && most > 0 && !given) { r.Points += 5; given = true; } r.Last = i + 1; if (i == 0) r.Wins++; if (i < 5) r.Top5++; }
        int me = order.ToList().FindIndex(o => o.Car == You) + 1; Results.Add($"{Schedule[Next]}: won by {Drivers.Get(order[0].Car).Name}. You finished {Game.Race.Nth(me)}."); Next++;
    }
    public List<Row> Standings() => Rows.OrderByDescending(r => r.Points).ThenByDescending(r => r.Wins).ToList();
}
