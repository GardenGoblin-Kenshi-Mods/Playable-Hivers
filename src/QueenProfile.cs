using Meitou.Data;
using Meitou.Data.Gameplay.Bodies;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

public sealed record QueenProfile(
    string RaceId,
    string Worker,
    string Soldier,
    string Prince,
    string Queen,
    string? GiantPraetorian,
    float HungerCostMultiplier,
    float NewbornKnockOutSeconds,
    HiveId Hive = HiveId.Western)
{
    public const float WorkerCost = 1.00f;
    public const float SoldierCost = 1.80f;
    public const float PrinceCost = 2.30f;
    public const float QueenCost = 2.30f;
    public const float GiantPraetorianCost = 2.30f;
    public const string DeadhiveQueenRaceId = "41-PlayableHivers.mod";

    internal static readonly QueenProfile WesternDefault = new(
        "33-PlayableHivers.mod",
        "12-PlayableHivers.mod",
        "10-PlayableHivers.mod",
        "11-PlayableHivers.mod",
        "13-PlayableHivers.mod",
        GiantPraetorian: null,
        HungerCostMultiplier: 1.0f,
        NewbornKnockOutSeconds: 600f,
        Hive: HiveId.Western);

    internal static readonly QueenProfile SouthernDefault = new(
        "37-PlayableHivers.mod",
        "18-PlayableHivers.mod",
        "19-PlayableHivers.mod",
        "20-PlayableHivers.mod",
        "16-PlayableHivers.mod",
        GiantPraetorian: null,
        HungerCostMultiplier: 1.0f,
        NewbornKnockOutSeconds: 600f,
        Hive: HiveId.Southern);

    internal static readonly QueenProfile DeadhiveDefault = new(
        DeadhiveQueenRaceId,
        "22-PlayableHivers.mod",
        "23-PlayableHivers.mod",
        "24-PlayableHivers.mod",
        "17-PlayableHivers.mod",
        GiantPraetorian: null,
        HungerCostMultiplier: 0.50f,
        NewbornKnockOutSeconds: 300f,
        Hive: HiveId.Deadhive);

    static readonly QueenProfile[] s_builtInProfiles =
    [
        WesternDefault,
        SouthernDefault,
        DeadhiveDefault,
    ];

    /// <summary>True when this profile represents the Deadhive Queen.</summary>
    public bool IsDeadhive => Hive == HiveId.Deadhive;

    public static bool IsQueen(GameRecord? race) => race is not null && Of(race.StringId) is not null;

    public static bool IsQueen(GameDatabase? database, GameRecord? race) =>
        race is not null && Of(race.StringId, database) is not null;

    public static bool IsQueen(RaceData? race) => race is not null && Of(race.StringId) is not null;

    public static QueenProfile? Of(string? raceId, GameDatabase? database = null)
    {
        if (string.IsNullOrEmpty(raceId))
            return null;

        if (database is not null && HiveLineageRegistry.ForDatabase(database).TryGetQueenProfile(raceId) is { } dbProfile)
            return dbProfile;

        if (HiveLineageRegistry.Active.TryGetQueenProfile(raceId) is { } activeProfile)
            return activeProfile;

        return s_builtInProfiles.FirstOrDefault(profile => string.Equals(profile.RaceId, raceId, StringComparison.Ordinal));
    }

    /// <summary>Returns the default hunger cost (0–3 scale) for <paramref name="kind"/>.</summary>
    public float HungerCost(BirthKind kind) => HungerCost(kind, settings: null);

    /// <summary>Returns the live hunger cost (0–3 scale) for <paramref name="kind"/> using <paramref name="settings"/> when provided.</summary>
    public float HungerCost(BirthKind kind, SettingsBridge? settings)
    {
        if (settings is not null)
            return settings.LiveBirthHungerCost(Hive, kind) / 100f;

        float baseCost = kind switch
        {
            BirthKind.Worker => WorkerCost,
            BirthKind.Soldier => SoldierCost,
            BirthKind.Prince => PrinceCost,
            BirthKind.Queen => QueenCost,
            BirthKind.GiantPraetorian => GiantPraetorianCost,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        return baseCost * HungerCostMultiplier;
    }

    /// <summary>Returns the default right-click menu caption for <paramref name="kind"/>.</summary>
    public string MenuCaption(BirthKind kind) => MenuCaption(kind, settings: null, translator: null);

    /// <summary>Returns the live right-click menu caption for <paramref name="kind"/> using <paramref name="settings"/> when provided.</summary>
    public string MenuCaption(BirthKind kind, SettingsBridge? settings) =>
        MenuCaption(kind, settings, translator: null);

    /// <summary>Returns the localized live right-click menu caption for <paramref name="kind"/> using <paramref name="settings"/> and <paramref name="translator"/>.</summary>
    public string MenuCaption(BirthKind kind, SettingsBridge? settings, PlayableHiversTranslator? translator)
    {
        string displayCostText = FormattableString.Invariant($"{HungerCost(kind, settings) * 100f:0}");
        string template = kind switch
        {
            BirthKind.Worker => "Give birth: Drone ({1})",
            BirthKind.Soldier => "Give birth: Soldier Drone ({1})",
            BirthKind.Prince => "Give birth: Prince ({1})",
            BirthKind.Queen => "Give birth: Queen ({1})",
            BirthKind.GiantPraetorian => "Give birth: Praetorian ({1})",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        return (translator ?? PlayableHiversTranslator.English).TrFormat(template, displayCostText);
    }
}
