using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Rewards;

namespace VillageAct;

[HarmonyPatch]
internal static class VillageLootLibrary
{
    [HarmonyPostfix, HarmonyPatch(typeof(SpecialCardReward),nameof(SpecialCardReward.RewardsSetIndex),MethodType.Getter)]
    private static void AfterCardChoice(CardModel? ____card,ref int __result)
    {
        if(____card is VillageLootCard) __result=6;
    }

    // Only collectible drops belong in the event library. Combat tokens stay out.
    internal static CardModel[] Drops => [
            ModelDb.Card<VillageFeather>(), ModelDb.Card<VillageStrawHat>(),
            ModelDb.Card<VillageDagger>(), ModelDb.Card<VillageJavelin>(), ModelDb.Card<VillagePistol>(),
            ModelDb.Card<VillageFireball>(), ModelDb.Card<VillageIcicle>(), ModelDb.Card<VillageTempest>(),
            ModelDb.Card<VillageVenomGland>(), ModelDb.Card<VillageScimitar>(), ModelDb.Card<VillageMercenaryShield>(),
            ModelDb.Card<VillageMercenaryTonic>(), ModelDb.Card<VillageSaddle>(), ModelDb.Card<VillageKnightLance>(),
            ModelDb.Card<VillageMantle>(), ModelDb.Card<VillageLionClaw>(), ModelDb.Card<VillageTongs>(),
            ModelDb.Card<VillageSmithHammer>()
        ];

    [HarmonyPostfix, HarmonyPatch(typeof(EventCardPool), "GenerateAllCards")]
    private static void Register(ref CardModel[] __result)
    {
        __result = __result.Concat(Drops).DistinctBy(c => c.Id).ToArray();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(SpecialCardReward),"ExtraHoverTips",MethodType.Getter)]
    private static void Compare(CardModel? ____card, ref IEnumerable<IHoverTip> __result)
    {
        if (____card is VillageLootCard { IsUpgradable: true } drop)
            __result = __result.Append(HoverTipFactory.FromCard(drop, upgrade:true));
        if (____card is VillagePistol pistol)
            __result = __result.Append(HoverTipFactory.FromCard<VillageReload>(upgrade: pistol.IsUpgraded));
    }
}
