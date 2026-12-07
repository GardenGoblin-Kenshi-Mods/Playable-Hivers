using System.Numerics;
using System.Reflection;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Save;
using Meitou.Data.World;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;
using PlayableHivers.Compatibility;

namespace PlayableHivers.Tests.Harness;

/// <summary>
/// Shared synthetic builders and path/reflection helpers used across core and compatibility tests.
/// </summary>
internal static class TestFixtures
{
    internal sealed class StubWeatherSource(Func<float, float, WeatherHere?> lookup) : IWeatherSource
    {
        public WeatherHere? At(float x, float z) => lookup(x, z);
        public IReadOnlyList<WeatherAffectZone> Zones => [];
    }

    public static RaceData FogWorkerRace() => new()
    {
        StringId = FogmenRaces.PlayableWorkerId,
        Name = "Fog Worker Drone",
        BloodColour = 0x9E9921u,
        BleedRate = 1f,
    };

    public static RaceData HumanRace() => new()
    {
        StringId = "17-gamedata.quack",
        Name = "Greenlander",
        BloodColour = 0x800000u,
        BleedRate = 1f,
    };

    public static RaceData SouthernHiverRace() => new()
    {
        StringId = HiverRaceRegistry.VanillaSouthernWorkerId,
        Name = "Southern Hive Worker Drone",
        BloodColour = 0xA5A32Eu,
        BleedRate = 1f,
    };

    public static CharacterAppearance BuildAppearance(string raceId, string raceName)
    {
        var db = new GameDatabase();
        var record = new FcsRecord
        {
            RecordType = FcsRecordType.Race,
            StringId = raceId,
            Name = raceName,
        };
        db.Change(record, "test.mod");
        return new CharacterAppearance
        {
            Race = db.Find(raceId)!,
        };
    }

    public static UiMenuContext CreateMenuContext(
        CharacterSnapshot target,
        IReadOnlyList<CharacterId> selected,
        Func<long> tick,
        Action<SimCommand> enqueue,
        Func<bool>? shift = null) =>
        new(target, selected, Vector2.Zero, shift ?? (static () => false), tick, enqueue);

    public static SaveCharacter CreateSavedCharacter(string name, string recordId, string raceId)
    {
        var appearance = new FcsRecord { StringId = "app-1", RecordType = FcsRecordType.CharacterAppearance, Name = "app" };
        appearance.References["race"] = [new FcsReference(raceId, 0, 0, 0)];
        var gameState = new FcsRecord { StringId = "gs-1", RecordType = FcsRecordType.Character, Name = name };
        var instance = new FcsInstance { Id = "inst-1" };
        var platoon = new SavePlatoon(new FcsRecord { Name = "Player" }, file: null);
        return new SaveCharacter(platoon, instance)
        {
            GameState = gameState,
            RecordId = recordId,
            Appearance = appearance,
        };
    }

    public static ModSettingsGroup CreateSettingsGroup(string modId, object settings)
    {
        var ctor = typeof(ModSettingsGroup).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
            binder: null,
            types: [typeof(string), typeof(string), typeof(object), typeof(Action<string>)],
            modifiers: null);
        return ctor is not null
            ? (ModSettingsGroup)ctor.Invoke([modId, modId, settings, null])
            : throw new InvalidOperationException("ModSettingsGroup internal constructor not found.");
    }

    public static string LocateModRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "meitou.json"))
                && Directory.Exists(Path.Combine(directory.FullName, "locale")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate mods/playable-hivers root from test base directory.");
    }
}
