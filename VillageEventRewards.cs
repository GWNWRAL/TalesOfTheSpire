using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.PotionPools;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;

namespace VillageAct;

[Pool(typeof(EventPotionPool))]
public sealed class VillageHomemadeWine : CustomPotionModel
{
    public override PotionRarity Rarity => PotionRarity.Event;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;
    public override string CustomPackedImagePath => VillageArt.Icon("wine");
    public override string? CustomPackedOutlinePath => VillageArt.Icon("wine_outline");
    public override string CustomLargeImagePath => CustomPackedImagePath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];
    public override List<(string, string)> Localization =>
        [("title", "自酿酒"), ("description", "获得{Energy:energyIcons()}。获得1点[gold]力量[/gold]。将2张[gold]眩晕[/gold]洗入抽牌堆。")];
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.ForEnergy(this), .. HoverTipFactory.FromCardWithCardHoverTips<Dazed>()];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, 1, Owner.Creature, null);
        var combat = Owner.Creature.CombatState!;
        await CardPileCmd.AddGeneratedCardsToCombat(
            [combat.CreateCard<Dazed>(Owner), combat.CreateCard<Dazed>(Owner)],
            PileType.Draw, Owner, CardPilePosition.Random);
    }
}

public abstract class VillagePaintingRelic : CustomRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Event;
    public override string PackedIconPath => VillageArt.Icon(IconBaseName);
    protected override string PackedIconOutlinePath => VillageArt.Icon(IconBaseName + "_outline");
    protected override string BigIconPath => VillageArt.Icon(IconBaseName + "_large");
    protected abstract string PaintingName { get; }
    protected abstract string EffectDescription { get; }
    public override List<(string, string)> Localization =>
        [("title", PaintingName), ("description", EffectDescription), ("flavor", "村落画家的作品。")];
}

[Pool(typeof(EventRelicPool))]
public sealed class VillageWarpedTongs : CustomRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Event;
    public override string PackedIconPath => VillageArt.Icon("tongs");
    protected override string PackedIconOutlinePath => VillageArt.Icon("tongs_outline");
    protected override string BigIconPath => VillageArt.Icon("tongs_large");
    public override List<(string, string)> Localization =>
        [("title", "弯曲铁钳"), ("description", "在你的每个回合开始时，随机升级手牌中的1张牌，直到本场战斗结束。"),
         ("flavor", "钳口已经弯了，夹住一张牌却刚刚好。")];

    public override Task AfterPlayerTurnStartLate(PlayerChoiceContext context, Player player)
    {
        if (player != Owner)
            return Task.CompletedTask;
        var cards = PileType.Hand.GetPile(player).Cards.Where(card => card.IsUpgradable).ToArray();
        if (cards.Length > 0)
        {
            Flash();
            CardCmd.Upgrade(cards[player.RunState.Rng.CombatCardSelection.NextInt(cards.Length)]);
        }
        return Task.CompletedTask;
    }
}

[Pool(typeof(EventRelicPool))]
public sealed class VillageSunflowers : VillagePaintingRelic
{
    protected override string IconBaseName => "sunflowers";
    protected override string PaintingName => "向日葵";
    protected override string EffectDescription => "每场战斗的第2回合开始时，获得1能量。";

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner || player.PlayerCombatState?.TurnNumber != 2)
            return Task.CompletedTask;

        Flash();
        return PlayerCmd.GainEnergy(1, Owner);
    }
}

[Pool(typeof(EventRelicPool))]
public sealed class VillageStarryNight : VillagePaintingRelic
{
    protected override string IconBaseName => "starry_night";
    protected override string PaintingName => "星月夜";
    protected override string EffectDescription => "每回合开始时，获得1辉星。";

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner)
            return Task.CompletedTask;

        Flash();
        return PlayerCmd.GainStars(1, Owner);
    }
}

[Pool(typeof(EventRelicPool))]
public sealed class VillageSelfPortrait : VillagePaintingRelic
{
    protected override string IconBaseName => "self_portrait";
    protected override string PaintingName => "自画像";
    protected override string EffectDescription => "获得时，最大生命值增加15%。";
    public override bool HasUponPickupEffect => true;
    public override Task AfterObtained() => CreatureCmd.GainMaxHp(
        Owner.Creature, Math.Round(Owner.Creature.MaxHp * 0.15m, MidpointRounding.AwayFromZero));
}

[Pool(typeof(EventRelicPool))]
public sealed class VillageArles : VillagePaintingRelic
{
    protected override string IconBaseName => "arles";
    protected override string PaintingName => "黄房子";
    protected override string EffectDescription => "进入休息地点时，回复8点生命。";

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is not RestSiteRoom)
            return Task.CompletedTask;

        Flash();
        return CreatureCmd.Heal(Owner.Creature, 8);
    }
}

public sealed class VillagePainted : CustomEnchantmentModel, ILocalizationProvider
{
    public string LocTable => "enchantments";
    protected override string CustomIconPath => VillageArt.Icon("painted");

    public List<(string, string)> Localization =>
        [("title", "绘画"), ("description", "这张牌的能量费用减少1，打出后消耗。")];

    public override bool ShowAmount => false;
    public override bool CanEnchant(CardModel card) => base.CanEnchant(card) && !card.EnergyCost.CostsX;

    protected override void OnEnchant()
    {
        if (Card.EnergyCost.GetWithModifiers(CostModifiers.None) > 0)
            Card.EnergyCost.UpgradeBy(-1);

        if (!Card.Keywords.Contains(CardKeyword.Exhaust))
            Card.AddKeyword(CardKeyword.Exhaust);
    }
}

