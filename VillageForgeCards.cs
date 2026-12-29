using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace VillageAct;

[HarmonyPatch(typeof(Burn), nameof(Burn.MaxUpgradeLevel), MethodType.Getter)]
internal static class VillageForcedUpgrade
{
    [ThreadStatic]
    private static Burn? _beingUpgraded;

    // MintySpire builds a fresh, ownerless comparison card when drawing a Burn+.
    // Only allow that temporary copy to replay the upgrade inside UpgradeInternal.
    [HarmonyPatch(typeof(CardModel), nameof(CardModel.UpgradeInternal))]
    private static class PreviewUpgrade
    {
        private static void Prefix(CardModel __instance, out Burn? __state)
        {
            __state = _beingUpgraded;
            if (__instance is Burn burn && burn.IsMutable && burn.Owner == null)
                _beingUpgraded = burn;
        }

        private static void Finalizer(Burn? __state) => _beingUpgraded = __state;
    }

    internal static bool Upgrade(CardModel card)
    {
        if (card.IsUpgradable)
        {
            CardCmd.Upgrade(card);
            return card.IsUpgraded;
        }
        if (card is not Burn burn || burn.IsUpgraded)
            return false;
        var previous = _beingUpgraded;
        _beingUpgraded = burn;
        try
        {
            CardCmd.Upgrade(card);
            return card.IsUpgraded;
        }
        finally
        {
            _beingUpgraded = previous;
        }
    }

    private static void Postfix(Burn __instance, ref int __result)
    {
        if (__result == 0 && (ReferenceEquals(__instance, _beingUpgraded) || __instance.IsUpgraded))
            __result = 1;
    }
}

[HarmonyPatch(typeof(CardModel), "OnUpgrade")]
internal static class VillageBurnUpgrade
{
    private static void Postfix(CardModel __instance)
    {
        if (__instance is Burn)
            __instance.DynamicVars.Damage.UpgradeValueBy(2);
    }
}
