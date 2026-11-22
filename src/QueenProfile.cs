using Meitou.Data;
using Meitou.Data.Gameplay.Bodies;

namespace PlayableHivers;

public sealed record QueenProfile(string RaceId, string Worker, string Praetorian, string Prince, string Queen, float HungerCostMultiplier,
    float NewbornKnockOutSeconds)
{
    public const float WorkerCost = 1;
    public const float PraetorianCost = 1.80f;
    public const float PrinceCost = 2.30f;

    static readonly QueenProfile[] s_profiles =
    [
        new("33-PlayableHivers.mod", "12-PlayableHivers.mod", "10-PlayableHivers.mod", "11-PlayableHivers.mod", "13-PlayableHivers.mod",
            1, 600),
        new("37-PlayableHivers.mod", "18-PlayableHivers.mod", "19-PlayableHivers.mod", "20-PlayableHivers.mod", "16-PlayableHivers.mod",
            1, 600),
        new("41-PlayableHivers.mod", "22-PlayableHivers.mod", "23-PlayableHivers.mod", "24-PlayableHivers.mod", "17-PlayableHivers.mod",
            1f / 3, 300),
    ];

    public static bool IsQueen(GameRecord? race) => race is not null && Of(race.StringId) is not null;

    public static bool IsQueen(RaceData? race) => race is not null && Of(race.StringId) is not null;

    public static QueenProfile? Of(string raceId) => s_profiles.FirstOrDefault(profile => profile.RaceId == raceId);

    public float HungerCost(BirthKind kind) => kind switch
    {
        BirthKind.Worker => WorkerCost * HungerCostMultiplier,
        BirthKind.Praetorian => PraetorianCost * HungerCostMultiplier,
        BirthKind.Prince or BirthKind.Queen => PrinceCost * HungerCostMultiplier,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public string MenuCaption(BirthKind kind) => kind switch
    {
        BirthKind.Worker => $"Give birth: Drone ({HungerCost(kind) * 100:0})",
        BirthKind.Praetorian => $"Give birth: Praetorian ({HungerCost(kind) * 100:0})",
        BirthKind.Prince => $"Give birth: Prince ({HungerCost(kind) * 100:0})",
        BirthKind.Queen => $"Give birth: Queen ({HungerCost(kind) * 100:0})",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}