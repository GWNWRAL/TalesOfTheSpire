using Godot;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Relics;

namespace VillageAct;

[HarmonyLib.HarmonyPatch]
internal sealed class VillageRelicLock
{
    private static readonly HashSet<string> CombatHooks =
    [
        nameof(AbstractModel.AfterCreatureAddedToCombat), nameof(AbstractModel.BeforeAttack), nameof(AbstractModel.AfterAttack),
        nameof(AbstractModel.BeforeBlockGained), nameof(AbstractModel.AfterBlockGained), nameof(AbstractModel.AfterBlockBroken),
        nameof(AbstractModel.BeforeDamageReceived), nameof(AbstractModel.AfterDamageReceived),
        nameof(AbstractModel.AfterDamageReceivedLate), nameof(AbstractModel.AfterDamageGiven),
        nameof(AbstractModel.AfterCardEnteredCombat), nameof(AbstractModel.AfterCardGeneratedForCombat),
        nameof(AbstractModel.AfterCardDrawnEarly), nameof(AbstractModel.AfterCardDrawn),
        nameof(AbstractModel.AfterCardDiscarded), nameof(AbstractModel.AfterCardExhausted),
        nameof(AbstractModel.BeforeCardAutoPlayed), nameof(AbstractModel.BeforeCardPlayed),
        nameof(AbstractModel.AfterCardPlayed), nameof(AbstractModel.AfterCardPlayedLate),
        nameof(AbstractModel.AfterCardChangedPiles), nameof(AbstractModel.AfterCardChangedPilesLate),
        nameof(AbstractModel.BeforeSideTurnStart), nameof(AbstractModel.AfterSideTurnStart), nameof(AbstractModel.AfterSideTurnStartLate),
        nameof(AbstractModel.AfterPlayerTurnStartEarly), nameof(AbstractModel.AfterPlayerTurnStart), nameof(AbstractModel.AfterPlayerTurnStartLate),
        nameof(AbstractModel.BeforeSideTurnEndVeryEarly), nameof(AbstractModel.BeforeSideTurnEndEarly),
        nameof(AbstractModel.BeforeSideTurnEnd), nameof(AbstractModel.AfterSideTurnEnd), nameof(AbstractModel.AfterSideTurnEndLate),
        nameof(AbstractModel.AfterEnergyReset), nameof(AbstractModel.AfterEnergyResetLate), nameof(AbstractModel.AfterEnergySpent),
        nameof(AbstractModel.BeforeHandDraw), nameof(AbstractModel.BeforeHandDrawLate), nameof(AbstractModel.AfterHandEmptied),
        nameof(AbstractModel.BeforeFlush), nameof(AbstractModel.BeforeFlushLate), nameof(AbstractModel.AfterFlush),
        nameof(AbstractModel.BeforePowerAmountChanged), nameof(AbstractModel.AfterPowerAmountChanged),
        nameof(AbstractModel.AfterShuffle), nameof(AbstractModel.ModifyShuffleOrder),
        nameof(AbstractModel.AfterOrbChanneled), nameof(AbstractModel.AfterOrbEvoked),
        nameof(AbstractModel.AfterForge), nameof(AbstractModel.AfterSummon), nameof(AbstractModel.AfterOstyRevived),
        nameof(AbstractModel.AfterStarsGained), nameof(AbstractModel.AfterStarsSpent),
        nameof(AbstractModel.AfterArrowImpaled), nameof(AbstractModel.AfterArrowShot), nameof(AbstractModel.AfterArrowDislodged),
        nameof(AbstractModel.BeforePotionUsed), nameof(AbstractModel.AfterPotionUsed),
        nameof(AbstractModel.BeforeDeath), nameof(AbstractModel.AfterDeath),
        nameof(AbstractModel.ShouldDie), nameof(AbstractModel.ShouldDieLate), nameof(AbstractModel.AfterPreventingDeath),
        nameof(AbstractModel.ModifyAttackHitCount), nameof(AbstractModel.ModifyDamageAdditive),
        nameof(AbstractModel.ModifyDamageMultiplicative), nameof(AbstractModel.ModifyDamageMultiplicativeLate), nameof(AbstractModel.ModifyDamageCap),
        nameof(AbstractModel.ModifyHpLostBeforeOsty), nameof(AbstractModel.ModifyHpLostBeforeOstyLate),
        nameof(AbstractModel.ModifyHpLostAfterOsty), nameof(AbstractModel.ModifyHpLostAfterOstyLate),
        nameof(AbstractModel.ModifyBlockAdditive), nameof(AbstractModel.ModifyBlockMultiplicative),
        nameof(AbstractModel.ModifyHandDraw), nameof(AbstractModel.ModifyHandDrawLate), nameof(AbstractModel.ModifyMaxEnergy),
        nameof(AbstractModel.ModifyEnergyGain), nameof(AbstractModel.ModifyOrbPassiveTriggerCounts), nameof(AbstractModel.ModifyOrbValue),
        nameof(AbstractModel.ModifyCardPlayCount), nameof(AbstractModel.ModifyCardPlayResultLocation),
        nameof(AbstractModel.ModifySummonAmount), nameof(AbstractModel.ModifyXValue),
        nameof(AbstractModel.ModifyPowerAmountGivenAdditive), nameof(AbstractModel.ModifyPowerAmountGivenMultiplicative),
        nameof(AbstractModel.TryModifyPowerAmountReceived), nameof(AbstractModel.TryModifyStarCost),
        nameof(AbstractModel.TryModifyEnergyCostInCombat), nameof(AbstractModel.TryModifyEnergyCostInCombatLate),
        nameof(AbstractModel.TryModifyKeywordsInCombat), nameof(AbstractModel.ShouldEtherealTrigger),
        nameof(AbstractModel.ShouldClearBlock), nameof(AbstractModel.ShouldDraw), nameof(AbstractModel.ShouldPlay),
        nameof(AbstractModel.ShouldTakeExtraTurnEarly), nameof(AbstractModel.ShouldTakeExtraTurn),
        nameof(AbstractModel.ShouldPlayerResetEnergy), nameof(AbstractModel.ShouldPayExcessEnergyCostWithStars)
    ];

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<RelicModel,VillageRelicLock> Stolen = new();

    private static bool Negative(RelicModel relic) =>
        relic is VillageTrapRelic or CursedPearl or NeowsTorment ||
        relic.GetType().Name.StartsWith("Fake",StringComparison.Ordinal) ||
        relic.GetType().GetProperty("IsNegative") is { PropertyType: var type } property &&
            type==typeof(bool) && property.GetValue(relic) is true;

    private static bool IsCombatHook(System.Reflection.MethodInfo method)
    {
        // Hextech forwards combat hooks through shared adapters. Only actual overrides count.
        const string adapter = "HextechRunes.HextechRelicBase";
        var origin = method.GetBaseDefinition().DeclaringType;
        if (method.DeclaringType == typeof(AbstractModel) || method.DeclaringType?.FullName == adapter)
            return false;
        if (origin?.FullName == adapter)
            return CombatHooks.Contains(method.Name) || method.Name is
                "ModifyDamageAdditiveCompat" or "ModifyDamageMultiplicativeCompat" or
                "ModifyCardPlayResultPileTypeAndPositionCompat" or "AfterModifyingCardPlayResultPileOrPositionCompat" or
                "BeforeTurnEnd" or "AfterTurnEnd";
        return origin == typeof(AbstractModel) && CombatHooks.Contains(method.Name);
    }

    private static int Priority(RelicModel relic, bool dominion)
    {
        if (Negative(relic)) return 3;
        int opening = dominion ? 1 : 2;
        if (relic is BagOfPreparation or Lantern or Anchor or BagOfMarbles or Toolbox or RedMask or
            DivineRight or RingOfTheSnake or CrackedCore or Vajra or OddlySmoothStone or BloodVial or DataDisk)
            return opening;

        var methods = relic.GetType().GetMethods();
        if (relic.ShouldReceiveCombatHooks && methods.Any(IsCombatHook)) return 0;
        if (methods.Any(m => m.DeclaringType != typeof(AbstractModel) &&
            m.GetBaseDefinition().DeclaringType == typeof(AbstractModel) &&
            m.Name is "BeforeCombatStart" or "BeforeCombatStartLate" or "BeforeRoomEntered" or "AfterRoomEntered"))
            return opening;
        return dominion ? 2 : 1;
    }

    internal static RelicModel[] Candidates(Player player, bool dominion) =>
        player.Relics.Where(r => !r.IsMelted && !r.IsUsedUp && !Stolen.TryGetValue(r, out _))
            .GroupBy(r => Priority(r, dominion)).OrderBy(group => group.Key).FirstOrDefault()?.ToArray() ?? [];

    [HarmonyLib.HarmonyPostfix]
    [HarmonyLib.HarmonyPatch(typeof(MegaCrit.Sts2.Core.Runs.RunState),"IterateHookListeners")]
    private static void FilterRun(ref IEnumerable<AbstractModel> __result) => Filter(ref __result);

    [HarmonyLib.HarmonyPostfix]
    [HarmonyLib.HarmonyPatch(typeof(MegaCrit.Sts2.Core.Combat.CombatState),"IterateHookListeners")]
    private static void Filter(ref IEnumerable<AbstractModel> __result)
    {
        if (Stolen.Any())
            __result=__result.Where(model=>model is not RelicModel r || !Stolen.TryGetValue(r,out _));
    }

    [HarmonyLib.HarmonyPostfix]
    [HarmonyLib.HarmonyPatch(typeof(RelicModel),nameof(RelicModel.HoverTip),HarmonyLib.MethodType.Getter)]
    private static void Describe(RelicModel __instance, ref MegaCrit.Sts2.Core.HoverTips.HoverTip __result)
    {
        if (!Stolen.TryGetValue(__instance,out _)) return;
        __result=new MegaCrit.Sts2.Core.HoverTips.HoverTip(__instance.Title,
            "[red]被偷窃[/red]。找回前无法生效。\n"+__instance.DynamicDescription.GetFormattedText());
        __result.SetCanonicalModel(__instance.CanonicalInstance);
    }

    private readonly RelicModel _relic;
    private readonly RelicStatus _previousStatus;
    private readonly Color _previousColor;

    internal VillageRelicLock(RelicModel relic)
    {
        _relic = relic;
        _previousStatus = relic.Status;
        _previousColor = FindIcon()?.SelfModulate ?? Colors.White;
        Stolen.Add(relic,this);
        relic.Status = RelicStatus.Disabled;
        if (FindIcon() is { } icon)
            icon.SelfModulate = new Color(.65f,.5f,.5f);
    }

    internal RelicModel Relic => _relic;

    internal void Restore()
    {
        if (!Stolen.Remove(_relic)) return;
        _relic.Status = _previousStatus;
        if (FindIcon() is { } icon)
        {
            icon.SelfModulate = _previousColor;
            _relic.UpdateTexture(icon);
        }
    }

    private TextureRect? FindIcon() => NRun.Instance?.GlobalUi.RelicInventory.RelicNodes
        .Select(holder => holder.Relic).FirstOrDefault(node => node.Model == _relic)?.Icon;
}
