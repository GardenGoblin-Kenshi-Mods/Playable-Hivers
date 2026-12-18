using System.Reflection;
using HarmonyLib;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Carrying;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Population;
using Meitou.Simulation.Trading;

namespace PlayableHivers;

/// <summary>
/// Runtime settings binding for <see cref="TradeSystem"/> and <see cref="DialogueSystem"/> patches
/// that allow unprovoked recognized same-Hive player Hivers to trade and use merchant/surgeon dialogues
/// with hostile-faction same-Hive NPCs (for example UWE's <c>Fog Bone Merchant</c>, <c>Fog Shaman</c>,
/// and <c>Southern Hive</c> shopkeepers). Failed trades on sleeping/unstocked merchants are prevented
/// from escalating into combat natively by <see cref="FogmenRecognitionSystem"/> (<see cref="Meitou.Simulation.Combat.ICombatEngageFilter"/>).
/// </summary>
static class FogmenTradeRuntime
{
    static SettingsBridge? _bridge;
    static PopulationData? _populationData;

    internal static SettingsBridge? Bridge => _bridge;

    internal static void Bind(SettingsBridge bridge, PopulationData? populationData = null)
    {
        _bridge = bridge;
        _populationData = populationData;
    }

    internal static void Reset()
    {
        _bridge = null;
        _populationData = null;
    }

    internal static PopulationData? ResolvePopulationData(World world) =>
        world.SystemOf<PopulationSystem>()?.Data ?? _populationData;

    internal static bool IsHostileHiveMerchantOrServiceNpc(
        World world,
        DialogueSystem dialogue,
        GameDatabase database,
        CharacterId speakerId,
        CharacterCold speakerCold)
    {
        if (speakerCold.NpcClass == FundamentalType.Trader)
            return true;

        if (speakerCold.SquadId >= 0 && world.Squads.Find(speakerCold.SquadId) is { Shop: not null })
            return true;

        if (world.Characters.TryResolveNext(speakerId, out int speakerSlot) && dialogue.Trades(world, speakerSlot))
            return true;

        if (!string.IsNullOrEmpty(speakerCold.RecordId)
            && database.Find(speakerCold.RecordId) is { Type: FcsRecordType.Character } charRecord
            && charRecord.GetBool("is trader"))
        {
            return true;
        }

        return false;
    }

    internal static bool ShouldSpareSameHiveTrade(
        World world,
        FactionRelations relations,
        CharacterId customerId,
        CharacterCold customerCold,
        CharacterCold traderCold)
    {
        var bridge = _bridge;
        if (bridge is null || !bridge.LiveNpcDeadhiveRecognizePlayerDeadhive())
            return false;

        if (!customerCold.IsPlayer || traderCold.IsPlayer)
            return false;

        var dialogue = world.SystemOf<DialogueSystem>();
        return FogmenAggroPolicy.ShouldNpcHiveSparePlayerHiver(
            world,
            relations,
            dialogue?.Memory,
            traderCold,
            customerId,
            customerCold,
            bridge);
    }
}

/// <summary>
/// Allows <see cref="TradeSystem"/> to open and stock shops for an unprovoked recognized same-Hive
/// player Hiver trading with a hostile-faction same-Hive NPC trader when faction hostility was the
/// only check blocking <c>TradeSystem.CanOpen</c>.
/// </summary>
[HarmonyPatch]
static class FogmenTradePartiesPatch
{
    internal static MethodInfo? TargetMethod()
    {
        var tradeWindowType = typeof(TradeSystem).Assembly.GetType("Meitou.Simulation.Trading.TradeWindow");
        return tradeWindowType is null
            ? null
            : AccessTools.DeclaredMethod(
                typeof(TradeSystem),
                "Parties",
                [typeof(World), tradeWindowType, typeof(int).MakeByRefType(), typeof(int).MakeByRefType()]);
    }

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Postfix(World world, ref int c, ref int t, ref bool __result)
    {
        if (__result)
            return;

        var bridge = FogmenTradeRuntime.Bridge;
        if (bridge is null || !bridge.LiveNpcDeadhiveRecognizePlayerDeadhive())
            return;

        var characters = world.Characters;
        int limit = Math.Min(characters.HighWater, Math.Min(characters.Next.Length, characters.Previous.Length));
        if (c < 0 || t < 0 || c >= limit || t >= limit)
            return;

        var customerCold = characters.Cold(c);
        var traderCold = characters.Cold(t);
        if (customerCold is null || traderCold is null)
            return;

        bool canCustomerTrade = customerCold.IsPlayer
            && customerCold.Inventory is not null
            && customerCold.Medical is not { Dead: true } and not { Incapacitated: true };
        bool canTraderTrade = !traderCold.IsPlayer
            && traderCold.Medical is not { Incapacitated: true }
            && !traderCold.InCombat
            && !traderCold.IsImprisoned
            && !traderCold.FormerVendor
            && !CarrySystem.Asleep(characters, t);
        if (!canCustomerTrade || !canTraderTrade)
            return;

        var relations = FogmenTradeRuntime.ResolvePopulationData(world)?.Relations;
        if (relations is null || !AggroSystem.IsEnemy(relations, customerCold.Faction, traderCold.Faction))
            return;

        var customerId = new CharacterId(c, characters.Next[c].Generation);
        if (FogmenTradeRuntime.ShouldSpareSameHiveTrade(world, relations, customerId, customerCold, traderCold))
            __result = true;
    }
}

/// <summary>
/// Evaluates dialogue conditions <c>DC 24</c> (<c>IS_ALLY</c>) as true and <c>DC 25</c> (<c>IS_HOSTILE</c>) as
/// false when a hostile-faction same-Hive merchant or service NPC (such as UWE's <c>Fog Bone Merchant</c>,
/// <c>Fog Shaman</c>, or <c>Southern Hive</c> armor shopkeeper) checks an unprovoked recognized player Hiver
/// of the same <see cref="Compatibility.HiveId"/>. Scoped strictly to hostile-faction traders/service NPCs so
/// neutral Western Hive shopkeepers and non-merchant wild Fogman recruitment lines stay unaffected.
/// </summary>
[HarmonyPatch]
static class FogmenTradeDialogueConditionPatch
{
    const int IsAllyCondition = 24;
    const int IsHostileCondition = 25;

    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(DialogueSystem), "Condition");

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Postfix(
        DialogueSystem __instance,
        World world,
        DialogueCondition dc,
        CharacterId me,
        CharacterCold mc,
        CharacterId other,
        ref bool __result)
    {
        if (dc.Condition is not (IsAllyCondition or IsHostileCondition) || dc.Who == 0)
            return;

        var bridge = FogmenTradeRuntime.Bridge;
        if (bridge is null || !bridge.LiveNpcDeadhiveRecognizePlayerDeadhive() || mc.IsPlayer)
            return;

        var characters = world.Characters;
        if (!characters.TryResolveNext(other, out int targetSlot)
            || characters.Cold(targetSlot) is not { IsPlayer: true } targetCold)
        {
            return;
        }

        var data = FogmenTradeRuntime.ResolvePopulationData(world);
        if (data is null || !data.Relations.IsHostile(mc.Faction, targetCold.Faction))
            return;

        if (!FogmenTradeRuntime.IsHostileHiveMerchantOrServiceNpc(world, __instance, data.Db, me, mc))
            return;

        if (!FogmenAggroPolicy.ShouldNpcHiveSparePlayerHiver(
                world, data.Relations, __instance.Memory, mc, other, targetCold, bridge))
        {
            return;
        }

        bool isExpectedTrue = dc.Value > 0;
        __result = dc.Condition == IsAllyCondition ? isExpectedTrue : !isExpectedTrue;
    }
}
