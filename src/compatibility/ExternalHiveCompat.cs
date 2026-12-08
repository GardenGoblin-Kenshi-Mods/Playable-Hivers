using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Generalized data-phase compatibility adapter for external Workshop Hiver race mods and their
/// companion Queen / Praetorian patches (<c>100</c>–<c>229-PlayableHivers.mod</c>):
/// Pearl Hive, Radiant Primordial Hive, Northern Hive Race, Dark Hive, Veil Hive, Ultimate Hive Mod
/// (Eastern + UHM Northern correlation), Hive Life (Ashland, Feral, Sandstorm, Swampland),
/// Ashen Hive, Visceral Hive, and Universal Wasteland Expansion (Midland + UWE Northern correlation).
/// Base Western/Southern/Deadhive races remain untouched; external NPC records remain untouched.
/// </summary>
static class ExternalHiveCompat
{
    const string ExiledQueenStartId = "15-PlayableHivers.mod";
    const string ExiledTroupeStartId = "49-PlayableHivers.mod";
    const string TheHiveExileStartId = "1533657-rebirth.mod";

    const string HiverDialoguePackageId = "18104-Dialogue.mod";
    const string FogmanDialoguePackageId = "42043-rebirth.mod";
    const string HiverPersonalityId = "48770-Dialogue.mod";
    const string RandomPersonalityId = "17196-Dialogue.mod";

    const string FallbackWorkerLimits = @".\data\editor\editor_data_stick_people.xml";
    const string FallbackSoldierLimits = @".\data\editor\editor_data_stick_soldier.xml";
    const string FallbackPrinceLimits = @".\data\editor\editor_data_stick_prince.xml";
    const string FallbackQueenLimits = @".\data\editor\editor_data_stick_queen.xml";

    static readonly string[] AllHiveExileStartIds =
    [
        ExiledQueenStartId,
        ExiledTroupeStartId,
        TheHiveExileStartId,
    ];

    static readonly Dictionary<string, string> s_nameFixes = new(StringComparer.Ordinal)
    {
        ["Sabdstorm Hive Queen"] = "Sandstorm Hive Queen",
        ["Dark Hive DQuen"] = "Dark Hive Queen",
        ["Ashen HIve"] = "Ashen Hive",
    };

    /// <summary>Returns whether any race belonging to <paramref name="spec"/> is loaded in <paramref name="data"/>.</summary>
    public static bool IsHiveModPresent(GameDatabase data, ExternalHiveSpec spec)
    {
        bool hasBaseCaste = HasRace(data, spec.SourceWorkerId)
            || HasRace(data, spec.SourceSoldierId)
            || HasRace(data, spec.SourcePrinceId)
            || spec.AlternateWorkerIds.Any(id => HasRace(data, id))
            || spec.AlternateSoldierIds.Any(id => HasRace(data, id))
            || spec.AlternatePrinceIds.Any(id => HasRace(data, id));

        if (hasBaseCaste)
            return true;

        // Orphan companion Queen/Praetorian patches loaded without their base Hive mod must NOT
        // mark the parent Hive loaded/enabled or register orphaned factions/starts.
        if (spec.QueenPatchModFile is not null || spec.PraetorianPatchModFile is not null)
            return false;

        return HasRace(data, spec.SourceQueenId)
            || spec.AlternateQueenIds.Any(id => HasRace(data, id));
    }

    /// <summary>
    /// Clones every loaded &amp; enabled external Hiver lineage into its deterministic <c>100</c>–<c>229</c>
    /// Playable Hivers race and birth-spawn character IDs, registers factions/starts/Queens in
    /// <see cref="CompatEditSession.Lineages"/>, and correlates UWE/UHM aliases cleanly.
    /// </summary>
    public static int EditData(
        CompatEditSession session,
        bool? allowRawMeatDietOverride = null,
        IReadOnlyDictionary<HiveId, bool>? enableOverrides = null)
    {
        _ = allowRawMeatDietOverride;

        session.Lineages.HasUltimateHiveMod = UltimateHiveModCompat.IsPresent(session.Data);

        if (session.Lineages.HasUltimateHiveMod)
            session.Lineages.SuppressRaceGroupInCreation(HiveLineageRegistry.UhmDeadhiveGroupId);

        session.Lineages.HasUniversalWastelandExpansion = UniversalWastelandExpansionCompat.IsPresent(session.Data);

        if (session.Lineages.HasUniversalWastelandExpansion)
        {
            session.Lineages.SuppressRaceGroupInCreation(HiveLineageRegistry.UweDeadhiveGroupId);
            bool useUweHooks = session.UserSettings.ReadBoolOrDefault(
                nameof(HiveSettings.UseUweTradeAndFactionHooks),
                defaultValue: true);
            if (useUweHooks
                && session.Data.Find(HiveLineageRegistry.UweWrathOfTheFogStartId) is { Type: FcsRecordType.NewGameStartoff })
            {
                session.Lineages.RegisterHiveStart(HiveLineageRegistry.UweWrathOfTheFogStartId);
            }
        }

        int totalClonedHives = 0;
        foreach (var spec in HiveLineageRegistry.ExternalSpecs)
        {
            if (!IsHiveModPresent(session.Data, spec))
                continue;

            bool isEnabled = enableOverrides is not null && enableOverrides.TryGetValue(spec.Hive, out bool overrideEnabled)
                ? overrideEnabled
                : session.UserSettings.ReadBoolOrDefault(spec.EnableSettingProperty, defaultValue: true);

            session.Lineages.MarkHiveLoaded(spec.Hive, isEnabled);

            if (!isEnabled)
            {
                session.Log(FormattableString.Invariant(
                    $"compat ExternalHive ({spec.DisplayName}): disabled by {spec.EnableSettingProperty} — skipping runtime cloning and leaving external records untouched"));
                continue;
            }

            RegisterFactionsAndStarts(session, spec);

            session.TryRunPass(FormattableString.Invariant($"ExternalHive({spec.DisplayName})"), () =>
            {
                if (CloneExternalHive(session, spec))
                    totalClonedHives++;
            });
        }

        return totalClonedHives;
    }

    static bool CloneExternalHive(CompatEditSession session, ExternalHiveSpec spec)
    {
        string? workerSource = ResolveFirstPresentRace(session.Data, spec.SourceWorkerId, spec.AlternateWorkerIds);
        string? soldierSource = ResolveFirstPresentRace(session.Data, spec.SourceSoldierId, spec.AlternateSoldierIds);
        string? princeSource = ResolveFirstPresentRace(session.Data, spec.SourcePrinceId, spec.AlternatePrinceIds);
        string? queenSource = ResolveFirstPresentRace(session.Data, spec.SourceQueenId, spec.AlternateQueenIds);
        string? praetorianSource = ResolveFirstPresentRace(session.Data, spec.SourcePraetorianId, spec.AlternatePraetorianIds);

        string? targetGroupId = EnsureTargetRaceGroup(session, spec);
        int clonedCastes = 0;

        bool hasWorker = workerSource is not null
            && ConfigureCasteDirectly(session, spec, HiveCaste.Worker, workerSource, spec.SpawnWorkerCharId, targetGroupId);
        if (hasWorker && workerSource is not null)
        {
            clonedCastes++;
            RegisterAlternateAliases(session, spec.Hive, HiveCaste.Worker, workerSource, spec.SourceWorkerId, spec.AlternateWorkerIds, workerSource);
        }

        bool hasSoldier = soldierSource is not null
            && ConfigureCasteDirectly(session, spec, HiveCaste.Soldier, soldierSource, spec.SpawnSoldierCharId, targetGroupId);
        if (hasSoldier && soldierSource is not null)
        {
            clonedCastes++;
            RegisterAlternateAliases(session, spec.Hive, HiveCaste.Soldier, soldierSource, spec.SourceSoldierId, spec.AlternateSoldierIds, soldierSource);
        }

        bool hasPrince = princeSource is not null
            && ConfigureCasteDirectly(session, spec, HiveCaste.Prince, princeSource, spec.SpawnPrinceCharId, targetGroupId);
        if (hasPrince && princeSource is not null)
        {
            clonedCastes++;
            RegisterAlternateAliases(session, spec.Hive, HiveCaste.Prince, princeSource, spec.SourcePrinceId, spec.AlternatePrinceIds, princeSource);
        }

        bool hasQueen = queenSource is not null
            && ConfigureCasteDirectly(session, spec, HiveCaste.Queen, queenSource, spec.SpawnQueenCharId, targetGroupId);
        if (hasQueen && queenSource is not null)
        {
            clonedCastes++;
            RegisterAlternateAliases(session, spec.Hive, HiveCaste.Queen, queenSource, spec.SourceQueenId, spec.AlternateQueenIds, queenSource);
        }

        bool hasPraetorian = praetorianSource is not null
            && ConfigureCasteDirectly(session, spec, HiveCaste.Praetorian, praetorianSource, spec.SpawnPraetorianCharId, targetGroupId);
        if (hasPraetorian && praetorianSource is not null)
        {
            clonedCastes++;
            RegisterAlternateAliases(session, spec.Hive, HiveCaste.Praetorian, praetorianSource, spec.SourcePraetorianId, spec.AlternatePraetorianIds, praetorianSource);
        }

        // If a loaded lineage has a Queen (or base castes) but is missing a corresponding Worker/Soldier/Prince
        // caste record, dynamically synthesize the missing base caste from a sibling race of the same lineage
        // and hook it into targetGroupId, exile starts, birth templates, and HiveLineageData just like any other caste.
        string? donorForMissingBase = workerSource ?? princeSource ?? soldierSource ?? queenSource;
        if (donorForMissingBase is not null && clonedCastes > 0)
        {
            if (!hasWorker && SynthesizeMissingBaseCaste(session, spec, HiveCaste.Worker, donorForMissingBase, spec.CloneWorkerId, spec.SpawnWorkerCharId, targetGroupId))
            {
                hasWorker = true;
                workerSource = spec.CloneWorkerId;
                clonedCastes++;
            }

            if (!hasSoldier && SynthesizeMissingBaseCaste(session, spec, HiveCaste.Soldier, donorForMissingBase, spec.CloneSoldierId, spec.SpawnSoldierCharId, targetGroupId))
            {
                hasSoldier = true;
                soldierSource = spec.CloneSoldierId;
                clonedCastes++;
            }

            if (!hasPrince && SynthesizeMissingBaseCaste(session, spec, HiveCaste.Prince, donorForMissingBase, spec.ClonePrinceId, spec.SpawnPrinceCharId, targetGroupId))
            {
                hasPrince = true;
                princeSource = spec.ClonePrinceId;
                clonedCastes++;
            }
        }

        // Unify ALL present primary and alternate races of a correlated lineage under targetGroupId
        // (and strip them from suppressed AlternateRaceGroupIds) so DialogueDatabase.RaceGroupOf
        // preserves DC_IS_SAME_RACE_AS_ME parity between player and alternate-mod NPC Hivers,
        // while keeping non-chosen alternate NPC races suppressed from character creation.
        var allPresentLineageRaces = CollectAllPresentLineageRaces(
            session.Data,
            spec,
            workerSource,
            soldierSource,
            princeSource,
            queenSource,
            praetorianSource);
        if (!string.IsNullOrEmpty(targetGroupId))
        {
            foreach (string raceId in allPresentLineageRaces)
                session.TryAppendReference(targetGroupId, "races", raceId);
        }

        foreach (string altGroupId in spec.AlternateRaceGroupIds)
        {
            if (!string.Equals(targetGroupId, altGroupId, StringComparison.Ordinal)
                && session.Data.Find(altGroupId) is { Type: FcsRecordType.RaceGroup } altGroup
                && CompatEditSession.IsRealRecord(altGroup))
            {
                session.Lineages.SuppressRaceGroupInCreation(altGroupId);
                foreach (string raceId in allPresentLineageRaces)
                    session.TryRemoveReference(altGroupId, "races", raceId);
            }
        }

        // Special handling for Pearl Hive Executor (5007342-Pearl Hive.mod):
        // - When Pearl Hive Praetorian.mod is loaded, suppress 5007342 from creation (replaced by Praetorian).
        // - When UHM unlocks 5007342 (playable=true) without Pearl Hive Praetorian.mod, include it in all playable
        //   Soldier/Praetorian lists (equipment slots, Soldier Plate Armor, raw foods, AllHiversTestStart).
        // - When unplayable (standalone Pearl Hive without UHM), keep NPC lineage mapping only.
        if (spec.Hive == HiveId.Pearl
            && session.Data.Find(HiveLineageRegistry.PearlExecutorRaceId) is { Type: FcsRecordType.Race } pearlExecutor
            && CompatEditSession.IsRealRecord(pearlExecutor))
        {
            if (hasPraetorian)
            {
                session.Lineages.SuppressRaceInCreation(HiveLineageRegistry.PearlExecutorRaceId);
            }
            else
            {
                bool isPlayableExecutor = pearlExecutor.GetBool("playable");
                session.Lineages.RegisterUnclonedHiveRace(
                    HiveId.Pearl,
                    HiveCaste.Soldier,
                    HiveLineageRegistry.PearlExecutorRaceId,
                    includeInPlayableLists: isPlayableExecutor);
                if (isPlayableExecutor && !string.IsNullOrEmpty(targetGroupId))
                    session.TryAppendReference(targetGroupId, "races", HiveLineageRegistry.PearlExecutorRaceId);
            }
        }

        // Companion patch lineage-trait parity:
        // - Pearl Hive Queen & Praetorian inherit Pearl Hive's signature DustStorm immunity, rapid healing (4.0), and low bleed (0.15).
        if (spec.Hive == HiveId.Pearl
            && (hasQueen || hasPraetorian)
            && session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.PropagatePearlTraitsToCompanions), defaultValue: true))
        {
            if (hasQueen && queenSource is not null)
                ApplyPearlCompanionTraits(session, queenSource);
            if (hasPraetorian && praetorianSource is not null)
                ApplyPearlCompanionTraits(session, praetorianSource);
        }

        // - Radiant Primordial Hive Praetorian inherits Primordial Hive's signature amphibious 3.0x swim speed.
        if (spec.Hive == HiveId.Primordial
            && hasPraetorian
            && praetorianSource is not null
            && session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.PropagatePrimordialSwimToPraetorian), defaultValue: true))
        {
            var praeEdit = session.GetOrEdit(praetorianSource);
            praeEdit.Floats["swim speed mult"] = 3.0f;
        }

        // Register dynamic QueenProfile directly on the external Queen race ID when loaded.
        if (hasQueen && queenSource is not null)
        {
            var profile = new QueenProfile(
                RaceId: queenSource,
                Worker: hasWorker ? spec.SpawnWorkerCharId : "12-PlayableHivers.mod",
                Soldier: hasSoldier ? spec.SpawnSoldierCharId : "10-PlayableHivers.mod",
                Prince: hasPrince ? spec.SpawnPrinceCharId : "11-PlayableHivers.mod",
                Queen: spec.SpawnQueenCharId,
                GiantPraetorian: hasPraetorian ? spec.SpawnPraetorianCharId : null,
                HungerCostMultiplier: 1.0f,
                NewbornKnockOutSeconds: 600f,
                Hive: spec.Hive);
            session.Lineages.RegisterQueenProfile(spec.Hive, profile);
        }

        if (clonedCastes > 0)
        {
            session.Log(FormattableString.Invariant(
                $"compat ExternalHive ({spec.DisplayName}): configured {clonedCastes} caste(s) (queen={hasQueen}, praetorian={hasPraetorian})"));
        }

        return clonedCastes > 0;
    }

    static bool ConfigureCasteDirectly(
        CompatEditSession session,
        ExternalHiveSpec spec,
        HiveCaste caste,
        string? sourceRaceId,
        string spawnCharId,
        string? targetGroupId)
    {
        if (string.IsNullOrEmpty(sourceRaceId)
            || string.Equals(sourceRaceId, HiveLineageRegistry.DarkHiveQueensPuppyId, StringComparison.Ordinal))
        {
            return false;
        }

        if (session.Data.Find(sourceRaceId) is not { Type: FcsRecordType.Race } source
            || !CompatEditSession.IsRealRecord(source))
        {
            return false;
        }

        if (source.GetPath("male mesh").Length == 0)
        {
            session.LogError(FormattableString.Invariant(
                $"compat ExternalHive ({spec.DisplayName}): skipping {sourceRaceId} ({source.Name}) — missing male mesh path"));
            return false;
        }

        string cleanName = NormalizeRaceName(source.Name);

        // Alter the external mod's race record directly in-place (zero cloned race IDs).
        var edit = session.GetOrEdit(sourceRaceId);
        if (!string.Equals(cleanName, source.Name, StringComparison.Ordinal))
        {
            edit.Name = cleanName;
            edit.Flags |= 2;
        }

        edit.Bools["playable"] = true;

        if (string.IsNullOrWhiteSpace(source.GetPath("editor limits")))
            edit.Filenames["editor limits"] = FallbackLimitsForCaste(caste);

        if (caste == HiveCaste.Queen)
            NormalizeExternalQueen(session, edit, source);

        // Non-destructive Acid immunity append (preserves DustStorm, Burning, Gas, etc.).
        // Raw foods diet is reconciled live per player character in HiverModifierSystem via ModifierTable.
        CompatRaceMechanics.AppendWeatherImmunity(session, sourceRaceId, WeatherAffecting.Acid);

        if (session.Data.Find(spawnCharId) is null)
        {
            var spawnChar = session.AddRecord(spawnCharId, FcsRecordType.Character, cleanName);
            PopulateBirthCharacter(spawnChar, sourceRaceId, spec.Hive, caste);
        }

        if (!string.IsNullOrEmpty(targetGroupId))
            session.TryAppendReference(targetGroupId, "races", sourceRaceId);

        foreach (string startId in AllHiveExileStartIds)
            session.TryAppendReference(startId, "force race", sourceRaceId);

        string sourceModFile = CompatEditSession.ResolveRealSourceModFile(source, spec.PrimaryModFile);
        session.Lineages.RegisterClonedRace(
            spec.Hive,
            caste,
            sourceRaceId,
            sourceRaceId,
            sourceModFile,
            suppressSourceInCreation: false);
        return true;
    }

    static void NormalizeExternalQueen(CompatEditSession session, FcsRecord edit, GameRecord source)
    {
        bool isOrganicQueens = session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.OrganicQueens),
            defaultValue: false);
        bool staysRobotic = !isOrganicQueens && source.GetBool("is robot", false);
        if (isOrganicQueens)
            edit.Bools["is robot"] = false;

        if (!staysRobotic)
        {
            edit.Ints["heal stat"] = (int)StatsEnumerated.HiveMedic;
        }
        else
        {
            // Preserve valid mod-authored heal stats (Robotics/HiveMedic/Medic) on robotic external Queens,
            // while repairing upstream typos (e.g. Dark Hive Queen's SmithingWeapon = 7) to Robotics (6).
            int authoredHealStat = source.Ints.GetValueOrDefault("heal stat", 0);
            if (authoredHealStat is not ((int)StatsEnumerated.Robotics or (int)StatsEnumerated.HiveMedic or (int)StatsEnumerated.Medic))
                edit.Ints["heal stat"] = (int)StatsEnumerated.Robotics;
        }

        // Fix zero-hunger Queens (e.g. Dark Hive Queen 5007287 has hunger rate = 0.0) while preserving
        // authored positive rates (e.g. Primordial Hive Queen 5011714's 2.0 or Pearl Queen's 3.0).
        if (!source.Floats.TryGetValue("hunger rate", out float hungerRate) || hungerRate <= 0f)
            edit.Floats["hunger rate"] = 3.0f;

        // Upgrade slow NPC Queen speeds (20/30) to playable 60/90 floor without nerfing faster Queens (Dark Queen 80/135).
        int currentMin = source.Ints.GetValueOrDefault("speed min skill", 0);
        int currentMax = source.Ints.GetValueOrDefault("speed max skill", 0);
        edit.Ints["speed min skill"] = Math.Max(currentMin, 60);
        edit.Ints["speed max skill"] = Math.Max(currentMax, 90);
    }

    static bool SynthesizeMissingBaseCaste(
        CompatEditSession session,
        ExternalHiveSpec spec,
        HiveCaste caste,
        string donorRaceId,
        string targetRaceId,
        string spawnCharId,
        string? targetGroupId)
    {
        if (session.Data.Find(donorRaceId) is not { Type: FcsRecordType.Race } donor
            || !CompatEditSession.IsRealRecord(donor)
            || donor.GetPath("male mesh").Length == 0)
        {
            return false;
        }

        string displayName = caste switch
        {
            HiveCaste.Worker => FormattableString.Invariant($"{spec.DisplayName} Worker Drone"),
            HiveCaste.Soldier => FormattableString.Invariant($"{spec.DisplayName} Soldier Drone"),
            HiveCaste.Prince => FormattableString.Invariant($"{spec.DisplayName} Prince"),
            _ => spec.DisplayName,
        };

        if (session.Data.Find(targetRaceId) is null)
        {
            var created = session.AddRecord(targetRaceId, FcsRecordType.Race, displayName);
            CopyRecordContents(donor, created);
            created.Bools["playable"] = true;
            created.Bools["is robot"] = false;
            created.Bools["no hats"] = caste == HiveCaste.Soldier;
            created.Bools["no shirts"] = false;
            created.Bools["no shoes"] = true;
            created.Ints["heal stat"] = (int)StatsEnumerated.HiveMedic;
            created.Filenames["editor limits"] = FallbackLimitsForCaste(caste);
            CompatRaceMechanics.AppendWeatherImmunity(session, targetRaceId, WeatherAffecting.Acid);
        }

        if (session.Data.Find(spawnCharId) is null)
        {
            var spawnChar = session.AddRecord(spawnCharId, FcsRecordType.Character, displayName);
            PopulateBirthCharacter(spawnChar, targetRaceId, spec.Hive, caste);
        }

        if (!string.IsNullOrEmpty(targetGroupId))
            session.TryAppendReference(targetGroupId, "races", targetRaceId);

        foreach (string startId in AllHiveExileStartIds)
            session.TryAppendReference(startId, "force race", targetRaceId);

        string sourceModFile = CompatEditSession.ResolveRealSourceModFile(donor, spec.PrimaryModFile);
        session.Lineages.RegisterClonedRace(
            spec.Hive,
            caste,
            targetRaceId,
            targetRaceId,
            sourceModFile,
            suppressSourceInCreation: false);
        session.Log(FormattableString.Invariant(
            $"compat ExternalHive ({spec.DisplayName}): dynamically synthesized missing {caste} caste '{targetRaceId}' from sibling '{donorRaceId}'"));
        return true;
    }

    static void CopyRecordContents(GameRecord source, FcsRecord target)
    {
        foreach (var (key, value) in source.Bools)
            target.Bools[key] = value;
        foreach (var (key, value) in source.Floats)
            target.Floats[key] = value;
        foreach (var (key, value) in source.Ints)
            target.Ints[key] = value;
        foreach (var (key, value) in source.Strings)
            target.Strings[key] = value;
        foreach (var (key, value) in source.Filenames)
            target.Filenames[key] = value;
        foreach (string category in source.ReferenceLists)
        {
            var refs = source.GetReferences(category);
            if (refs.Count == 0)
                continue;
            target.References[category] = [.. refs.Select(static r => new FcsReference(r.TargetStringId, r.Values.Value0, r.Values.Value1, r.Values.Value2))];
        }
    }

    static List<string> CollectAllPresentLineageRaces(
        GameDatabase data,
        ExternalHiveSpec spec,
        string? workerSource,
        string? soldierSource,
        string? princeSource,
        string? queenSource,
        string? praetorianSource)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        void AddIfPresent(string? id)
        {
            if (HasRace(data, id))
                ids.Add(id!);
        }

        AddIfPresent(spec.SourceWorkerId);
        AddIfPresent(spec.SourceSoldierId);
        AddIfPresent(spec.SourcePrinceId);
        AddIfPresent(spec.SourceQueenId);
        AddIfPresent(spec.SourcePraetorianId);
        foreach (string id in spec.AlternateWorkerIds) AddIfPresent(id);
        foreach (string id in spec.AlternateSoldierIds) AddIfPresent(id);
        foreach (string id in spec.AlternatePrinceIds) AddIfPresent(id);
        foreach (string id in spec.AlternateQueenIds) AddIfPresent(id);
        foreach (string id in spec.AlternatePraetorianIds) AddIfPresent(id);

        if (!string.IsNullOrEmpty(workerSource)) ids.Add(workerSource);
        if (!string.IsNullOrEmpty(soldierSource)) ids.Add(soldierSource);
        if (!string.IsNullOrEmpty(princeSource)) ids.Add(princeSource);
        if (!string.IsNullOrEmpty(queenSource)) ids.Add(queenSource);
        if (!string.IsNullOrEmpty(praetorianSource)) ids.Add(praetorianSource);

        return [.. ids.OrderBy(static id => id, StringComparer.Ordinal)];
    }

    static string? EnsureTargetRaceGroup(CompatEditSession session, ExternalHiveSpec spec)
    {
        string? resolved = ResolveTargetRaceGroupId(session.Data, spec);
        if (!string.IsNullOrEmpty(resolved))
        {
            if (session.Data.Find(resolved) is { Type: FcsRecordType.RaceGroup } existingGroup)
            {
                string cleanGroupName = NormalizeRaceName(existingGroup.Name);
                if (!string.Equals(cleanGroupName, existingGroup.Name, StringComparison.Ordinal))
                {
                    var groupEdit = session.GetOrEdit(resolved);
                    groupEdit.Name = cleanGroupName;
                    groupEdit.Flags |= 2;
                }
            }

            return resolved;
        }

        if (string.IsNullOrEmpty(spec.PrimaryRaceGroupId))
            return null;

        session.AddRecord(spec.PrimaryRaceGroupId, FcsRecordType.RaceGroup, spec.DisplayName);
        return spec.PrimaryRaceGroupId;
    }

    static void RegisterAlternateAliases(
        CompatEditSession session,
        HiveId hive,
        HiveCaste caste,
        string chosenSourceId,
        string? primaryId,
        string[] alternateIds,
        string cloneRaceId)
    {
        if (!string.IsNullOrEmpty(primaryId)
            && !string.Equals(primaryId, chosenSourceId, StringComparison.Ordinal)
            && HasRace(session.Data, primaryId))
        {
            session.Lineages.RegisterSourceAlias(hive, caste, primaryId, cloneRaceId, suppressInCreation: true);
        }

        foreach (string altId in alternateIds)
        {
            if (string.Equals(altId, chosenSourceId, StringComparison.Ordinal))
                continue;

            if (HasRace(session.Data, altId))
                session.Lineages.RegisterSourceAlias(hive, caste, altId, cloneRaceId, suppressInCreation: true);
        }
    }

    static void RegisterFactionsAndStarts(CompatEditSession session, ExternalHiveSpec spec)
    {
        foreach (string factionId in spec.NpcFactionIds)
        {
            if (session.Data.Find(factionId) is { Type: FcsRecordType.Faction })
                session.Lineages.RegisterFaction(factionId, spec.Hive);
        }

        foreach (string startId in spec.ModStartIds)
        {
            if (session.Data.Find(startId) is { Type: FcsRecordType.NewGameStartoff })
                session.Lineages.RegisterHiveStart(startId);
        }
    }

    static string? ResolveFirstPresentRace(GameDatabase data, string? primaryId, string[] alternateIds)
    {
        if (HasRace(data, primaryId))
            return primaryId;

        foreach (string altId in alternateIds)
        {
            if (HasRace(data, altId))
                return altId;
        }

        return null;
    }

    static string? ResolveTargetRaceGroupId(GameDatabase data, ExternalHiveSpec spec)
    {
        if (data.Find(spec.PrimaryRaceGroupId) is { Type: FcsRecordType.RaceGroup } primaryGroup
            && CompatEditSession.IsRealRecord(primaryGroup))
        {
            return spec.PrimaryRaceGroupId;
        }

        foreach (string altGroupId in spec.AlternateRaceGroupIds)
        {
            if (data.Find(altGroupId) is { Type: FcsRecordType.RaceGroup } altGroup
                && CompatEditSession.IsRealRecord(altGroup))
            {
                return altGroupId;
            }
        }

        return null;
    }

    static void ApplyPearlCompanionTraits(CompatEditSession session, string cloneRaceId)
    {
        CompatRaceMechanics.AppendWeatherImmunity(session, cloneRaceId, WeatherAffecting.DustStorm);
        var edit = session.GetOrEdit(cloneRaceId);
        edit.Floats["heal rate"] = 4.0f;
        edit.Floats["bleed rate"] = 0.15f;
    }

    static bool HasRace(GameDatabase data, string? id) =>
        !string.IsNullOrEmpty(id)
        && data.Find(id) is { Type: FcsRecordType.Race } race
        && CompatEditSession.IsRealRecord(race);

    static string NormalizeRaceName(string rawName)
    {
        string trimmed = rawName.Trim();
        return s_nameFixes.TryGetValue(trimmed, out string? fixedName) ? fixedName : trimmed;
    }

    static string FallbackLimitsForCaste(HiveCaste caste) => caste switch
    {
        HiveCaste.Worker => FallbackWorkerLimits,
        HiveCaste.Prince => FallbackPrinceLimits,
        HiveCaste.Queen => FallbackQueenLimits,
        _ => FallbackSoldierLimits,
    };

    static void PopulateBirthCharacter(FcsRecord record, string raceId, HiveId hive, HiveCaste caste)
    {
        record.Bools["assigns bounties"] = false;
        record.Bools["dumb"] = false;
        record.Bools["is trader"] = false;
        record.Bools["named"] = false;
        record.Bools["shaved"] = false;
        record.Bools["unique"] = false;
        record.Bools["wears uniform"] = false;
        if (caste == HiveCaste.Queen)
        {
            record.Floats["faction importance"] = 1f;
            record.Ints["armour grade"] = 1;
            record.Ints["combat stats"] = 1;
            record.Ints["female chance"] = 100;
            record.Ints["NPC class"] = 9;
            record.Ints["wages"] = 2500;
            record.References["dialogue package"] = [new FcsReference("96109-Dialogue.mod", 0, 0, 0)];
            record.References["dialogue package player"] = [new FcsReference("96109-Dialogue.mod", 0, 0, 0)];
            record.References["personality"] = [new FcsReference(RandomPersonalityId, 0, 0, 0)];
        }
        else
        {
            record.Floats["faction importance"] = 0.05f;
            record.Floats["money item prob"] = 0f;
            record.Ints["NPC class"] = 4;
            string dialoguePkg = hive is HiveId.Deadhive or HiveId.Ashen ? FogmanDialoguePackageId : HiverDialoguePackageId;
            string personality = caste == HiveCaste.Prince ? RandomPersonalityId : HiverPersonalityId;
            record.References["dialogue package"] = [new FcsReference(dialoguePkg, 0, 0, 0)];
            record.References["personality"] = [new FcsReference(personality, 0, 0, 0)];
        }

        record.References["race"] = [new FcsReference(raceId, 100, 0, 0)];
    }
}
