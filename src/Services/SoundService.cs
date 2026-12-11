using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Dalamud.Game.Config;
using HitSpark.Models;
using HitSpark.Presets;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace HitSpark.Services;

/// <summary>
/// Plays the player's own sound files when categories of their combat text appear.
///
/// Files are decoded once, off the game thread, into memory at the mixer's format, so playing
/// one is only a matter of adding it to a mixer: no file access, decoding or thread per sound.
/// The output device is opened on the first sound and closed again after a quiet spell.
/// </summary>
public sealed class SoundService : IDisposable
{
    private const int SampleRate = 48000;
    private const int Channels = 2;
    private const int MaxVoices = 12;
    private const double MaxClipSeconds = 10;
    private const double IdleCloseSeconds = 20;

    public static readonly string[] Extensions = [".wav", ".mp3"];

    private sealed class Clip
    {
        public float[] Samples = [];
        public string? Error;
        public double Seconds => Samples.Length / (double)(SampleRate * Channels);
    }

    private readonly ConfigurationService configService;
    private readonly PresetService presets;
    private readonly object gate = new();
    private readonly Dictionary<string, Task<Clip>> clips = new(StringComparer.OrdinalIgnoreCase);
    private readonly Stopwatch clock = Stopwatch.StartNew();

    private IWavePlayer? output;
    private MixingSampleProvider? mixer;
    private double lastSound = double.NegativeInfinity;
    private double lastActive;
    private bool disposed;

    /// <summary>Sounds played this session.</summary>
    public long Played { get; private set; }

    /// <summary>Why the last attempt to open the audio device failed, or null.</summary>
    public string? DeviceError { get; private set; }

    public SoundService(ConfigurationService configService, PresetService presets)
    {
        this.configService = configService;
        this.presets = presets;
        if (Config.EnsureSoundProfiles()) configService.Save();
        Preload();
    }

    private Configuration Config => configService.Configuration;

    // ------------------------------------------------------------------
    // Profiles
    // ------------------------------------------------------------------

    public System.Collections.Generic.List<SoundProfile> Profiles => Config.SoundProfiles;

    public SoundProfile DefaultProfile
    {
        get
        {
            var profile = Config.SoundProfiles.Find(p => p.IsDefault);
            if (profile is not null) return profile;
            Config.EnsureSoundProfiles();
            return Config.SoundProfiles.Find(p => p.IsDefault)!;
        }
    }

    public SoundProfile? FindProfile(string? id) => id is null ? null : Config.SoundProfiles.Find(p => p.Id == id);

    /// <summary>
    /// The profile linked to a preset, or the default one. Presets already switch by content and
    /// by job, so the sounds follow them without links of their own.
    /// </summary>
    public SoundProfile ProfileFor(string presetId)
        => Config.PresetSoundProfiles.TryGetValue(presetId, out var id) && FindProfile(id) is { } linked ? linked : DefaultProfile;

    /// <summary>The profile that plays right now: the one of the preset in use.</summary>
    public SoundProfile ActiveProfile() => ProfileFor(presets.Active.Id);

    public SoundProfile CreateProfile(SoundProfile? from = null)
    {
        var profile = from?.Clone() ?? new SoundProfile();
        profile.Id = Guid.NewGuid().ToString("N");
        profile.Name = UniqueProfileName(from is null ? "New profile" : from.Name + " copy");
        Config.SoundProfiles.Add(profile);
        configService.Save();
        return profile;
    }

    public void RenameProfile(SoundProfile profile, string name)
    {
        name = name.Trim();
        if (name.Length == 0) return;
        profile.Name = name.Length > 40 ? name[..40] : name;
        configService.Save();
    }

    /// <summary>Deletes a profile; presets linked to it go back to the default.</summary>
    public void DeleteProfile(SoundProfile profile)
    {
        if (profile.IsDefault) return;
        Config.SoundProfiles.Remove(profile);
        foreach (var key in Config.PresetSoundProfiles.Where(r => r.Value == profile.Id).Select(r => r.Key).ToList())
            Config.PresetSoundProfiles.Remove(key);
        configService.Save();
    }

    /// <summary>Links a preset to a profile; null (or the default profile) unlinks it.</summary>
    public void LinkPreset(string presetId, SoundProfile? profile)
    {
        if (profile is null || profile.IsDefault)
            Config.PresetSoundProfiles.Remove(presetId);
        else
            Config.PresetSoundProfiles[presetId] = profile.Id;
        configService.Save();
    }

    private string UniqueProfileName(string name)
    {
        var baseName = name.Length > 34 ? name[..34] : name;
        var candidate = baseName;
        var n = 2;
        while (Config.SoundProfiles.Exists(p => string.Equals(p.Name, candidate, StringComparison.OrdinalIgnoreCase)))
            candidate = $"{baseName} {n++}";
        return candidate;
    }

    // ------------------------------------------------------------------
    // Playing
    // ------------------------------------------------------------------

    /// <summary>Whether the category has a sound that would play.</summary>
    public bool HasCue(Category category)
        => Config.SoundsEnabled && ActiveProfile().Sounds.TryGetValue(category, out var cue) && cue.Enabled && cue.FilePath.Length > 0;

    /// <summary>Plays the category's sound for one of your events, unless it played just now.</summary>
    public void OnEvent(Category category)
    {
        if (!Config.SoundsEnabled) return;
        if (!ActiveProfile().Sounds.TryGetValue(category, out var cue) || !cue.Enabled || cue.FilePath.Length == 0) return;

        var now = clock.Elapsed.TotalSeconds;
        if ((now - lastSound) * 1000.0 < Config.SoundMinIntervalMs) return;

        var volume = Math.Clamp(cue.Volume, 0f, 1f) * Math.Clamp(Config.SoundVolume, 0f, 1f);
        if (Config.SoundFollowGameVolume) volume *= GameSfxVolume();
        if (volume <= 0.001f) return;

        lastSound = now;
        Play(cue.FilePath, volume, 0.5);
    }

    /// <summary>Plays a file now at the given volume (the test button), following the game's volume when set.</summary>
    public void Test(SoundCue cue)
    {
        var volume = Math.Clamp(cue.Volume, 0f, 1f) * Math.Clamp(Config.SoundVolume, 0f, 1f);
        if (Config.SoundFollowGameVolume) volume *= GameSfxVolume();
        Play(cue.FilePath, volume, 5.0);
    }

    /// <summary>
    /// The state of a file for the settings: null when it's loaded and fine, otherwise why it
    /// can't play ("Loading...", "File not found", a decoder error).
    /// </summary>
    public string? Problem(string path, out double seconds)
    {
        seconds = 0;
        if (path.Length == 0) return null;

        var task = Load(path);
        if (!task.IsCompleted) return "Loading...";

        var clip = task.Result;
        seconds = clip.Seconds;
        return clip.Error;
    }

    /// <summary>Forgets a decoded file, so a changed file on disk is read again.</summary>
    public void Reload(string path)
    {
        lock (gate)
            clips.Remove(path);
        Load(path);
    }

    /// <summary>Decodes every configured file of every profile in the background, so the first crit doesn't wait.</summary>
    public void Preload()
    {
        foreach (var profile in Config.SoundProfiles)
        {
            foreach (var cue in profile.Sounds.Values)
            {
                if (cue.Enabled && cue.FilePath.Length > 0)
                    Load(cue.FilePath);
            }
        }
    }

    /// <summary>Called every frame: closes the audio device after a quiet spell.</summary>
    public void Update()
    {
        IWavePlayer? idle = null;
        lock (gate)
        {
            if (output is null || clock.Elapsed.TotalSeconds - lastActive < IdleCloseSeconds) return;
            if (mixer is not null && HasVoices(mixer)) return;

            idle = output;
            output = null;
            mixer = null;
        }

        // Stopping waits for the playback thread; keep that off the game thread.
        Task.Run(() => SafeDispose(idle));
    }

    private static bool HasVoices(MixingSampleProvider mixer)
    {
        foreach (var _ in mixer.MixerInputs) return true;
        return false;
    }

    /// <summary>The game's sound effects volume times its master volume, 0 when either is muted.</summary>
    public static float GameSfxVolume()
    {
        try
        {
            var gc = Plugin.GameConfig;
            if (gc.TryGet(SystemConfigOption.IsSndMaster, out bool masterMuted) && masterMuted) return 0f;
            if (gc.TryGet(SystemConfigOption.IsSndSe, out bool sfxMuted) && sfxMuted) return 0f;

            var master = gc.TryGet(SystemConfigOption.SoundMaster, out uint m) ? m / 100f : 1f;
            var sfx = gc.TryGet(SystemConfigOption.SoundSe, out uint s) ? s / 100f : 1f;
            return Math.Clamp(master, 0f, 1f) * Math.Clamp(sfx, 0f, 1f);
        }
        catch
        {
            return 1f;
        }
    }

    /// <summary>Plays a file; one still decoding plays when ready, unless that takes longer than <paramref name="maxWait"/> seconds.</summary>
    private void Play(string path, float volume, double maxWait)
    {
        if (disposed || path.Length == 0) return;

        var task = Load(path);
        if (task.IsCompletedSuccessfully)
        {
            Start(task.Result, volume);
            return;
        }

        // Still decoding (a file picked a moment ago): play it as soon as it's ready, if still timely.
        var requested = clock.Elapsed.TotalSeconds;
        task.ContinueWith(t =>
        {
            if (t.IsCompletedSuccessfully && clock.Elapsed.TotalSeconds - requested < maxWait)
                Start(t.Result, volume);
        }, TaskScheduler.Default);
    }

    private void Start(Clip clip, float volume)
    {
        if (clip.Error is not null || clip.Samples.Length == 0) return;

        lock (gate)
        {
            if (disposed) return;
            var mix = EnsureOutput();
            if (mix is null) return;

            // A burst of sounds beyond the voice cap is dropped rather than turning into noise.
            var voices = 0;
            foreach (var _ in mix.MixerInputs) voices++;
            if (voices >= MaxVoices) return;

            mix.AddMixerInput(new Voice(clip.Samples, volume));
            lastActive = clock.Elapsed.TotalSeconds;
            Played++;
        }
    }

    /// <summary>The mixer feeding an open device, opening one if needed. Null when no device works.</summary>
    private MixingSampleProvider? EnsureOutput()
    {
        if (output is not null && mixer is not null) return mixer;

        var mix = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, Channels)) { ReadFully = true };
        IWavePlayer? device = null;
        try
        {
            device = new WasapiOut(AudioClientShareMode.Shared, true, 60);
            device.Init(new SampleToWaveProvider(mix));
        }
        catch (Exception ex)
        {
            // WASAPI can be missing or refuse the format (older systems, Wine): DirectSound is the fallback.
            Plugin.Log.Debug(ex, "WASAPI output unavailable, trying DirectSound");
            SafeDispose(device);
            device = null;
            try
            {
                device = new DirectSoundOut(60);
                device.Init(new SampleToWaveProvider(mix));
            }
            catch (Exception ex2)
            {
                SafeDispose(device);
                DeviceError = ex2.Message;
                Plugin.Log.Warning(ex2, "No audio output available for HitSpark sounds");
                return null;
            }
        }

        device.PlaybackStopped += OnPlaybackStopped;
        device.Play();
        output = device;
        mixer = mix;
        DeviceError = null;
        lastActive = clock.Elapsed.TotalSeconds;
        return mix;
    }

    /// <summary>The device went away (headset unplugged, default device changed): reopen on the next sound.</summary>
    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        lock (gate)
        {
            if (!ReferenceEquals(sender, output)) return;
            output = null;
            mixer = null;
        }

        if (e.Exception is not null)
            Plugin.Log.Info("Audio device stopped ({Reason}); HitSpark reopens it on the next sound", e.Exception.Message);
        Task.Run(() => SafeDispose(sender as IWavePlayer));
    }

    private Task<Clip> Load(string path)
    {
        lock (gate)
        {
            if (clips.TryGetValue(path, out var task)) return task;
            task = Task.Run(() => Decode(path));
            clips[path] = task;
            return task;
        }
    }

    private static Clip Decode(string path)
    {
        try
        {
            if (!File.Exists(path)) return new Clip { Error = "File not found" };

            using var reader = Open(path);
            ISampleProvider source = reader.ToSampleProvider();

            if (source.WaveFormat.Channels == 1)
                source = new MonoToStereoSampleProvider(source);
            else if (source.WaveFormat.Channels != 2)
                return new Clip { Error = $"{source.WaveFormat.Channels} channels: use a mono or stereo file" };

            if (source.WaveFormat.SampleRate != SampleRate)
                source = new WdlResamplingSampleProvider(source, SampleRate);

            var max = (int)(MaxClipSeconds * SampleRate * Channels);
            var samples = new List<float>(Math.Min(max, SampleRate * Channels));
            var buffer = new float[SampleRate * Channels / 10];
            int read;
            while (samples.Count < max && (read = source.Read(buffer, 0, buffer.Length)) > 0)
            {
                for (var i = 0; i < read && samples.Count < max; i++)
                    samples.Add(buffer[i]);
            }

            if (samples.Count == 0) return new Clip { Error = "The file has no sound in it" };
            return new Clip { Samples = samples.ToArray() };
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "Couldn't read sound file {Path}", path);
            return new Clip { Error = $"Can't play this file: {ex.Message}" };
        }
    }

    /// <summary>
    /// WAV through NAudio's own reader, which works everywhere (Wine included); anything else, or a
    /// compressed WAV it can't read, through Windows Media Foundation.
    /// </summary>
    private static WaveStream Open(string path)
    {
        if (path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
        {
            WaveFileReader? wav = null;
            try
            {
                wav = new WaveFileReader(path);
                if (wav.WaveFormat.Encoding is WaveFormatEncoding.Pcm or WaveFormatEncoding.IeeeFloat or WaveFormatEncoding.Extensible)
                    return wav;
            }
            catch
            {
                // Fall through to Media Foundation.
            }

            wav?.Dispose();
        }

        return new MediaFoundationReader(path);
    }

    private static void SafeDispose(IWavePlayer? player)
    {
        if (player is null) return;
        try
        {
            player.Stop();
            player.Dispose();
        }
        catch (Exception ex)
        {
            Plugin.Log.Debug(ex, "Error closing the audio device");
        }
    }

    public void Dispose()
    {
        IWavePlayer? device;
        lock (gate)
        {
            disposed = true;
            device = output;
            output = null;
            mixer = null;
            clips.Clear();
        }

        SafeDispose(device);
    }

    /// <summary>One playing sound: reads the decoded samples once, at its own volume.</summary>
    private sealed class Voice : ISampleProvider
    {
        private readonly float[] samples;
        private readonly float volume;
        private int position;

        public Voice(float[] samples, float volume)
        {
            this.samples = samples;
            this.volume = volume;
        }

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, Channels);

        public int Read(float[] buffer, int offset, int count)
        {
            var n = Math.Min(count, samples.Length - position);
            for (var i = 0; i < n; i++)
                buffer[offset + i] = samples[position + i] * volume;
            position += n;
            return n;
        }
    }
}
