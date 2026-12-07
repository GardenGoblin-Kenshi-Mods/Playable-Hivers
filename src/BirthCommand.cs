using Meitou.Simulation;

namespace PlayableHivers;

public enum BirthKind
{
    Worker,
    Soldier,
    Prince,
    Queen,
    GiantPraetorian,
}

public sealed record QueenBirthCommand(CharacterId Queen, BirthKind Kind) : SimCommand, IPausedCommand;

public sealed record NewbornKnockOutCommand(CharacterId Newborn, float Seconds) : SimCommand, IPausedCommand;
