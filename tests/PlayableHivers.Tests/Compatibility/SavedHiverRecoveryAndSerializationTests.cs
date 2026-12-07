using System.Numerics;
using System.Text;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Save;
using Meitou.Game.Rendering.Frame;
using Meitou.Simulation;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Verifies B-27 save safety, mid-campaign mod-removal/toggle-off recovery, <see cref="UserSettingsSnapshot"/>
/// hardening, bloodspatter 512 write caps, phantom-stub rejection, and API v4 <see cref="BirthEditorGate"/>
/// frame state machine + reset hygiene.
/// </summary>
[Collection("HarmonyTests")]
public sealed class SavedHiverRecoveryAndSerializationTests
{
    [Fact]
    public void SavedCharacterRecoveryPrefersSourceRaceWhenToggledOffAndFallsBackToBuiltInWhenModRemoved()
    {
        SavedHiverRecoveryRuntime.ResetPendingCountForTests();
        var loggedErrors = new List<string>();
        SavedHiverRecoveryRuntime.Bind(loggedErrors.Add);

        try
        {
            using var harness = new CompatTestHarness();
            var pearlSource = new FcsFile { Author = "Dudodlak", Description = "Pearl Hive", NextId = 5007400 };
            var pearlWorker = new FcsRecord { StringId = "5007282-Pearl Hive.mod", RecordType = FcsRecordType.Race, Name = "Pearl Hive Worker Drone" };
            pearlWorker.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
            pearlSource.Records.Add(pearlWorker);

            // Case 1: Compatibility toggled Off (100-PlayableHivers.mod absent, 5007282-Pearl Hive.mod STILL loaded).
            var dbToggleOff = harness.Load(
                ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
                ("PlayableHivers.mod", BuildPhWithBirthChars()),
                ("Pearl Hive.mod", pearlSource));

            var savedToggleOff = CreateSavedCharacter("PearlWorker", recordId: "105-PlayableHivers.mod", raceId: "100-PlayableHivers.mod");
            Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(savedToggleOff, dbToggleOff));
            Assert.Equal("12-PlayableHivers.mod", savedToggleOff.RecordId);
            Assert.Equal("5007282-Pearl Hive.mod", savedToggleOff.Appearance!.References["race"][0].TargetStringId);

            // Case 2: External mod completely uninstalled (both 100 and 5007282 absent -> falls back to built-in 18960-gamedata.base).
            var dbModRemoved = harness.Load(
                ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
                ("PlayableHivers.mod", BuildPhWithBirthChars()));

            var savedModRemoved = CreateSavedCharacter("PearlQueen", recordId: "108-PlayableHivers.mod", raceId: "103-PlayableHivers.mod");
            Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(savedModRemoved, dbModRemoved));
            Assert.Equal("13-PlayableHivers.mod", savedModRemoved.RecordId);
            Assert.Equal(HiverRaceRegistry.WesternQueenId, savedModRemoved.Appearance!.References["race"][0].TargetStringId);

            Assert.Equal(2, SavedHiverRecoveryRuntime.ConsumePendingRecoveredCount());
            Assert.Equal(0, SavedHiverRecoveryRuntime.ConsumePendingRecoveredCount());
            Assert.NotEmpty(loggedErrors);
        }
        finally
        {
            SavedHiverRecoveryRuntime.Bind(null);
            SavedHiverRecoveryRuntime.ResetPendingCountForTests();
        }
    }

    [Fact]
    public void UserSettingsSnapshotStopsAtFirstExistingFileAndSurvivesMalformedJson()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"ph-usercfg-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string firstPath = Path.Combine(tempDir, "first.json");
            string secondPath = Path.Combine(tempDir, "second.json");
            File.WriteAllText(firstPath, """{ "modSettings": {} }""");
            File.WriteAllText(secondPath, """{ "modSettings": { "playable-hivers": { "EnablePearlCompat": false } } }""");

            // Stops at first existing file (matching Meitou UserConfig.Load), so secondPath does not override defaults.
            var snap = UserSettingsSnapshot.Load("playable-hivers", [firstPath, secondPath]);
            Assert.True(snap.ReadBoolOrDefault("EnablePearlCompat", defaultValue: true));

            // Malformed JSON logs error and returns safe defaults without throwing.
            string badPath = Path.Combine(tempDir, "bad.json");
            File.WriteAllText(badPath, "{ not valid json");
            var errors = new List<string>();
            var badSnap = UserSettingsSnapshot.Load("playable-hivers", [badPath], errors.Add);
            Assert.True(badSnap.ReadBoolOrDefault("EnablePearlCompat", defaultValue: true));
            Assert.Single(errors);

            // Wrong JSON root/property types (e.g. array instead of object) never throw InvalidOperationException.
            string arrayPath = Path.Combine(tempDir, "array.json");
            File.WriteAllText(arrayPath, """{ "modSettings": [] }""");
            var arrSnap = UserSettingsSnapshot.Load("playable-hivers", [arrayPath]);
            Assert.True(arrSnap.ReadBoolOrDefault("EnablePearlCompat", defaultValue: true));
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public void BloodTrackerCapsWriteAt512EntriesSoRoundTripNeverDropsPayload()
    {
        var tracker = new FogmenFeedBloodTracker();
        for (ulong id = 1; id <= 600; id++)
            tracker.RecordBite(new LastingId(id), fleshRemoved: 10f + (id % 20), victimBloodHex: 0x800000u);

        Assert.Equal(600, tracker.Count);

        using var ms = new MemoryStream();
        using (var writer = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
            tracker.Write(writer);

        ms.Position = 0;
        var reloaded = new FogmenFeedBloodTracker();
        using (var reader = new BinaryReader(ms, Encoding.UTF8, leaveOpen: true))
            reloaded.Read(reader);

        Assert.Equal(FogmenFeedBloodTracker.MaxSavedSpatters, reloaded.Count);
    }

    [Fact]
    public void BirthEditorGateOpensViaModInterfaceAndQueuesKnockOutOnCloseAndResetsOnWorldChange()
    {
        BirthEditorGate.Reset();
        var enqueued = new List<SimCommand>();
        BirthEditorGate.Bind(enqueued.Add, _ => { });

        try
        {
            using var testWorld = new MeitouTestWorld(publishSnapshots: true);
            var db = new GameDatabase();
            db.Change(new FcsRecord { RecordType = FcsRecordType.Race, StringId = "18960-gamedata.base", Name = "Worker" }, "gamedata.base");
            var newborn = testWorld.SpawnPlayer(
                "Newborn",
                new Vector3(5f, 0f, 5f),
                appearance: new CharacterAppearance { Race = db.Find("18960-gamedata.base")! });
            testWorld.RunTicks(1);
            var snapshot = testWorld.World.Snapshot!;

            BirthEditorGate.Queue(newborn.Id, knockOutSeconds: 300f);

            bool editorOpen = false;
            var openedIds = new List<CharacterId>();

            // Frame 1: editor closed, newborn present -> opens editor cleanly.
            BirthEditorGate.StepFrame(
                worldNumber: 1,
                snapshot,
                isEditorOpen: () => editorOpen,
                openEditor: id => { openedIds.Add(id); editorOpen = true; return true; });
            Assert.Equal([newborn.Id], openedIds);
            Assert.Empty(enqueued);

            // Frame 2: editor still open -> no KO yet.
            BirthEditorGate.StepFrame(1, snapshot, () => editorOpen, _ => false);
            Assert.Empty(enqueued);

            // Frame 3: player closes editor -> enqueues NewbornKnockOutCommand(300s).
            editorOpen = false;
            BirthEditorGate.StepFrame(1, snapshot, () => editorOpen, _ => false);
            var ko = Assert.IsType<NewbornKnockOutCommand>(Assert.Single(enqueued));
            Assert.Equal(newborn.Id, ko.Newborn);
            Assert.Equal(300f, ko.Seconds);

            // World change resets pending queue cleanly without leaking commands.
            BirthEditorGate.Queue(newborn.Id, knockOutSeconds: 600f);
            BirthEditorGate.StepFrame(worldNumber: 2, snapshot, () => false, id => { openedIds.Add(id); return true; });
            Assert.Single(openedIds);
        }
        finally
        {
            BirthEditorGate.Reset();
        }
    }

    [Fact]
    public void BirthEditorDrawnPatchTargetResolvesAgainstMeitouClient()
    {
        Assert.NotNull(BirthEditorDrawnPatch.TargetMethod());
    }

    [Fact]
    public void BirthEditorGateClearsRagdollBonesAndRotationWhileNewbornIsInEditorAndPreservesWorldRagdolls()
    {
        BirthEditorGate.Reset();
        var enqueued = new List<SimCommand>();
        BirthEditorGate.Bind(enqueued.Add, _ => { });

        try
        {
            using var testWorld = new MeitouTestWorld(publishSnapshots: true);
            var db = new GameDatabase();
            db.Change(new FcsRecord { RecordType = FcsRecordType.Race, StringId = "18960-gamedata.base", Name = "Worker" }, "gamedata.base");
            var appearance = new CharacterAppearance { Race = db.Find("18960-gamedata.base")! };
            var newborn = testWorld.SpawnPlayer("Newborn", new Vector3(5f, 0f, 5f), appearance: appearance);
            var bystander = testWorld.SpawnPlayer("Bystander", new Vector3(8f, 0f, 5f), appearance: appearance);
            testWorld.RunTicks(1);
            var snapshot = testWorld.World.Snapshot!;

            var newbornSnapshot = snapshot.Characters.Single(character => character.Id == newborn.Id);
            var bystanderSnapshot = snapshot.Characters.Single(character => character.Id == bystander.Id);
            var ragdollBones = new BonePose(boneCount: 1);
            var leanRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.4f);

            // Before the editor opens, ragdoll bones and rotation stay intact.
            var beforeOpen = new CharacterInstance(101L, appearance, Vector3.Zero, 0f, [])
            {
                Bones = ragdollBones,
                Rotation = leanRotation,
            };
            Assert.False(BirthEditorGate.TryClearEditedCharacterRagdoll(newbornSnapshot, ref beforeOpen));
            Assert.Same(ragdollBones, beforeOpen.Bones);
            Assert.Equal(leanRotation, beforeOpen.Rotation);

            // Open the recruit editor for the knocked-out newborn.
            BirthEditorGate.Queue(newborn.Id, knockOutSeconds: 600f);
            bool isEditorOpen = false;
            BirthEditorGate.StepFrame(
                worldNumber: 1,
                snapshot,
                isEditorOpen: () => isEditorOpen,
                openEditor: _ => { isEditorOpen = true; return true; });

            // While the editor is open on newborn, its ragdoll bones and rotation are cleared so it stands on the platform.
            var whileEditing = new CharacterInstance(101L, appearance, Vector3.Zero, 0f, [])
            {
                Bones = ragdollBones,
                Rotation = leanRotation,
            };
            Assert.True(BirthEditorGate.TryClearEditedCharacterRagdoll(newbornSnapshot, ref whileEditing));
            Assert.Null(whileEditing.Bones);
            Assert.Null(whileEditing.Rotation);

            // Fast path: an already-standing instance with no ragdoll or rotation is untouched.
            var alreadyStanding = new CharacterInstance(101L, appearance, Vector3.Zero, 0f, []);
            Assert.False(BirthEditorGate.TryClearEditedCharacterRagdoll(newbornSnapshot, ref alreadyStanding));

            // Bystander is not being edited -> its world ragdoll stays intact.
            var bystanderInstance = new CharacterInstance(102L, appearance, Vector3.Zero, 0f, [])
            {
                Bones = ragdollBones,
                Rotation = leanRotation,
            };
            Assert.False(BirthEditorGate.TryClearEditedCharacterRagdoll(bystanderSnapshot, ref bystanderInstance));
            Assert.Same(ragdollBones, bystanderInstance.Bones);
            Assert.Equal(leanRotation, bystanderInstance.Rotation);

            // Closing the editor stops clearing ragdoll bones so world collapse resumes immediately.
            isEditorOpen = false;
            BirthEditorGate.StepFrame(worldNumber: 1, snapshot, isEditorOpen: () => isEditorOpen, openEditor: _ => false);

            var afterClose = new CharacterInstance(101L, appearance, Vector3.Zero, 0f, [])
            {
                Bones = ragdollBones,
                Rotation = leanRotation,
            };
            Assert.False(BirthEditorGate.TryClearEditedCharacterRagdoll(newbornSnapshot, ref afterClose));
            Assert.Same(ragdollBones, afterClose.Bones);
            Assert.Equal(leanRotation, afterClose.Rotation);
        }
        finally
        {
            BirthEditorGate.Reset();
        }
    }

    [Fact]
    public void NewGameDrainsPendingRecoveryCountWithoutPostingBogusToastAndRejectsPhantomStubRace()
    {
        SavedHiverRecoveryRuntime.ResetPendingCountForTests();
        SavedHiverRecoveryRuntime.Bind(_ => { });
        try
        {
            using var harness = new CompatTestHarness();
            // Phantom stub from Animation - Collection Pack.mod carrying a mesh path without real Pearl Hive.mod loaded.
            var acpStub = new FcsFile { Author = "ACP", Description = "Phantom stub", NextId = 5007400 };
            var phantomPearl = new FcsRecord { StringId = "5007282-Pearl Hive.mod", RecordType = FcsRecordType.Race, Name = "" };
            phantomPearl.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
            acpStub.Records.Add(phantomPearl);

            var db = harness.Load(
                ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
                ("PlayableHivers.mod", BuildPhWithBirthChars()),
                ("Animation - Collection Pack.mod", acpStub));

            // Recovery must reject the phantom stub and fall back to built-in Western Worker (18960-gamedata.base),
            // incrementing pending recovery count.
            var saved = CreateSavedCharacter("PearlWorker", recordId: "105-PlayableHivers.mod", raceId: "100-PlayableHivers.mod");
            Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(saved, db));
            Assert.Equal(HiveLineageRegistry.VanillaHiveWorkerId, saved.Appearance!.References["race"][0].TargetStringId);

            // Starting a New Game (fromSave: false) must drain the pending count without posting a save-recovery toast.
            using var testWorld = new MeitouTestWorld();
            var normalizer = new HiverCompatNormalizationSystem(data: null, _ => { });
            normalizer.Ready(testWorld.World, fromSave: false);

            Assert.Empty(testWorld.World.TakeMessages());
            Assert.Equal(0, SavedHiverRecoveryRuntime.ConsumePendingRecoveredCount());
        }
        finally
        {
            SavedHiverRecoveryRuntime.Bind(null);
            SavedHiverRecoveryRuntime.ResetPendingCountForTests();
        }
    }

    [Fact]
    public void BirthEditorGateDeferredResetClearsPendingStateOnNextHostFrame()
    {
        BirthEditorGate.Reset();
        var enqueued = new List<SimCommand>();
        BirthEditorGate.Bind(enqueued.Add, _ => { });
        try
        {
            using var testWorld = new MeitouTestWorld(publishSnapshots: true);
            var db = new GameDatabase();
            db.Change(new FcsRecord { RecordType = FcsRecordType.Race, StringId = "18960-gamedata.base", Name = "Worker" }, "gamedata.base");
            var newborn = testWorld.SpawnPlayer(
                "Newborn",
                Vector3.Zero,
                appearance: new CharacterAppearance { Race = db.Find("18960-gamedata.base")! });
            testWorld.RunTicks(1);
            var snapshot = testWorld.World.Snapshot!;

            BirthEditorGate.Queue(newborn.Id, knockOutSeconds: 300f);
            BirthEditorGate.RequestResetFromWorldReady();

            bool opened = false;
            BirthEditorGate.StepFrame(1, snapshot, () => false, _ => { opened = true; return true; });
            Assert.False(opened);
            Assert.Empty(enqueued);
        }
        finally
        {
            BirthEditorGate.Reset();
        }
    }

    [Fact]
    public void CompatSessionScrubsRemovedTombstoneOnReappendReadsAddedBoolAndClearsDisabledHive()
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(("gamedata.base", CompatTestHarness.BuildVanillaBase()));
        var session = CompatTestHarness.CreateSession(db);

        // 1. Remove then re-append on an existing record must scrub the stale Removed tombstone.
        Assert.False(session.TryAppendReference("42901-rebirth.mod", "races", "18960-gamedata.base"));
        Assert.True(session.TryRemoveReference("42901-rebirth.mod", "races", "18960-gamedata.base"));
        Assert.True(session.TryAppendReference("42901-rebirth.mod", "races", "18960-gamedata.base"));
        var pendingRefs = session.PendingEdits["42901-rebirth.mod"].References["races"];
        Assert.DoesNotContain(pendingRefs, r => r.TargetStringId == "18960-gamedata.base" && r.IsRemoved);

        // 2. ReadEffectiveBool must inspect session.AddedRecords (e.g. newly added Queen with no shirts = true).
        var addedQueen = session.AddRecord("999-test.mod", FcsRecordType.Race, "Added Queen");
        addedQueen.Bools["no shirts"] = true;
        Assert.True(CompatRaceMechanics.ReadEffectiveBool(session, "999-test.mod", "no shirts", fallback: false));

        // 3. HiveLineageData.MarkHiveLoaded(hive, isEnabled: false) clears a previously-enabled Hive.
        var lineages = new HiveLineageData();
        lineages.MarkHiveLoaded(HiveId.Pearl, isEnabled: true);
        Assert.True(lineages.IsHiveEnabled(HiveId.Pearl));
        lineages.MarkHiveLoaded(HiveId.Pearl, isEnabled: false);
        Assert.False(lineages.IsHiveEnabled(HiveId.Pearl));
    }

    static FcsFile BuildPhWithBirthChars()
    {
        var mod = CompatTestHarness.BuildPlayableHiversStub();
        mod.Records.Add(new FcsRecord { StringId = "12-PlayableHivers.mod", RecordType = FcsRecordType.Character, Name = "Worker Drone" });
        mod.Records.Add(new FcsRecord { StringId = "13-PlayableHivers.mod", RecordType = FcsRecordType.Character, Name = "Hive Queen" });
        return mod;
    }

    static SaveCharacter CreateSavedCharacter(string name, string recordId, string raceId) =>
        TestFixtures.CreateSavedCharacter(name, recordId, raceId);
}
