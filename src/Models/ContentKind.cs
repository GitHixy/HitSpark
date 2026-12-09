namespace HitSpark.Models;

/// <summary>
/// The kinds of content a preset can be set for. Detected from the territory's intended use
/// (see <see cref="Services.ContentDetector"/>). Appended only, as it is saved by name.
/// </summary>
public enum ContentKind
{
    /// <summary>Open world, cities, housing: anywhere outside a duty.</summary>
    Overworld,
    Dungeon,
    Trial,
    /// <summary>Normal and savage raids, alliance raids and chaotic.</summary>
    Raid,
    DeepDungeon,
    /// <summary>Eureka, Bozja, Delubrum Reginae and the Occult Crescent.</summary>
    FieldOperation,
    PvP,
    /// <summary>Any other duty: solo duties, quest battles, treasure dungeons, Hall of the Novice...</summary>
    OtherDuty,
}

public static class ContentKindInfo
{
    public static string Name(ContentKind kind) => kind switch
    {
        ContentKind.Overworld => "Overworld",
        ContentKind.Dungeon => "Dungeons",
        ContentKind.Trial => "Trials",
        ContentKind.Raid => "Raids",
        ContentKind.DeepDungeon => "Deep dungeons",
        ContentKind.FieldOperation => "Field operations",
        ContentKind.PvP => "PvP",
        _ => "Other duties",
    };

    public static string Description(ContentKind kind) => kind switch
    {
        ContentKind.Overworld => "Open world, cities and housing: anywhere outside a duty, FATEs and hunts included.",
        ContentKind.Dungeon => "Dungeons, variant and criterion dungeons.",
        ContentKind.Trial => "Normal, extreme and unreal trials.",
        ContentKind.Raid => "Normal and savage raids, alliance raids and chaotic alliance raids.",
        ContentKind.DeepDungeon => "Palace of the Dead, Heaven-on-High, Eureka Orthos and the other deep dungeons.",
        ContentKind.FieldOperation => "Eureka, Bozja, Delubrum Reginae and the Occult Crescent.",
        ContentKind.PvP => "Frontline, Crystalline Conflict and Rival Wings.",
        _ => "Every other duty: solo duties and quest battles, treasure dungeons, the Hall of the Novice and so on.",
    };
}
