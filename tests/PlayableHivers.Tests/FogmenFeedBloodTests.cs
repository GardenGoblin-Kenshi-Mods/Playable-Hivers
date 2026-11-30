using System.Numerics;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using Meitou.Game.Rendering.Frame;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Weather;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

public sealed class FogmenFeedBloodTests
{
    static RaceData FogWorkerRace() => new()
    {
        StringId = FogmenRaces.PlayableWorkerId,
        Name = "Fog Worker Drone",
        BloodColour = 0x9E9921u,
        BleedRate = 1f,
    };

    static RaceData HumanRace() => new()
    {
        StringId = "17-gamedata.quack",
        Name = "Greenlander",
        BloodColour = 0x800000u,
        BleedRate = 1f,
    };

    static RaceData SouthernHiverRace() => new()
    {
        StringId = "34-PlayableHivers.mod",
        Name = "Southern Hive Worker Drone",
        BloodColour = 0xA5A32Eu,
        BleedRate = 1f,
    };

    static RaceData BloodlessOrganicRace() => new()
    {
        StringId = "bloodless-test-race",
        Name = "Dry Husk",
        BloodColour = 0x800000u,
        BleedRate = 0f,
    };

    static MedicalState CorpseMedical()
    {
        var chest = new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest", Vital = true, Type = BodyPartType.Torso }, 120, 120f);
        var leftLeg = new HealthPart(new BodyPartTemplate { StringId = "lleg", Name = "Left Leg", Vital = false, Type = BodyPartType.Leg }, 80, 80f);
        var medical = new MedicalState([chest, leftLeg]);
        medical.Kill(null);
        return medical;
    }

    [Fact]
    public void RendererPatchTargetsAndMaterialAccessorResolveAgainstMeitouClient()
    {
        Assert.NotNull(FogmenFeedBloodDrawnPatch.TargetMethod());
        Assert.NotNull(FogmenFeedBloodMaterialsPatch.TargetMethod());
        Assert.True(FogmenFeedBloodRuntime.IsMaterialAccessorReady);
    }

    [Fact]
    public void FeedingAccumulatesVictimColouredSpatterWithoutMutatingFeederMedicalState()
    {
        var settings = new HiveSettings { DeadhiveConsumeCorpses = true, DeadhiveFeedingBloodspatter = true };
        var bridge = new SettingsBridge(settings);
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { }, bindBloodRuntime: false);

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
        var feeder = testWorld.SpawnPlayer("Foggy", Vector3.Zero, race: FogWorkerRace());
        feeder.Cold.Medical!.Hunger = 0.2f;

        var corpse = testWorld.SpawnNpc("HumanBandit", new Vector3(2f, 0f, 0f), isDead: true);
        corpse.Cold.Race = HumanRace();
        corpse.Cold.Medical = CorpseMedical();

        ulong shownBloodBeforeFeed = feeder.Cold.Medical.ShownBlood;

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(60);

        // Real MedicalState stays untouched (feeding never modifies the Fogman's own injury blood).
        Assert.Equal(shownBloodBeforeFeed, feeder.Cold.Medical.ShownBlood);

        Assert.True(feedSystem.BloodTracker.TryGetActive(feeder.Id, out var spatter));
        Assert.True(spatter.Intensity > 0.2f);
        Assert.True(spatter.Colour.X > spatter.Colour.Y * 4f, $"Expected red human blood colour, got {spatter.Colour}.");

        // Head, chest, stomach, left arm, right arm receive spatter; legs remain untouched.
        byte head = (byte)(spatter.BloodAmounts & 0xFFUL);
        byte chest = (byte)((spatter.BloodAmounts >> 8) & 0xFFUL);
        byte stomach = (byte)((spatter.BloodAmounts >> 16) & 0xFFUL);
        byte leftArm = (byte)((spatter.BloodAmounts >> 24) & 0xFFUL);
        byte rightArm = (byte)((spatter.BloodAmounts >> 32) & 0xFFUL);
        byte leftLeg = (byte)((spatter.BloodAmounts >> 40) & 0xFFUL);
        byte rightLeg = (byte)((spatter.BloodAmounts >> 48) & 0xFFUL);

        Assert.True(head > leftArm && leftArm == rightArm && leftArm > chest && chest > stomach && stomach > 0);
        Assert.Equal(0, leftLeg);
        Assert.Equal(0, rightLeg);
    }

    [Fact]
    public void SlowFeedingSpeedStillAccumulatesSpatterAcrossTicks()
    {
        var settings = new HiveSettings
        {
            DeadhiveConsumeCorpses = true,
            DeadhiveFeedingSpeed = 0.05f,
            DeadhiveFeedingBloodspatter = true,
        };
        var feedSystem = new FogmenFeedSystem(data: null, new SettingsBridge(settings), _ => { }, bindBloodRuntime: false);

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
        var feeder = testWorld.SpawnPlayer("SlowFoggy", Vector3.Zero, race: FogWorkerRace());
        feeder.Cold.Medical!.Hunger = 0.2f;

        var corpse = testWorld.SpawnNpc("HumanBandit", new Vector3(2f, 0f, 0f), isDead: true);
        corpse.Cold.Race = HumanRace();
        corpse.Cold.Medical = CorpseMedical();

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(120);

        Assert.True(feedSystem.BloodTracker.TryGetActive(feeder.Id, out var spatter));
        Assert.True(spatter.Intensity > 0.02f);
    }

    [Fact]
    public void BloodlessVictimDoesNotProduceFeedingBloodspatter()
    {
        var settings = new HiveSettings { DeadhiveConsumeCorpses = true, DeadhiveFeedingBloodspatter = true };
        var feedSystem = new FogmenFeedSystem(data: null, new SettingsBridge(settings), _ => { }, bindBloodRuntime: false);

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
        var feeder = testWorld.SpawnPlayer("Foggy", Vector3.Zero, race: FogWorkerRace());
        feeder.Cold.Medical!.Hunger = 0.2f;

        var corpse = testWorld.SpawnNpc("Husk", new Vector3(2f, 0f, 0f), isDead: true);
        corpse.Cold.Race = BloodlessOrganicRace();
        corpse.Cold.Medical = CorpseMedical();

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(40);

        Assert.False(feedSystem.BloodTracker.TryGetActive(feeder.Id, out _));
        Assert.Equal(0, feedSystem.BloodTracker.Count);
    }

    [Fact]
    public void VictimBloodColoursMatchRaceAndBlendAcrossMeals()
    {
        var tracker = new FogmenFeedBloodTracker();
        var feederId = new LastingId(77);

        tracker.RecordBite(feederId, 40f, HumanRace().BloodColour);
        tracker.RecordBite(feederId, 40f, SouthernHiverRace().BloodColour);

        var settings = new HiveSettings();
        var feedSystem = new FogmenFeedSystem(data: null, new SettingsBridge(settings), _ => { }, bindBloodRuntime: false);
        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
        var feeder = testWorld.SpawnPlayer("Foggy", Vector3.Zero, race: FogWorkerRace());
        var lastingId = testWorld.World.LastingIds.GetOrGive(feeder.Id);

        tracker.Clear();
        tracker.RecordBite(lastingId, 40f, HumanRace().BloodColour);
        tracker.Tick(testWorld.World, activelyFeeding: null);
        Assert.True(tracker.TryGetActive(feeder.Id, out var redSpatter));

        tracker.RecordBite(lastingId, 40f, SouthernHiverRace().BloodColour);
        tracker.Tick(testWorld.World, activelyFeeding: null);
        Assert.True(tracker.TryGetActive(feeder.Id, out var blendedSpatter));

        Assert.True(blendedSpatter.Colour.Y > redSpatter.Colour.Y + 0.15f, "Eating a yellow-blooded hiver should shift spatter green channel upward.");
    }

    [Fact]
    public void SpatterWashesOffFasterInRainAndWaterAndClearsWhenGone()
    {
        var feedSystem = new FogmenFeedSystem(data: null, new SettingsBridge(new HiveSettings()), _ => { }, bindBloodRuntime: false);
        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);

        var dryFeeder = testWorld.SpawnPlayer("Dry", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        var rainFeeder = testWorld.SpawnPlayer("Rain", new Vector3(10f, 0f, 0f), race: FogWorkerRace());
        var wetFeeder = testWorld.SpawnPlayer("Wet", new Vector3(20f, 0f, 0f), race: FogWorkerRace());

        rainFeeder.Cold.Weather = WeatherAffecting.Rain;
        rainFeeder.Cold.WeatherStrength = 1f;
        wetFeeder.Cold.WaterState = 1;

        var dryLasting = testWorld.World.LastingIds.GetOrGive(dryFeeder.Id);
        var rainLasting = testWorld.World.LastingIds.GetOrGive(rainFeeder.Id);
        var wetLasting = testWorld.World.LastingIds.GetOrGive(wetFeeder.Id);

        feedSystem.BloodTracker.RecordBite(dryLasting, FogmenFeedBloodTracker.FullSpatterFleshHp, HumanRace().BloodColour);
        feedSystem.BloodTracker.RecordBite(rainLasting, FogmenFeedBloodTracker.FullSpatterFleshHp, HumanRace().BloodColour);
        feedSystem.BloodTracker.RecordBite(wetLasting, FogmenFeedBloodTracker.FullSpatterFleshHp, HumanRace().BloodColour);

        // Step 6 seconds (180 ticks at 1/30 s) directly so dry-plane MovementSystem does not overwrite WaterState.
        for (int tick = 0; tick < 180; tick++)
            feedSystem.SlowWorld(testWorld.World);

        Assert.True(feedSystem.BloodTracker.TryGetActive(dryFeeder.Id, out var dryAfter));
        Assert.True(feedSystem.BloodTracker.TryGetActive(rainFeeder.Id, out var rainAfter));
        Assert.True(feedSystem.BloodTracker.TryGetActive(wetFeeder.Id, out var wetAfter));

        Assert.True(dryAfter.Intensity > rainAfter.Intensity, "Rain should wash spatter faster than dry air.");
        Assert.True(rainAfter.Intensity > wetAfter.Intensity, "Wading in water should wash spatter faster than rain.");

        // Another 10 seconds in water should completely wash the wading Fogman clean.
        for (int tick = 0; tick < 300; tick++)
            feedSystem.SlowWorld(testWorld.World);

        Assert.False(feedSystem.BloodTracker.TryGetActive(wetFeeder.Id, out _));
        Assert.True(feedSystem.BloodTracker.TryGetActive(dryFeeder.Id, out _));
    }

    sealed class StubWeatherSource(Func<float, float, WeatherHere?> lookup) : IWeatherSource
    {
        public WeatherHere? At(float x, float z) => lookup(x, z);
        public IReadOnlyList<WeatherAffectZone> Zones => [];
    }

    [Fact]
    public void WorldWeatherAcidRainAndWetRainWashOffAcidImmuneFogmen()
    {
        var feedSystem = new FogmenFeedSystem(data: null, new SettingsBridge(new HiveSettings()), _ => { }, bindBloodRuntime: false);
        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);

        // Place three Fogmen in different weather zones (all with cold.Weather == None, simulating acid-immune Fogmen).
        var dryFeeder = testWorld.SpawnPlayer("Dry", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        var acidRainFeeder = testWorld.SpawnPlayer("AcidRain", new Vector3(100f, 0f, 0f), race: FogWorkerRace());
        var wetRainFeeder = testWorld.SpawnPlayer("WetRain", new Vector3(200f, 0f, 0f), race: FogWorkerRace());

        testWorld.World.Weather = new StubWeatherSource((x, _) => x switch
        {
            < 50f => new WeatherHere(WeatherAffecting.None, 0f, 0f, 0f, Wetness: 0f),
            < 150f => new WeatherHere(WeatherAffecting.Acid, 1f, 0f, 0f, Wetness: 0f),
            _ => new WeatherHere(WeatherAffecting.None, 0f, 0f, 0f, Wetness: 0.8f),
        });

        feedSystem.BloodTracker.RecordBite(testWorld.World.LastingIds.GetOrGive(dryFeeder.Id), FogmenFeedBloodTracker.FullSpatterFleshHp, HumanRace().BloodColour);
        feedSystem.BloodTracker.RecordBite(testWorld.World.LastingIds.GetOrGive(acidRainFeeder.Id), FogmenFeedBloodTracker.FullSpatterFleshHp, HumanRace().BloodColour);
        feedSystem.BloodTracker.RecordBite(testWorld.World.LastingIds.GetOrGive(wetRainFeeder.Id), FogmenFeedBloodTracker.FullSpatterFleshHp, HumanRace().BloodColour);

        // Step 30 seconds (900 ticks at 1/30 s).
        for (int tick = 0; tick < 900; tick++)
            feedSystem.SlowWorld(testWorld.World);

        Assert.True(feedSystem.BloodTracker.TryGetActive(dryFeeder.Id, out var dryAfter));
        Assert.True(feedSystem.BloodTracker.TryGetActive(acidRainFeeder.Id, out var acidAfter));
        Assert.True(feedSystem.BloodTracker.TryGetActive(wetRainFeeder.Id, out var wetAfter));

        Assert.True(dryAfter.Intensity > wetAfter.Intensity + 0.1f, "Wet rain (Wetness > 0) should wash off spatter even without a combat WeatherAffecting.");
        Assert.True(wetAfter.Intensity > acidAfter.Intensity, "Full-strength acid rain (1.0) should wash faster than 0.8 wetness rain even for acid-immune Fogmen.");
    }

    [Fact]
    public void MergeBloodAmountsPreservesExistingWoundsAndAddsSpatterBytes()
    {
        // Existing blood on Left Leg (byte 5 = 200) and Head (byte 0 = 40).
        ulong existing = 40UL | (200UL << 40);
        ulong spatter = FogmenFeedBloodTracker.PackSpatterAmounts(1.0f);

        ulong merged = FogmenFeedBloodTracker.MergeBloodAmounts(existing, spatter);

        Assert.Equal(255UL, merged & 0xFFUL);
        Assert.Equal(200UL, (merged >> 40) & 0xFFUL);
        Assert.True(((merged >> 24) & 0xFFUL) > 200UL);
    }

    [Fact]
    public void DrawnBloodHookRespectsLiveSettingToggle()
    {
        var settings = new HiveSettings { DeadhiveFeedingBloodspatter = true };
        var bridge = new SettingsBridge(settings);
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { }, bindBloodRuntime: true);
        FogmenFeedBloodRuntime.Bind(bridge);
        FogmenFeedBloodRuntime.ResetRenderCachesForTests();

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
        var feeder = testWorld.SpawnPlayer("Foggy", Vector3.Zero, race: FogWorkerRace());
        var lastingId = testWorld.World.LastingIds.GetOrGive(feeder.Id);
        feedSystem.BloodTracker.RecordBite(lastingId, FogmenFeedBloodTracker.FullSpatterFleshHp, HumanRace().BloodColour);
        testWorld.RunTicks(1);

        var snapshot = new CharacterSnapshot(feeder.Id, null, Vector3.Zero, 0f, []);
        var instance = new CharacterInstance(42L, null!, Vector3.Zero, 0f, []) { Blood = 0UL };

        Assert.True(FogmenFeedBloodRuntime.TryApplyDrawnBlood(snapshot, ref instance));
        Assert.NotEqual(0UL, instance.Blood);

        // Toggle Off live -> Drawn hook stops injecting spatter immediately.
        settings.DeadhiveFeedingBloodspatter = false;
        var cleanInstance = new CharacterInstance(42L, null!, Vector3.Zero, 0f, []) { Blood = 0UL };
        Assert.False(FogmenFeedBloodRuntime.TryApplyDrawnBlood(snapshot, ref cleanInstance));
        Assert.Equal(0UL, cleanInstance.Blood);

        FogmenFeedBloodRuntime.AttachTracker(null);
        FogmenFeedBloodRuntime.ResetRenderCachesForTests();
    }

    [Fact]
    public void SaveLoadPersistsFeedingBloodspatterAndReadsLegacyV2Safely()
    {
        var settings = new HiveSettings { DeadhiveConsumeCorpses = true, DeadhiveFeedingBloodspatter = true };
        var bridge = new SettingsBridge(settings);
        var savedSystem = new FogmenFeedSystem(data: null, bridge, _ => { }, bindBloodRuntime: false);

        using var testWorld = new MeitouTestWorld(modSystems: [savedSystem]);
        var feeder = testWorld.SpawnPlayer("Foggy", Vector3.Zero, race: FogWorkerRace());
        var lastingId = testWorld.World.LastingIds.GetOrGive(feeder.Id);
        savedSystem.BloodTracker.RecordBite(lastingId, 60f, HumanRace().BloodColour);
        testWorld.RunTicks(1);

        using var v3Buffer = new MemoryStream();
        savedSystem.Write(v3Buffer);
        v3Buffer.Position = 0;

        var reloadedSystem = new FogmenFeedSystem(data: null, bridge, _ => { }, bindBloodRuntime: false);
        reloadedSystem.Read(v3Buffer);
        reloadedSystem.SlowWorld(testWorld.World);

        Assert.True(reloadedSystem.BloodTracker.TryGetActive(feeder.Id, out var restored));
        Assert.True(restored.Intensity > 0.7f);
        Assert.True(restored.Colour.X > restored.Colour.Y * 4f);

        // Legacy v2 stream (no trailing spatter section) must load without error or stale spatter.
        using var v2Buffer = new MemoryStream();
        using (var writer = new BinaryWriter(v2Buffer, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(0x50484631u);
            writer.Write(2);
            writer.Write(0);
        }

        v2Buffer.Position = 0;
        reloadedSystem.Read(v2Buffer);
        Assert.Equal(0, reloadedSystem.BloodTracker.Count);
    }

    [Fact]
    public void FeedingBloodspatterBuildupSliderScalesAccumulationAndClampsOutOfRangeValues()
    {
        var clampSettings = new HiveSettings { DeadhiveFeedingBloodspatterBuildupRate = 0.01f };
        var clampBridge = new SettingsBridge(clampSettings);
        Assert.Equal(SettingsBridge.MinDeadhiveBloodspatterRate, clampBridge.LiveDeadhiveFeedingBloodspatterBuildupRate());
        clampSettings.DeadhiveFeedingBloodspatterBuildupRate = 25f;
        Assert.Equal(SettingsBridge.MaxDeadhiveBloodspatterRate, clampBridge.LiveDeadhiveFeedingBloodspatterBuildupRate());
        clampSettings.DeadhiveFeedingBloodspatterBuildupRate = float.NaN;
        Assert.Equal(SettingsBridge.DefaultDeadhiveBloodspatterRate, clampBridge.LiveDeadhiveFeedingBloodspatterBuildupRate());

        float slowIntensity = RunFixedTicksForSpatterIntensity(buildupRate: 0.5f, ticks: 30);
        float fastIntensity = RunFixedTicksForSpatterIntensity(buildupRate: 2.0f, ticks: 30);

        Assert.True(slowIntensity > 0f);
        Assert.InRange(fastIntensity / slowIntensity, 3.8f, 4.2f);
    }

    [Fact]
    public void FeedingBloodspatterDecaySliderScalesFadeRateLiveAndClampsOutOfRangeValues()
    {
        var settings = new HiveSettings { DeadhiveFeedingBloodspatterDecayRate = 0.01f };
        var bridge = new SettingsBridge(settings);
        Assert.Equal(SettingsBridge.MinDeadhiveBloodspatterRate, bridge.LiveDeadhiveFeedingBloodspatterDecayRate());
        settings.DeadhiveFeedingBloodspatterDecayRate = 25f;
        Assert.Equal(SettingsBridge.MaxDeadhiveBloodspatterRate, bridge.LiveDeadhiveFeedingBloodspatterDecayRate());
        settings.DeadhiveFeedingBloodspatterDecayRate = float.NaN;
        Assert.Equal(SettingsBridge.DefaultDeadhiveBloodspatterRate, bridge.LiveDeadhiveFeedingBloodspatterDecayRate());

        settings.DeadhiveFeedingBloodspatterDecayRate = 0.5f;
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { }, bindBloodRuntime: false);
        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
        var feeder = testWorld.SpawnPlayer("Foggy", Vector3.Zero, race: FogWorkerRace());
        var lastingId = testWorld.World.LastingIds.GetOrGive(feeder.Id);

        feedSystem.BloodTracker.RecordBite(lastingId, FogmenFeedBloodTracker.FullSpatterFleshHp, HumanRace().BloodColour);
        for (int tick = 0; tick < 300; tick++)
            feedSystem.SlowWorld(testWorld.World);

        Assert.True(feedSystem.BloodTracker.TryGetActive(feeder.Id, out var afterSlowDecay));
        float slowDrop = 1f - afterSlowDecay.Intensity;

        // Increase decay multiplier live -> same tick count drops noticeably more intensity.
        settings.DeadhiveFeedingBloodspatterDecayRate = 4.0f;
        for (int tick = 0; tick < 300; tick++)
            feedSystem.SlowWorld(testWorld.World);

        Assert.True(feedSystem.BloodTracker.TryGetActive(feeder.Id, out var afterFastDecay));
        float fastDrop = afterSlowDecay.Intensity - afterFastDecay.Intensity;

        Assert.True(slowDrop > 0f);
        Assert.InRange(fastDrop / slowDrop, 7.5f, 8.5f);
    }

    static float RunFixedTicksForSpatterIntensity(float buildupRate, int ticks)
    {
        var settings = new HiveSettings
        {
            DeadhiveConsumeCorpses = true,
            DeadhiveFeedingBloodspatter = true,
            DeadhiveFeedingBloodspatterBuildupRate = buildupRate,
        };
        var feedSystem = new FogmenFeedSystem(data: null, new SettingsBridge(settings), _ => { }, bindBloodRuntime: false);
        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
        var feeder = testWorld.SpawnPlayer("Foggy", Vector3.Zero, race: FogWorkerRace());
        feeder.Cold.Medical!.Hunger = 0.2f;

        var corpse = testWorld.SpawnNpc("HumanBandit", new Vector3(2f, 0f, 0f), isDead: true);
        corpse.Cold.Race = HumanRace();
        corpse.Cold.Medical = CorpseMedical();

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(ticks);

        Assert.True(feedSystem.BloodTracker.TryGetActive(feeder.Id, out var spatter));
        return spatter.Intensity;
    }

    [Fact]
    public void FeedingBloodspatterToggleDoesNotAlterSimulationStateHash()
    {
        ulong hashOn = RunFeedHashWithBloodspatter(isEnabled: true);
        ulong hashOff = RunFeedHashWithBloodspatter(isEnabled: false);
        Assert.Equal(hashOn, hashOff);
    }

    static ulong RunFeedHashWithBloodspatter(bool isEnabled)
    {
        var settings = new HiveSettings
        {
            DeadhiveConsumeCorpses = true,
            DeadhiveFeedingBloodspatter = isEnabled,
        };
        var feedSystem = new FogmenFeedSystem(data: null, new SettingsBridge(settings), _ => { }, bindBloodRuntime: false);

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem], seed: 98765);
        var feeder = testWorld.SpawnPlayer("Foggy", Vector3.Zero, race: FogWorkerRace());
        feeder.Cold.Medical!.Hunger = 0.5f;

        var corpse = testWorld.SpawnNpc("Bandit", new Vector3(2f, 0f, 0f), isDead: true);
        corpse.Cold.Race = HumanRace();
        corpse.Cold.Medical = CorpseMedical();

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(30);
        return testWorld.World.StateHash();
    }
}
