using System.Numerics;
using HarmonyLib;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using Meitou.Simulation;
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
        var harmony = new Harmony($"ph-acid-test-{Guid.NewGuid():N}");
        try
        {
            FogmenAcidImmunityPatch.Bind(bridge);
            harmony.Patch(
                FogmenAcidImmunityPatch.TargetMethod(),
                postfix: new HarmonyMethod(typeof(FogmenAcidImmunityPatch), "Postfix"));

            var race = new RaceData
            {
                StringId = fogRaceId,
                Name = fogRaceId,
                WeatherImmunity = [WeatherAffecting.Acid, WeatherAffecting.DustStorm],
            };

            Assert.True(settings.DeadhiveAcidImmunity);
            Assert.True(race.ImmuneTo(WeatherAffecting.Acid));
            Assert.True(race.ImmuneTo(WeatherAffecting.DustStorm));

            settings.DeadhiveAcidImmunity = false;
            Assert.False(race.ImmuneTo(WeatherAffecting.Acid));
            Assert.True(race.ImmuneTo(WeatherAffecting.DustStorm));

            settings.DeadhiveAcidImmunity = true;
            Assert.True(race.ImmuneTo(WeatherAffecting.Acid));
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }

    [Theory]
    [InlineData("18960-gamedata.base")]
    [InlineData("33-PlayableHivers.mod")]
    [InlineData("34-PlayableHivers.mod")]
    [InlineData("37-PlayableHivers.mod")]
    public void WesternAndSouthernHiversRemainAcidImmuneWhenFogmenAcidImmunityIsOff(string nonFogRaceId)
    {
        var settings = new HiveSettings { DeadhiveAcidImmunity = false };
        var bridge = new SettingsBridge(settings);
        var harmony = new Harmony($"ph-acid-nonfog-{Guid.NewGuid():N}");
        try
        {
            FogmenAcidImmunityPatch.Bind(bridge);
            harmony.Patch(
                FogmenAcidImmunityPatch.TargetMethod(),
                postfix: new HarmonyMethod(typeof(FogmenAcidImmunityPatch), "Postfix"));

            var race = new RaceData
            {
                StringId = nonFogRaceId,
                Name = nonFogRaceId,
                WeatherImmunity = [WeatherAffecting.Acid],
            };

            Assert.True(race.ImmuneTo(WeatherAffecting.Acid));
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }

    [Fact]
    public void RegisteredBridgeFogmanChildRaceObeysAcidImmunityToggleAndCleansUpOnUnregister()
    {
        const string owner = "test-bridge-mod";
        const string childRaceId = "999-test-fog-child.mod";
        var settings = new HiveSettings { DeadhiveAcidImmunity = false };
        var bridge = new SettingsBridge(settings);
        var harmony = new Harmony($"ph-acid-bridge-{Guid.NewGuid():N}");
        try
        {
            FogmenRaces.RegisterPlayableFogmanRace(owner, childRaceId);
            FogmenAcidImmunityPatch.Bind(bridge);
            harmony.Patch(
                FogmenAcidImmunityPatch.TargetMethod(),
                postfix: new HarmonyMethod(typeof(FogmenAcidImmunityPatch), "Postfix"));

            var race = new RaceData
            {
                StringId = childRaceId,
                Name = "Deadhive Child",
                WeatherImmunity = [WeatherAffecting.Acid],
            };

            Assert.False(race.ImmuneTo(WeatherAffecting.Acid));

            FogmenRaces.UnregisterOwner(owner);
            Assert.True(race.ImmuneTo(WeatherAffecting.Acid));
        }
        finally
        {
            FogmenRaces.UnregisterOwner(owner);
            harmony.UnpatchAll(harmony.Id);
        }
    }

    [Fact]
    public void WeatherSystemDamagesPlayableFogmanInAcidRainOnlyWhenToggleIsOff()
    {
        var settings = new HiveSettings { DeadhiveAcidImmunity = true };
        var bridge = new SettingsBridge(settings);
        var harmony = new Harmony($"ph-acid-weather-{Guid.NewGuid():N}");
        try
        {
            FogmenAcidImmunityPatch.Bind(bridge);
            harmony.Patch(
                FogmenAcidImmunityPatch.TargetMethod(),
                postfix: new HarmonyMethod(typeof(FogmenAcidImmunityPatch), "Postfix"));

            var weatherSystem = new WeatherSystem(new GameConstants { BluntPermanentOrganDamage = 0.2f });
            using var testWorld = new MeitouTestWorld(modSystems: [weatherSystem]);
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
            var western = testWorld.SpawnPlayer("Beep", new Vector3(12f, 0f, 10f), race: westernRace);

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
            Assert.True(fogman.Cold.Medical.Parts[0].Stun > 0f, "Playable Deadhive should take acid stun damage when DeadhiveAcidImmunity is Off.");
            Assert.Equal(westernStartFlesh, western.Cold.Medical.Parts[0].Flesh);
            Assert.Equal(0f, western.Cold.Medical.Parts[0].Stun);

            // Toggle back On live: Deadhive stops taking further acid damage.
            settings.DeadhiveAcidImmunity = true;
            float fogAfterOff = fogman.Cold.Medical.Parts[0].Flesh;
            testWorld.RunTicks(30);
            Assert.Equal(fogAfterOff, fogman.Cold.Medical.Parts[0].Flesh);
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }
}
