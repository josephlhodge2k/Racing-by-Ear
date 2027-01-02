namespace RacingByEar.UI;

internal static class Guide
{
    public static readonly string[] HowTo =
    {
        "The idea. You drive one of 22 cars from the 1991 season, live, against the other 21. You do everything by ear. Stereo headphones are strongly recommended.",
        "Hold Up arrow for gas. Down arrow is the brake. Left and Right arrow steer. Short taps make small corrections.",
        "The one rule to remember: steer toward the beeps. A beep in your left ear means steer left. Faster, higher beeps mean steer more. No beeps means you are right where you should be.",
        "The wall is the rushing sound in your right ear. It gets louder and brighter as the wall gets closer, and it swells just before a curve because the wall is about to bend across in front of you. Turn left until it eases off.",
        "Before each turn you hear up to three horn notes on the side the track is about to bend. Lower notes mean a slower turn.",
        "A growling tone means you are too fast for what is coming. Let off the gas, or brake, until it stops. Screeching tires mean you are at the limit.",
        "There are three lanes: low, middle and high. A click tells you when you change lanes, and its pitch tells you which. The beeps then hold you in the new lane. Low is the shortest way around. On an oval, high is closest to the wall.",
        "Every other car has its own engine, and you hear it where it is. In front sounds clear, behind sounds muffled. The spotter says car left or car right when someone is beside you. Do not turn into them.",
        "A wooden knocking means you are about to hit the car in front. Lift, or change lanes. The faster it knocks, the closer you are.",
        "To pass, wait for the spotter to say there is room on the left or right, then steer that way until you hear the lane click.",
        "Lapping. Some cars are slower, mostly the ones that start at the back. If you run up front you will catch them and go by a whole lap ahead. The spotter says lapped car when you reach one, and its driver moves over to give you room. Press N to hear who is next on the road and whether you are racing them for position.",
        "It works the other way too. If the spotter says someone is coming to lap you, hold your lane and let them go by. They will find a way around.",
        "Drafting. Tuck in close behind another car on a fast track and the wind noise drops. You go faster in there, and can swing out to pass.",
        "Yellow flag. When there is a wreck you hear four falling notes. Your speed is matched to the pace car, but you still steer. If the wreck is ahead, harsh double beeps show which side it is on, and the spotter tells you which lane is safe.",
        "Pit stops. Every race needs at least one. Your crew tells you when fuel is low. Press P to call your stop, and the beeps move you to the low lane. The growl tells you when to slow for pit road.",
        "On pit road you do not steer. Stay under the speed limit. Beeps get faster as you near your stall. Stop when they turn into one steady high tone. When the crew yells go, hold the gas.",
        "Before you stop, 1 picks fuel only, 2 picks two tires, 3 picks four tires, and 4 adds repairs. New tires hold the turns better. Fuel only is quickest.",
        "Pitting under a yellow flag costs far fewer places, because everyone else is going slowly.",
        "Manual transmission. Press Shift to shift up and Enter to shift down. Listen to the engine. Two quick high beeps mean it is time to shift up. If the engine sounds low and lazy, shift down. With an automatic, you can ignore this.",
        "Winning. The white flag means one lap to go, and the checkered flag ends the race.",
        "If it is too hard, open Settings. Full steering help makes the car follow the turns, so you only change lanes. Braking help slows you for turns, traffic and your pit stall.",
        "Good first steps: Practice, then Drive alone, at Daytona. Next try Pit stop practice. Then race on Rookie.",
    };
    public static readonly string[] Keys =
    {
        "Up arrow: gas", "Down arrow: brake", "Left and Right arrow: steer", "Shift: shift up, with a manual transmission", "Enter: shift down, with a manual transmission", "P: call a pit stop, or cancel it", "1: fuel only at the next stop. 2: two tires and fuel. 3: four tires and fuel. 4: add or remove repairs",
        "C: your position, lap, and whether you are on the lead lap", "S: speed and gear", "F: fuel and tires", "D: damage", "A: the car one place ahead of you. B: the car one place behind you", "N: the next car on the road in front of you, and whether it is a lap down", "T: lap times", "L: the top five", "W: where you are on the track, and the next turn", "Y: which flag is out", "G: steering beeps off, when off line, or always",
        "R: repeat the last message", "Space: quiet the voices, or skip the engine starting", "Escape: pause", "F1: read these keys",
    };
    public static readonly (string Name, string Sound, double Pan, double Pitch)[] Sounds =
    {
        ("Steer left, a little", "guide", -1, 1), ("Steer right, a lot", "guide", 1, 1.5), ("You are on line, if beeps are set to always", "online", 0, 1), ("Left turn coming, fast", "turn", -.95, 1.15), ("Left turn coming, slow and tight", "turn", -.95, .75), ("Right turn coming", "turn", .95, .9),
        ("Too fast. Slow down", "slow", 0, 1), ("About to hit the car in front", "knock", 0, 1.1), ("Wreck or stopped car, on the left", "hazard", -1, 1), ("Changed to the low lane", "lane", 0, .75), ("Changed to the middle lane", "lane", 0, 1.03), ("Changed to the high lane", "lane", 0, 1.31),
        ("Time to shift up", "shift_now", 0, 1), ("Shifting up", "shift_up", .1, 1), ("Shifting down", "shift_down", .1, 1), ("No more gears that way", "nogear", 0, 1), ("Grinding a gear, too fast to shift down", "grind", 0, 1),
        ("Green flag", "green", 0, 1), ("Yellow flag", "yellow", 0, 1), ("Restart coming", "ready", 0, 1), ("White or checkered flag", "flag", 0, 1), ("Entering pit road", "pit_in", 0, 1), ("Getting near your pit stall", "park", 0, 1), ("In your pit stall. Stop now", "park_in", 0, 1), ("Air wrench", "airgun", .7, 1), ("Jack", "jack", .7, 1), ("Fuel going in", "fuel", -.6, 1), ("Repairs", "hammer", .3, 1), ("Go", "pit_go", 0, 1), ("Leaving pit road", "pit_out", 0, 1),
        ("A light bump on the right", "bump", .9, 1), ("A hard crash", "crash", 0, 1), ("A wreck nearby", "crash_far", -.5, 1), ("Spinning out", "skid", 0, 1), ("Tire blowing out", "blowout", .4, 1), ("Out of gas", "sputter", 0, 1), ("Crowd", "cheer_big", 0, 1), ("Starting your engine", "start_engines", 0, 1),
    };
}
