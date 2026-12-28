namespace RacingByEar.Data;

/// <summary>Ratings are rough estimates of 1991 form: speedways, short tracks and road courses.</summary>
public sealed record Driver(int Number, string Name, string Make, string Team, int Speedway, int Short, int Road)
{
    public string Last => Name.Split(' ')[^1];
    /// <summary>What the spotter calls them, so the three pairs who share a last name are never confused.</summary>
    public string Call => Drivers.All.Count(d => d.Last == Last) > 1 ? Name : Last;
    public int For(Track t) => t.Road ? Road : t.Length < 1700 ? Short : Speedway;
}

public static class Drivers
{
    public static readonly Driver[] All =
    {
        new(2, "Rusty Wallace", "Pontiac", "Penske Racing", 87, 96, 96),
        new(3, "Dale Earnhardt", "Chevrolet", "Richard Childress Racing", 98, 97, 91),
        new(4, "Ernie Irvan", "Chevrolet", "Morgan-McClure Motorsports", 94, 88, 94),
        new(5, "Ricky Rudd", "Chevrolet", "Hendrick Motorsports", 90, 92, 97),
        new(6, "Mark Martin", "Ford", "Roush Racing", 93, 94, 95),
        new(7, "Alan Kulwicki", "Ford", "AK Racing", 89, 93, 86),
        new(8, "Rick Wilson", "Buick", "Stavola Brothers Racing", 82, 80, 77),
        new(9, "Bill Elliott", "Ford", "Melling Racing", 97, 88, 90),
        new(10, "Derrike Cope", "Chevrolet", "Bob Whitcomb Racing", 84, 80, 80),
        new(11, "Geoff Bodine", "Ford", "Junior Johnson and Associates", 91, 92, 93),
        new(15, "Morgan Shepherd", "Ford", "Bud Moore Engineering", 89, 87, 82),
        new(17, "Darrell Waltrip", "Chevrolet", "Darrell Waltrip Motorsports", 90, 93, 89),
        new(21, "Dale Jarrett", "Ford", "Wood Brothers Racing", 89, 84, 82),
        new(22, "Sterling Marlin", "Ford", "Junior Johnson and Associates", 92, 87, 80),
        new(25, "Ken Schrader", "Chevrolet", "Hendrick Motorsports", 93, 88, 84),
        new(26, "Brett Bodine", "Buick", "King Racing", 85, 86, 83),
        new(28, "Davey Allison", "Ford", "Robert Yates Racing", 97, 91, 92),
        new(30, "Michael Waltrip", "Pontiac", "Bahari Racing", 89, 84, 82),
        new(33, "Harry Gant", "Oldsmobile", "Leo Jackson Motorsports", 95, 96, 83),
        new(42, "Kyle Petty", "Pontiac", "SABCO Racing", 90, 85, 87),
        new(43, "Richard Petty", "Pontiac", "Petty Enterprises", 83, 80, 79),
        new(94, "Terry Labonte", "Oldsmobile", "Hagan Racing", 88, 89, 91),
    };
    public static Driver Get(int number) => All.FirstOrDefault(d => d.Number == number) ?? All.First(d => d.Number == 9);
}
