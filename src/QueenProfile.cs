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
    string GiantPraetorian,
    float HungerCostMultiplier,
    float NewbornKnockOutSeconds)
{
    public const float WorkerCost = 1;
    public const float SoldierCost = 1.80f;
    public const float PrinceCost = 2.30f;
    public const float QueenCost = 2.30f;
    public const float GiantPraetorianCost = 2.30f;
    public const string DeadhiveQueenRaceId = "41-PlayableHivers.mod";

    static readonly QueenProfile[] s_profiles =
    [
        new("33-PlayableHivers.mod", "12-PlayableHivers.mod", "10-PlayableHivers.mod", "11-PlayableHivers.mod", "13-PlayableHivers.mod",
            HivesExpanded.WesternPraetorianSpawnCharId, 1, 600),
        new("37-PlayableHivers.mod", "18-PlayableHivers.mod", "19-PlayableHivers.mod", "20-PlayableHivers.mod", "16-PlayableHivers.mod",
            HivesExpanded.SouthernPraetorianSpawnCharId, 1, 600),
        new(DeadhiveQueenRaceId, "22-PlayableHivers.mod", "23-PlayableHivers.mod", "24-PlayableHivers.mod", "17-PlayableHivers.mod",
            HivesExpanded.DeadhivePraetorianSpawnCharId, 0.33f, 300),
    ];

    /// <summary>True when this profile represents the Deadhive Queen, whose costs scale by the Deadhive percentage slider.</summary>
    public bool IsDeadhive => RaceId == DeadhiveQueenRaceId;

    public static bool IsQueen(GameRecord? race) => race is not null && Of(race.StringId) is not null;

    public static bool IsQueen(RaceData? race) => race is not null && Of(race.StringId) is not null;

    public static QueenProfile? Of(string raceId) => s_profiles.FirstOrDefault(profile => profile.RaceId == raceId);

    /// <summary>Returns the default hunger cost (0–3 scale) for <paramref name="kind"/>.</summary>
    public float HungerCost(BirthKind kind) => HungerCost(kind, settings: null);

    /// <summary>Returns the live hunger cost (0–3 scale) for <paramref name="kind"/> using <paramref name="settings"/> when provided.</summary>
    public float HungerCost(BirthKind kind, SettingsBridge? settings)
    {
        float baseCost = settings is not null
            ? settings.LiveBirthHungerCost(kind) / 100f
            : kind switch
            {
                BirthKind.Worker => WorkerCost,
                BirthKind.Soldier => SoldierCost,
                BirthKind.Prince => PrinceCost,
                BirthKind.Queen => QueenCost,
                BirthKind.GiantPraetorian => GiantPraetorianCost,
                _ => throw new ArgumentOutOfRangeException(nameof(kind)),
            };

        float multiplier = IsDeadhive && settings is not null
            ? settings.LiveDeadhiveBirthCostPercent() / 100f
            : HungerCostMultiplier;

        return baseCost * multiplier;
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
