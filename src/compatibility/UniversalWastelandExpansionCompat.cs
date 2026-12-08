using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.World;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for <c>Universal Wasteland Expansion</c> (<c>Universal Wasteland Expansion.mod</c>,
/// Workshop <c>2142406806</c>). Propagates UWE's race-specific Hiver mechanics onto Playable Hivers'
/// vanilla-derived Hivers (<c>33</c>–<c>41</c>) and exposes clean opt-out toggles on UWE-cloned Hivers
/// (<c>68</c>–<c>70</c>, <c>120</c>–<c>124</c>, <c>220</c>–<c>224</c>), plus an explicit opt-in
/// (<see cref="HiveSettings.ExtendUweMechanicsToExternalHives"/>, default <c>true</c>) to extend UWE's
/// universal combat/animation/AI mechanics to other external playable Hive mods.
/// Never mutates external NPC records.
/// </summary>
static class UniversalWastelandExpansionCompat
{
    public const string ModFileName = "Universal Wasteland Expansion.mod";
    public const string FistsHiverWeaponId = "5037670-Universal Wasteland Expansion.mod";
    public const string LeisureAnimationFileId = "14-CBT Leisure Objects and Furniture.mod";
    public const string GetOutOfBedGoalId = "12607-gamedata.base";
    public const string DeadhiveGroupId = "44-PlayableHivers.mod";
    public const string UweDeadhiveGroupId = "5022194-Universal Wasteland Expansion.mod";
    public const string UweSouthernExileStartId = "5037173-Universal Wasteland Expansion.mod";
    public const string UweFogmanLeaderRecruitDialogueId = "5030388-Universal Wasteland Expansion.mod";
    public const string UweHiveShopWelcomeLineId = "5063993-Universal Wasteland Expansion.mod";
    const string UweBodyMaskFileName = "stick_people_body_mask.dds";

    /// <summary>UWE expanded Hive trader/barman/animal-boss/bribe-trader rejection lines gated by <c>DC 400000</c>.</summary>
    public static readonly string[] UweHiveShopRejectLineIds =
    [
        "5061232-Universal Wasteland Expansion.mod",
        "5007731-Universal Wasteland Expansion.mod",
        "2757377-Hiver Bars.mod",
        "2757384-Hiver Bars.mod",
        "5055880-Universal Wasteland Expansion.mod",
        "5064611-Universal Wasteland Expansion.mod",
    ];

    static readonly (string RaceId, bool IsDeadhive)[] DirectVanillaRaceSpecs =
    [
        (HiveLineageRegistry.VanillaHiveWorkerId, false),
        (HiveLineageRegistry.VanillaHiveSoldierId, false),
        (HiveLineageRegistry.VanillaHivePrinceId, false),
        (HiverRaceRegistry.SouthernWorkerId, false),
        (HiverRaceRegistry.SouthernSoldierId, false),
        (HiverRaceRegistry.SouthernPrinceId, false),
        (HiverRaceRegistry.DeadhiveWorkerId, true),
        (HiverRaceRegistry.DeadhiveSoldierId, true),
        (HiverRaceRegistry.DeadhivePrinceId, true),
    ];

    static readonly string[] VanillaDerivedQueenIds =
    [
        HiverRaceRegistry.WesternQueenId,
        HiverRaceRegistry.SouthernQueenId,
        HiverRaceRegistry.DeadhiveQueenId,
    ];

    static readonly (string PlayableId, string VanillaSourceId, bool IsQueen, bool IsDeadhive)[] VanillaPairs =
    [
        (HiverRaceRegistry.WesternQueenId, HiverRaceRegistry.VanillaHiveQueenId, true, false),
        (HiverRaceRegistry.SouthernQueenId, HiverRaceRegistry.VanillaHiveQueenId, true, false),
        (HiverRaceRegistry.DeadhiveQueenId, HiverRaceRegistry.VanillaHiveQueenId, true, true),
    ];

    /// <summary>Returns whether <c>Universal Wasteland Expansion.mod</c> is loaded in <paramref name="data"/>.</summary>
    public static bool IsPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(
            data,
            ModFileName,
            static db => db.Find(FistsHiverWeaponId) is { Type: FcsRecordType.Weapon }
                || db.Find("5007824-Universal Wasteland Expansion.mod") is { Type: FcsRecordType.RaceGroup }
                || db.Find(UweDeadhiveGroupId) is { Type: FcsRecordType.RaceGroup });

    /// <summary>
    /// Data-phase (<c>EditData</c>): propagates enabled UWE Hiver mechanics onto PH vanilla-derived
    /// races (<c>33</c>–<c>41</c>), strips opted-out UWE mechanics from UWE-cloned races, optionally extends
    /// universal mechanics to non-UWE external playable Hives when <see cref="HiveSettings.ExtendUweMechanicsToExternalHives"/>
    /// is On, and aligns <c>Wrath of the Fog</c> <c>DC 65</c> Deadhive group parity.
    /// </summary>
    public static int EditData(CompatEditSession session)
    {
        if (!IsPresent(session.Data))
            return 0;

        session.Lineages.HasUniversalWastelandExpansion = true;

        bool useFists = session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.UseUweHiverFists), defaultValue: true);
        bool useGasImmunity = session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.UseUweGasImmunity), defaultValue: true);
        bool useRebalance = session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.UseUweHiveRebalance), defaultValue: true);
        bool useAttackSlots = session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.UseUwePraetorianAttackSlots), defaultValue: true);
        bool useCosmeticsAndAi = session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.UseUweHiverCosmeticsAndAi), defaultValue: true);
        bool useTradeAndFactionHooks = session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.UseUweTradeAndFactionHooks), defaultValue: true);
        bool extendToExternal = session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.ExtendUweMechanicsToExternalHives), defaultValue: true);

        // Register The Southern Hive Exile start when present for Hive start tracking.
        if (useTradeAndFactionHooks && session.Data.Find(UweSouthernExileStartId) is { Type: FcsRecordType.NewGameStartoff })
            session.Lineages.RegisterHiveStart(UweSouthernExileStartId);

        int touched = 0;

        var uwePraetorianIds = GetUwePraetorianIds(session);
        var uweManagedRaceIds = GetUweManagedRaceIds(session);

        // 1. FISTS- hiver unarmed weapon
        if (session.Data.Find(FistsHiverWeaponId) is { Type: FcsRecordType.Weapon })
        {
            if (useFists)
            {
                foreach (string raceId in VanillaDerivedQueenIds)
                {
                    if (CompatRaceMechanics.SetFistsWeapon(session, raceId, FistsHiverWeaponId))
                        touched++;
                }

                // Also ensure built-in Praetorians receive FISTS- hiver even when Hiver_Expansion.mod loads after UWE.
                foreach (string praeId in new[]
                {
                    HiverRaceRegistry.WesternPraetorianId,
                    HiverRaceRegistry.SouthernPraetorianId,
                    HiverRaceRegistry.DeadhivePraetorianId,
                })
                {
                    if (session.HasRace(praeId)
                        && CompatRaceMechanics.SetFistsWeapon(session, praeId, FistsHiverWeaponId))
                    {
                        touched++;
                    }
                }

                if (extendToExternal)
                {
                    foreach (string raceId in GetNonUweExternalPlayableRaceIds(session))
                    {
                        if (CompatRaceMechanics.SetFistsWeapon(session, raceId, FistsHiverWeaponId))
                            touched++;
                    }
                }
            }
            else
            {
                foreach (string raceId in uweManagedRaceIds)
                {
                    if (CompatRaceMechanics.RemoveFistsWeapon(session, raceId, FistsHiverWeaponId))
                        touched++;
                }
            }
        }

        // 2. Fish & Human Teeth raw-food diet is handled live per player character by HiverModifierSystem.

        // 3. Soldier & Deadhive Gas immunity (vanilla Hivers already carry UWE's direct edits;
        //    propagate onto explicit Deadhive Queen and Hives Expanded Deadhive Praetorian when On so
        //    Hiver_Expansion.mod loading after UWE cannot drop Gas immunity, or restore baselines when Off).
        if (useGasImmunity)
        {
            if (session.HasRace(HiverRaceRegistry.DeadhiveQueenId)
                && CompatRaceMechanics.AppendWeatherImmunity(session, HiverRaceRegistry.DeadhiveQueenId, WeatherAffecting.Gas))
            {
                touched++;
            }

            if (session.HasRace(HiverRaceRegistry.DeadhivePraetorianId)
                && CompatRaceMechanics.AppendWeatherImmunity(session, HiverRaceRegistry.DeadhivePraetorianId, WeatherAffecting.Gas))
            {
                touched++;
            }
        }
        else
        {
            var gasStripCandidates = new HashSet<string>(StringComparer.Ordinal)
            {
                HiveLineageRegistry.VanillaHiveWorkerId,
                HiveLineageRegistry.VanillaHiveSoldierId,
                HiveLineageRegistry.VanillaHivePrinceId,
                HiverRaceRegistry.SouthernWorkerId,
                HiverRaceRegistry.SouthernSoldierId,
                HiverRaceRegistry.SouthernPrinceId,
                HiverRaceRegistry.DeadhiveWorkerId,
                HiverRaceRegistry.DeadhiveSoldierId,
                HiverRaceRegistry.DeadhivePrinceId,
                HiverRaceRegistry.DeadhivePraetorianId,
            };
            foreach (string raceId in GetUweExternalByCaste(session, HiveId.Northern, HiveCaste.Soldier))
                gasStripCandidates.Add(raceId);
            foreach (string raceId in GetUweExternalByCaste(session, HiveId.Midland, HiveCaste.Soldier))
                gasStripCandidates.Add(raceId);

            foreach (string raceId in gasStripCandidates.OrderBy(static id => id, StringComparer.Ordinal))
            {
                if (!session.HasRace(raceId) || IsNonUweNorthernRace(session, raceId))
                    continue;

                if (CompatRaceMechanics.RestoreWeatherImmunityFromBase(session, raceId, WeatherAffecting.Gas))
                    touched++;
            }
        }

        // 4. Stat, blood, vision, anatomy & Deadhive hunger/skills (race attributes only; equipment wearing left untouched)
        if (useRebalance)
        {
            foreach (var (playableId, sourceId, _, _) in VanillaPairs)
            {
                if (!session.HasRace(playableId)
                    || session.Data.Find(sourceId) is not { Type: FcsRecordType.Race } source)
                {
                    continue;
                }

                bool hasModified = false;

                if (source.Floats.TryGetValue("vision range mult", out float vision) && vision > 0f)
                {
                    session.GetOrEdit(playableId).Floats["vision range mult"] = vision;
                    hasModified = true;
                }

                if (CompatRaceMechanics.MergeAnatomyFrom(session, playableId, source))
                    hasModified = true;

                if (hasModified)
                    touched++;
            }
        }
        else
        {
            bool uhmRebalanceEnabled = UltimateHiveModCompat.IsPresent(session.Data)
                && session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.UseUhmHiveRebalance), defaultValue: true);

            if (session.BaseGameData is null)
            {
                session.Log("compat UWE: BaseGameData unavailable; cannot revert vanilla race attributes when UseUweHiveRebalance=false");
            }
            else if (!uhmRebalanceEnabled)
            {
                // Reverse UWE's race-attribute rebalance on all 9 shared vanilla races using clean BaseGameData
                // (skipped when UHM's rebalance is simultaneously enabled so we don't clobber UHM's active overhaul).
                foreach (var (raceId, isDeadhive) in DirectVanillaRaceSpecs)
                {
                    bool hasRestored = false;
                    if (CompatRaceMechanics.RestoreFloatFromBase(session, raceId, "vision range mult"))
                        hasRestored = true;
                    if (CompatRaceMechanics.RestoreFloatFromBase(session, raceId, "min blood"))
                        hasRestored = true;
                    if (CompatRaceMechanics.RestoreFloatFromBase(session, raceId, "max blood"))
                        hasRestored = true;
                    if (isDeadhive && CompatRaceMechanics.RestoreFloatFromBase(session, raceId, "hunger rate"))
                        hasRestored = true;
                    if (isDeadhive && CompatRaceMechanics.RestoreStatBonusListsFromBase(session, raceId))
                        hasRestored = true;
                    if (CompatRaceMechanics.RestoreAnatomyFromBase(session, raceId))
                        hasRestored = true;

                    if (hasRestored)
                        touched++;
                }

                // Restore clean Hives Expanded Praetorian baselines (UWE edits vision range mult=1.2 on all 3
                // and hunger rate=2.0 / strength=1.1 on Deadhive Praetorian 1535116 vs HE's 1.0 / 3.0 / 1.05).
                if (HivesExpanded.IsPresent(session.Data))
                {
                    foreach (string praeId in new[]
                    {
                        HiverRaceRegistry.WesternPraetorianId,
                        HiverRaceRegistry.SouthernPraetorianId,
                        HiverRaceRegistry.DeadhivePraetorianId,
                    })
                    {
                        if (!session.HasRace(praeId))
                            continue;

                        bool hasRestoredPrae = false;
                        if (RestoreFloatIfChanged(session, praeId, "vision range mult", 1.0f))
                            hasRestoredPrae = true;
                        if (string.Equals(praeId, HiverRaceRegistry.DeadhivePraetorianId, StringComparison.Ordinal))
                        {
                            if (RestoreFloatIfChanged(session, praeId, "hunger rate", 3.0f))
                                hasRestoredPrae = true;
                            if (RestoreFloatIfChanged(session, praeId, "strength", 1.05f))
                                hasRestoredPrae = true;
                        }

                        if (hasRestoredPrae)
                            touched++;
                    }
                }
            }
        }

        // 5. Praetorian extra attack slots = 2
        if (useAttackSlots)
        {
            foreach (string praeId in uwePraetorianIds)
            {
                if (!session.HasRace(praeId))
                    continue;

                int current = ReadEffectiveExtraAttackSlots(session, praeId);
                if (current < 2)
                {
                    session.GetOrEdit(praeId).Ints["extra attack slots"] = 2;
                    touched++;
                }
            }

            if (extendToExternal)
            {
                foreach (string praeId in session.Lineages.GetAllPlayablePraetorianIds())
                {
                    if (!session.HasRace(praeId) || uwePraetorianIds.Contains(praeId, StringComparer.Ordinal))
                        continue;

                    int current = ReadEffectiveExtraAttackSlots(session, praeId);
                    if (current < 2)
                    {
                        session.GetOrEdit(praeId).Ints["extra attack slots"] = 2;
                        touched++;
                    }
                }
            }
        }
        else
        {
            foreach (string praeId in uwePraetorianIds)
            {
                if (!session.HasRace(praeId) || IsNonUweNorthernRace(session, praeId))
                    continue;

                if (ReadEffectiveExtraAttackSlots(session, praeId) != 0)
                {
                    session.GetOrEdit(praeId).Ints["extra attack slots"] = 0;
                    touched++;
                }
            }
        }

        // 6. Expanded heads, body masks, Leisure animations & get-out-of-bed AI goal
        bool hasLeisure = session.Data.Find(LeisureAnimationFileId) is { Type: FcsRecordType.AnimationFile };
        bool hasBedGoal = session.Data.Find(GetOutOfBedGoalId) is not null;
        if (useCosmeticsAndAi)
        {
            foreach (var (playableId, sourceId, _, _) in VanillaPairs)
            {
                if (!session.HasRace(playableId)
                    || session.Data.Find(sourceId) is not { Type: FcsRecordType.Race })
                {
                    continue;
                }

                if (hasLeisure && session.TryAppendReference(playableId, "animation files", LeisureAnimationFileId))
                    touched++;
                if (hasBedGoal && session.TryAppendReference(playableId, "AI Goals", GetOutOfBedGoalId, value0: 4, value1: 100))
                    touched++;
            }

            foreach (string praeId in new[]
            {
                HiverRaceRegistry.WesternPraetorianId,
                HiverRaceRegistry.SouthernPraetorianId,
                HiverRaceRegistry.DeadhivePraetorianId,
            })
            {
                if (!session.HasRace(praeId))
                    continue;

                if (hasLeisure && session.TryAppendReference(praeId, "animation files", LeisureAnimationFileId))
                    touched++;
                if (hasBedGoal && session.TryAppendReference(praeId, "AI Goals", GetOutOfBedGoalId, value0: 4, value1: 100))
                    touched++;
            }

            if (extendToExternal)
            {
                foreach (string raceId in GetNonUweExternalPlayableRaceIds(session))
                {
                    if (hasLeisure && session.TryAppendReference(raceId, "animation files", LeisureAnimationFileId))
                        touched++;
                    if (hasBedGoal && session.TryAppendReference(raceId, "AI Goals", GetOutOfBedGoalId, value0: 4, value1: 100))
                        touched++;
                }
            }
        }
        else
        {
            foreach (string raceId in uweManagedRaceIds)
            {
                if (!session.HasRace(raceId) || IsNonUweNorthernRace(session, raceId))
                    continue;

                if (session.TryRemoveReference(raceId, "animation files", LeisureAnimationFileId))
                    touched++;
                if (session.TryRemoveReference(raceId, "AI Goals", GetOutOfBedGoalId))
                    touched++;
            }

            foreach (var (raceId, _) in DirectVanillaRaceSpecs)
            {
                if (CompatRaceMechanics.RemoveHeadsDefinedByMod(session, raceId, ModFileName))
                    touched++;
                if (CompatRaceMechanics.RestoreBodyMasksFromBase(session, raceId))
                    touched++;
            }

            // Also strip UWE heads and body masks forwarded from 57335-Newwworld.mod onto 33/37/41.
            var baseVanillaQueen = session.BaseGameData?.Find(HiverRaceRegistry.VanillaHiveQueenId);
            foreach (string queenId in new[]
            {
                HiverRaceRegistry.WesternQueenId,
                HiverRaceRegistry.SouthernQueenId,
                HiverRaceRegistry.DeadhiveQueenId,
            })
            {
                if (!session.HasRace(queenId))
                    continue;

                if (CompatRaceMechanics.RemoveHeadsDefinedByMod(session, queenId, ModFileName))
                    touched++;

                foreach (string maskField in new[] { "body mask male", "body mask female" })
                {
                    string currentMask = session.PendingEdits.TryGetValue(queenId, out var pending)
                        && pending.Filenames.TryGetValue(maskField, out string? pendingMask)
                            ? pendingMask ?? ""
                            : session.Data.Find(queenId)?.GetPath(maskField) ?? "";
                    if (currentMask.Contains(UweBodyMaskFileName, StringComparison.OrdinalIgnoreCase))
                    {
                        string baseMask = baseVanillaQueen?.GetPath(maskField) ?? "";
                        session.GetOrEdit(queenId).Filenames[maskField] = baseMask;
                        touched++;
                    }
                }
            }

            if (HivesExpanded.IsPresent(session.Data))
            {
                foreach (string praeId in new[]
                {
                    HiverRaceRegistry.WesternPraetorianId,
                    HiverRaceRegistry.SouthernPraetorianId,
                    HiverRaceRegistry.DeadhivePraetorianId,
                })
                {
                    if (!session.HasRace(praeId))
                        continue;

                    if (CompatRaceMechanics.RemoveHeadsDefinedByMod(session, praeId, ModFileName))
                        touched++;

                    foreach (string maskField in new[] { "body mask male", "body mask female" })
                    {
                        string currentMask = session.PendingEdits.TryGetValue(praeId, out var pending)
                            && pending.Filenames.TryGetValue(maskField, out string? pendingMask)
                                ? pendingMask ?? ""
                                : session.Data.Find(praeId)?.GetPath(maskField) ?? "";
                        if (currentMask.Contains(UweBodyMaskFileName, StringComparison.OrdinalIgnoreCase))
                        {
                            session.GetOrEdit(praeId).Filenames[maskField] = "";
                            touched++;
                        }
                    }
                }
            }
        }

        // 7. Wrath of the Fog DC 65 (IS_SAME_RACE) Deadhive RACE_GROUP parity (load-order-independent)
        if (useTradeAndFactionHooks
            && session.Data.Find(DeadhiveGroupId) is { Type: FcsRecordType.RaceGroup }
            && session.Data.Find(UweDeadhiveGroupId) is { Type: FcsRecordType.RaceGroup })
        {
            string[] allDeadhiveRaces =
            [
                HiverRaceRegistry.DeadhiveWorkerId,
                HiverRaceRegistry.DeadhiveSoldierId,
                HiverRaceRegistry.DeadhivePrinceId,
                HiverRaceRegistry.DeadhiveQueenId,
                HiverRaceRegistry.DeadhivePraetorianId,
            ];

            foreach (string raceId in allDeadhiveRaces)
            {
                if (!session.HasRace(raceId))
                    continue;

                if (session.TryAppendReference(DeadhiveGroupId, "races", raceId))
                    touched++;
                if (session.TryAppendReference(UweDeadhiveGroupId, "races", raceId))
                    touched++;
            }
        }

        session.Log(FormattableString.Invariant(
            $"compat UWE: applied {touched} update(s) (fists={useFists}, gas={useGasImmunity}, rebalance={useRebalance}, attackSlots={useAttackSlots}, cosmeticsAi={useCosmeticsAndAi}, hooks={useTradeAndFactionHooks}, extendExternal={extendToExternal})"));
        return touched;
    }

    static IEnumerable<string> GetNonUweExternalPlayableRaceIds(CompatEditSession session)
    {
        foreach (string raceId in session.Lineages.GetAllActivePlayableRaceIds()
                     .OrderBy(static id => id, StringComparer.Ordinal))
        {
            if (!session.HasRace(raceId))
                continue;
            if (!session.Lineages.TryGetPlayableHive(raceId, out var hive))
                continue;
            if (hive is HiveId.Western or HiveId.Southern or HiveId.Deadhive or HiveId.Midland)
                continue;
            if (hive == HiveId.Northern && !IsNonUweNorthernRace(session, raceId))
                continue;

            yield return raceId;
        }
    }

    static List<string> GetUwePraetorianIds(CompatEditSession session)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal)
        {
            HiverRaceRegistry.WesternPraetorianId,
            HiverRaceRegistry.SouthernPraetorianId,
            HiverRaceRegistry.DeadhivePraetorianId,
        };
        foreach (string id in GetUweExternalByCaste(session, HiveId.Northern, HiveCaste.Praetorian))
        {
            if (!IsNonUweNorthernRace(session, id))
                ids.Add(id);
        }
        foreach (string id in GetUweExternalByCaste(session, HiveId.Midland, HiveCaste.Praetorian))
            ids.Add(id);
        return [.. ids.OrderBy(static id => id, StringComparer.Ordinal)];
    }

    static List<string> GetUweManagedRaceIds(CompatEditSession session)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal)
        {
            HiveLineageRegistry.VanillaHiveWorkerId,
            HiveLineageRegistry.VanillaHiveSoldierId,
            HiveLineageRegistry.VanillaHivePrinceId,
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.SouthernSoldierId,
            HiverRaceRegistry.SouthernPrinceId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveWorkerId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.DeadhivePrinceId,
            HiverRaceRegistry.DeadhiveQueenId,
            HiverRaceRegistry.WesternPraetorianId,
            HiverRaceRegistry.SouthernPraetorianId,
            HiverRaceRegistry.DeadhivePraetorianId,
        };
        foreach (string id in session.Lineages.GetPlayableRaceIdsForHive(HiveId.Northern))
            ids.Add(id);
        foreach (string id in session.Lineages.GetPlayableRaceIdsForHive(HiveId.Midland))
            ids.Add(id);
        return [.. ids.OrderBy(static id => id, StringComparer.Ordinal)];
    }

    static IEnumerable<string> GetUweExternalByCaste(CompatEditSession session, HiveId hive, HiveCaste caste)
    {
        foreach (string raceId in session.Lineages.GetPlayableRaceIdsForHive(hive))
        {
            if (session.Lineages.TryGetPlayableCaste(raceId, out var resolvedCaste) && resolvedCaste == caste)
                yield return raceId;
        }
    }

    static bool IsNonUweNorthernRace(CompatEditSession session, string raceId) =>
        session.Lineages.TryGetPlayableHive(raceId, out var hive)
        && hive == HiveId.Northern
        && session.Lineages.TryGetSourceModForClone(raceId, out string? srcMod)
        && !string.Equals(srcMod, ModFileName, StringComparison.OrdinalIgnoreCase);

    static int ReadEffectiveExtraAttackSlots(CompatEditSession session, string raceId) =>
        CompatRaceMechanics.ReadEffectiveInt(session, raceId, "extra attack slots", fallback: 0);

    static bool RestoreFloatIfChanged(CompatEditSession session, string raceId, string field, float targetValue)
    {
        float current = session.PendingEdits.TryGetValue(raceId, out var pending)
            && pending.Floats.TryGetValue(field, out float pendingValue)
                ? pendingValue
                : session.Data.Find(raceId)?.GetFloat(field, targetValue) ?? targetValue;
        if (MathF.Abs(current - targetValue) <= 0.0001f)
            return false;

        session.GetOrEdit(raceId).Floats[field] = targetValue;
        return true;
    }
}
