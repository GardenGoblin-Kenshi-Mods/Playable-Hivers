using Meitou.Simulation;

namespace PlayableHivers;

public enum BirthKind
{
    Worker,
    Praetorian,
    Prince,
    Queen,
}

public sealed record QueenBirthCommand(CharacterId Queen, BirthKind Kind) : SimCommand;

public sealed record NewbornKnockOutCommand(CharacterId Newborn, float Seconds) : SimCommand;
