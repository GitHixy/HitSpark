using System;
using System.Collections.Generic;
using System.Linq;

namespace HitSpark.UI;

/// <summary>What a single release note is about, which drives its colour and tag.</summary>
public enum NoteKind
{
    Added,
    Changed,
    Improved,
    Fixed,
    Removed,
}

/// <summary>One line in a release's notes.</summary>
public readonly record struct Note(NoteKind Kind, string Text);

/// <summary>One published version and everything that went into it.</summary>
public readonly record struct Release(string Version, string Headline, Note[] Notes);

/// <summary>
/// The release notes shown after an update. Newest first - add a new entry at the top
/// whenever the assembly version in HitSpark.csproj changes.
/// </summary>
public static class Changelog
{
    public static readonly Release[] Releases =
    [
        new("0.8.0", "Hear your crits",
        [
            new(NoteKind.Added, "Sounds (new Settings page): pick your own WAV or MP3 file for any category of your combat text, "
                                + "like crits, direct hits, crit heals or positionals you land or miss. Each has its own volume, "
                                + "they can follow the game's volume, and a minimum gap stops area attacks from spamming them. "
                                + "Group them in profiles and pick the profile each preset plays with the speaker button in Presets."),
            new(NoteKind.Added, "A preset for each job (Presets, By job): HitSpark switches when you change job. "
                                + "A preset set for the content you're in still wins."),
            new(NoteKind.Added, "Positionals can colour the damage number instead of adding \"Rear\" / \"Flank\" text, or both "
                                + "(Settings, General, Positionals). The colour is the one of the \"Positionals landed\" or \"missed\" style."),
            new(NoteKind.Added, "Multi-hit: turn on Merge for an action and its hits add up into one number in one place, changing "
                                + "colour with each hit, until the total replaces it. \"Uniform colour\" keeps every hit in its style's colour."),
        ]),
        new("0.7.0", "Yours and theirs",
        [
            new(NoteKind.Added, "Buffs and debuffs on you and on others now have separate styles: \"Buffs gained (others)\", "
                                + "\"Debuffs gained (others)\" and their \"lost\" versions cover the debuffs you put on enemies "
                                + "and the buffs on your party, apart from the ones on you. They start out looking exactly like "
                                + "before (your presets included) until you change them."),
            new(NoteKind.Added, "Text alignment (Text tab, Alignment): put the left or right edge of the text on its anchor "
                                + "instead of the centre, so a scrolling column lines its numbers up on one side."),
            new(NoteKind.Added, "A preset for each kind of content (Presets, By content): pick different presets for dungeons, "
                                + "trials, raids, deep dungeons, field operations, PvP, other duties and the overworld. "
                                + "HitSpark switches on its own as you enter and leave them."),
        ]),
        new("0.6.3", "The right Phantom EXP",
        [
            new(NoteKind.Fixed, "Phantom EXP in the Occult Crescent showed a small, wrong number instead of the EXP your phantom job actually gained."),
        ]),
        new("0.6.2", "Omnidirectional enemies",
        [
            new(NoteKind.Fixed, "Positionals on enemies that can be hit from any side (no arrow on their target ring, like many "
                                + "Bozja mobs and bosses at the edge of their arena) showed \"missed\" even though the game gave you "
                                + "the bonus. They now always count as landed, just like with True North."),
        ]),
        new("0.6.1", "The right EXP",
        [
            new(NoteKind.Fixed, "Experience showed a small, wrong number (like \"29 EXP\") instead of the EXP you actually gained."),
        ]),
        new("0.6.0", "Your own font",
        [
            new(NoteKind.Added, "Custom font: pick \"Custom (your choice)\" as the font of a number or caption, then \"Choose…\" "
                                + "to open Dalamud's font chooser with the game's, Dalamud's and your installed Windows fonts. "
                                + "To use a font of your own, install it in Windows first. The choice is kept in your settings, "
                                + "so it applies to every preset that uses Custom."),
        ]),
        new("0.5.0", "Auto-attacks, apart",
        [
            new(NoteKind.Added, "Auto-attack critical hits, direct hits and critical direct hits now have their own styles, so they "
                                + "can look different from the crits and direct hits of your abilities. They start out looking "
                                + "exactly like before (your presets included) until you change them. Pet attacks count as auto-attacks."),
            new(NoteKind.Added, "Caption font: the label or action name can use a different font from the number (Text tab, under "
                                + "the caption settings). It stays the same as the number unless you pick one."),
            new(NoteKind.Changed, "Game Default now writes action names in the interface font under its serif numbers, like the game does."),
        ]),
        new("0.4.0", "Closer to the game, your way",
        [
            new(NoteKind.Added, "Game Default preset: the game's fonts and plain colours with no extra effects, as close to the "
                                + "native fly text as HitSpark gets. A good base to duplicate and build your own style on."),
            new(NoteKind.Added, "Colour vision (Settings → General): adjusts the colours of every preset, yours included, for "
                                + "protan, deutan or tritan colour blindness, so heals, crits and damage taken stay easy to tell "
                                + "apart. A before/after preview shows the difference."),
            new(NoteKind.Added, "Opacity per category (style editor → Text → Colour): fades the whole text at once, outline, shadow, "
                                + "caption and icon included. The global opacity still applies on top."),
            new(NoteKind.Added, "Letter case (style editor → Text → Content): show text as the game writes it, in UPPER CASE, "
                                + "lower case or with Capitalised Words. It applies to the caption too."),
            new(NoteKind.Added, "Caption position: the action name or label can sit below, above, left or right of the number."),
            new(NoteKind.Fixed, "Buff and debuff icons were stretched sideways; they now keep their real proportions."),
            new(NoteKind.Fixed, "Multi-hit: switching one group or action off made the other switches in the list glitch."),
            new(NoteKind.Fixed, "Multi-hit: Shift + click on the trash icon didn't remove the group."),
        ]),
        new("0.3.0", "Positionals, and numbers under the UI",
        [
            new(NoteKind.Added, "Positionals: on Monk, Dragoon, Ninja, Samurai, Reaper and Viper, a small \"Rear\" or \"Flank\" now "
                                + "shows up above your damage when you land a positional, and \"Rear missed\" or \"Flank missed\" when "
                                + "you don't. They have their own styles in every preset, so you can recolour or hide them."),
            new(NoteKind.Added, "Below game UI (Settings → General): numbers slide under your hotbars, party list, chat and the other "
                                + "game windows instead of covering them, but stay on top of your target's bars and your own HP/MP. Off by default."),
            new(NoteKind.Added, "Max distance (Settings → General): numbers from other people farther than 50 yalms away, like a "
                                + "FATE on the other side of the map, are no longer shown. Set it to whatever you like, or turn the limit off."),
            new(NoteKind.Fixed, "Numbers, DoT ticks above all, kept showing during cutscenes in the middle of a duty, such as the one "
                                + "in the final fight of the second Dawntrail alliance raid. HitSpark now hides whenever the game hides its own HUD."),
        ]),
        new("0.2.0", "Multi-hit (beta)",
        [
            new(NoteKind.Added, "Multi-hit (beta): one damage number can split into several hits that land with the animation, "
                                + "for actions (often modded) that strike more than once. Find it in Settings → Multi-hit."),
            new(NoteKind.Added, "Works with MultiHit's action groups: import them from MultiHit's settings, from an exported .json "
                                + "file or from the clipboard. Hit timings, shares, colours, custom names, the final total and "
                                + "interruptible splits all carry over."),
            new(NoteKind.Added, "Each group and action can be switched on or off, and HitSpark warns you when MultiHit is loaded too, "
                                + "since it can't see the numbers HitSpark draws."),
        ]),
        new("0.1.0", "Welcome to HitSpark",
        [
            new(NoteKind.Added, "HitSpark redraws the game's combat text with its own renderer: damage you deal and take, "
                                + "healing, misses and evades, status effects, and everything else the game floats, "
                                + "including experience, crafting and loot."),
            new(NoteKind.Added, "Eight built-in presets, each with its own fonts, colours and motion: Classic+, Heroic, Tally, "
                                + "Onslaught, Elemental, Grim, Minimal and Retro. Pick one in Settings → Presets."),
            new(NoteKind.Added, "Real motion: rising, falling, arcing and fountain paths, scrolling columns for what hits you, "
                                + "and a pop, punch, shake, flash, sparks or a trail when a crit lands."),
            new(NoteKind.Added, "Multi-hits and ticks can merge into one number that rolls up as the hits land."),
            new(NoteKind.Added, "Damage over time has its own colour and a \"DoT Tick\" caption, and each tick is credited to "
                                + "whoever applied it, so your DoTs always count as yours."),
            new(NoteKind.Added, "Other players' numbers can be shown smaller, or hidden, separately for your party and for "
                                + "everyone else (Settings → General)."),
            new(NoteKind.Added, "A style editor for every category of text - font, colours, outline, shadow, icons, captions, "
                                + "path, timing, impact and merging - with a live preview as you drag."),
            new(NoteKind.Added, "Share a preset as a short code, and import anyone's from the clipboard."),
            new(NoteKind.Added, "Test in world plays sample numbers of every kind on you and your target, even out of combat."),
            new(NoteKind.Added, "HitSpark follows the game's own \"Display flying text\" and \"Display pop-up text\" options, "
                                + "hides in cutscenes and GPose, and never shows more than the game would."),
            new(NoteKind.Added, "If a game update ever breaks it, HitSpark steps aside and the game's own numbers come back. "
                                + "/hitspark native does the same by hand."),
            new(NoteKind.Added, "A Diagnostics page with a live log, an event recorder and Copy report, plus buttons to report "
                                + "a bug or suggest a feature on GitHub."),
        ]),
    ];

    /// <summary>The running assembly's version, formatted the way the notes list them.</summary>
    public static string CurrentVersion
    {
        get
        {
            var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            return v is null ? "0.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    /// <summary>The newest release, or null when the list is empty.</summary>
    public static Release? Latest => Releases.Length > 0 ? Releases[0] : null;

    /// <summary>
    /// Everything published since <paramref name="sinceVersion"/>. An unknown or missing
    /// version yields just the newest release, so an upgrade never dumps the whole history.
    /// </summary>
    public static IReadOnlyList<Release> Since(string sinceVersion)
    {
        if (!Version.TryParse(sinceVersion, out var seen))
            return Latest.HasValue ? [Latest.Value] : [];

        return Releases
            .Where(r => Version.TryParse(r.Version, out var v) && v > seen)
            .ToList();
    }

    /// <summary>True when the user has not yet dismissed the notes for the running version.</summary>
    public static bool HasUnseenNotes(string lastSeenVersion)
        => !string.Equals(lastSeenVersion, CurrentVersion, StringComparison.Ordinal)
           && Since(lastSeenVersion).Count > 0;

    public static string KindLabel(NoteKind kind) => kind switch
    {
        NoteKind.Added => "NEW",
        NoteKind.Changed => "CHANGED",
        NoteKind.Improved => "IMPROVED",
        NoteKind.Fixed => "FIXED",
        NoteKind.Removed => "REMOVED",
        _ => "NOTE",
    };

    public static System.Numerics.Vector4 KindColor(NoteKind kind) => kind switch
    {
        NoteKind.Added => Theme.Good,
        NoteKind.Changed => Theme.Crystal,
        NoteKind.Improved => Theme.Gold,
        NoteKind.Fixed => Theme.Warn,
        NoteKind.Removed => Theme.Bad,
        _ => Theme.TextMuted,
    };
}
