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
/// Runtime settings binding and compiled accessors for <see cref="TradeSystem"/> and
/// <see cref="DialogueSystem"/> patches that allow unprovoked recognized same-Hive player Hivers to
/// trade and use merchant/surgeon dialogues with hostile-faction same-Hive NPCs (for example UWE's
/// <c>Fog Bone Merchant</c>, <c>Fog Shaman</c>, and <c>Southern Hive</c> shopkeepers) without triggering
/// Meitou's hostile-trader <see cref="Meitou.Simulation.Combat.AttackOrder"/> redirect.
/// </summary>
static class FogmenTradeRuntime
{
    delegate void CloseDelegate(TradeSystem instance, World world);
    delegate bool AcceptsDelegate(TradeSystem instance, World world, CharacterId customer, CharacterId trader, out int customerSlot);

    static SettingsBridge? _bridge;

    static readonly FieldInfo? s_dataField = AccessTools.Field(typeof(TradeSystem), "_data");
    static readonly FieldInfo? s_dialogueDataField = AccessTools.Field(typeof(DialogueSystem), "_data");
    static readonly CloseDelegate? s_close = BuildCloseDelegate();
    static readonly AcceptsDelegate? s_accepts = BuildAcceptsDelegate();

    internal static SettingsBridge? Bridge => _bridge;

    /// <summary>True when all private <see cref="TradeSystem"/> and <see cref="DialogueSystem"/> accessors resolved cleanly.</summary>
    internal static bool IsAccessorsReady =>
        s_dataField is not null
        && s_dialogueDataField is not null
        && s_close is not null
        && s_accepts is not null;

    internal static void Bind(SettingsBridge bridge) => _bridge = bridge;

    internal static FactionRelations? GetRelations(TradeSystem tradeSystem) =>
        s_dataField?.GetValue(tradeSystem) is PopulationData data ? data.Relations : null;

    internal static PopulationData? GetDialogueData(DialogueSystem dialogue) =>
        s_dialogueDataField?.GetValue(dialogue) as PopulationData;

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

    internal static bool ProbeCanGiveTradeOrder(TradeSystem tradeSystem, World world, OpenTrade order)
    {
        if (s_close is null || s_accepts is null)
            return false;

        s_close(tradeSystem, world);
        bool trades = s_accepts(tradeSystem, world, order.Customer, order.Trader, out _);
        s_close(tradeSystem, world);

        return trades && world.SystemOf<DialogueSystem>() is not null;
    }

    static CloseDelegate? BuildCloseDelegate()
    {
        var method = AccessTools.DeclaredMethod(typeof(TradeSystem), "Close", [typeof(World)]);
        return method is null ? null : (CloseDelegate)Delegate.CreateDelegate(typeof(CloseDelegate), method);
    }

    static AcceptsDelegate? BuildAcceptsDelegate()
    {
        var method = AccessTools.DeclaredMethod(
            typeof(TradeSystem),
            "Accepts",
            [typeof(World), typeof(CharacterId), typeof(CharacterId), typeof(int).MakeByRefType()]);
        return method is null ? null : (AcceptsDelegate)Delegate.CreateDelegate(typeof(AcceptsDelegate), method);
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
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(
            typeof(TradeSystem),
            "Parties",
            [typeof(World), typeof(int).MakeByRefType(), typeof(int).MakeByRefType()]);

    static bool Prepare() => TargetMethod() is not null;

    static void Postfix(TradeSystem __instance, World world, ref int c, ref int t, ref bool __result)
    {
        if (__result)
            return;

        var bridge = FogmenTradeRuntime.Bridge;
        if (bridge is null || !bridge.LiveNpcDeadhiveRecognizePlayerDeadhive())
            return;

        var table = world.Characters;
        if (c < 0 || t < 0 || c >= table.HighWater || t >= table.HighWater)
            return;

        var customerCold = table.Cold(c);
        var traderCold = table.Cold(t);
        if (customerCold is null || traderCold is null)
            return;

        bool customerCanTrade = customerCold.IsPlayer
            && customerCold.Inventory is not null
            && customerCold.Medical is not { Dead: true } and not { Incapacitated: true };
        bool traderCanTrade = !traderCold.IsPlayer
            && traderCold.Medical is not { Incapacitated: true }
            && !traderCold.InCombat
            && !traderCold.IsImprisoned
            && !CarrySystem.Asleep(table, t);
        if (!customerCanTrade || !traderCanTrade)
            return;

        var relations = FogmenTradeRuntime.GetRelations(__instance);
        if (relations is null || !AggroSystem.IsEnemy(relations, customerCold.Faction, traderCold.Faction))
            return;

        if (FogmenTradeRuntime.ShouldSpareSameHiveTrade(world, relations, table.IdOf(c), customerCold, traderCold))
            __result = true;
    }
}

/// <summary>
/// Prevents <see cref="TradeSystem"/> from redirecting a failed <see cref="OpenTrade"/> (for example on a
/// sleeping or unstocked merchant) into a hostile-trader <see cref="Meitou.Simulation.Combat.AttackOrder"/>
/// when the customer is an unprovoked recognized same-Hive player Hiver.
/// </summary>
[HarmonyPatch]
static class FogmenTradeGiveTradePatch
{
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(TradeSystem), "GiveTrade", [typeof(World), typeof(OpenTrade)]);

    static bool Prepare() => TargetMethod() is not null;

    static bool Prefix(TradeSystem __instance, World world, OpenTrade order)
    {
        var bridge = FogmenTradeRuntime.Bridge;
        if (bridge is null || !bridge.LiveNpcDeadhiveRecognizePlayerDeadhive() || !FogmenTradeRuntime.IsAccessorsReady)
            return true;

        var table = world.Characters;
        bool hasCustomer = table.TryResolveNext(order.Customer, out int customerSlot);
        bool hasTrader = table.TryResolveNext(order.Trader, out int traderSlot);
        CharacterCold? customerCold = hasCustomer ? table.Cold(customerSlot) : null;
        CharacterCold? traderCold = hasTrader ? table.Cold(traderSlot) : null;
        if (!hasCustomer || !hasTrader || customerCold is null || traderCold is null || traderCold.InCombat)
            return true;

        var relations = FogmenTradeRuntime.GetRelations(__instance);
        if (relations is null || !AggroSystem.IsEnemy(relations, world.Player.Faction, traderCold.Faction))
            return true;

        if (!FogmenTradeRuntime.ShouldSpareSameHiveTrade(world, relations, order.Customer, customerCold, traderCold))
            return true;

        // When TradeSystem can issue the PlayerTalkTo trade order, let vanilla GiveTrade run cleanly
        // (it returns early before the hostile AttackOrder fallback). Otherwise suppress the AttackOrder.
        return FogmenTradeRuntime.ProbeCanGiveTradeOrder(__instance, world, order);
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

    static bool Prepare() => TargetMethod() is not null;

    static void Postfix(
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

        var table = world.Characters;
        if (!table.TryResolveNext(other, out int targetSlot)
            || table.Cold(targetSlot) is not { IsPlayer: true } targetCold)
        {
            return;
        }

        var data = FogmenTradeRuntime.GetDialogueData(__instance);
        if (data is null || !data.Relations.IsHostile(mc.Faction, targetCold.Faction))
            return;

        if (!FogmenTradeRuntime.IsHostileHiveMerchantOrServiceNpc(world, __instance, data.Db, me, mc))
            return;

        if (!FogmenAggroPolicy.ShouldNpcHiveSparePlayerHiver(
                world, data.Relations, __instance.Memory, mc, other, targetCold, bridge))
        {
            return;
        }

        bool expectsTrue = dc.Value > 0;
        __result = dc.Condition == IsAllyCondition ? expectsTrue : !expectsTrue;
    }
}
