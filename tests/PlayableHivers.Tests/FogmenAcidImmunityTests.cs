using System.Numerics;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Weather;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

[Collection("HarmonyTests")]
public sealed class FogmenAcidImmunityTests
{
    sealed class ForcedAcidRainSource : IWeatherSource
    {
        public IReadOnlyList<WeatherAffectZone> Zones => [];

        public WeatherHere? At(float x, float z) =>
            new(WeatherAffecting.Acid, Strength: 1f, AcidicGround: 0f, AcidicWater: 0f);
    }

    [Theory]
    [InlineData(FogmenRaces.PlayableWorkerId)]
    [InlineData(FogmenRaces.PlayableSoldierId)]
    [InlineData(FogmenRaces.PlayablePrinceId)]
    [InlineData(FogmenRaces.PlayableQueenId)]
    public void PlayableFogmenToggleAcidImmunityLiveWithoutAffectingOtherWeathers(string fogRaceId)
    {
        var settings = new HiveSettings();
        var bridge = new SettingsBridge(settings);
        var modifierSystem = new HiverModifierSystem(database: null, bridge);
        using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem]);

        var race = new RaceData
        {
            StringId = fogRaceId,
            Name = fogRaceId,
            WeatherImmunity = [WeatherAffecting.Acid, WeatherAffecting.DustStorm],
        };
        var fogman = testWorld.SpawnPlayer("Fogman", Vector3.Zero, race: race);
        fogman.Cold.Stats = new CharacterStats();

        modifierSystem.Ready(testWorld.World, fromSave: false);
        testWorld.RunTicks(1);

        Assert.True(settings.DeadhiveAcidImmunity);
        Assert.True(fogman.Cold.Race!.ImmuneTo(WeatherAffecting.Acid));
        Assert.True(fogman.Cold.Race.ImmuneTo(WeatherAffecting.DustStorm));

        settings.DeadhiveAcidImmunity = false;
        testWorld.RunTicks(2);
        Assert.False(fogman.Cold.Race.ImmuneTo(WeatherAffecting.Acid));
        Assert.True(fogman.Cold.Race.ImmuneTo(WeatherAffecting.DustStorm));

        settings.DeadhiveAcidImmunity = true;
        testWorld.RunTicks(2);
        Assert.True(fogman.Cold.Race.ImmuneTo(WeatherAffecting.Acid));
    }

    [Theory]
    [InlineData("18960-gamedata.base")]
    [InlineData("33-PlayableHivers.mod")]
    [InlineData("57772-Newwworld.mod")]
    [InlineData("37-PlayableHivers.mod")]
    public void WesternAndSouthernHiversRemainAcidImmuneWhenFogmenAcidImmunityIsOff(string nonFogRaceId)
    {
        var settings = new HiveSettings { DeadhiveAcidImmunity = false };
        var bridge = new SettingsBridge(settings);
        var modifierSystem = new HiverModifierSystem(database: null, bridge);
        using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem]);

        var race = new RaceData
        {
            StringId = nonFogRaceId,
            Name = nonFogRaceId,
            WeatherImmunity = [WeatherAffecting.Acid],
        };
        var hiver = testWorld.SpawnPlayer("Hiver", Vector3.Zero, race: race);
        hiver.Cold.Stats = new CharacterStats();

        modifierSystem.Ready(testWorld.World, fromSave: false);
        testWorld.RunTicks(1);

        Assert.True(hiver.Cold.Race!.ImmuneTo(WeatherAffecting.Acid));
    }

    [Fact]
    public void RegisteredBridgeFogmanChildRaceObeysAcidImmunityToggleAndCleansUpOnUnregister()
    {
        const string Owner = "test-bridge-mod";
        const string ChildRaceId = "999-test-fog-child.mod";
        var settings = new HiveSettings { DeadhiveAcidImmunity = false };
        var bridge = new SettingsBridge(settings);
        var modifierSystem = new HiverModifierSystem(database: null, bridge);
        using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem]);
        try
        {
            FogmenRaces.RegisterPlayableFogmanRace(Owner, ChildRaceId);

            var race = new RaceData
            {
                StringId = ChildRaceId,
                Name = "Deadhive Child",
                WeatherImmunity = [WeatherAffecting.Acid],
            };
            var child = testWorld.SpawnPlayer("Deadhive Child", Vector3.Zero, race: race);
            child.Cold.Stats = new CharacterStats();

            modifierSystem.Ready(testWorld.World, fromSave: false);
            testWorld.RunTicks(1);
            Assert.False(child.Cold.Race!.ImmuneTo(WeatherAffecting.Acid));

            FogmenRaces.UnregisterOwner(Owner);
            testWorld.RunTicks(2);
            Assert.True(child.Cold.Race.ImmuneTo(WeatherAffecting.Acid));
        }
        finally
        {
            FogmenRaces.UnregisterOwner(Owner);
        }
    }

    [Fact]
    public void WeatherSystemDamagesPlayableFogmanInAcidRainOnlyWhenToggleIsOff()
    {
        var settings = new HiveSettings { DeadhiveAcidImmunity = true };
        var bridge = new SettingsBridge(settings);
        var modifierSystem = new HiverModifierSystem(database: null, bridge);
        var weatherSystem = new WeatherSystem(new GameConstants { BluntPermanentOrganDamage = 0.2f });
        using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem, weatherSystem]);
        testWorld.World.Weather = new ForcedAcidRainSource();

        var fogRace = new RaceData
        {
            StringId = FogmenRaces.PlayableWorkerId,
            Name = "Deadhive Worker",
            WeatherImmunity = [WeatherAffecting.Acid],
        };
        var westernRace = new RaceData
        {
            StringId = "18960-gamedata.base",
            Name = "Hive Worker Drone",
            WeatherImmunity = [WeatherAffecting.Acid],
        };

        var fogman = testWorld.SpawnPlayer("Foggy", new Vector3(10f, 0f, 10f), race: fogRace);
        fogman.Cold.Stats = new CharacterStats();
        var western = testWorld.SpawnPlayer("Beep", new Vector3(12f, 0f, 10f), race: westernRace);
        western.Cold.Stats = new CharacterStats();

        modifierSystem.Ready(testWorld.World, fromSave: false);

        float fogStartFlesh = fogman.Cold.Medical!.Parts[0].Flesh;
        float westernStartFlesh = western.Cold.Medical!.Parts[0].Flesh;

        // Default On: neither character takes acid rain damage.
        testWorld.RunTicks(30);
        Assert.Equal(fogStartFlesh, fogman.Cold.Medical.Parts[0].Flesh);
        Assert.Equal(0f, fogman.Cold.Medical.Parts[0].Stun);
        Assert.Equal(westernStartFlesh, western.Cold.Medical.Parts[0].Flesh);

        // Toggle Off live: Deadhive burns while Western Hiver stays untouched.
        settings.DeadhiveAcidImmunity = false;
        testWorld.RunTicks(60);
        Assert.True(fogman.Cold.Medical.Parts[0].Flesh < fogStartFlesh, "Playable Deadhive should burn in acid rain when DeadhiveAcidImmunity is Off.");
        Assert.Equal(westernStartFlesh, western.Cold.Medical.Parts[0].Flesh);
        Assert.Equal(0f, western.Cold.Medical.Parts[0].Stun);

        // Toggle back On live: damage stops immediately.
        settings.DeadhiveAcidImmunity = true;
        testWorld.RunTicks(2);
        float fleshAfterToggleBackOn = fogman.Cold.Medical.Parts[0].Flesh;
        testWorld.RunTicks(30);
        Assert.True(fogman.Cold.Medical.Parts[0].Flesh >= fleshAfterToggleBackOn);
    }
}
