using System.Numerics;
using System.Text.Json;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Modding;
using Meitou.Simulation;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Compatibility;
using Xunit;

namespace PlayableHivers.Tests;

public sealed class HiverFcsInspectorCommandTests : IDisposable
{
    readonly string _tempDir;

    public HiverFcsInspectorCommandTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "ph-fcs-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public void ListModeListsActivePlayableAndNpcHiverRacesWithBleedRate()
    {
        var (db, lineages) = BuildDatabaseWithSouthernPrinceDiff();

        string output = HiverFcsInspectorCommand.Execute(
            db,
            lineages,
            EmptyContext(["list"]),
            defaultExportDirectory: _tempDir);

        Assert.Contains(HiverRaceRegistry.SouthernPrinceId, output, StringComparison.Ordinal);
        Assert.Contains(HiverRaceRegistry.VanillaSouthernPrinceId, output, StringComparison.Ordinal);
        Assert.Contains("bleed=", output, StringComparison.Ordinal);
    }

    [Fact]
    public void FilterByHiveAndCasteMatchesBothPlayableAndNpcSouthernPrince()
    {
        var (db, lineages) = BuildDatabaseWithSouthernPrinceDiff();

        string output = HiverFcsInspectorCommand.Execute(
            db,
            lineages,
            EmptyContext(["southern", "prince"]),
            defaultExportDirectory: _tempDir);

        Assert.Contains(HiverRaceRegistry.SouthernPrinceId, output, StringComparison.Ordinal);
        Assert.Contains(HiverRaceRegistry.VanillaSouthernPrinceId, output, StringComparison.Ordinal);
        Assert.Contains("bleed rate=0.4", output, StringComparison.Ordinal);
        Assert.Contains("bleed rate=0.2", output, StringComparison.Ordinal);
    }

    [Fact]
    public void FilterPlayableOnlyMatchesOnlyPlayableSouthernPrince()
    {
        var (db, lineages) = BuildDatabaseWithSouthernPrinceDiff();

        string output = HiverFcsInspectorCommand.Execute(
            db,
            lineages,
            EmptyContext(["southern", "prince", "playable"]),
            defaultExportDirectory: _tempDir);

        Assert.Contains(HiverRaceRegistry.SouthernPrinceId, output, StringComparison.Ordinal);
        Assert.DoesNotContain(HiverRaceRegistry.VanillaSouthernPrinceId, output, StringComparison.Ordinal);
    }

    [Fact]
    public void ExactStringIdInspectsSpecificRecord()
    {
        var (db, lineages) = BuildDatabaseWithSouthernPrinceDiff();

        string output = HiverFcsInspectorCommand.Execute(
            db,
            lineages,
            EmptyContext([HiverRaceRegistry.SouthernPrinceId]),
            defaultExportDirectory: _tempDir);

        Assert.Contains(HiverRaceRegistry.SouthernPrinceId, output, StringComparison.Ordinal);
        Assert.Contains("bleed rate=0.4", output, StringComparison.Ordinal);
        Assert.DoesNotContain(HiverRaceRegistry.VanillaSouthernPrinceId, output, StringComparison.Ordinal);
    }

    [Fact]
    public void DiffFlagShowsFieldAndRaceStatDivergenceBetweenNpcAndPlayable()
    {
        var (db, lineages) = BuildDatabaseWithSouthernPrinceDiff();

        string output = HiverFcsInspectorCommand.Execute(
            db,
            lineages,
            EmptyContext(["southern", "prince", "--diff"]),
            defaultExportDirectory: _tempDir);

        Assert.Contains("DIFF", output, StringComparison.Ordinal);
        Assert.Contains("bleed rate", output, StringComparison.Ordinal);
        Assert.Contains("0.2", output, StringComparison.Ordinal);
        Assert.Contains("0.4", output, StringComparison.Ordinal);
    }

    [Fact]
    public void ExportFlagWritesCompleteJsonFileWithLiveFcsValuesAndRaceData()
    {
        var (db, lineages) = BuildDatabaseWithSouthernPrinceDiff();
        string exportPath = Path.Combine(_tempDir, "southern-prince.json");

        string output = HiverFcsInspectorCommand.Execute(
            db,
            lineages,
            EmptyContext(["southern", "prince", "--export", exportPath]),
            defaultExportDirectory: _tempDir);

        Assert.Contains(exportPath, output, StringComparison.Ordinal);
        Assert.True(File.Exists(exportPath));

        using var doc = JsonDocument.Parse(File.ReadAllText(exportPath));
        var records = doc.RootElement.GetProperty("records");
        Assert.Equal(2, records.GetArrayLength());

        var playable = records.EnumerateArray()
            .Single(e => e.GetProperty("stringId").GetString() == HiverRaceRegistry.SouthernPrinceId);
        Assert.Equal(0.4f, playable.GetProperty("floats").GetProperty("bleed rate").GetSingle(), precision: 3);
        Assert.Equal(0.4f, playable.GetProperty("raceData").GetProperty("bleedRate").GetSingle(), precision: 3);
        Assert.True(playable.GetProperty("bools").GetProperty("playable").GetBoolean());

        var npc = records.EnumerateArray()
            .Single(e => e.GetProperty("stringId").GetString() == HiverRaceRegistry.VanillaSouthernPrinceId);
        Assert.Equal(0.2f, npc.GetProperty("floats").GetProperty("bleed rate").GetSingle(), precision: 3);
    }

    [Fact]
    public void SelectedKeywordInspectsRaceOfSelectedCharacter()
    {
        var (db, lineages) = BuildDatabaseWithSouthernPrinceDiff();
        var selectedId = new CharacterId(1, 1);
        var appearance = new CharacterAppearance
        {
            Race = db.Find(HiverRaceRegistry.SouthernPrinceId)!,
        };
        var snapshot = new WorldSnapshot(
            10,
            [new CharacterSnapshot(selectedId, appearance, Vector3.Zero, 0f, [])]);
        var ctx = new ConsoleCommandContext(
            ["selected"],
            [selectedId],
            Vector3.Zero,
            snapshot,
            Tick: 10,
            Enqueue: static _ => { });

        string output = HiverFcsInspectorCommand.Execute(db, lineages, ctx, defaultExportDirectory: _tempDir);

        Assert.Contains(HiverRaceRegistry.SouthernPrinceId, output, StringComparison.Ordinal);
        Assert.Contains("bleed rate=0.4", output, StringComparison.Ordinal);
    }

    [Fact]
    public void UnknownFilterReturnsClearMessageWithoutThrowing()
    {
        var (db, lineages) = BuildDatabaseWithSouthernPrinceDiff();

        string output = HiverFcsInspectorCommand.Execute(
            db,
            lineages,
            EmptyContext(["nonexistent-caste-xyz"]),
            defaultExportDirectory: _tempDir);

        Assert.Contains("No matching Hiver race", output, StringComparison.OrdinalIgnoreCase);
    }

    static ConsoleCommandContext EmptyContext(IReadOnlyList<string> args) => new(
        args,
        [],
        Vector3.Zero,
        new WorldSnapshot(0, []),
        Tick: 0,
        Enqueue: static _ => { });

    static (GameDatabase Db, HiveLineageData Lineages) BuildDatabaseWithSouthernPrinceDiff()
    {
        var db = new GameDatabase();
        db.Apply(CompatTestHarness.BuildVanillaBase(), "rebirth.mod");
        db.Apply(CompatTestHarness.BuildPlayableHiversStub(), "PlayableHivers.mod");

        var npcEdit = new FcsRecord
        {
            RecordType = FcsRecordType.Race,
            StringId = HiverRaceRegistry.VanillaSouthernPrinceId,
            Name = "Hive Prince South Hive",
            Flags = 1,
        };
        npcEdit.Floats["bleed rate"] = 0.2f;
        npcEdit.Floats["heal rate"] = 1.0f;
        npcEdit.Floats["hunger rate"] = 0.5f;
        npcEdit.Ints["stats good0"] = (int)StatsEnumerated.HiveMedic;
        db.Change(npcEdit, "Newwworld.mod");

        var playableEdit = new FcsRecord
        {
            RecordType = FcsRecordType.Race,
            StringId = HiverRaceRegistry.SouthernPrinceId,
            Name = "Southern Hive Prince",
            Flags = 1,
        };
        playableEdit.Floats["bleed rate"] = 0.4f;
        playableEdit.Floats["heal rate"] = 2.0f;
        playableEdit.Floats["hunger rate"] = 0.5f;
        playableEdit.Ints["stats good0"] = (int)StatsEnumerated.Perception;
        db.Change(playableEdit, "PlayableHivers.mod");

        return (db, HiveLineageRegistry.ForDatabase(db));
    }
}
