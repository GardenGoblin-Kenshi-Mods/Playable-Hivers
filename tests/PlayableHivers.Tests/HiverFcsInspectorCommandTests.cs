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
        var (db, _, lineages) = BuildDatabaseWithSouthernPrinceDiff();

        string output = HiverFcsInspectorCommand.Execute(
            db,
            lineages,
            EmptyContext(["list"]),
            defaultExportDirectory: _tempDir);

        Assert.Contains(HiverRaceRegistry.SouthernPrinceId, output, StringComparison.Ordinal);
        Assert.Contains(HiverRaceRegistry.WesternQueenId, output, StringComparison.Ordinal);
        Assert.Contains(HiverRaceRegistry.VanillaHiveQueenId, output, StringComparison.Ordinal);
        Assert.Contains("bleed=", output, StringComparison.Ordinal);
    }

    [Fact]
    public void FilterByHiveAndCasteMatchesUnifiedSouthernPrinceRecord()
    {
        var (db, baseDb, lineages) = BuildDatabaseWithSouthernPrinceDiff();

        string output = HiverFcsInspectorCommand.Execute(
            db,
            lineages,
            EmptyContext(["southern", "prince"]),
            defaultExportDirectory: _tempDir,
            baseGameData: baseDb);

        Assert.Contains(HiverRaceRegistry.SouthernPrinceId, output, StringComparison.Ordinal);
        Assert.Contains("bleed rate=0.4", output, StringComparison.Ordinal);
    }

    [Fact]
    public void FilterPlayableOnlyMatchesOnlyPlayableQueensAndUnifiedHivers()
    {
        var (db, baseDb, lineages) = BuildDatabaseWithSouthernPrinceDiff();

        string output = HiverFcsInspectorCommand.Execute(
            db,
            lineages,
            EmptyContext(["western", "queen", "playable"]),
            defaultExportDirectory: _tempDir,
            baseGameData: baseDb);

        Assert.Contains(HiverRaceRegistry.WesternQueenId, output, StringComparison.Ordinal);
        Assert.DoesNotContain(HiverRaceRegistry.VanillaHiveQueenId, output, StringComparison.Ordinal);
    }

    [Fact]
    public void ExactStringIdInspectsSpecificRecord()
    {
        var (db, baseDb, lineages) = BuildDatabaseWithSouthernPrinceDiff();

        string output = HiverFcsInspectorCommand.Execute(
            db,
            lineages,
            EmptyContext([HiverRaceRegistry.SouthernPrinceId]),
            defaultExportDirectory: _tempDir,
            baseGameData: baseDb);

        Assert.Contains(HiverRaceRegistry.SouthernPrinceId, output, StringComparison.Ordinal);
        Assert.Contains("bleed rate=0.4", output, StringComparison.Ordinal);
        Assert.DoesNotContain(HiverRaceRegistry.WesternQueenId, output, StringComparison.Ordinal);
    }

    [Fact]
    public void DiffFlagShowsFieldDivergenceAgainstBaseGameForUnifiedRaceAndSourceForExplicitQueen()
    {
        var (db, baseDb, lineages) = BuildDatabaseWithSouthernPrinceDiff();

        string directDiff = HiverFcsInspectorCommand.Execute(
            db,
            lineages,
            EmptyContext(["southern", "prince", "--diff"]),
            defaultExportDirectory: _tempDir,
            baseGameData: baseDb);

        Assert.Contains("DIFF", directDiff, StringComparison.Ordinal);
        Assert.Contains("[base]", directDiff, StringComparison.Ordinal);
        Assert.Contains("bleed rate", directDiff, StringComparison.Ordinal);
        Assert.Contains("0.2", directDiff, StringComparison.Ordinal);
        Assert.Contains("0.4", directDiff, StringComparison.Ordinal);

        string queenDiff = HiverFcsInspectorCommand.Execute(
            db,
            lineages,
            EmptyContext([HiverRaceRegistry.WesternQueenId, "--diff"]),
            defaultExportDirectory: _tempDir,
            baseGameData: baseDb);

        Assert.Contains("DIFF", queenDiff, StringComparison.Ordinal);
        Assert.Contains(HiverRaceRegistry.VanillaHiveQueenId, queenDiff, StringComparison.Ordinal);
        Assert.Contains(HiverRaceRegistry.WesternQueenId, queenDiff, StringComparison.Ordinal);
    }

    [Fact]
    public void ExportFlagWritesCompleteJsonFileWithLiveFcsValuesAndRaceData()
    {
        var (db, baseDb, lineages) = BuildDatabaseWithSouthernPrinceDiff();
        string exportPath = Path.Combine(_tempDir, "southern-prince.json");

        string output = HiverFcsInspectorCommand.Execute(
            db,
            lineages,
            EmptyContext(["southern", "prince", "--export", exportPath]),
            defaultExportDirectory: _tempDir,
            baseGameData: baseDb);

        Assert.Contains(exportPath, output, StringComparison.Ordinal);
        Assert.True(File.Exists(exportPath));

        using var doc = JsonDocument.Parse(File.ReadAllText(exportPath));
        var records = doc.RootElement.GetProperty("records");
        Assert.Equal(1, records.GetArrayLength());

        var playable = records.EnumerateArray()
            .Single(e => e.GetProperty("stringId").GetString() == HiverRaceRegistry.SouthernPrinceId);
        Assert.Equal(0.4f, playable.GetProperty("floats").GetProperty("bleed rate").GetSingle(), precision: 3);
        Assert.Equal(0.4f, playable.GetProperty("raceData").GetProperty("bleedRate").GetSingle(), precision: 3);
        Assert.True(playable.GetProperty("bools").GetProperty("playable").GetBoolean());
    }

    [Fact]
    public void SelectedKeywordInspectsRaceOfSelectedCharacter()
    {
        var (db, baseDb, lineages) = BuildDatabaseWithSouthernPrinceDiff();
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

        string output = HiverFcsInspectorCommand.Execute(
            db,
            lineages,
            ctx,
            defaultExportDirectory: _tempDir,
            baseGameData: baseDb);

        Assert.Contains(HiverRaceRegistry.SouthernPrinceId, output, StringComparison.Ordinal);
        Assert.Contains("bleed rate=0.4", output, StringComparison.Ordinal);
    }

    [Fact]
    public void UnknownFilterReturnsClearMessageWithoutThrowing()
    {
        var (db, baseDb, lineages) = BuildDatabaseWithSouthernPrinceDiff();

        string output = HiverFcsInspectorCommand.Execute(
            db,
            lineages,
            EmptyContext(["nonexistent-caste-xyz"]),
            defaultExportDirectory: _tempDir,
            baseGameData: baseDb);

        Assert.Contains("No matching Hiver race", output, StringComparison.OrdinalIgnoreCase);
    }

    static ConsoleCommandContext EmptyContext(IReadOnlyList<string> args) => new(
        args,
        [],
        Vector3.Zero,
        new WorldSnapshot(0, []),
        Tick: 0,
        Enqueue: static _ => { });

    static (GameDatabase Db, GameDatabase BaseDb, HiveLineageData Lineages) BuildDatabaseWithSouthernPrinceDiff()
    {
        var baseDb = new GameDatabase();
        baseDb.Apply(CompatTestHarness.BuildVanillaBase(), "rebirth.mod");
        var basePrinceEdit = new FcsRecord
        {
            RecordType = FcsRecordType.Race,
            StringId = HiverRaceRegistry.VanillaSouthernPrinceId,
            Name = "Hive Prince South Hive",
            Flags = 1,
        };
        basePrinceEdit.Floats["bleed rate"] = 0.2f;
        basePrinceEdit.Floats["heal rate"] = 1.0f;
        basePrinceEdit.Floats["hunger rate"] = 0.5f;
        basePrinceEdit.Ints["stats good0"] = (int)StatsEnumerated.HiveMedic;
        baseDb.Change(basePrinceEdit, "Newwworld.mod");

        var db = new GameDatabase();
        db.Apply(CompatTestHarness.BuildVanillaBase(), "rebirth.mod");
        db.Apply(CompatTestHarness.BuildPlayableHiversStub(), "PlayableHivers.mod");
        db.Change(basePrinceEdit, "Newwworld.mod");

        var modEdit = new FcsRecord
        {
            RecordType = FcsRecordType.Race,
            StringId = HiverRaceRegistry.SouthernPrinceId,
            Name = "Hive Prince South Hive",
            Flags = 1,
        };
        modEdit.Bools["playable"] = true;
        modEdit.Floats["bleed rate"] = 0.4f;
        modEdit.Floats["heal rate"] = 2.0f;
        modEdit.Floats["hunger rate"] = 0.5f;
        modEdit.Ints["stats good0"] = (int)StatsEnumerated.Perception;
        db.Change(modEdit, "Overhaul.mod");

        return (db, baseDb, HiveLineageRegistry.ForDatabase(db));
    }
}
