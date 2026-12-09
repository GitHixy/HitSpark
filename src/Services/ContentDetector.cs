using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.Enums;
using FFXIVClientStructs.FFXIV.Client.Game;
using HitSpark.Models;

namespace HitSpark.Services;

/// <summary>
/// Which kind of content you are in, for presets set per content. Read from the territory's
/// intended use the game keeps in <see cref="GameMain"/>; cheap enough to poll every frame.
/// </summary>
public static unsafe class ContentDetector
{
    public static ContentKind Current()
    {
        // The Wolves' Den is a PvP area too, but it's a lobby: it counts as the overworld.
        if (Plugin.ClientState.IsPvPExcludingDen) return ContentKind.PvP;

        var main = GameMain.Instance();
        if (main != null && Classify(main->CurrentTerritoryIntendedUseId) is { } kind)
            return kind;

        var inDuty = Plugin.Condition[ConditionFlag.BoundByDuty]
                     || Plugin.Condition[ConditionFlag.BoundByDuty56]
                     || Plugin.Condition[ConditionFlag.BoundByDuty95];
        return inDuty ? ContentKind.OtherDuty : ContentKind.Overworld;
    }

    /// <summary>The content kind of a territory use, or null when it says nothing on its own.</summary>
    private static ContentKind? Classify(TerritoryIntendedUse use) => use switch
    {
        TerritoryIntendedUse.Dungeon or TerritoryIntendedUse.VariantDungeon
            or TerritoryIntendedUse.CriterionDungeon or TerritoryIntendedUse.CriterionDungeonSavage => ContentKind.Dungeon,
        TerritoryIntendedUse.Trial => ContentKind.Trial,
        TerritoryIntendedUse.Raid1 or TerritoryIntendedUse.Raid2 or TerritoryIntendedUse.AllianceRaid
            or TerritoryIntendedUse.ChaoticRaid => ContentKind.Raid,
        TerritoryIntendedUse.DeepDungeon => ContentKind.DeepDungeon,
        TerritoryIntendedUse.Eureka or TerritoryIntendedUse.Bozja or TerritoryIntendedUse.DelubrumReginae
            or TerritoryIntendedUse.DelubrumReginaeSavage or TerritoryIntendedUse.OccultCrescent => ContentKind.FieldOperation,
        TerritoryIntendedUse.Frontline or TerritoryIntendedUse.CrystallineConflict
            or TerritoryIntendedUse.CrystallineConflictCustomMatch or TerritoryIntendedUse.RivalWings => ContentKind.PvP,
        _ => null,
    };
}
