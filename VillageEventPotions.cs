using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;

namespace VillageAct;

internal static class VillageEventPotions
{
    internal static Task Give<T>(Player player) where T:PotionModel =>
        Give(ModelDb.Potion<T>().ToMutable(),player);

    internal static async Task Give(PotionModel potion,Player player)
    {
        if(player.HasOpenPotionSlots)
            await PotionCmd.TryToProcure(potion,player);
        else
            await RewardsCmd.OfferCustom(player,[new PotionReward(potion,player)]);
    }
}
