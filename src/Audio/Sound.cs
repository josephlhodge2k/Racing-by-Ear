using System.Collections.Concurrent;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using RacingByEar.Data;
using RacingByEar.Game;
using NAudio.CoreAudioApi;
using NAudio.Wave;
namespace RacingByEar.Audio;

/// <summary>Sounds plus the voices. Speech is rendered to memory with the Windows voices and played through the same
/// mixer, so the engines can drop under it and a stale call is never spoken.</summary>
public sealed class Sound : IRaceAudio, IDisposable
{
    private sealed record Line(string Text, Say Kind, long Born, int Gen);
    private readonly Mixer _mix = new(); private readonly ConcurrentDictionary<string, float[]> _s = new(); private readonly Settings _set; private IWavePlayer? _out;
    private readonly LinkedList<Line> _q = new(); private readonly object _k = new(); private readonly AutoResetEvent _wake = new(false); private readonly Thread _talker; private volatile bool _quit, _busy; private int _gen; private Say _playing;
    private SpeechSynthesizer? _voice; private readonly Dictionary<string, float[]> _cache = new();
    public string? Problem { get; private set; } public string? Trouble { get; private set; } public int Spoken { get; private set; } public string Last { get; private set; } = "";
    public readonly ManualResetEventSlim Ready = new(false); public List<string> Voices { get; } = new(); public LiveState Live { get; } = new();

    public Sound(Settings set, bool device = true)
    {
        _set = set; ApplyVolumes(); _talker = new Thread(Talker) { IsBackground = true, Name = "Voices" }; _talker.SetApartmentState(ApartmentState.MTA);
        try { _voice = new SpeechSynthesizer(); foreach (var v in _voice.GetInstalledVoices()) if (v.Enabled) Voices.Add(v.VoiceInfo.Name); } catch { _voice = null; }
        if (Voices.Count == 0) { _voice = null; Problem = "No Windows text to speech voice was found, so the spotter will be silent."; }
        if (device) OpenDevice(); _talker.Start();
        Task.Run(() =>
        {
            try { foreach (var (n, d) in Synth.BuildAll()) _s[n] = d; LoadOwn(); _mix.Live.Crowd = _s["crowd"]; } catch (Exception e) { Problem = "Some sounds could not be created. " + e.Message; } finally { Ready.Set(); }
        });
    }
    private void OpenDevice()
    {
        try { var w = new WasapiOut(AudioClientShareMode.Shared, true, 30); w.Init(_mix); _out = w; }
        catch { try { var w = new WaveOutEvent { DesiredLatency = 90 }; w.Init(_mix); _out = w; } catch { Problem = "No sound device could be opened."; return; } }
        // carry on if headphones are unplugged or the default device changes
        _out.PlaybackStopped += (_, _) => { if (_quit) return; Task.Delay(600).ContinueWith(_ => { if (_quit) return; try { _out?.Dispose(); } catch { } OpenDevice(); }); }; _out.Play();
    }
    public void ApplyVolumes()
    {
        _mix.Vol[0] = _set.EffectsVolume / 10.0; _mix.Vol[1] = _set.CueVolume / 10.0 * 1.1; _mix.Vol[2] = _set.VoiceVolume / 10.0 * 1.25; var l = _mix.Live; l.EngineVol = _set.EngineVolume / 10.0; l.TrafficVol = _set.TrafficVolume / 10.0; l.WallVol = _set.WallVolume / 10.0; l.EffectsVol = _set.EffectsVolume / 10.0;
    }
    public void ClearVoiceCache() { lock (_cache) _cache.Clear(); }

    /// <summary>Your own WAV files replace the built in sounds. A loop named engine_7000.wav, a steady engine recorded near 7000 rpm, replaces the engine.</summary>
    private void LoadOwn()
    {
        string dir = Path.Combine(Store.Folder, "sounds"); if (!Directory.Exists(dir)) return;
        foreach (var f in Directory.GetFiles(dir, "*.wav"))
            try
            {
                using var rd = new AudioFileReader(f); var mono = rd.WaveFormat.Channels == 1 ? rd : rd.ToMono(); var rs = new NAudio.Wave.SampleProviders.WdlResamplingSampleProvider(mono, Synth.Rate);
                var l = new List<float>(); var b = new float[8192]; int n; while ((n = rs.Read(b, 0, b.Length)) > 0) l.AddRange(b.Take(n)); if (l.Count == 0) continue; string name = Path.GetFileNameWithoutExtension(f).ToLowerInvariant();
                if (name.StartsWith("engine_") && int.TryParse(name[7..], out int rpm) && rpm > 500) { _mix.Live.RecordingRpm = rpm; _mix.Live.Recording = l.ToArray(); } else _s[name] = l.ToArray();
            }
            catch { }
    }
    public IEnumerable<string> Names => _s.Keys; public float[]? Data(string n) => _s.TryGetValue(n, out var d) ? d : null;

    // ------------------------------------------------------------------ effects
    private static readonly HashSet<string> Cue = new() { "guide", "online", "lane", "turn", "slow", "shift_now", "hazard", "knock", "park", "park_in" };
    public void Play(string name, double pan = 0, double gain = 1, double pitch = 1) { if (_s.TryGetValue(name, out var d)) _mix.Play(d, pan, gain * (Cue.Contains(name) ? .8 : 1), pitch, 1, Cue.Contains(name) ? Bus.Cues : Bus.Effects); }
    public bool OnTrack { set { _mix.Live.State = value ? Live : null; } }
    public bool Paused { set { _mix.MenuTalk = false; _mix.Paused = value; } }
    public bool MenuTalk { set => _mix.MenuTalk = value; }
    /// <summary>How long a sound lasts, in seconds.</summary>
    public double Length(string name) => Data(name) is { } d ? d.Length / (double)Synth.Rate : 0;
    public void StopSounds() { _mix.StopBus(Bus.Effects); _mix.StopBus(Bus.Cues); }

    // ------------------------------------------------------------------ voices
    public bool Talking { get { lock (_k) return _q.Count > 0 || _busy || _mix.Remaining(Bus.Voice) > .02; } }
    public void Say(string text, Say kind)
    {
        if (string.IsNullOrWhiteSpace(text)) return; bool urgent = kind is Game.Say.Spotter or Game.Say.Info;
        lock (_k)
        {   // the newest call wins; an old one is worse than silence
            if (urgent) { for (var n = _q.First; n != null;) { var x = n.Next; if (n.Value.Kind == kind) _q.Remove(n); n = x; } if (_playing == kind || _playing == Game.Say.Booth || kind == Game.Say.Info) _mix.StopBus(Bus.Voice); }
            var line = new Line(text, kind, Environment.TickCount64, _gen); if (urgent) _q.AddFirst(line); else { while (_q.Count > 3) _q.RemoveFirst(); _q.AddLast(line); }
        }
        if (kind != Game.Say.Spotter || text.Length > 14) Last = text; _wake.Set();
    }
    public void Hush() { lock (_k) { _q.Clear(); _gen++; } _mix.StopBus(Bus.Voice); }
    /// <summary>Gets the spotter's most common calls ready, so they come out instantly.</summary>
    public void Rehearse()
    {
        Task.Run(() => { foreach (var t in new[] { "Car left.", "Car right.", "Clear.", "Clear left.", "Clear right.", "Three wide, you're in the middle.", "Wreck ahead! Go low!", "Wreck ahead! Go high!", "Wreck ahead! Go middle!", "Wreck ahead! Hold your lane!", "Turn 1.", "Turn 3.", "Green flag! Go, go, go!", "Green flag! Green, green, green!" }) { if (_quit) return; try { Get(new Line(t, Game.Say.Spotter, 0, 0)); } catch { return; } } });
    }

    private void Talker()
    {
        while (!_quit)
        {
            Line? l = null; lock (_k) { double rem = _mix.Remaining(Bus.Voice); if (_q.Count > 0 && rem < .03) { l = _q.First!.Value; _q.RemoveFirst(); _busy = true; } }
            if (l == null) { _wake.WaitOne(_q.Count > 0 ? 10 : 200); continue; }
            try
            {
                long age = Environment.TickCount64 - l.Born; if (l.Kind == Game.Say.Spotter && age > 2200 || l.Kind == Game.Say.Crew && age > 12000) continue; var d = Get(l); if (d.Length > 0) Spoken++;
                if (l.Gen == _gen && d.Length > 0) { _playing = l.Kind; _mix.Play(d, 0, 1, 1, 1, Bus.Voice); }
            }
            catch (Exception e) { Problem = "The voices could not speak. " + e.Message; Trouble = e.ToString(); }
            finally { _busy = false; }
        }
    }
    private float[] Get(Line l)
    {
        string key = (int)l.Kind + l.Text; lock (_cache) if (_cache.TryGetValue(key, out var c)) return c; if (_voice == null) return Array.Empty<float>();
        string crew = _set.CrewVoice != "" && Voices.Contains(_set.CrewVoice) ? _set.CrewVoice : Voices.FirstOrDefault(v => v != Main) ?? Main; int rate = Math.Clamp(_set.VoiceRate + (l.Kind == Game.Say.Spotter ? 1 : l.Kind == Game.Say.Booth ? -2 : 0), -5, 10);
        var d = Synth.Norm(Trim(Up(Render(l.Text, l.Kind == Game.Say.Crew ? crew : Main, rate))), .85); if (_set.Radio && l.Kind is Game.Say.Crew or Game.Say.Spotter && _set.Radio) d = Radio(d);
        lock (_cache) { if (_cache.Count > 600) _cache.Clear(); _cache[key] = d; } return d;
    }
    private string Main => _set.MainVoice != "" && Voices.Contains(_set.MainVoice) ? _set.MainVoice : Voices.FirstOrDefault() ?? "";
    private float[] Render(string text, string voice, int rate)
    {
        lock (_voice!)
        {
            using var ms = new MemoryStream(); if (voice != "" && _voice.Voice.Name != voice) _voice.SelectVoice(voice); _voice.Rate = rate; _voice.SetOutputToAudioStream(ms, new SpeechAudioFormatInfo(22050, AudioBitsPerSample.Sixteen, AudioChannel.Mono)); _voice.Speak(text); _voice.SetOutputToNull();
            var b = ms.ToArray(); var f = new float[b.Length / 2]; for (int i = 0; i < f.Length; i++) f[i] = BitConverter.ToInt16(b, i * 2) / 32768f; return f;
        }
    }
    /// <summary>A two way radio: no deep bass or top end, a little crunch, and a click at each end.</summary>
    private float[] Radio(float[] d)
    {
        double lo = 0, a = 0, b = 0; var o = new float[d.Length + 1200]; for (int i = 0; i < d.Length; i++) { lo += (d[i] - lo) * .045; double x = d[i] - lo; a += (x - a) * .5; b += (a - b) * .5; o[i] = (float)Math.Tanh(b * 2.2); }
        if (Data("radio_on") is { } click) for (int i = 0; i < click.Length; i++) { if (i < o.Length) o[i] += click[i] * .5f; int e = o.Length - click.Length + i; if (e >= 0) o[e] += click[i] * .4f; } return Synth.Norm(o, .85);
    }
    private static float[] Up(float[] d) { var o = new float[d.Length * 2]; for (int i = 0; i < o.Length; i++) { int k = i / 2; o[i] = i % 2 == 0 || k + 1 >= d.Length ? d[k] : (d[k] + d[k + 1]) / 2; } return o; }
    private static float[] Trim(float[] d) { int a = 0, b = d.Length - 1; while (a < b && Math.Abs(d[a]) < .006) a++; while (b > a && Math.Abs(d[b]) < .006) b--; return d.Length == 0 ? d : d[Math.Max(0, a - 150)..Math.Min(d.Length, b + 700)]; }
    /// <summary>For tests: mixes without a sound card.</summary>
    public float[] Pull(double sec) { var b = new float[(int)(sec * Synth.Rate) * 2]; _mix.Read(b, 0, b.Length); return b; }
    public void Dispose() { _quit = true; _wake.Set(); try { _out?.Stop(); _out?.Dispose(); } catch { } }
}
