using System;
using System.Collections.Generic;

namespace HitSpark.Models;

/// <summary>A sound played when one category of your combat text appears.</summary>
[Serializable]
public class SoundCue
{
    public bool Enabled { get; set; } = true;

    /// <summary>Full path of a WAV or MP3 file on this computer.</summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>This sound's own volume, 0 to 1, on top of the global one.</summary>
    public float Volume { get; set; } = 1f;

    public SoundCue Clone() => (SoundCue)MemberwiseClone();
}

/// <summary>
/// A named set of sounds, one per category. The one that plays is the one linked to the preset
/// in use, else the default profile (see <see cref="Services.SoundService"/>).
/// </summary>
[Serializable]
public class SoundProfile
{
    public const string DefaultId = "default";

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Default";
    public Dictionary<Category, SoundCue> Sounds { get; set; } = new();

    public bool IsDefault => Id == DefaultId;

    public SoundProfile Clone()
    {
        var copy = (SoundProfile)MemberwiseClone();
        copy.Sounds = new Dictionary<Category, SoundCue>();
        foreach (var (category, cue) in Sounds)
            copy.Sounds[category] = cue.Clone();
        return copy;
    }
}

/// <summary>How a positional you landed or missed shows up.</summary>
public enum PositionalDisplay
{
    /// <summary>A separate "Rear" / "Flank" text next to the damage.</summary>
    Text,
    /// <summary>The damage number itself takes the positional's colour.</summary>
    Color,
    /// <summary>Both.</summary>
    Both,
}
