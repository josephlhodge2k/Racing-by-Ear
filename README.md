# Racing by Ear

A live 1991 stock car racing game for blind players on Windows, in the spirit of the old DOS racing games. You drive in real time, entirely by sound, against 21 other drivers. Stereo headphones are strongly recommended.

**[Download the latest version](https://github.com/josephlhodge2k/Racing-by-Ear/releases/latest)**, then open `RacingByEar.exe`. It is one file and needs nothing installed. If Windows warns about an unrecognized program, choose More info, then Run anyway.

## Start here

1. Choose **Practice**, then **Drive alone**, then **Daytona**. You never need the brake there.
2. Hold **Up arrow**. **Steer toward the beeps.** No beeps means you are on line.
3. The rushing sound in your right ear is the wall. It swells just before a curve. Turn left until it eases.
4. Try **Pit stop practice**, then **Race** on Rookie.

If it is too hard, set **Steering help** to full: the car follows the turns and you only change lanes. **Braking help** slows you for turns, traffic and your pit stall.

## Keys

| Key | What it does |
|---|---|
| Up / Down | Gas / brake |
| Left / Right | Steer |
| Shift / Enter | Shift up / shift down, with a manual transmission |
| P | Call or cancel a pit stop |
| 1, 2, 3, 4 | Fuel only, two tires, four tires, add repairs |
| C, S, F, D | Position and lap, speed and gear, fuel and tires, damage |
| A / B | Car one place ahead / behind |
| N | Next car on the road, and whether it is a lap down |
| T, L, W, Y | Lap times, top five, where am I, which flag |
| G | Steering beeps off, when off line, or always |
| R / Space | Repeat / quiet the voices, or skip the engine start |
| Escape / F1 | Pause / keys |

## What you are listening for

- **Beeps** in one ear: steer that way. Faster and higher means more.
- **The wall**, right ear: louder and brighter as it gets closer.
- **Horn notes** on one side: a turn that way is coming. Lower means slower.
- **Growl**: too fast for what is ahead. **Knocking**: about to hit the car in front.
- **Harsh double beeps**: a wrecked car, on that side.
- **A click**: you changed lanes, low, middle or high by its pitch.
- **Engines**: every car is where you hear it. Clear is ahead, muffled is behind.

## Racing

- 22 drivers of 1991 and ten tracks: Daytona, Talladega, Charlotte, Atlanta, Michigan, Darlington, Bristol, Martinsville, and the Sears Point and Watkins Glen road courses.
- Every race needs at least one pit stop, and longer ones need more. Short races use a smaller tank to make that so.
- Slower cars run toward the back, so you can catch and lap them, and be lapped. They move over for you, and the spotter calls them. Settings has how many.
- Yellow flags come from wrecks, including yours. The pace car matches your speed while you steer. Pitting under yellow costs the fewest places.
- Races from about 5 minutes up to the full distance. Drafting, tire wear, damage, qualifying, gearing and spoiler settings.
- A ten race season with the points system of the time, saved after every race.

All 22 cars are equal in your hands. The other drivers' speed comes from rough ratings of their 1991 form. Track sizes and banking are close to the real ones; the road courses are approximate.

## Sounds

Every sound is made by the program, including the V8 engines, which are built pulse by pulse from a real firing order. To use recordings instead, put WAV files in `Documents\Racing by Ear\sounds`, named after the sound, such as `crash.wav`, or `start_engines.wav` for the engine firing up before a race (up to 15 seconds). A steady engine loop recorded near 7000 rpm goes in as `engine_7000.wav`, and every engine will follow it.

## Screen readers

Menus are ordinary Windows lists, so NVDA and JAWS read them in your own voice. On the track the game uses its own spotter and crew chief voices, because a screen reader stops talking every time you press a key.

While you drive, the driving keys go straight to the car, so you can hold them down with JAWS, NVDA or anything else running. This happens only while the game is the window in front. In menus, and with Insert, Caps Lock, Control, Alt or Windows held, keys reach your screen reader as usual.

While you drive, the game switches off the Windows shortcut that offers Sticky Keys after five taps of Shift, and puts it back afterward.

## Building and testing

`build.bat` makes `dist\RacingByEar.exe`. It needs the .NET 8 SDK. `dotnet run -c Release --project tests` drives every track by the beeps alone, runs whole races and measures the sound. Add `-- ui menus`, `-- ui race` or `-- ui season` to drive the real screens.

To publish a new version, update `RELEASE-NOTES.md` and push a tag such as `v1.0.1`. GitHub builds, checks and posts it.

## Notes

This is an unofficial fan project, not connected with NASCAR, any driver, team, track or manufacturer. Check on naming rights before selling or widely distributing it.
