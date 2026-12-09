using System;
using System.Linq;

namespace HitSpark.Models;

/// <summary>
/// The user-facing kinds of combat text. Every game FlyTextKind maps to exactly one of these
/// (see <see cref="Capture.EventClassifier"/>), and each one has its own style in a preset.
/// </summary>
public enum Category
{
    // Damage you deal
    AutoAttack,
    Ability,
    DamageOverTime,
    CriticalHit,
    DirectHit,
    CriticalDirectHit,

    // Healing
    Heal,
    HealOverTime,
    CriticalHeal,
    HealReceived,

    // Damage you take
    DamageTaken,
    CriticalDamageTaken,
    Blocked,
    Parried,

    // Avoidance and immunity
    Miss,
    Evade,
    Immune,

    // Status effects
    StatusGained,
    StatusLost,
    DebuffGained,
    DebuffLost,
    StatusResisted,

    // Everything else the game floats
    Resource,
    Experience,
    Crafting,
    Loot,
    Interrupted,
    Other,

    // Added later: appended so saved presets and share codes keep their meaning.
    PositionalHit,
    PositionalMiss,
    AutoAttackCriticalHit,
    AutoAttackDirectHit,
    AutoAttackCriticalDirectHit,
    // Statuses on someone other than you (debuffs you put on enemies, buffs on party members).
    // The four status categories above them now only cover statuses on you.
    StatusGainedOthers,
    StatusLostOthers,
    DebuffGainedOthers,
    DebuffLostOthers,
}

/// <summary>Groups used to lay categories out in the settings.</summary>
public enum CategoryGroup
{
    Outgoing,
    Healing,
    Incoming,
    Avoidance,
    Status,
    Misc,
}

/// <summary>What HitSpark does with a category.</summary>
public enum CategoryMode
{
    /// <summary>HitSpark draws it and the native text is suppressed.</summary>
    Replace,
    /// <summary>The game draws its own text, untouched.</summary>
    Native,
    /// <summary>Suppressed and not drawn at all.</summary>
    Hide,
}

/// <summary>Who an event involves, as the game classifies it.</summary>
[Flags]
public enum Involvement
{
    None = 0,
    You = 1,
    Party = 2,
    Others = 4,
    All = You | Party | Others,
}

public static class CategoryInfo
{
    public static readonly Category[] All = Enum.GetValues<Category>();

    public static int Count => All.Length;

    /// <summary>
    /// Every category in the order the settings list them. The enum only grows at the end, so
    /// related categories added later are slotted next to their siblings here.
    /// </summary>
    public static readonly Category[] Ordered =
    [
        Category.AutoAttack,
        Category.Ability,
        Category.DamageOverTime,
        Category.CriticalHit,
        Category.DirectHit,
        Category.CriticalDirectHit,
        Category.AutoAttackCriticalHit,
        Category.AutoAttackDirectHit,
        Category.AutoAttackCriticalDirectHit,
        Category.PositionalHit,
        Category.PositionalMiss,
        .. All.Where(c => Group(c) is CategoryGroup.Healing or CategoryGroup.Incoming or CategoryGroup.Avoidance),
        Category.StatusGained,
        Category.StatusLost,
        Category.DebuffGained,
        Category.DebuffLost,
        Category.StatusGainedOthers,
        Category.StatusLostOthers,
        Category.DebuffGainedOthers,
        Category.DebuffLostOthers,
        Category.StatusResisted,
        .. All.Where(c => Group(c) == CategoryGroup.Misc),
    ];

    /// <summary>
    /// The category a newer one was split out of. Presets saved before the split start with a
    /// copy of that style, so nothing changes until the player edits it.
    /// </summary>
    public static Category? SplitFrom(Category c) => c switch
    {
        Category.AutoAttackCriticalHit => Category.CriticalHit,
        Category.AutoAttackDirectHit => Category.DirectHit,
        Category.AutoAttackCriticalDirectHit => Category.CriticalDirectHit,
        Category.StatusGainedOthers => Category.StatusGained,
        Category.StatusLostOthers => Category.StatusLost,
        Category.DebuffGainedOthers => Category.DebuffGained,
        Category.DebuffLostOthers => Category.DebuffLost,
        _ => null,
    };

    public static CategoryGroup Group(Category c) => c switch
    {
        Category.AutoAttack or Category.Ability or Category.DamageOverTime or Category.CriticalHit
            or Category.DirectHit or Category.CriticalDirectHit or Category.PositionalHit
            or Category.PositionalMiss or Category.AutoAttackCriticalHit or Category.AutoAttackDirectHit
            or Category.AutoAttackCriticalDirectHit => CategoryGroup.Outgoing,
        Category.Heal or Category.HealOverTime or Category.CriticalHeal or Category.HealReceived => CategoryGroup.Healing,
        Category.DamageTaken or Category.CriticalDamageTaken or Category.Blocked or Category.Parried => CategoryGroup.Incoming,
        Category.Miss or Category.Evade or Category.Immune => CategoryGroup.Avoidance,
        Category.StatusGained or Category.StatusLost or Category.DebuffGained or Category.DebuffLost
            or Category.StatusResisted or Category.StatusGainedOthers or Category.StatusLostOthers
            or Category.DebuffGainedOthers or Category.DebuffLostOthers => CategoryGroup.Status,
        _ => CategoryGroup.Misc,
    };

    public static string GroupName(CategoryGroup g) => g switch
    {
        CategoryGroup.Outgoing => "Damage dealt",
        CategoryGroup.Healing => "Healing",
        CategoryGroup.Incoming => "Damage taken",
        CategoryGroup.Avoidance => "Avoidance",
        CategoryGroup.Status => "Status effects",
        _ => "Other",
    };

    public static string Name(Category c) => c switch
    {
        Category.AutoAttack => "Auto-attacks",
        Category.Ability => "Abilities",
        Category.DamageOverTime => "Damage over time",
        Category.CriticalHit => "Critical hits",
        Category.DirectHit => "Direct hits",
        Category.CriticalDirectHit => "Critical direct hits",
        Category.AutoAttackCriticalHit => "Auto-attack critical hits",
        Category.AutoAttackDirectHit => "Auto-attack direct hits",
        Category.AutoAttackCriticalDirectHit => "Auto-attack critical direct hits",
        Category.Heal => "Heals",
        Category.HealOverTime => "Heals over time",
        Category.CriticalHeal => "Critical heals",
        Category.HealReceived => "Heals received",
        Category.DamageTaken => "Damage taken",
        Category.CriticalDamageTaken => "Critical damage taken",
        Category.Blocked => "Blocked",
        Category.Parried => "Parried",
        Category.Miss => "Misses",
        Category.Evade => "Evades",
        Category.Immune => "Immune / resisted / reflected",
        Category.StatusGained => "Buffs gained (you)",
        Category.StatusLost => "Buffs lost (you)",
        Category.DebuffGained => "Debuffs gained (you)",
        Category.DebuffLost => "Debuffs lost (you)",
        Category.StatusGainedOthers => "Buffs gained (others)",
        Category.StatusLostOthers => "Buffs lost (others)",
        Category.DebuffGainedOthers => "Debuffs gained (others)",
        Category.DebuffLostOthers => "Debuffs lost (others)",
        Category.StatusResisted => "Status resisted / no effect",
        Category.Resource => "MP, TP, GP, CP",
        Category.Experience => "Experience",
        Category.Crafting => "Crafting",
        Category.Loot => "Looted items",
        Category.Interrupted => "Interrupted / incapacitated",
        Category.PositionalHit => "Positionals landed",
        Category.PositionalMiss => "Positionals missed",
        _ => "Other",
    };

    /// <summary>Numbers that carry impact and deserve crit-level emphasis by default.</summary>
    public static bool IsCritical(Category c)
        => c is Category.CriticalHit or Category.CriticalDirectHit or Category.CriticalHeal or Category.CriticalDamageTaken
            or Category.AutoAttackCriticalHit or Category.AutoAttackCriticalDirectHit;

    /// <summary>
    /// Text HitSpark adds on its own: the game has no native version, so "Game" mode shows nothing.
    /// </summary>
    public static bool IsHitSparkOnly(Category c)
        => c is Category.PositionalHit or Category.PositionalMiss;

    /// <summary>Categories whose text is about the local player and float near them by default.</summary>
    public static bool IsIncoming(Category c)
        => c is Category.HealReceived or Category.DamageTaken or Category.CriticalDamageTaken or Category.Blocked
            or Category.Parried or Category.Evade or Category.Resource or Category.Experience or Category.Crafting
            or Category.Loot or Category.StatusGained or Category.StatusLost or Category.DebuffGained or Category.DebuffLost;

    /// <summary>
    /// The status category for a status on you (<paramref name="onYou"/>) or on anyone else:
    /// the debuffs you put on enemies, the buffs you give your party.
    /// </summary>
    public static Category StatusFor(Category onYouCategory, bool onYou) => onYou ? onYouCategory : onYouCategory switch
    {
        Category.StatusGained => Category.StatusGainedOthers,
        Category.StatusLost => Category.StatusLostOthers,
        Category.DebuffGained => Category.DebuffGainedOthers,
        Category.DebuffLost => Category.DebuffLostOthers,
        _ => onYouCategory,
    };

    /// <summary>The categories that carry a status name and icon.</summary>
    public static bool IsStatusChange(Category c)
        => c is Category.StatusGained or Category.StatusLost or Category.DebuffGained or Category.DebuffLost
            or Category.StatusGainedOthers or Category.StatusLostOthers or Category.DebuffGainedOthers or Category.DebuffLostOthers;
}
