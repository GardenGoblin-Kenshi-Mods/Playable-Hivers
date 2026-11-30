using Meitou.Data;
using Meitou.Simulation;

namespace PlayableHivers;

/// <summary>
/// Custom dialogue conditions registered by Playable Hivers.
/// </summary>
public static class HiveDialogueConditions
{
    /// <summary>
    /// Garden Goblin dialogue condition code (<c>400000</c>): true when Western Hive shopkeepers reject
    /// Southern Hivers and Fogmen (i.e. <see cref="HiveSettings.WesternHiversTradeWithOtherHives"/> is Off).
    /// </summary>
    public const int WesternHiveRejectsOtherHivesCode = 400000;

    /// <summary>
    /// Garden Goblin dialogue condition code (<c>400001</c>): true when <see cref="HiveSettings.AllowDeadhiveRecruitment"/>
    /// is On, the initiating player speaker (<c>who = 1</c>) is an eligible playable Deadhive caste (Prince/Queen by default,
    /// or any playable Deadhive caste when <see cref="HiveSettings.AnyDeadhiveCanRecruit"/> is On), and the NPC Deadhive is recruitable.
    /// </summary>
    public const int FogmanSpeakerRecruitmentCode = 400001;

    /// <summary>
    /// Evaluates <see cref="WesternHiveRejectsOtherHivesCode"/> against the live Mods-page setting.
    /// </summary>
    public static bool EvaluateWesternHiveRejectsOtherHives(SettingsBridge bridge, DialogueCheck check)
    {
        ArgumentNullException.ThrowIfNull(bridge);
        bool rejectsOtherHives = !bridge.LiveWesternHiversTradeWithOtherHives();
        bool expected = check.Condition.Value > 0;
        return rejectsOtherHives == expected;
    }

    /// <summary>
    /// Returns whether <paramref name="speakerCold"/> is a living player character whose Deadhive caste is allowed
    /// to recruit NPC Deadhive under the current live settings.
    /// </summary>
    public static bool CanSpeakerRecruitFogman(SettingsBridge bridge, CharacterCold? speakerCold)
    {
        ArgumentNullException.ThrowIfNull(bridge);
        if (!bridge.LiveAllowDeadhiveRecruitment())
            return false;

        if (speakerCold is not { IsPlayer: true, Medical: { Dead: false } })
            return false;

        return bridge.LiveAnyDeadhiveCanRecruit()
            ? FogmenRaces.IsPlayableFogman(speakerCold.Race)
            : FogmenRaces.IsFogPrinceOrQueen(speakerCold.Race);
    }

    /// <summary>
    /// Evaluates <see cref="FogmanSpeakerRecruitmentCode"/> strictly on the initiating player speaker
    /// (<see cref="DialogueCheck.Subject"/>) and the NPC Deadhive (<see cref="DialogueCheck.Speaker"/>),
    /// never matching squad-wide.
    /// </summary>
    public static bool EvaluateFogmanSpeakerRecruitment(SettingsBridge bridge, GameDatabase? database, DialogueCheck check)
    {
        ArgumentNullException.ThrowIfNull(bridge);
        bool isEligible = IsEligibleFogmanRecruitment(bridge, database, check);
        return check.Matches(isEligible);
    }

    static bool IsEligibleFogmanRecruitment(SettingsBridge bridge, GameDatabase? database, DialogueCheck check)
    {
        if (!bridge.LiveAllowDeadhiveRecruitment() || check.World is null)
            return false;

        var characters = check.World.Characters;
        bool hasSubjectSlot = characters.TryResolveNext(check.Subject, out int subjectSlot);
        CharacterCold? subjectCold = hasSubjectSlot ? characters.Cold(subjectSlot) : null;
        if (!hasSubjectSlot || !CanSpeakerRecruitFogman(bridge, subjectCold))
            return false;

        bool hasNpcSlot = characters.TryResolveNext(check.Speaker, out int npcSlot);
        CharacterCold? npcCold = hasNpcSlot ? characters.Cold(npcSlot) : null;
        if (!hasNpcSlot || npcCold is not { IsPlayer: false, Medical: { Dead: false } })
            return false;

        if (database is not null && !string.IsNullOrEmpty(npcCold.RecordId)
            && database.Find(npcCold.RecordId)?.GetBool("unique") == true)
        {
            return false;
        }

        return true;
    }
}
