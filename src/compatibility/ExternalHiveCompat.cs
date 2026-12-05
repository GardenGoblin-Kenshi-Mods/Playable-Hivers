using Meitou.Data;
using Meitou.Data.Fcs;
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
    const string HiverPersonalityId = "48770-Dialogue.mod";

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
    };

    /// <summary>Returns whether any race belonging to <paramref name="spec"/> is loaded in <paramref name="data"/>.</summary>
    public static bool IsHiveModPresent(GameDatabase data, ExternalHiveSpec spec)
    {
        if (HasRace(data, spec.SourceWorkerId)
            || HasRace(data, spec.SourceSoldierId)
            || HasRace(data, spec.SourcePrinceId)
            || HasRace(data, spec.SourceQueenId))
        {
            return true;
        }

        foreach (string altId in spec.AlternateWorkerIds)
        {
            if (HasRace(data, altId))
                return true;
        }

        foreach (string altId in spec.AlternateSoldierIds)
        {
            if (HasRace(data, altId))
                return true;
        }

        foreach (string altId in spec.AlternatePrinceIds)
        {
            if (HasRace(data, altId))
                return true;
        }

        foreach (string altId in spec.AlternateQueenIds)
        {
            if (HasRace(data, altId))
                return true;
        }

        return false;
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
        bool allowRawMeatDiet = allowRawMeatDietOverride ?? session.UserSettings.ReadBoolOrDefault(
            "PlayableHiversRawMeatDiet",
            defaultValue: true);

        session.Lineages.HasUltimateHiveMod = CompatEditSession.HasModHeaderOrFallback(
            session.Data,
            "Ultimate Hive Mod.mod",
            db => db.Find("27-Ultimate Hive Mod.mod") is { Type: FcsRecordType.RaceGroup }
                || db.Find(HiveLineageRegistry.UhmDeadhiveGroupId) is { Type: FcsRecordType.RaceGroup });

        if (session.Lineages.HasUltimateHiveMod)
            session.Lineages.SuppressRaceGroupInCreation(HiveLineageRegistry.UhmDeadhiveGroupId);

        session.Lineages.HasUniversalWastelandExpansion = CompatEditSession.HasModHeaderOrFallback(
            session.Data,
            HivesExpanded.UniversalWastelandExpansionModFileName,
            db => db.Find("5007824-Universal Wasteland Expansion.mod") is { Type: FcsRecordType.RaceGroup }
                || db.Find(HiveLineageRegistry.UweDeadhiveGroupId) is { Type: FcsRecordType.RaceGroup });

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
                if (CloneExternalHive(session, spec, allowRawMeatDiet))
                    totalClonedHives++;
            });
        }

        return totalClonedHives;
    }

    static bool CloneExternalHive(CompatEditSession session, ExternalHiveSpec spec, bool allowRawMeatDiet)
    {
        string? workerSource = ResolveFirstPresentRace(session.Data, spec.SourceWorkerId, spec.AlternateWorkerIds);
        string? soldierSource = ResolveFirstPresentRace(session.Data, spec.SourceSoldierId, spec.AlternateSoldierIds);
        string? princeSource = ResolveFirstPresentRace(session.Data, spec.SourcePrinceId, spec.AlternatePrinceIds);
        string? queenSource = ResolveFirstPresentRace(session.Data, spec.SourceQueenId, spec.AlternateQueenIds);
        string? praetorianSource = ResolveFirstPresentRace(session.Data, spec.SourcePraetorianId, spec.AlternatePraetorianIds);

        // Guard against orphan companion patches loaded without their base Hive mod (e.g., Pearl queen patch.mod
        // without Pearl Hive.mod): skip activation so the Queen never falls back to Western birth templates.
        if (workerSource is null && soldierSource is null && princeSource is null
            && (spec.QueenPatchModFile is not null || spec.PraetorianPatchModFile is not null))
        {
            session.Log(FormattableString.Invariant(
                $"compat ExternalHive ({spec.DisplayName}): base Hive castes absent (companion patch loaded alone) — skipping registration"));
            return false;
        }

        string? targetGroupId = ResolveTargetRaceGroupId(session.Data, spec);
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

        // Suppress any non-chosen duplicate race groups for correlated lineages (e.g. UWE Northern 5007825 and/or
        // UHM Northern 23 when standalone Northern Hive Race.mod 10 is present, or UHM 23 when UWE 5007825 is chosen),
        // and remove any active lineage race (e.g., fallback Praetorian 5032401 / 22) from the suppressed group so
        // DialogueDatabase.RaceGroupOf (last group wins) keeps same-race parity with targetGroupId.
        string?[] activeLineageRaces = [workerSource, soldierSource, princeSource, queenSource, praetorianSource];
        foreach (string altGroupId in spec.AlternateRaceGroupIds)
        {
            if (!string.Equals(targetGroupId, altGroupId, StringComparison.Ordinal)
                && session.Data.Find(altGroupId) is { Type: FcsRecordType.RaceGroup })
            {
                session.Lineages.SuppressRaceGroupInCreation(altGroupId);
                foreach (string? activeRaceId in activeLineageRaces)
                {
                    if (!string.IsNullOrEmpty(activeRaceId))
                        session.TryRemoveReference(altGroupId, "races", activeRaceId);
                }
            }
        }

        // Special handling for Pearl Hive Executor (5007342-Pearl Hive.mod):
        // - When Pearl Hive Praetorian.mod is loaded, suppress 5007342 from creation (replaced by Praetorian).
        // - When UHM unlocks 5007342 without Pearl Hive Praetorian.mod, keep it registered under HiveId.Pearl so per-Hive settings apply cleanly.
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
                session.Lineages.RegisterUnclonedHiveRace(HiveId.Pearl, HiveCaste.Soldier, HiveLineageRegistry.PearlExecutorRaceId);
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
                $"compat ExternalHive ({spec.DisplayName}): configured {clonedCastes} caste(s) directly in-place (queen={hasQueen}, praetorian={hasPraetorian}, rawMeatDiet={allowRawMeatDiet})"));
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
        if (caste is HiveCaste.Soldier or HiveCaste.Praetorian)
            edit.Bools["no hats"] = true;

        if (string.IsNullOrWhiteSpace(source.GetPath("editor limits")))
            edit.Filenames["editor limits"] = FallbackLimitsForCaste(caste);

        if (caste == HiveCaste.Queen)
            NormalizeExternalQueen(edit, source);

        // Non-destructive Acid immunity append (preserves DustStorm, Burning, Gas, etc.).
        // Raw foods diet is reconciled authoritatively per Hive in CompatRaceMechanics.ApplyRawFoodsDiet.
        CompatRaceMechanics.AppendWeatherImmunity(session, sourceRaceId, WeatherAffecting.Acid);

        if (session.Data.Find(spawnCharId) is null)
        {
            var spawnChar = session.AddRecord(spawnCharId, FcsRecordType.Character, cleanName);
            PopulateBirthCharacter(spawnChar, sourceRaceId, caste);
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

    static void NormalizeExternalQueen(FcsRecord edit, GameRecord source)
    {
        edit.Bools["is robot"] = false;

        // Fix zero-hunger Queens (e.g. Dark Hive Queen 5007287 has hunger rate = 0.0) while preserving
        // authored positive organic rates (e.g. Primordial Hive Queen 5011714's 2.0 or Pearl Queen's 3.0).
        if (!source.Floats.TryGetValue("hunger rate", out float hungerRate) || hungerRate <= 0f)
            edit.Floats["hunger rate"] = 3.0f;

        // Upgrade slow NPC Queen speeds (20/30) to playable 60/90 floor without nerfing faster Queens (Dark Queen 80/135).
        int currentMin = source.Ints.GetValueOrDefault("speed min skill", 0);
        int currentMax = source.Ints.GetValueOrDefault("speed max skill", 0);
        edit.Ints["speed min skill"] = Math.Max(currentMin, 60);
        edit.Ints["speed max skill"] = Math.Max(currentMax, 90);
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
        if (data.Find(spec.PrimaryRaceGroupId) is { Type: FcsRecordType.RaceGroup })
            return spec.PrimaryRaceGroupId;

        foreach (string altGroupId in spec.AlternateRaceGroupIds)
        {
            if (data.Find(altGroupId) is { Type: FcsRecordType.RaceGroup })
                return altGroupId;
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

    static void PopulateBirthCharacter(FcsRecord record, string raceId, HiveCaste caste)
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
            record.References["personality"] = [new FcsReference("17196-Dialogue.mod", 0, 0, 0)];
        }
        else
        {
            record.Floats["faction importance"] = 0.05f;
            record.Floats["money item prob"] = 0f;
            record.Ints["NPC class"] = 4;
            record.References["dialogue package"] = [new FcsReference(HiverDialoguePackageId, 0, 0, 0)];
            record.References["personality"] = [new FcsReference(HiverPersonalityId, 0, 0, 0)];
        }

        record.References["race"] = [new FcsReference(raceId, 100, 0, 0)];
    }
}
