using System.Globalization;
using System.Text;
using System.Text.Json;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Modding;
using Meitou.Simulation;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Live in-game dev-console command (<c>ph-fcs</c>) for inspecting and exporting Playable Hivers'
/// post-<c>EditData</c> / post-<c>EditLateData</c> FCS race records (and their mapped NPC sources)
/// directly from the running <see cref="GameDatabase"/>.
/// </summary>
internal static class HiverFcsInspectorCommand
{
    public const string CommandName = "ph-fcs";

    public const string Usage =
        "ph-fcs [list | all | selected | <filter...> | <recordId>] [--diff] [--export [path]]";

    public const string Help =
        "Inspect or export live post-EditData FCS values for Playable Hivers races (use --diff to compare against clean base-game or paired Queen source, e.g. 'ph-fcs southern prince --diff --export').";

    readonly record struct HiverCatalogEntry(
        GameRecord Record,
        HiveId? Hive,
        HiveCaste? Caste,
        string Role,
        string? PairedSourceId);

    readonly record struct ParsedArguments(
        List<string> Tokens,
        bool HasDiffFlag,
        bool HasExportFlag,
        string? ExportPath);

    static readonly JsonWriterOptions s_jsonOptions = new() { Indented = true };

    /// <summary>Executes the <c>ph-fcs</c> console command against the live <paramref name="database"/>.</summary>
    public static string Execute(
        GameDatabase database,
        HiveLineageData lineages,
        ConsoleCommandContext context,
        Action<string>? log = null,
        string? defaultExportDirectory = null,
        GameDatabase? baseGameData = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(lineages);
        ArgumentNullException.ThrowIfNull(context);

        var parsed = ParseArguments(context.Arguments);
        var catalog = CollectHiverCatalog(database, lineages);

        bool isListRequest = parsed.Tokens.Count == 0
            || (parsed.Tokens.Count == 1 && string.Equals(parsed.Tokens[0], "list", StringComparison.OrdinalIgnoreCase));
        if (isListRequest)
        {
            if (parsed.HasExportFlag)
                return FormatAndOptionallyExport(database, catalog, parsed, context.Tick, log, defaultExportDirectory, baseGameData);

            return FormatCatalogList(database, catalog);
        }

        List<HiverCatalogEntry> matches;
        bool isAllRequest = parsed.Tokens.Count == 1 && string.Equals(parsed.Tokens[0], "all", StringComparison.OrdinalIgnoreCase);
        bool isSelectedRequest = parsed.Tokens.Count == 1 && string.Equals(parsed.Tokens[0], "selected", StringComparison.OrdinalIgnoreCase);
        if (isAllRequest)
        {
            matches = catalog;
        }
        else if (isSelectedRequest)
        {
            matches = ResolveSelectedCharacters(database, catalog, context);
            if (matches.Count == 0)
                return "No selected character with a loaded race record found in the current snapshot.";
        }
        else
        {
            matches = ResolveFilterMatches(database, catalog, parsed.Tokens);
        }

        if (matches.Count == 0)
        {
            return FormattableString.Invariant(
                $"No matching Hiver race found for '{string.Join(' ', parsed.Tokens)}'. Run 'ph-fcs list' to see loaded Hiver races.");
        }

        return FormatAndOptionallyExport(database, matches, parsed, context.Tick, log, defaultExportDirectory, baseGameData);
    }

    static string FormatAndOptionallyExport(
        GameDatabase database,
        List<HiverCatalogEntry> matches,
        ParsedArguments parsed,
        long tick,
        Action<string>? log,
        string? defaultExportDirectory,
        GameDatabase? baseGameData)
    {
        var outputBuilder = new StringBuilder();

        if (parsed.HasExportFlag)
        {
            string exportPath = ResolveExportPath(parsed.ExportPath, parsed.Tokens, defaultExportDirectory);
            WriteJsonExport(exportPath, database, matches, tick);
            string notice = FormattableString.Invariant($"Exported {matches.Count} live FCS record(s) to: {exportPath}");
            outputBuilder.AppendLine(notice);
            log?.Invoke($"ph-fcs: {notice}");
        }

        if (parsed.HasDiffFlag)
            AppendDiffSection(outputBuilder, database, matches, baseGameData);

        foreach (var entry in matches)
            AppendRecordSummary(outputBuilder, database, entry);

        string output = outputBuilder.ToString().TrimEnd();
        log?.Invoke(FormattableString.Invariant($"ph-fcs [{string.Join(' ', parsed.Tokens)}]: matched {matches.Count} record(s)\n{output}"));
        return output;
    }

    static string FormatCatalogList(GameDatabase database, List<HiverCatalogEntry> catalog)
    {
        var outputBuilder = new StringBuilder();
        outputBuilder.AppendLine(FormattableString.Invariant($"Loaded Hiver races ({catalog.Count}):"));
        foreach (var entry in catalog)
        {
            var record = entry.Record;
            var raceData = RaceData.From(record, database);
            string modifiedBy = record.ModifiedBy.Count > 0 ? $" [mod: {string.Join(", ", record.ModifiedBy)}]" : "";
            outputBuilder.AppendLine(FormattableString.Invariant(
                $"  {record.StringId,-32} ({entry.Role,-8} {entry.Hive?.ToString() ?? "-"} {entry.Caste?.ToString() ?? "-"}) '{record.Name}' | bleed={raceData.BleedRate:G} heal={raceData.HealRate:G} hunger={raceData.HungerRate:G} blood={raceData.MinBlood:G}/{raceData.MaxBlood:G}{modifiedBy}"));
        }

        outputBuilder.AppendLine("Examples: 'ph-fcs southern prince', 'ph-fcs southern prince --diff', 'ph-fcs southern prince --export', 'ph-fcs selected --export'");
        return outputBuilder.ToString().TrimEnd();
    }

    static List<HiverCatalogEntry> CollectHiverCatalog(GameDatabase database, HiveLineageData lineages)
    {
        var entries = new List<HiverCatalogEntry>();
        var seenRaceIds = new HashSet<string>(StringComparer.Ordinal);
        var sourceByPlayableId = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var mapping in HiverRaceRegistry.All)
        {
            if (!string.Equals(mapping.SourceRaceId, mapping.SwapTargetId, StringComparison.Ordinal))
                sourceByPlayableId.TryAdd(mapping.SwapTargetId, mapping.SourceRaceId);
        }

        foreach (var mapping in lineages.GetAllDynamicMappings())
        {
            if (!string.Equals(mapping.SourceRaceId, mapping.SwapTargetId, StringComparison.Ordinal))
                sourceByPlayableId[mapping.SwapTargetId] = mapping.SourceRaceId;
        }

        // Pair explicit Southern & Deadhive Queens against vanilla Hive Queen when QueenRetexture isn't loaded.
        sourceByPlayableId.TryAdd(HiverRaceRegistry.SouthernQueenId, HiverRaceRegistry.VanillaHiveQueenId);
        sourceByPlayableId.TryAdd(HiverRaceRegistry.DeadhiveQueenId, HiverRaceRegistry.VanillaHiveQueenId);

        foreach (string raceId in lineages.GetAllActivePlayableRaceIds())
        {
            if (!seenRaceIds.Add(raceId) || database.Find(raceId) is not { Type: FcsRecordType.Race } record)
                continue;

            HiveId? hive = lineages.TryGetPlayableHive(raceId, out var resolvedHive) ? resolvedHive : null;
            HiveCaste? caste = lineages.TryGetPlayableCaste(raceId, out var resolvedCaste) ? resolvedCaste : null;
            sourceByPlayableId.TryGetValue(raceId, out string? pairedSourceId);
            entries.Add(new HiverCatalogEntry(record, hive, caste, "playable", pairedSourceId));
        }

        void AddNpcSource(string sourceId, HiveId hive, HiveCaste caste)
        {
            if (!seenRaceIds.Add(sourceId) || database.Find(sourceId) is not { Type: FcsRecordType.Race } record)
                return;

            entries.Add(new HiverCatalogEntry(record, hive, caste, "npc", null));
        }

        foreach (var mapping in HiverRaceRegistry.All)
            AddNpcSource(mapping.SourceRaceId, mapping.Hive, mapping.Caste);
        foreach (var mapping in lineages.GetAllDynamicMappings())
            AddNpcSource(mapping.SourceRaceId, mapping.Hive, mapping.Caste);

        entries.Sort(static (left, right) =>
        {
            int hiveComparison = ((int)(left.Hive ?? (HiveId)99)).CompareTo((int)(right.Hive ?? (HiveId)99));
            if (hiveComparison != 0)
                return hiveComparison;

            int casteComparison = ((int)(left.Caste ?? (HiveCaste)99)).CompareTo((int)(right.Caste ?? (HiveCaste)99));
            if (casteComparison != 0)
                return casteComparison;

            int roleComparison = StringComparer.Ordinal.Compare(left.Role, right.Role);
            return roleComparison != 0 ? roleComparison : StringComparer.Ordinal.Compare(left.Record.StringId, right.Record.StringId);
        });

        return entries;
    }

    static List<HiverCatalogEntry> ResolveSelectedCharacters(
        GameDatabase database,
        List<HiverCatalogEntry> catalog,
        ConsoleCommandContext context)
    {
        var entriesById = catalog.ToDictionary(static entry => entry.Record.StringId, StringComparer.Ordinal);
        var snapshotsById = new Dictionary<CharacterId, CharacterSnapshot>();
        foreach (var characterSnapshot in context.Snapshot.Characters)
            snapshotsById[characterSnapshot.Id] = characterSnapshot;

        var results = new List<HiverCatalogEntry>();
        var seenRaceIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var characterId in context.Selected)
        {
            if (!snapshotsById.TryGetValue(characterId, out var characterSnapshot))
                continue;

            string? raceId = characterSnapshot.Appearance?.Race?.StringId;
            if (string.IsNullOrEmpty(raceId) || !seenRaceIds.Add(raceId))
                continue;

            if (entriesById.TryGetValue(raceId, out var catalogEntry))
                results.Add(catalogEntry);
            else if (database.Find(raceId) is { } rawRecord)
                results.Add(new HiverCatalogEntry(rawRecord, null, null, "record", null));
        }

        return results;
    }

    static List<HiverCatalogEntry> ResolveFilterMatches(
        GameDatabase database,
        List<HiverCatalogEntry> catalog,
        List<string> tokens)
    {
        var entriesById = catalog.ToDictionary(static entry => entry.Record.StringId, StringComparer.Ordinal);

        // If every token is an exact loaded record StringId, inspect those exact records directly.
        var exactMatches = new List<HiverCatalogEntry>();
        bool isAllExactMatch = true;
        foreach (string token in tokens)
        {
            if (entriesById.TryGetValue(token, out var catalogEntry))
            {
                exactMatches.Add(catalogEntry);
            }
            else if (database.Find(token) is { } directRecord)
            {
                exactMatches.Add(new HiverCatalogEntry(directRecord, null, null, "record", null));
            }
            else
            {
                isAllExactMatch = false;
                break;
            }
        }

        if (isAllExactMatch && exactMatches.Count > 0)
            return exactMatches;

        var filtered = new List<HiverCatalogEntry>();
        foreach (var entry in catalog)
        {
            string haystack = FormattableString.Invariant(
                $"{entry.Record.StringId} {entry.Record.Name} {entry.Record.BaseName} {entry.Hive} {entry.Caste} {entry.Role}");
            if (tokens.All(token => haystack.Contains(token, StringComparison.OrdinalIgnoreCase)))
                filtered.Add(entry);
        }

        return filtered;
    }

    static void AppendRecordSummary(StringBuilder outputBuilder, GameDatabase database, HiverCatalogEntry entry)
    {
        var record = entry.Record;
        outputBuilder.AppendLine(FormattableString.Invariant(
            $"=== {record.StringId} '{record.Name}' ({record.Type}, {entry.Role}, Hive={entry.Hive?.ToString() ?? "-"}, Caste={entry.Caste?.ToString() ?? "-"}) ==="));
        outputBuilder.AppendLine(FormattableString.Invariant(
            $"  DefinedBy={record.DefinedBy} | ModifiedBy=[{string.Join(", ", record.ModifiedBy)}]"));

        if (record.Type == FcsRecordType.Race)
        {
            var raceData = RaceData.From(record, database);
            outputBuilder.AppendLine(FormattableString.Invariant(
                $"  RaceData: bleed={raceData.BleedRate:G}, heal={raceData.HealRate:G}, hunger={raceData.HungerRate:G}, blood={raceData.MinBlood:G}/{raceData.MaxBlood:G}, speed={raceData.SpeedMinSkill:G}-{raceData.SpeedMaxSkill:G}, combatMove={raceData.CombatMoveSpeedMult:G}, vision={raceData.VisionRangeMult:G}, noHats={raceData.NoHats}, noShirts={raceData.NoShirts}, noShoes={raceData.NoShoes}, isRobot={raceData.IsRobot}"));
            outputBuilder.AppendLine(FormattableString.Invariant(
                $"  Weather:  [{string.Join(", ", raceData.WeatherImmunity)}]"));
            outputBuilder.AppendLine(FormattableString.Invariant(
                $"  Anatomy:  {string.Join(", ", raceData.Anatomy.Select(static part => FormattableString.Invariant($"{part.Part.Name}(w={part.HitWeight},hp={part.BaseHp:0.##})")))}"));
            var statLines = Enumerable.Range(1, raceData.StatMultipliers.Length - 1)
                .Where(statIndex => MathF.Abs(raceData.StatMultipliers[statIndex] - 1f) > 0.001f)
                .Select(statIndex => FormattableString.Invariant($"{(StatsEnumerated)statIndex}={(int)MathF.Round((raceData.StatMultipliers[statIndex] - 1f) * 100f):+0;-0}%"));
            outputBuilder.AppendLine(FormattableString.Invariant($"  Stats:    {string.Join(", ", statLines)}"));
        }

        if (record.Floats.Count > 0)
        {
            outputBuilder.AppendLine("  Floats:   " + string.Join(", ", record.Floats
                .OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                .Select(static pair => FormattableString.Invariant($"{pair.Key}={pair.Value:G}"))));
        }

        if (record.Ints.Count > 0)
        {
            outputBuilder.AppendLine("  Ints:     " + string.Join(", ", record.Ints
                .OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                .Select(static pair => FormattableString.Invariant($"{pair.Key}={pair.Value}"))));
        }

        if (record.Bools.Count > 0)
        {
            outputBuilder.AppendLine("  Bools:    " + string.Join(", ", record.Bools
                .OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                .Select(static pair => $"{pair.Key}={pair.Value}")));
        }

        foreach (string listName in record.ReferenceLists.OrderBy(static key => key, StringComparer.Ordinal))
        {
            var references = record.GetReferences(listName);
            string formatted = string.Join(", ", references.Select(reference =>
            {
                string targetLabel = database.Find(reference.TargetStringId)?.Name is { Length: > 0 } targetName
                    ? $"{reference.TargetStringId}({targetName})"
                    : reference.TargetStringId;
                return FormattableString.Invariant($"{targetLabel}[{reference.Values.Value0},{reference.Values.Value1},{reference.Values.Value2}]");
            }));
            outputBuilder.AppendLine(FormattableString.Invariant($"  Ref[{listName}]: {formatted}"));
        }
    }

    static void AppendDiffSection(
        StringBuilder outputBuilder,
        GameDatabase database,
        List<HiverCatalogEntry> matches,
        GameDatabase? baseGameData)
    {
        GameRecord? left = null;
        GameRecord? right = null;
        string leftLabel = "";
        string rightLabel = "";

        if (matches.Count >= 2)
        {
            var npcEntry = matches.FirstOrDefault(static entry => string.Equals(entry.Role, "npc", StringComparison.Ordinal));
            var playableEntry = matches.FirstOrDefault(static entry => string.Equals(entry.Role, "playable", StringComparison.Ordinal));
            if (npcEntry.Record is not null && playableEntry.Record is not null)
            {
                left = npcEntry.Record;
                right = playableEntry.Record;
            }
            else
            {
                left = matches[0].Record;
                right = matches[1].Record;
            }
        }
        else if (matches.Count == 1)
        {
            var single = matches[0];
            if (single.PairedSourceId is { } sourceId
                && !string.Equals(sourceId, single.Record.StringId, StringComparison.Ordinal)
                && database.Find(sourceId) is { } sourceRecord)
            {
                left = sourceRecord;
                right = single.Record;
            }
            else
            {
                var resolvedBase = baseGameData;
                if (resolvedBase is null && GameInstall.Locate() is { } install)
                    resolvedBase = GameDatabase.Load(LoadOrder.BaseGame(install));

                if (resolvedBase?.Find(single.Record.StringId) is { } baseRecord)
                {
                    left = baseRecord;
                    right = single.Record;
                    leftLabel = " [base]";
                    rightLabel = " [live]";
                }
            }
        }

        if (left is null || right is null)
            return;

        outputBuilder.AppendLine(FormattableString.Invariant(
            $"=== DIFF {left.StringId} ('{left.Name}'{leftLabel}) -> {right.StringId} ('{right.Name}'{rightLabel}) ==="));

        int diffCount = 0;
        diffCount += AppendDictionaryDiff(outputBuilder, "Bool", left.Bools, right.Bools, static value => value.ToString());
        diffCount += AppendDictionaryDiff(outputBuilder, "Float", left.Floats, right.Floats, static value => value.ToString("G", CultureInfo.InvariantCulture));
        diffCount += AppendDictionaryDiff(outputBuilder, "Int", left.Ints, right.Ints, static value => value.ToString(CultureInfo.InvariantCulture));
        diffCount += AppendDictionaryDiff(outputBuilder, "Filename", left.Filenames, right.Filenames, static value => value);

        if (left.Type == FcsRecordType.Race && right.Type == FcsRecordType.Race)
        {
            var leftRaceData = RaceData.From(left, database);
            var rightRaceData = RaceData.From(right, database);
            int statCount = Math.Min(leftRaceData.StatMultipliers.Length, rightRaceData.StatMultipliers.Length);
            for (int statIndex = 1; statIndex < statCount; statIndex++)
            {
                if (MathF.Abs(leftRaceData.StatMultipliers[statIndex] - rightRaceData.StatMultipliers[statIndex]) > 0.001f)
                {
                    outputBuilder.AppendLine(FormattableString.Invariant(
                        $"  RaceStat {(StatsEnumerated)statIndex}: {FormatPercent(leftRaceData.StatMultipliers[statIndex])} -> {FormatPercent(rightRaceData.StatMultipliers[statIndex])}"));
                    diffCount++;
                }
            }
        }

        foreach (string listName in left.ReferenceLists.Union(right.ReferenceLists, StringComparer.Ordinal).OrderBy(static key => key, StringComparer.Ordinal))
        {
            string leftSummary = FormatReferenceSummary(left.GetReferences(listName));
            string rightSummary = FormatReferenceSummary(right.GetReferences(listName));
            if (!string.Equals(leftSummary, rightSummary, StringComparison.Ordinal))
            {
                outputBuilder.AppendLine(FormattableString.Invariant($"  Ref[{listName}]: [{leftSummary}] -> [{rightSummary}]"));
                diffCount++;
            }
        }

        if (diffCount == 0)
            outputBuilder.AppendLine("  (identical)");
    }

    static int AppendDictionaryDiff<T>(
        StringBuilder outputBuilder,
        string kind,
        IReadOnlyDictionary<string, T> left,
        IReadOnlyDictionary<string, T> right,
        Func<T, string> format)
    {
        int diffCount = 0;
        foreach (string key in left.Keys.Union(right.Keys, StringComparer.Ordinal).OrderBy(static fieldKey => fieldKey, StringComparer.Ordinal))
        {
            string? leftText = left.TryGetValue(key, out var leftValue) ? format(leftValue) : null;
            string? rightText = right.TryGetValue(key, out var rightValue) ? format(rightValue) : null;
            if (!string.Equals(leftText, rightText, StringComparison.Ordinal))
            {
                outputBuilder.AppendLine(FormattableString.Invariant($"  {kind} {key}: {leftText ?? "<missing>"} -> {rightText ?? "<missing>"}"));
                diffCount++;
            }
        }

        return diffCount;
    }

    static void WriteJsonExport(string path, GameDatabase database, List<HiverCatalogEntry> matches, long tick)
    {
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        using var stream = File.Create(path);
        using var writer = new Utf8JsonWriter(stream, s_jsonOptions);
        writer.WriteStartObject();
        writer.WriteString("exportedAtUtc", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        writer.WriteNumber("tick", tick);

        writer.WriteStartArray("loadedFiles");
        foreach (string file in database.Files)
            writer.WriteStringValue(file);
        writer.WriteEndArray();

        writer.WriteStartArray("records");
        foreach (var entry in matches)
            WriteRecordJson(writer, database, entry);
        writer.WriteEndArray();

        writer.WriteEndObject();
    }

    static void WriteRecordJson(Utf8JsonWriter writer, GameDatabase database, HiverCatalogEntry entry)
    {
        var record = entry.Record;
        writer.WriteStartObject();
        writer.WriteString("stringId", record.StringId);
        writer.WriteString("name", record.Name);
        writer.WriteString("baseName", record.BaseName);
        writer.WriteString("type", record.Type.ToString());
        writer.WriteString("role", entry.Role);
        if (entry.Hive is { } hive)
            writer.WriteString("hive", hive.ToString());
        if (entry.Caste is { } caste)
            writer.WriteString("caste", caste.ToString());
        writer.WriteString("definedBy", record.DefinedBy);

        writer.WriteStartArray("modifiedBy");
        foreach (string modName in record.ModifiedBy)
            writer.WriteStringValue(modName);
        writer.WriteEndArray();

        writer.WriteStartObject("bools");
        foreach (var pair in record.Bools.OrderBy(static item => item.Key, StringComparer.Ordinal))
            writer.WriteBoolean(pair.Key, pair.Value);
        writer.WriteEndObject();

        writer.WriteStartObject("floats");
        foreach (var pair in record.Floats.OrderBy(static item => item.Key, StringComparer.Ordinal))
            WriteFiniteNumber(writer, pair.Key, pair.Value);
        writer.WriteEndObject();

        writer.WriteStartObject("ints");
        foreach (var pair in record.Ints.OrderBy(static item => item.Key, StringComparer.Ordinal))
            writer.WriteNumber(pair.Key, pair.Value);
        writer.WriteEndObject();

        writer.WriteStartObject("strings");
        foreach (var pair in record.Strings.OrderBy(static item => item.Key, StringComparer.Ordinal))
            writer.WriteString(pair.Key, pair.Value);
        writer.WriteEndObject();

        writer.WriteStartObject("filenames");
        foreach (var pair in record.Filenames.OrderBy(static item => item.Key, StringComparer.Ordinal))
            writer.WriteString(pair.Key, pair.Value);
        writer.WriteEndObject();

        writer.WriteStartObject("references");
        foreach (string listName in record.ReferenceLists.OrderBy(static key => key, StringComparer.Ordinal))
        {
            writer.WriteStartArray(listName);
            foreach (var reference in record.GetReferences(listName))
            {
                writer.WriteStartObject();
                writer.WriteString("targetId", reference.TargetStringId);
                if (database.Find(reference.TargetStringId)?.Name is { Length: > 0 } targetName)
                    writer.WriteString("targetName", targetName);
                writer.WriteNumber("value0", reference.Values.Value0);
                writer.WriteNumber("value1", reference.Values.Value1);
                writer.WriteNumber("value2", reference.Values.Value2);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();

        if (record.Type == FcsRecordType.Race)
        {
            var raceData = RaceData.From(record, database);
            writer.WriteStartObject("raceData");
            WriteFiniteNumber(writer, "healRate", raceData.HealRate);
            WriteFiniteNumber(writer, "bleedRate", raceData.BleedRate);
            WriteFiniteNumber(writer, "hungerRate", raceData.HungerRate);
            WriteFiniteNumber(writer, "minBlood", raceData.MinBlood);
            WriteFiniteNumber(writer, "maxBlood", raceData.MaxBlood);
            writer.WriteNumber("speedMinSkill", raceData.SpeedMinSkill);
            writer.WriteNumber("speedMaxSkill", raceData.SpeedMaxSkill);
            WriteFiniteNumber(writer, "walkSpeed", raceData.WalkSpeed);
            WriteFiniteNumber(writer, "swimSpeedMult", raceData.SwimSpeedMult);
            WriteFiniteNumber(writer, "visionRangeMult", raceData.VisionRangeMult);
            WriteFiniteNumber(writer, "combatMoveSpeedMult", raceData.CombatMoveSpeedMult);
            writer.WriteBoolean("isRobot", raceData.IsRobot);
            writer.WriteBoolean("noHats", raceData.NoHats);
            writer.WriteBoolean("noShirts", raceData.NoShirts);
            writer.WriteBoolean("noShoes", raceData.NoShoes);

            writer.WriteStartArray("weatherImmunity");
            foreach (var weatherEffect in raceData.WeatherImmunity)
                writer.WriteStringValue(weatherEffect.ToString());
            writer.WriteEndArray();

            writer.WriteStartArray("anatomy");
            foreach (var bodyPart in raceData.Anatomy)
            {
                writer.WriteStartObject();
                writer.WriteString("partId", bodyPart.Part.StringId);
                writer.WriteString("partName", bodyPart.Part.Name);
                writer.WriteNumber("hitWeight", bodyPart.HitWeight);
                writer.WriteNumber("baseHp", bodyPart.BaseHp);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            writer.WriteStartObject("statMultipliers");
            for (int statIndex = 1; statIndex < raceData.StatMultipliers.Length; statIndex++)
            {
                if (MathF.Abs(raceData.StatMultipliers[statIndex] - 1f) > 0.001f)
                    writer.WriteNumber(((StatsEnumerated)statIndex).ToString(), raceData.StatMultipliers[statIndex]);
            }

            writer.WriteEndObject();

            writer.WriteStartArray("specialFood");
            foreach (string foodId in raceData.SpecialFood.OrderBy(static food => food, StringComparer.Ordinal))
                writer.WriteStringValue(foodId);
            writer.WriteEndArray();

            writer.WriteEndObject();
        }

        writer.WriteEndObject();
    }

    static string ResolveExportPath(string? explicitPath, List<string> tokens, string? defaultExportDirectory)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
            return Path.GetFullPath(explicitPath);

        string baseDirectory = !string.IsNullOrWhiteSpace(defaultExportDirectory)
            ? defaultExportDirectory
            : AppContext.BaseDirectory;
        string rawSlug = tokens.Count == 0 ? "all" : string.Join('-', tokens);
        var slugBuilder = new StringBuilder(rawSlug.Length);
        foreach (char character in rawSlug)
            slugBuilder.Append(char.IsAsciiLetterOrDigit(character) || character is '-' or '_' ? char.ToLowerInvariant(character) : '-');
        string slug = slugBuilder.ToString().Trim('-');
        if (slug.Length == 0)
            slug = "export";

        string timestamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        return Path.Combine(baseDirectory, FormattableString.Invariant($"ph-fcs-{slug}-{timestamp}.json"));
    }

    static string FormatReferenceSummary(IReadOnlyList<GameReference> references) =>
        string.Join(", ", references
            .Select(static reference => FormattableString.Invariant($"{reference.TargetStringId}({reference.Values.Value0},{reference.Values.Value1},{reference.Values.Value2})"))
            .OrderBy(static summary => summary, StringComparer.Ordinal));

    static string FormatPercent(float multiplier)
    {
        int percent = (int)MathF.Round((multiplier - 1f) * 100f);
        return percent == 0 ? "0%" : FormattableString.Invariant($"{percent:+0;-0}%");
    }

    static void WriteFiniteNumber(Utf8JsonWriter writer, string propertyName, float value)
    {
        if (float.IsFinite(value))
            writer.WriteNumber(propertyName, value);
        else
            writer.WriteNull(propertyName);
    }

    static ParsedArguments ParseArguments(IReadOnlyList<string> arguments)
    {
        var tokens = new List<string>();
        bool hasDiffFlag = false;
        bool hasExportFlag = false;
        string? exportPath = null;

        for (int index = 0; index < arguments.Count; index++)
        {
            string argument = arguments[index];
            if (string.Equals(argument, "--diff", StringComparison.OrdinalIgnoreCase))
            {
                hasDiffFlag = true;
            }
            else if (string.Equals(argument, "--export", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(argument, "--out", StringComparison.OrdinalIgnoreCase))
            {
                hasExportFlag = true;
                if (index + 1 < arguments.Count && !arguments[index + 1].StartsWith("--", StringComparison.Ordinal))
                    exportPath = arguments[++index];
            }
            else if (!string.IsNullOrWhiteSpace(argument))
            {
                tokens.Add(argument);
            }
        }

        return new ParsedArguments(tokens, hasDiffFlag, hasExportFlag, exportPath);
    }
}
