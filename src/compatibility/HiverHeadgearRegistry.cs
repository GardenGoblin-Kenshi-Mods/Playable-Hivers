using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Target Hiver castes supported by an explicit Hiver headgear record registered with
/// <see cref="HiverHeadgearRegistry"/> or auto-discovered from FCS <c>slot == 3</c> <c>Armour</c> whitelists.
/// </summary>
[Flags]
public enum HiverHeadgearScope
{
    None = 0,
    WorkersAndPrinces = 1 << 0,
    SoldiersAndPraetorians = 1 << 1,
    Queens = 1 << 2,
    AllHivers = WorkersAndPrinces | SoldiersAndPraetorians | Queens,
}

/// <summary>
/// Generalized data-phase Hiver headgear registration and post-ACP FCS auto-discovery registry.
/// Third-party code mods may call <see cref="Register(string, string, HiverHeadgearScope)"/> during <c>IModDataPhase.EditData</c> (regardless of
/// <c>mods.cfg</c> order), or pure-FCS mods may author explicit Hiver-only <c>races</c> whitelists on
/// <c>slot == 3</c> <c>Armour</c> records. Consumed authoritatively in <c>IModDataPhase.EditLateData</c> by
/// <see cref="CompatRaceMechanics.ReconcileHiverHeadAndShirtRules"/> after ACP Queen-pollution cleanup.
/// </summary>
public static class HiverHeadgearRegistry
{
    static readonly Lock s_sync = new();

    static readonly HashSet<string> s_workerIntendedMultiCasteHelmetMods = new(StringComparer.OrdinalIgnoreCase)
    {
        // UWE, Hives Expanded, Ultimate Hive Mod (which also embeds HE/Pearl helmets), and Pearl Hive
        // Worker-intended Hive Helmets list Workers/Soldiers/Princes together while relying on vanilla
        // Soldier `no hats = true` to keep Soldiers out of them. (`Hiver Shell` matches
        // s_builtInRegistrations first, so it remains AllHivers.)
        UniversalWastelandExpansionCompat.ModFileName,
        HivesExpanded.ModFileName,
        UltimateHiveModCompat.ModFileName,
        "Pearl Hive.mod",
    };

    static readonly Dictionary<string, HiverHeadgearScope> s_builtInRegistrations = new(StringComparer.Ordinal)
    {
        // Hiver Shell (Hiver Shell Experiment / Just a Hiver Mod / Ultimate Hive Mod): explicitly designed for all Hiver heads.
        [CompatRaceMechanics.HiverShellId] = HiverHeadgearScope.AllHivers,
    };

    static readonly Dictionary<string, Dictionary<string, HiverHeadgearScope>> s_customRegistrationsByOwner = new(StringComparer.Ordinal);

    /// <summary>
    /// Registers an explicit Hiver headgear <c>Armour</c> StringId and target caste scope for
    /// <c>EditLateData</c> reconciliation under a default anonymous owner. Prefer
    /// <see cref="Register(string, string, HiverHeadgearScope)"/> when registering from a dependent code mod
    /// so <see cref="UnregisterOwner"/> cleans up automatically if the dependent fails.
    /// </summary>
    public static void Register(string armourStringId, HiverHeadgearScope scope) =>
        Register(ownerModId: "", armourStringId, scope);

    /// <summary>
    /// Registers an explicit Hiver headgear <c>Armour</c> StringId and target caste scope scoped to
    /// <paramref name="ownerModId"/> for <c>EditLateData</c> reconciliation. Call during <c>IModDataPhase.EditData</c>;
    /// registrations are automatically cleared via <see cref="UnregisterOwner"/> if <paramref name="ownerModId"/>
    /// fails in <c>IModDependents.DependentFailed</c>.
    /// </summary>
    public static void Register(string ownerModId, string armourStringId, HiverHeadgearScope scope)
    {
        if (string.IsNullOrWhiteSpace(armourStringId) || scope == HiverHeadgearScope.None)
            return;

        string ownerKey = ownerModId ?? "";
        lock (s_sync)
        {
            if (!s_customRegistrationsByOwner.TryGetValue(ownerKey, out var owned))
            {
                owned = new Dictionary<string, HiverHeadgearScope>(StringComparer.Ordinal);
                s_customRegistrationsByOwner[ownerKey] = owned;
            }

            if (owned.TryGetValue(armourStringId, out var existing))
                owned[armourStringId] = existing | scope;
            else
                owned[armourStringId] = scope;
        }
    }

    /// <summary>Removes all headgear registrations belonging to <paramref name="ownerModId"/>.</summary>
    public static bool UnregisterOwner(string ownerModId)
    {
        if (ownerModId is null)
            return false;

        lock (s_sync)
            return s_customRegistrationsByOwner.Remove(ownerModId);
    }

    /// <summary>Removes a previously added custom headgear registration across all owners (primarily for tests).</summary>
    public static bool Unregister(string armourStringId)
    {
        if (string.IsNullOrWhiteSpace(armourStringId))
            return false;

        lock (s_sync)
        {
            bool removed = false;
            List<string>? emptyOwners = null;
            foreach (var (owner, owned) in s_customRegistrationsByOwner)
            {
                if (owned.Remove(armourStringId))
                {
                    removed = true;
                    if (owned.Count == 0)
                    {
                        emptyOwners ??= [];
                        emptyOwners.Add(owner);
                    }
                }
            }

            if (emptyOwners is not null)
            {
                foreach (string owner in emptyOwners)
                    s_customRegistrationsByOwner.Remove(owner);
            }

            return removed;
        }
    }

    /// <summary>Clears all custom headgear registrations while preserving built-in defaults (tests).</summary>
    internal static void ResetCustomRegistrationsForTests()
    {
        lock (s_sync)
            s_customRegistrationsByOwner.Clear();
    }

    /// <summary>Snapshot of all built-in + custom registered headgear items and their scopes.</summary>
    internal static Dictionary<string, HiverHeadgearScope> SnapshotRegistrations()
    {
        lock (s_sync)
        {
            var merged = new Dictionary<string, HiverHeadgearScope>(s_builtInRegistrations, StringComparer.Ordinal);
            foreach (var owned in s_customRegistrationsByOwner.Values)
            {
                foreach (var (id, scope) in owned)
                {
                    if (merged.TryGetValue(id, out var existing))
                        merged[id] = existing | scope;
                    else
                        merged[id] = scope;
                }
            }

            return merged;
        }
    }

    internal readonly record struct ActiveHiverHeadgear(
        HashSet<string> SoldierAllowedIds,
        HashSet<string> QueenAllowedIds,
        Dictionary<string, HiverHeadgearScope> ScopedItems)
    {
        public bool HasSoldierHeadgear => SoldierAllowedIds.Count > 0;
        public bool HasQueenHeadgear => QueenAllowedIds.Count > 0;
    }

    /// <summary>
    /// Discovers all real (non-phantom-stub) loaded Hiver headgear items from both explicit registrations
    /// and post-ACP FCS <c>slot == 3</c> <c>Armour</c> records whose non-empty <c>races</c> whitelist
    /// consists strictly of known Hiver race IDs.
    /// <list type="bullet">
    ///   <item>Soldiers &amp; Praetorians unlock only when a registered or FCS-discovered item explicitly targets Soldiers/Praetorians.</item>
    ///   <item>Queens unlock only when a registered item carries <see cref="HiverHeadgearScope.Queens"/> or an FCS-discovered Hiver-only helmet explicitly includes a Queen race ID (never Worker/Prince-only or Soldier-only helmets).</item>
    /// </list>
    /// </summary>
    internal static ActiveHiverHeadgear DiscoverActiveHeadgear(
        CompatEditSession session,
        HashSet<string> allKnownHiverRaceIds,
        HashSet<string> allSoldierAndPraetorianIds,
        HashSet<string> allQueenIds,
        Func<GameRecord, HashSet<string>> getEffectiveAllow)
    {
        var registrations = SnapshotRegistrations();
        var soldierAllowed = new HashSet<string>(StringComparer.Ordinal);
        var queenAllowed = new HashSet<string>(StringComparer.Ordinal);
        var scopedItems = new Dictionary<string, HiverHeadgearScope>(StringComparer.Ordinal);

        foreach (var armour in session.Data
                     .OfType(FcsRecordType.Armour)
                     .OrderBy(static r => r.StringId, StringComparer.Ordinal))
        {
            if (CompatEditSession.IsPhantomStub(armour))
                continue;

            int slot = armour.GetInt("slot", -1);
            if (slot != CompatRaceMechanics.HeadArmourSlot)
                continue;

            var scope = HiverHeadgearScope.None;
            if (registrations.TryGetValue(armour.StringId, out var registeredScope))
            {
                scope |= registeredScope;
            }
            else
            {
                var effectiveAllow = getEffectiveAllow(armour);
                if (effectiveAllow.Count > 0 && effectiveAllow.All(allKnownHiverRaceIds.Contains))
                {
                    bool includesWorkerOrPrince = effectiveAllow.Any(id =>
                        !allSoldierAndPraetorianIds.Contains(id) && !allQueenIds.Contains(id));

                    // Allow third-party multi-caste Hiver-only FCS helmets (e.g. [Worker, Soldier, Prince]) to
                    // unlock Soldiers/Praetorians automatically, while keeping known UWE / Hives Expanded /
                    // Ultimate Hive Mod / Pearl Hive Worker-intended helmets (which list all Hivers while relying
                    // on vanilla Soldier `no hats = true`) from falsely unlocking Soldiers/Praetorians — matching
                    // both defining source mod and StringId origin suffix so embedded copies behave identically
                    // across load orders.
                    string sourceMod = CompatEditSession.ResolveRealSourceModFile(armour, "");
                    int dash = armour.StringId.IndexOf('-');
                    string originMod = dash >= 0 && dash + 1 < armour.StringId.Length
                        ? armour.StringId[(dash + 1)..]
                        : "";
                    bool isKnownWorkerIntendedOverhaulHelmet = includesWorkerOrPrince
                        && (s_workerIntendedMultiCasteHelmetMods.Contains(sourceMod)
                            || (originMod.Length > 0 && s_workerIntendedMultiCasteHelmetMods.Contains(originMod)));
                    if (!isKnownWorkerIntendedOverhaulHelmet && effectiveAllow.Any(allSoldierAndPraetorianIds.Contains))
                        scope |= HiverHeadgearScope.SoldiersAndPraetorians;

                    if (effectiveAllow.Any(allQueenIds.Contains))
                        scope |= HiverHeadgearScope.Queens;

                    if (scope != HiverHeadgearScope.None && includesWorkerOrPrince)
                        scope |= HiverHeadgearScope.WorkersAndPrinces;
                }
            }

            if (scope == HiverHeadgearScope.None)
                continue;

            scopedItems[armour.StringId] = scope;
            if ((scope & HiverHeadgearScope.SoldiersAndPraetorians) != 0)
                soldierAllowed.Add(armour.StringId);
            if ((scope & HiverHeadgearScope.Queens) != 0)
                queenAllowed.Add(armour.StringId);
        }

        return new ActiveHiverHeadgear(soldierAllowed, queenAllowed, scopedItems);
    }
}
