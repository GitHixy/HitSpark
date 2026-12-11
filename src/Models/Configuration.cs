using System;
using System.Collections.Generic;

namespace HitSpark.Models;

public enum ReducedMotionMode
{
    /// <summary>Follow Dalamud's reduced motion setting.</summary>
    Auto,
    On,
    Off,
}

public enum ColorVision
{
    /// <summary>Colours as the preset defines them.</summary>
    Normal,
    /// <summary>Red-weak or red-blind.</summary>
    Protanopia,
    /// <summary>Green-weak or green-blind, the most common.</summary>
    Deuteranopia,
    /// <summary>Blue-yellow.</summary>
    Tritanopia,
}

/// <summary>
/// Configuration settings for the HitSpark plugin
/// </summary>
[Serializable]
public class Configuration
{
    public int Version { get; set; } = 1;

    // Presets
    public string ActivePresetId { get; set; } = "builtin.heroic";
    public List<Preset> UserPresets { get; set; } = new();

    /// <summary>Switch to the preset set for the content you're in, instead of always <see cref="ActivePresetId"/>.</summary>
    public bool ContentPresetsEnabled { get; set; }
    /// <summary>Preset id per kind of content. A missing kind uses <see cref="ActivePresetId"/>.</summary>
    public Dictionary<ContentKind, string> ContentPresets { get; set; } = new();

    /// <summary>Switch to the preset set for your job. A preset set for the content you're in still wins.</summary>
    public bool JobPresetsEnabled { get; set; }
    /// <summary>Preset id per job (ClassJob row; a base class counts as its job).</summary>
    public Dictionary<uint, string> JobPresets { get; set; } = new();

    // Global look
    /// <summary>Multiplies every size and distance, on top of the preset.</summary>
    public float GlobalScale { get; set; } = 1f;
    public float GlobalOpacity { get; set; } = 1f;
    public ReducedMotionMode ReducedMotion { get; set; } = ReducedMotionMode.Auto;

    /// <summary>Colour vision deficiency to correct every preset's colours for.</summary>
    public ColorVision ColorVision { get; set; } = ColorVision.Normal;
    /// <summary>How strongly colours are corrected, 0 to 1.</summary>
    public float ColorAssistStrength { get; set; } = 1f;

    /// <summary>
    /// The font behind the "Custom" choice, as picked in Dalamud's font chooser. Stored as the
    /// chooser's own JSON (see FontService.EncodeCustomFont); empty when nothing was picked.
    /// </summary>
    public string CustomFont { get; set; } = string.Empty;

    // Other players' numbers (pop-up text the game shows for party members and others)
    public bool ShowParty { get; set; } = true;
    public bool ShowOthers { get; set; } = true;
    /// <summary>Size of party members' numbers relative to your own.</summary>
    public float PartyScale { get; set; } = 0.85f;
    /// <summary>Size of everyone else's numbers relative to your own.</summary>
    public float OthersScale { get; set; } = 0.75f;
    /// <summary>
    /// Numbers that don't involve you are dropped when they happen farther than this from you,
    /// in yalms. 0 means no limit.
    /// </summary>
    public float MaxDistance { get; set; } = 50f;

    // Behaviour
    /// <summary>Hard cap on numbers alive at once. Oldest, least important ones make room.</summary>
    public int MaxLiveNumbers { get; set; } = 160;
    /// <summary>User-requested kill switch: hand every category back to the game.</summary>
    public bool NativeMode { get; set; }
    /// <summary>Numbers pass under the game's windows and HUD instead of over them.</summary>
    public bool BelowGameUi { get; set; }

    // Multi-hit
    /// <summary>Split configured actions' damage into several hits.</summary>
    public bool MultiHitEnabled { get; set; } = true;
    public List<MultiHitGroup> MultiHitGroups { get; set; } = new();
    /// <summary>Split hits keep the style's colour (damage type or fixed) instead of the colours set in the groups.</summary>
    public bool MultiHitUniformColor { get; set; }

    // Positionals
    /// <summary>Whether a positional shows as its own text, as a colour on the damage number, or both.</summary>
    public PositionalDisplay PositionalDisplay { get; set; } = PositionalDisplay.Text;

    // Sounds
    public bool SoundsEnabled { get; set; } = true;
    /// <summary>Volume of every HitSpark sound, 0 to 1.</summary>
    public float SoundVolume { get; set; } = 0.8f;
    /// <summary>Scale with the game's master and sound effects volume, and stay silent when either is muted.</summary>
    public bool SoundFollowGameVolume { get; set; } = true;
    /// <summary>List every category on the Sounds page, not only the ones that usually get a sound.</summary>
    public bool SoundShowAllCategories { get; set; }
    /// <summary>Shortest gap between two sounds, so an AoE crit on ten enemies plays once.</summary>
    public int SoundMinIntervalMs { get; set; } = 120;
    /// <summary>Sound profiles. The one with <see cref="SoundProfile.DefaultId"/> always exists.</summary>
    public List<SoundProfile> SoundProfiles { get; set; } = new();
    /// <summary>Sound profile id per preset id. A preset without one uses the default profile.</summary>
    public Dictionary<string, string> PresetSoundProfiles { get; set; } = new();

    /// <summary>Sounds of 0.8.0 test builds, before profiles: read once into the default profile, never written.</summary>
    public Dictionary<Category, SoundCue>? Sounds { get; set; }
    public bool ShouldSerializeSounds() => false;

    /// <summary>Makes sure the default sound profile exists. Returns true when something changed.</summary>
    public bool EnsureSoundProfiles()
    {
        SoundProfiles ??= new();
        PresetSoundProfiles ??= new();

        var changed = false;
        if (!SoundProfiles.Exists(p => p.IsDefault))
        {
            SoundProfiles.Insert(0, new SoundProfile { Id = SoundProfile.DefaultId, Name = "Default" });
            changed = true;
        }

        if (Sounds is { Count: > 0 })
        {
            var target = SoundProfiles.Find(p => p.IsDefault)!;
            foreach (var (category, cue) in Sounds)
                target.Sounds.TryAdd(category, cue);
            changed = true;
        }

        Sounds = null;
        return changed;
    }

    // Diagnostics
    /// <summary>Write every captured event to the Diagnostics log.</summary>
    public bool LogEvents { get; set; }

    // Release notes
    /// <summary>Last plugin version whose changelog the user dismissed.</summary>
    public string LastSeenVersion { get; set; } = string.Empty;

    /// <summary>Whether numbers involving this group are shown at all.</summary>
    public bool Allows(Involvement involvement) => involvement switch
    {
        Involvement.Party => ShowParty,
        Involvement.Others => ShowOthers,
        _ => true,
    };

    /// <summary>Size multiplier for numbers involving this group.</summary>
    public float ScaleFor(Involvement involvement) => involvement switch
    {
        Involvement.Party => Math.Clamp(PartyScale, 0.3f, 1.5f),
        Involvement.Others => Math.Clamp(OthersScale, 0.3f, 1.5f),
        _ => 1f,
    };
}
