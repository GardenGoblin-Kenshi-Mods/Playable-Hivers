using System.Reflection;
using Meitou.Simulation.Player;

namespace PlayableHivers.Tests.Harness;

static class MultiSeatTestHelper
{
    static readonly MethodInfo AddSeatMethod = typeof(PlayerRoster).GetMethod(
        "AddSeat",
        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
        binder: null,
        types: [typeof(PlayerFaction), typeof(string), typeof(string)],
        modifiers: null)
        ?? throw new InvalidOperationException("PlayerRoster.AddSeat(PlayerFaction, string?, string?) not found.");

    public static PlayerSeat AddSeat(
        PlayerRoster roster,
        PlayerFaction faction,
        string? playerId = null,
        string? playerName = null) =>
        (PlayerSeat)(AddSeatMethod.Invoke(roster, [faction, playerId, playerName])
            ?? throw new InvalidOperationException("PlayerRoster.AddSeat returned null."));
}
