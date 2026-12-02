using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.World;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Reusable, deterministic data-phase helpers for propagating or reverting compatibility-mod race
/// mechanics (weather immunities, natural armour, fists weapons, anatomy deltas, heads, animations,
/// AI goals, and skill stat multipliers) on Playable Hivers' owned playable race records without
/// ever mutating external NPC records.
/// </summary>
internal static class CompatRaceMechanics
{
    public const string HiverExoskeletonId = "1532525-Hiver Shell Experiment.mod";
    public const string HiverShellId = "1532526-Hiver Shell Experiment.mod";
    public const int HeadArmourSlot = 3;

    public const int SpecialFoodItemFunction = 15;
    public const string RawMeatId = "42243-rebirth.mod";
    public const string FoulRawMeatId = "50567-rebirth.mod";
    public const string HumanTeethId = "51372-rebirth.mod";
    public const string GrandFishId = "50514-Newwworld.mod";
    public const string ThinfishId = "50517-Newwworld.mod";
    const string LegacyRawMeatDietSettingKey = "PlayableHiversRawMeatDiet";

    static readonly string[] KnownRawFoodIds =
    [
        RawMeatId,
        FoulRawMeatId,
        HumanTeethId,
        GrandFishId,
        ThinfishId,
    ];

    /// <summary>
    /// Collects all raw/restricted food item IDs present in <paramref name="data"/>: the known vanilla &amp; UWE
    /// raw foods (<c>Raw Meat</c>, <c>Foul Raw Meat</c>, <c>Human Teeth</c>, <c>Grand Fish</c>, <c>Thinfish</c>)
    /// plus every <see cref="FcsRecordType.Item"/> with <c>item function == 15</c> (<c>ITEM_FOOD_RESTRICTED</c>)
    /// added by any overhaul or fishing/hunting mod.
    /// </summary>
    public static IReadOnlyList<string> CollectRawFoodItemIds(GameDatabase data)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (string knownId in KnownRawFoodIds)
        {
            if (data.Find(knownId) is { Type: FcsRecordType.Item })
                ids.Add(knownId);
        }

        foreach (var item in data.OfType(FcsRecordType.Item))
        {
            if (item.GetInt("item function", -1) == SpecialFoodItemFunction)
                ids.Add(item.StringId);
        }

        return [.. ids.OrderBy(static id => id, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Unified data-phase pass (runs at the end of <c>EditData</c>): applies each Hive's standardized
    /// <c>Consume raw foods (meat, teeth, fish)</c> setting (default <c>true</c>) across every playable race
    /// belonging to that Hive (built-in Western/Southern/Deadhive, cloned Praetorians, and all loaded external
    /// Hives). When On, appends every discovered raw/special food item; when Off, cleanly removes all of them
    /// regardless of third-party diet additions (<c>Unlocked Subraces</c>, <c>UWE</c>, <c>Hives Expanded</c>).
    /// </summary>
    public static int ApplyRawFoodsDiet(CompatEditSession session, bool? legacyGlobalOverride = null)
    {
        var rawFoodIds = CollectRawFoodItemIds(session.Data);
        if (rawFoodIds.Count == 0)
            return 0;

        int updated = 0;
        foreach (HiveId hive in HiveLineageRegistry.AllHives)
        {
            bool allowRawFoods = ResolveHiveRawFoodsSetting(session.UserSettings, hive, legacyGlobalOverride);
            var raceIds = session.Lineages.GetPlayableRaceIdsForHive(hive);
            foreach (string raceId in raceIds)
            {
                if (!session.HasRace(raceId))
                    continue;

                foreach (string foodId in rawFoodIds)
                {
                    bool changed = allowRawFoods
                        ? session.TryAppendReference(raceId, "special food", foodId)
                        : session.TryRemoveReference(raceId, "special food", foodId);
                    if (changed)
                        updated++;
                }
            }
        }

        session.Log(FormattableString.Invariant(
            $"compat RawFoodsDiet: reconciled {rawFoodIds.Count} raw food item(s) across all Hives ({updated} ref edit(s))"));
        return updated;
    }

    static bool ResolveHiveRawFoodsSetting(UserSettingsSnapshot settings, HiveId hive, bool? legacyGlobalOverride)
    {
        string propName = HiveLineageRegistry.ConsumeRawFoodsSettingProperty(hive);
        if (settings.TryGetBool(propName, out bool explicitValue))
            return explicitValue;

        if (legacyGlobalOverride.HasValue)
            return legacyGlobalOverride.Value;

        return settings.ReadBoolOrDefault(LegacyRawMeatDietSettingKey, defaultValue: true);
    }

    static readonly string[] VanillaDerivedQueenIds =
    [
        HiverRaceRegistry.WesternQueenId,
        HiverRaceRegistry.SouthernQueenId,
        HiverRaceRegistry.DeadhiveQueenId,
    ];

    static readonly string[] HeadCategories = ["heads male", "heads female"];

    /// <summary>Returns whether <c>Hiver Shell</c> (<c>1532526-Hiver Shell Experiment.mod</c>) is present as an armour record.</summary>
    public static bool HasHiverShellItem(GameDatabase data) =>
        data.Find(HiverShellId) is { Type: FcsRecordType.Armour };

    /// <summary>
    /// Data-phase (<c>EditData</c>): applies or reverts standardized <c>Hiver Shell</c> helmet-slot unlocks across
    /// every active playable Hive Soldier and Praetorian (<c>18961</c>, <c>35</c>, <c>39</c>, <c>68</c>–<c>70</c>,
    /// and all external Hive Soldiers/Praetorians). When <see cref="HiveSettings.ApplyHiverShellHelmets"/> is On
    /// (default) and <c>Hiver Shell</c> is present, sets <c>no hats = false</c>; otherwise normalizes every Soldier
    /// and Praetorian back to vanilla <c>no hats = true</c>. Idempotent across JHM &amp; UHM.
    /// </summary>
    public static int ApplyHiverShellHelmetCompatibility(CompatEditSession session, bool? applyOverride = null)
    {
        bool applySetting = applyOverride ?? session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.ApplyHiverShellHelmets),
            defaultValue: true);
        bool enableHiverShell = applySetting && HasHiverShellItem(session.Data);

        int updated = 0;
        foreach (string raceId in session.Lineages.GetAllPlayableSoldierAndPraetorianIds())
        {
            if (!session.HasRace(raceId))
                continue;

            session.GetOrEdit(raceId).Bools["no hats"] = !enableHiverShell;
            updated++;
        }

        return updated;
    }

    /// <summary>
    /// Late data-phase (<c>EditLateData</c>, runs after <see cref="EquipmentCompat.EditLateData"/>):
    /// when <c>Just a Hiver Mod</c> or <c>Ultimate Hive Mod</c> is loaded with <c>Hiver Shell</c> present and
    /// <see cref="HiveSettings.ApplyHiverShellHelmets"/> is On (default), extends <c>Hiver Shell</c>'s <c>races</c>
    /// allowlist to every active playable Hive Soldier and Praetorian and excludes them from all other head-slot
    /// (<c>slot = 3</c>) headgear so normal/modded helmets never clip through Soldier/Praetorian heads.
    /// </summary>
    public static int ApplyHiverShellEquipmentRules(CompatEditSession session)
    {
        if (!(session.Lineages.HasJustAHiverMod || session.Lineages.HasUltimateHiveMod))
            return 0;

        if (!HasHiverShellItem(session.Data))
            return 0;

        if (!session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.ApplyHiverShellHelmets), defaultValue: true))
            return 0;

        var soldierIds = session.Lineages.GetAllPlayableSoldierAndPraetorianIds()
            .Where(session.HasRace)
            .ToList();
        if (soldierIds.Count == 0)
            return 0;

        var soldierSet = new HashSet<string>(soldierIds, StringComparer.Ordinal);
        // Include mapped NPC source Soldier/Praetorian IDs so custom Soldier-only or Praetorian-only helmets
        // (which reference an NPC Soldier/Praetorian alongside PH's playable clones) are preserved rather than stripped.
        var allSoldierAndPraetorianSet = new HashSet<string>(soldierSet, StringComparer.Ordinal);
        foreach (var mapping in HiverRaceRegistry.All)
        {
            if (mapping.Caste is HiveCaste.Soldier or HiveCaste.Praetorian)
            {
                allSoldierAndPraetorianSet.Add(mapping.SourceRaceId);
                foreach (string targetId in mapping.DerivedPlayableIds)
                    allSoldierAndPraetorianSet.Add(targetId);
            }
        }

        foreach (var mapping in session.Lineages.GetAllDynamicMappings())
        {
            if (mapping.Caste is HiveCaste.Soldier or HiveCaste.Praetorian)
            {
                allSoldierAndPraetorianSet.Add(mapping.SourceRaceId);
                foreach (string targetId in mapping.DerivedPlayableIds)
                    allSoldierAndPraetorianSet.Add(targetId);
            }
        }

        int updated = 0;

        // 1. Allow every active playable Soldier & Praetorian to equip Hiver Shell (1532526).
        foreach (string raceId in soldierIds)
        {
            if (session.TryAppendReference(HiverShellId, "races", raceId))
                updated++;
        }

        // 2. Exclude playable Soldiers & Praetorians from every other head-slot (slot == 3) armour.
        foreach (var armour in session.Data
                     .OfType(FcsRecordType.Armour)
                     .OrderBy(static r => r.StringId, StringComparer.Ordinal))
        {
            if (string.Equals(armour.StringId, HiverShellId, StringComparison.Ordinal))
                continue;

            if (armour.GetInt("slot", -1) != HeadArmourSlot)
                continue;

            var effectiveAllow = BuildEffectiveReferenceSet(session, armour, "races");
            if (effectiveAllow.Count > 0)
            {
                bool hasNonSoldierAllowed = effectiveAllow.Any(id => !allSoldierAndPraetorianSet.Contains(id));
                if (!hasNonSoldierAllowed)
                    continue;

                foreach (string raceId in soldierIds)
                {
                    if (effectiveAllow.Contains(raceId)
                        && session.TryRemoveReference(armour.StringId, "races", raceId))
                    {
                        updated++;
                    }
                }
            }
            else
            {
                foreach (string raceId in soldierIds)
                {
                    if (session.TryAppendReference(armour.StringId, "races exclude", raceId))
                        updated++;
                }
            }
        }

        session.Log(FormattableString.Invariant(
            $"compat HiverShell: extended Hiver Shell & excluded normal helmets across {soldierIds.Count} Soldier/Praetorian race(s) ({updated} ref edit(s))"));
        return updated;
    }

    static HashSet<string> BuildEffectiveReferenceSet(CompatEditSession session, GameRecord record, string category)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var existing in record.GetReferences(category))
            set.Add(existing.TargetStringId);

        if (session.PendingEdits.TryGetValue(record.StringId, out var pending)
            && pending.References.TryGetValue(category, out var queued))
        {
            foreach (var entry in queued)
            {
                if (entry.IsRemoved)
                    set.Remove(entry.TargetStringId);
                else
                    set.Add(entry.TargetStringId);
            }
        }

        return set;
    }

    /// <summary>
    /// Returns whether <paramref name="data"/> contains the <c>Hiver Exoskeleton</c> / <c>Hiver Shell</c>
    /// natural armour records attached to <c>57335-Newwworld.mod</c> (shared by <c>Just a Hiver Mod</c>
    /// and <c>Ultimate Hive Mod</c>).
    /// </summary>
    public static bool HasQueenNaturalArmourSource(GameDatabase data)
    {
        if (data.Find(HiverRaceRegistry.VanillaHiveQueenId) is not { Type: FcsRecordType.Race } queen)
            return false;

        return queen.GetReferences("natural armour").Any(r =>
            (string.Equals(r.TargetStringId, HiverExoskeletonId, StringComparison.Ordinal)
                || string.Equals(r.TargetStringId, HiverShellId, StringComparison.Ordinal))
            && data.Find(r.TargetStringId) is { Type: FcsRecordType.Armour });
    }

    /// <summary>
    /// Propagates <c>Hiver Exoskeleton</c> and <c>Hiver Shell</c> natural armour from <c>57335-Newwworld.mod</c>
    /// onto Playable Hivers' vanilla-derived Queens (<c>33</c>, <c>37</c>, <c>41</c>) when
    /// <see cref="HiveSettings.ApplyHiverQueenNaturalArmour"/> is On (default). Idempotent across JHM &amp; UHM.
    /// </summary>
    public static int ApplyQueenNaturalArmourIfEnabled(CompatEditSession session, bool? applyOverride = null)
    {
        if (!HasQueenNaturalArmourSource(session.Data))
            return 0;

        bool apply = applyOverride ?? session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.ApplyHiverQueenNaturalArmour),
            defaultValue: true);

        if (!apply)
            return 0;

        if (session.Data.Find(HiverRaceRegistry.VanillaHiveQueenId) is not { } queenSource)
            return 0;
        var sourceIds = queenSource.GetReferences("natural armour")
            .Select(static r => r.TargetStringId)
            .Where(id => (string.Equals(id, HiverExoskeletonId, StringComparison.Ordinal)
                    || string.Equals(id, HiverShellId, StringComparison.Ordinal))
                && session.Data.Find(id) is { Type: FcsRecordType.Armour })
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static id => id, StringComparer.Ordinal)
            .ToList();

        if (sourceIds.Count == 0)
            return 0;

        int updated = 0;
        foreach (string queenId in VanillaDerivedQueenIds)
        {
            if (!session.HasRace(queenId))
                continue;

            bool changed = false;
            foreach (string armourId in sourceIds)
            {
                if (session.TryAppendReference(queenId, "natural armour", armourId))
                    changed = true;
            }

            if (changed)
                updated++;
        }

        return updated;
    }

    /// <summary>
    /// Appends <paramref name="kind"/> to <c>weather immunity*</c> on <paramref name="raceId"/> at the
    /// first free contiguous slot without overwriting existing immunities. Idempotent.
    /// </summary>
    public static bool AppendWeatherImmunity(CompatEditSession session, string raceId, WeatherAffecting kind)
    {
        if (kind == WeatherAffecting.None || !session.HasRace(raceId))
            return false;

        var existing = ReadEffectiveWeatherImmunities(session, raceId, out int slotCount);
        if (existing.Contains(kind))
            return false;

        var edit = session.GetOrEdit(raceId);
        // Reuse the first zeroed slot if one exists; otherwise append at slotCount.
        int targetSlot = slotCount;
        for (int i = 0; i < slotCount; i++)
        {
            if (ReadEffectiveInt(session, raceId, $"weather immunity{i}", 0) == 0)
            {
                targetSlot = i;
                break;
            }
        }

        edit.Ints[$"weather immunity{targetSlot}"] = (int)kind;
        return true;
    }

    /// <summary>
    /// Removes <paramref name="kind"/> from <c>weather immunity*</c> on <paramref name="raceId"/>,
    /// compacting remaining immunities into contiguous slots and zeroing trailing slots so
    /// <c>ArmourData.NumberedKinds</c> skips them cleanly.
    /// </summary>
    public static bool RemoveWeatherImmunity(CompatEditSession session, string raceId, WeatherAffecting kind)
    {
        if (kind == WeatherAffecting.None || !session.HasRace(raceId))
            return false;

        var existing = ReadEffectiveWeatherImmunities(session, raceId, out int slotCount);
        if (!existing.Remove(kind))
            return false;

        var edit = session.GetOrEdit(raceId);
        for (int i = 0; i < slotCount; i++)
            edit.Ints[$"weather immunity{i}"] = i < existing.Count ? (int)existing[i] : 0;

        return true;
    }

    /// <summary>Attaches <paramref name="weaponId"/> to both <c>fists lv1</c> and <c>fists lv100</c> on <paramref name="raceId"/>.</summary>
    public static bool SetFistsWeapon(CompatEditSession session, string raceId, string weaponId)
    {
        if (!session.HasRace(raceId))
            return false;

        bool changed = false;
        if (session.TryAppendReference(raceId, "fists lv1", weaponId))
            changed = true;
        if (session.TryAppendReference(raceId, "fists lv100", weaponId))
            changed = true;
        return changed;
    }

    /// <summary>Removes <paramref name="weaponId"/> from both <c>fists lv1</c> and <c>fists lv100</c> on <paramref name="raceId"/>.</summary>
    public static bool RemoveFistsWeapon(CompatEditSession session, string raceId, string weaponId)
    {
        if (!session.HasRace(raceId))
            return false;

        bool changed = false;
        if (session.TryRemoveReference(raceId, "fists lv1", weaponId))
            changed = true;
        if (session.TryRemoveReference(raceId, "fists lv100", weaponId))
            changed = true;
        return changed;
    }

    /// <summary>
    /// Merges <c>combat anatomy</c> entries (hit weight <c>Value0</c> and base HP <c>Value1</c>) from
    /// <paramref name="sourceRace"/> onto <paramref name="targetRaceId"/>, updating matching body parts
    /// while preserving any untouched body parts.
    /// </summary>
    public static bool MergeAnatomyFrom(CompatEditSession session, string targetRaceId, GameRecord sourceRace)
    {
        var sourceAnatomy = sourceRace.GetReferences("combat anatomy");
        if (sourceAnatomy.Count == 0 || !session.HasRace(targetRaceId))
            return false;

        var edit = session.GetOrEdit(targetRaceId);
        if (!TryGetMutableAnatomy(session, targetRaceId, edit, out var targetAnatomy))
            return false;

        bool changed = false;
        foreach (var src in sourceAnatomy)
        {
            int idx = targetAnatomy.FindIndex(entry =>
                string.Equals(entry.TargetStringId, src.TargetStringId, StringComparison.Ordinal));
            if (idx >= 0)
            {
                var cur = targetAnatomy[idx];
                if (cur.Value0 != src.Values.Value0 || cur.Value1 != src.Values.Value1 || cur.Value2 != src.Values.Value2)
                {
                    targetAnatomy[idx] = new FcsReference(src.TargetStringId, src.Values.Value0, src.Values.Value1, src.Values.Value2);
                    changed = true;
                }
            }
            else
            {
                targetAnatomy.Add(new FcsReference(src.TargetStringId, src.Values.Value0, src.Values.Value1, src.Values.Value2));
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>Appends missing <c>heads male</c> and <c>heads female</c> from <paramref name="sourceRace"/> onto <paramref name="targetRaceId"/>.</summary>
    public static bool AppendHeadsFrom(CompatEditSession session, string targetRaceId, GameRecord sourceRace)
    {
        if (!session.HasRace(targetRaceId))
            return false;

        bool changed = false;
        foreach (string category in HeadCategories)
        {
            foreach (var headRef in sourceRace.GetReferences(category)
                         .OrderBy(static r => r.TargetStringId, StringComparer.Ordinal))
            {
                if (session.TryAppendReference(targetRaceId, category, headRef.TargetStringId,
                        headRef.Values.Value0, headRef.Values.Value1, headRef.Values.Value2))
                {
                    changed = true;
                }
            }
        }

        return changed;
    }

    /// <summary>Copies <c>stats good*</c> and <c>stats bad*</c> numbered ints from <paramref name="sourceRace"/> onto <paramref name="targetRaceId"/>.</summary>
    public static bool CopyStatBonusLists(CompatEditSession session, string targetRaceId, GameRecord sourceRace)
    {
        if (!session.HasRace(targetRaceId))
            return false;

        bool changed = false;
        var edit = session.GetOrEdit(targetRaceId);
        foreach (string prefix in new[] { "stats good", "stats bad" })
        {
            for (int i = 0; sourceRace.Ints.TryGetValue(prefix + i, out int statValue); i++)
            {
                string key = prefix + i;
                if (ReadEffectiveInt(session, targetRaceId, key, int.MinValue) != statValue)
                {
                    edit.Ints[key] = statValue;
                    changed = true;
                }
            }
        }

        return changed;
    }

    /// <summary>Copies a non-empty <c>body mask male</c> / <c>body mask female</c> path from <paramref name="sourceRace"/> onto <paramref name="targetRaceId"/>.</summary>
    public static bool CopyBodyMasks(CompatEditSession session, string targetRaceId, GameRecord sourceRace)
    {
        if (!session.HasRace(targetRaceId))
            return false;

        bool changed = false;
        var edit = session.GetOrEdit(targetRaceId);
        foreach (string field in new[] { "body mask male", "body mask female" })
        {
            string path = sourceRace.GetPath(field);
            if (path.Length > 0)
            {
                edit.Filenames[field] = path;
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>Reads effective non-zero <see cref="WeatherAffecting"/> entries on <paramref name="raceId"/>.</summary>
    public static List<WeatherAffecting> ReadEffectiveWeatherImmunities(CompatEditSession session, string raceId, out int slotCount)
    {
        var result = new List<WeatherAffecting>();
        slotCount = 0;
        for (int i = 0; i < 16; i++)
        {
            string key = $"weather immunity{i}";
            if (!TryReadEffectiveInt(session, raceId, key, out int value))
                break;

            slotCount = i + 1;
            var kind = (WeatherAffecting)value;
            if (kind != WeatherAffecting.None && !result.Contains(kind))
                result.Add(kind);
        }

        return result;
    }

    static bool TryReadEffectiveInt(CompatEditSession session, string raceId, string key, out int value)
    {
        if (session.AddedRecords.TryGetValue(raceId, out var added))
            return added.Ints.TryGetValue(key, out value);

        if (session.PendingEdits.TryGetValue(raceId, out var pending) && pending.Ints.TryGetValue(key, out value))
            return true;

        if (session.Data.Find(raceId) is { } merged && merged.Ints.TryGetValue(key, out value))
            return true;

        value = 0;
        return false;
    }

    static int ReadEffectiveInt(CompatEditSession session, string raceId, string key, int fallback) =>
        TryReadEffectiveInt(session, raceId, key, out int value) ? value : fallback;

    static bool TryGetMutableAnatomy(
        CompatEditSession session,
        string raceId,
        FcsRecord record,
        out List<FcsReference> anatomy)
    {
        if (record.References.TryGetValue("combat anatomy", out var existing))
        {
            anatomy = existing;
            return true;
        }

        if (session.Data.Find(raceId) is { Type: FcsRecordType.Race } merged)
        {
            var refs = merged.GetReferences("combat anatomy");
            if (refs.Count > 0)
            {
                anatomy = [.. refs.Select(r => new FcsReference(r.TargetStringId, r.Values.Value0, r.Values.Value1, r.Values.Value2))];
                record.References["combat anatomy"] = anatomy;
                return true;
            }
        }

        anatomy = [];
        return false;
    }
}
