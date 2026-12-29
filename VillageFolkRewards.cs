using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.PotionPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.ValueProps;

namespace VillageAct;

[Pool(typeof(EventCardPool))]
public sealed class VillageTightrope : CustomCardModel
{
    public VillageTightrope() : base(0, CardType.Skill, CardRarity.Event, TargetType.Self) { }

    public override string CustomPortraitPath => VillageArt.Icon("tightrope");
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromKeyword(CardKeyword.Exhaust)];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new CardsVar(3), new DynamicVar("FallDamage", 5)];
    public override List<(string, string)> Localization =>
        [("title", "走钢索"), ("description", "抽{Cards:diff()}张牌。\n有{FallChance}%的概率改为受到{FallDamage:diff()}点伤害并[gold]消耗[/gold]。此伤害不会致死。本场战斗中每打出一次走钢索，下次失手概率增加10个百分点。")];

    private int FallChance(bool currentPlay)
    {
        if (!currentPlay && (!IsInCombat || !CombatManager.Instance.IsInProgress)) return 10;
        int plays = CombatManager.Instance.History.CardPlaysStarted.Count(entry =>
            entry.Actor == Owner.Creature && entry.CardPlay.Card is VillageTightrope);
        // OnPlay runs after recording this play. Previews predict the next one.
        return Math.Clamp(plays + (currentPlay ? 0 : 1), 1, 10) * 10;
    }

    protected override void AddExtraArgsToDescription(MegaCrit.Sts2.Core.Localization.LocString description)
    {
        base.AddExtraArgsToDescription(description);
        description.Add("FallChance", FallChance(currentPlay: false));
    }

    public override decimal ModifyHpLostAfterOstyLate(Creature target, decimal amount, ValueProp props,
        Creature? dealer, MegaCrit.Sts2.Core.Models.CardModel? cardSource, DamagePreviewTiming timing) =>
        cardSource == this && target == Owner.Creature ? Math.Min(amount, Math.Max(0, target.CurrentHp - 1)) : amount;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.RunState.Rng.CombatCardSelection.NextInt(100) < FallChance(currentPlay: true))
        {
            await CreatureCmd.Damage(choiceContext, Owner.Creature, Math.Min(DynamicVars["FallDamage"].BaseValue, Math.Max(0, Owner.Creature.CurrentHp - 1)),
                ValueProp.Unpowered, this, cardPlay);
            if (Pile?.Type == PileType.Play)
                await CardCmd.Exhaust(choiceContext, this);
            return;
        }
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1);
        DynamicVars["FallDamage"].UpgradeValueBy(-2);
    }
}

[Pool(typeof(EventPotionPool))]
public sealed class VillageShepherdTonic : CustomPotionModel
{
    public override PotionRarity Rarity => PotionRarity.Event;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;
    public override string CustomPackedImagePath => VillageArt.Icon("shepherd_tonic");
    public override string? CustomPackedOutlinePath => VillageArt.Icon("shepherd_tonic_outline");
    public override string CustomLargeImagePath => CustomPackedImagePath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(6, ValueProp.Unpowered)];
    public override List<(string, string)> Localization =>
        [("title", "牧羊人的药酒"), ("description", "移除你的[gold]虚弱[/gold]和[gold]易伤[/gold]。获得{Block:diff()}点格挡。")];
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<WeakPower>(), HoverTipFactory.FromPower<VulnerablePower>(), HoverTipFactory.Static(StaticHoverTip.Block)];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        await PowerCmd.Remove<WeakPower>(Owner.Creature);
        await PowerCmd.Remove<VulnerablePower>(Owner.Creature);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, null);
    }
}

[Pool(typeof(EventRelicPool))]
public sealed class VillageDonkeyBell : CustomRelicModel
{
    private bool _ready;
    public override RelicRarity Rarity => RelicRarity.Event;
    public override string PackedIconPath => VillageArt.Icon("donkey_bell");
    protected override string PackedIconOutlinePath => VillageArt.Icon("donkey_bell_outline");
    protected override string BigIconPath => PackedIconPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(4, ValueProp.Unpowered)];
    public override List<(string, string)> Localization =>
        [("title", "驴铃"), ("description", "每回合第一次打出技能牌时，获得{Block}点格挡。"),
         ("flavor", "一声铃响，众人便点头。")];

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player == Owner)
            _ready = true;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!_ready || cardPlay.Card.Owner != Owner || cardPlay.Card.Type != CardType.Skill)
            return;
        _ready = false;
        Flash();
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, null);
    }
}

[Pool(typeof(EventCardPool))]
public sealed class VillageGust : CustomCardModel
{
    public VillageGust() : base(1, CardType.Skill, CardRarity.Event, TargetType.AnyEnemy) { }
    public override string CustomPortraitPath => VillageArt.Icon("gust");
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<WeakPower>(2), new PowerVar<VulnerablePower>(2)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<WeakPower>(), HoverTipFactory.FromPower<VulnerablePower>()];
    public override List<(string, string)> Localization =>
        [("title", "北风骤起"), ("description", "给予{WeakPower:diff()}层[gold]虚弱[/gold]和{VulnerablePower:diff()}层[gold]易伤[/gold]。")];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target!, DynamicVars.Weak.BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target!, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Weak.UpgradeValueBy(1);
        DynamicVars.Vulnerable.UpgradeValueBy(1);
    }
}

[Pool(typeof(EventPotionPool))]
public sealed class VillageStoneBroth : CustomPotionModel
{
    public override PotionRarity Rarity => PotionRarity.Event;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;
    public override string CustomPackedImagePath => VillageArt.Icon("stone_broth");
    public override string? CustomPackedOutlinePath => VillageArt.Icon("stone_broth_outline");
    public override string CustomLargeImagePath => CustomPackedImagePath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1), new PowerVar<DexterityPower>(1)];
    public override List<(string, string)> Localization =>
        [("title", "石头浓汤"), ("description", "获得{Energy:energyIcons()}。获得{DexterityPower}点[gold]敏捷[/gold]。")];
    public override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.ForEnergy(this), HoverTipFactory.FromPower<DexterityPower>()];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, DynamicVars.Dexterity.BaseValue, Owner.Creature, null);
    }
}

[Pool(typeof(EventRelicPool))]
public sealed class VillageRatFlute : CustomRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Event;
    public override string PackedIconPath => VillageArt.Icon("rat_flute");
    protected override string PackedIconOutlinePath => VillageArt.Icon("rat_flute_outline");
    protected override string BigIconPath => PackedIconPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];
    public override List<(string, string)> Localization =>
        [("title", "引鼠笛"), ("description", "每场战斗的第2回合开始时，额外抽{Cards}张牌。"),
         ("flavor", "吹响它时，别忘了回头看看。")];

    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        if (player != Owner || player.PlayerCombatState?.TurnNumber != 2)
            return count;
        return count + DynamicVars.Cards.BaseValue;
    }
}


