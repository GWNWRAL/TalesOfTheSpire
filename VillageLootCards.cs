using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace VillageAct;

public abstract class VillageLootCard(int cost, CardType type, CardRarity rarity, TargetType target, string art)
    : CustomCardModel(cost, type, rarity, target, autoAdd: false)
{
    public override CardPoolModel Pool => ModelDb.CardPool<EventCardPool>();
    public override string CustomPortraitPath => VillageArt.Icon("loot_" + art);

    protected sealed override Task OnPlay(PlayerChoiceContext context,CardPlay play)
    {
        if (art is not ("hat" or "mantle" or "saddle" or "storm" or "red_cloth"))
            VillageSpellArt.Loot(art,Owner.Creature,play.Target);
        return ResolveLoot(context,play);
    }
    protected abstract Task ResolveLoot(PlayerChoiceContext context,CardPlay play);

    protected Task RemoveUsedCard() => DeckVersion is { Pile.Type: PileType.Deck } original
        ? CardPileCmd.RemoveFromDeck(original, false) : Task.CompletedTask;

    protected async Task AddToDraw<T>() where T : CardModel
    {
        var card = Owner.Creature.CombatState!.CreateCard<T>(Owner);
        if (IsUpgraded)
            CardCmd.Upgrade(card);
        CardCmd.PreviewCardPileAdd([await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Draw, Owner)], 1f);
    }
}

public abstract class VillageLootAttack(int cost, CardRarity rarity, string art, int damage, int upgrade, int hits = 1)
    : VillageLootCard(cost, CardType.Attack, rarity, TargetType.AnyEnemy, art)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(damage, ValueProp.Move)];
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(upgrade);

    protected override async Task ResolveLoot(PlayerChoiceContext context, CardPlay play)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play).Targeting(play.Target!)
            .WithHitCount(hits).WithHitFx("vfx/vfx_attack_slash").Execute(context);
    }
}

public sealed class VillageDagger : VillageLootAttack
{
    public VillageDagger() : base(0, CardRarity.Event, "dagger", 3, 1, 2) { }
    public override List<(string, string)> Localization =>
        [("title", "地精匕首"), ("description", "造成{Damage:diff()}点伤害2次。")];
}

public sealed class VillageVenomGland : VillageLootCard
{
    public VillageVenomGland() : base(1, CardType.Power, CardRarity.Event, TargetType.Self, "gland") { }
    public override int MaxUpgradeLevel => 0;
    public override List<(string, string)> Localization =>
        [("title", "毒腺"), ("description", "获得1层[gold]涂毒[/gold]。使用后从牌组中移除。")];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<EnvenomPower>()];

    protected override async Task ResolveLoot(PlayerChoiceContext context, CardPlay play)
    {
        await PowerCmd.Apply<EnvenomPower>(context, Owner.Creature, 1, Owner.Creature, this);
        await RemoveUsedCard();
    }
}

public sealed class VillageScimitar : VillageLootAttack
{
    public VillageScimitar() : base(2, CardRarity.Event, "scimitar", 19, 2) { }
    public override List<(string, string)> Localization =>
        [("title", "佣兵弯刀"), ("description", "造成{Damage:diff()}点伤害。")];
}

public sealed class VillageMercenaryShield : VillageLootCard
{
    public VillageMercenaryShield() : base(1, CardType.Skill, CardRarity.Event, TargetType.Self, "shield") { }
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(10, ValueProp.Move)];
    public override List<(string, string)> Localization =>
        [("title", "佣兵盾"), ("description", "获得{Block:diff()}点格挡。")];
    protected override Task ResolveLoot(PlayerChoiceContext context, CardPlay play) =>
        CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3);
}

public sealed class VillageMercenaryTonic : VillageLootCard
{
    public VillageMercenaryTonic() : base(2, CardType.Power, CardRarity.Event, TargetType.Self, "tonic") { }
    public override List<(string, string)> Localization =>
        [("title", "佣兵秘药"), ("description", "获得1点[gold]力量[/gold]和1点[gold]敏捷[/gold]。回复2点生命值。")];
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<StrengthPower>(), HoverTipFactory.FromPower<DexterityPower>()];

    protected override async Task ResolveLoot(PlayerChoiceContext context, CardPlay play)
    {
        await PowerCmd.Apply<StrengthPower>(context, Owner.Creature, 1, Owner.Creature, this);
        await PowerCmd.Apply<DexterityPower>(context, Owner.Creature, 1, Owner.Creature, this);
        await CreatureCmd.Heal(Owner.Creature, 2);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

public sealed class VillageJavelin : VillageLootAttack
{
    private Creature? _aimed;
    public VillageJavelin() : base(1, CardRarity.Event, "javelin", 8, 2) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [.. base.CanonicalVars, new DynamicVar("Bonus", 7), new StringVar("TargetName", "")];
    public override List<(string, string)> Localization =>
        [("title", "地精投矛"), ("description", "造成{Damage:diff()}点伤害。\n保留时，随机瞄准1名敌人。此牌下次对其造成的伤害提高{Bonus:diff()}点。{TargetName}")];
    internal Creature? Aimed => _aimed is { IsAlive: true } ? _aimed : null;
    protected override void OnUpgrade()
    {
        base.OnUpgrade();
        DynamicVars["Bonus"].UpgradeValueBy(3);
    }

    public override Task AfterFlush(PlayerChoiceContext context, Player player,
        IReadOnlyCollection<CardModel> flushedCards, IReadOnlyCollection<CardModel> retainedCards)
    {
        if (player == Owner && retainedCards.Contains(this))
        {
            var enemies = Owner.Creature.CombatState!.HittableEnemies.ToArray();
            if (enemies.Length > 0)
            {
                _aimed = enemies[Owner.RunState.Rng.CombatCardSelection.NextInt(enemies.Length)];
                ((StringVar)DynamicVars["TargetName"]).StringValue = "\n瞄准：" + _aimed.Name;
            }
        }
        return Task.CompletedTask;
    }

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        cardSource == this && target != null && target == _aimed && props.IsPoweredAttack()
            ? DynamicVars["Bonus"].BaseValue : 0;

    protected override async Task ResolveLoot(PlayerChoiceContext context, CardPlay play)
    {
        await base.ResolveLoot(context, play);
        _aimed = null;
        ((StringVar)DynamicVars["TargetName"]).StringValue = "";
    }
}

public sealed class VillageTorch : VillageLootCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower(VillageScorch.Model)];
    public VillageTorch() : base(1, CardType.Skill, CardRarity.Event, TargetType.AnyEnemy, "torch") { }
    public override int MaxUpgradeLevel => 0;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Innate, CardKeyword.Retain, CardKeyword.Exhaust];
    public override List<(string, string)> Localization =>
        [("title", "火把"), ("description", "施加4层[gold]灼烧[/gold]。能把易燃物扫干净。使用后从牌组中移除。")];

    protected override async Task ResolveLoot(PlayerChoiceContext context, CardPlay play)
    {
        var target = play.Target!;
        if (target.Monster is VillageBurnable burnable)
            await burnable.BurnAway();
        else
            await VillageScorch.Give(context, this, target, 4);
        await RemoveUsedCard();
    }
}

public sealed class VillageScorch : CustomPowerModel
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    internal static PowerModel Model => ModelDb.AllPowers.FirstOrDefault(p =>
        p.GetType().FullName == "HextechRunes.HextechBurnPower") ?? ModelDb.Power<VillageScorch>();
    internal static Task Give(PlayerChoiceContext context, CardModel source, Creature target, int stacks) =>
        PowerCmd.Apply(context, Model.ToMutable(), target, stacks, source.Owner.Creature, source);
    public override string CustomPackedIconPath => VillageArt.Icon("scorch");
    public override string CustomBigIconPath => CustomPackedIconPath;
    private const string Text = "结算时受到等同于层数百分比的当前生命伤害，最低等同于层数。随后灼烧层数减少[blue]10%[/blue]。";
    public override List<(string, string)> Localization =>
        [("title", "灼烧"), ("description", Text), ("smartDescription", "结算时受到当前生命值的[blue]{Amount}%[/blue]伤害，最低[blue]{Amount}[/blue]点。随后灼烧层数减少[blue]10%[/blue]。")];

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != Owner.Side || !Owner.IsAlive || Amount <= 0)
            return;
        int stacks = Amount;
        int damage = Math.Max(stacks, (int)Math.Floor(Owner.CurrentHp * stacks / 100m));
        Flash();
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), Owner, damage, ValueProp.Unpowered | ValueProp.Unblockable, null, null);
        if (Owner.IsAlive)
            await PowerCmd.Apply<VillageScorch>(new ThrowingPlayerChoiceContext(), Owner, -Math.Ceiling(stacks / 10m), null, null);
    }
}

public sealed class VillagePistol : VillageLootAttack
{
    public VillagePistol() : base(1, CardRarity.Event, "pistol", 7, 2, 2) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override List<(string, string)> Localization =>
        [("title", "精妙手枪"), ("description", "造成{Damage:diff()}点伤害2次。将1张[gold]手枪装弹{IfUpgraded:show:+|}[/gold]加入抽牌堆。")];
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [.. HoverTipFactory.FromCardWithCardHoverTips<VillageReload>(upgrade: IsUpgraded)];

    protected override async Task ResolveLoot(PlayerChoiceContext context, CardPlay play)
    {
        await base.ResolveLoot(context, play);
        await AddToDraw<VillageReload>();
    }
}

public sealed class VillageReload : VillageLootCard
{
    public VillageReload() : base(0, CardType.Skill, CardRarity.Event, TargetType.Self, "reload") { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override List<(string, string)> Localization =>
        [("title", "手枪装弹"), ("description", "将1张[gold]精妙手枪{IfUpgraded:show:+|}[/gold]加入抽牌堆。")];
    protected override Task ResolveLoot(PlayerChoiceContext context, CardPlay play) => AddToDraw<VillagePistol>();
}

public sealed class VillageKnightLance : VillageLootAttack
{
    public VillageKnightLance() : base(1, CardRarity.Event, "lance", 13, 3) { }
    public override List<(string, string)> Localization =>
        [("title", "骑士长枪"), ("description", "造成{Damage:diff()}点伤害。此伤害同时受{IfUpgraded:show:3|2}倍[gold]敏捷[/gold]加成。")];
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        cardSource == this && props.IsPoweredAttack() ? (IsUpgraded ? 3 : 2) * (dealer?.GetPower<DexterityPower>()?.Amount ?? 0) : 0;
}

public sealed class VillageLionClaw : VillageLootAttack
{
    public VillageLionClaw() : base(1, CardRarity.Event, "claw", 4, 1, 3) { }
    public override List<(string, string)> Localization =>
        [("title", "狮爪"), ("description", "造成{Damage:diff()}点伤害3次。抽1张牌。将1张[gold]伤口[/gold]加入弃牌堆。")];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [.. HoverTipFactory.FromCardWithCardHoverTips<Wound>()];

    protected override async Task ResolveLoot(PlayerChoiceContext context, CardPlay play)
    {
        await base.ResolveLoot(context, play);
        await CardPileCmd.Draw(context, 1, Owner);
        await CardPileCmd.AddGeneratedCardToCombat(Owner.Creature.CombatState!.CreateCard<Wound>(Owner), PileType.Discard, Owner);
    }
}

public sealed class VillageSmithHammer : VillageLootAttack
{
    public VillageSmithHammer() : base(2, CardRarity.Event, "hammer", 20, 3) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [.. base.CanonicalVars, new CardsVar(1)];
    public override List<(string, string)> Localization =>
        [("title", "铁匠的大锤"), ("description", "造成{Damage:diff()}点伤害。在本场战斗中，随机升级手牌中的{Cards:diff()}张牌。")];
    protected override void OnUpgrade()
    {
        base.OnUpgrade();
        DynamicVars.Cards.UpgradeValueBy(1);
    }

    protected override async Task ResolveLoot(PlayerChoiceContext context, CardPlay play)
    {
        await base.ResolveLoot(context, play);
        var cards = PileType.Hand.GetPile(Owner).Cards.Where(card => card.IsUpgradable).ToList();
        for (int i = 0; i < DynamicVars.Cards.IntValue && cards.Count > 0; i++)
        {
            int index = Owner.RunState.Rng.CombatCardSelection.NextInt(cards.Count);
            CardCmd.Upgrade(cards[index]);
            cards.RemoveAt(index);
        }
    }
}

public sealed class VillageWindPearl : VillageLootCard
{
    public VillageWindPearl() : base(0, CardType.Skill, CardRarity.Event, TargetType.Self, "wind_pearl") { }
    public override string CustomPortraitPath => VillageArt.Icon("wind_pearl");

    public override int MaxUpgradeLevel => 0;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    public override List<(string, string)> Localization =>
        [("title", "捕风结"), ("description", "清除你的所有[gold]顺风[/gold]和[gold]逆风[/gold]。")];

    protected override async Task ResolveLoot(PlayerChoiceContext context, CardPlay play)
    {
        await PowerCmd.Remove<VillageHeadwindPower>(Owner.Creature);
        await PowerCmd.Remove<VillageTailwindPower>(Owner.Creature);
    }
}


