using NAudio.Wave; using NAudio.Wave.SampleProviders; using RacingByEar.Audio; using RacingByEar.Game;
/// <summary>Checks the bytes the sound card is really handed. It reuses one buffer, so anything not overwritten plays again and again.</summary>
static class CardTest
{
    public static void Run(Action<bool, string> check)
    {
        foreach (bool talk in new[] { false, true })
        {
            var m = new Mixer(); m.Live.State = new LiveState { Engine = true, Rpm = 7800, Throttle = 1, Speed = 85 }; var card = new SampleToWaveProvider(m); var b = new byte[441 * 8 * 3];
            double Peak() { double p = 0; for (int i = 0; i < b.Length; i += 4) p = Math.Max(p, Math.Abs(BitConverter.ToSingle(b, i))); return p; }
            for (int i = 0; i < 40; i++) card.Read(b, 0, b.Length); double driving = Peak(); m.Paused = true; m.MenuTalk = talk; card.Read(b, 0, b.Length); double paused = Peak(); check(driving > .05 && paused == 0, $"the sound card gets silence when paused{(talk ? " with the menu voice on" : "")}: {driving:0.000} driving, {paused:0.000} paused");
        }
    }
}
