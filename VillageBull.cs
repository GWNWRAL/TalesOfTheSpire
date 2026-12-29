using BaseLib.Abstracts;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;

namespace VillageAct;

public sealed class VillageSpearThief : VillageEncounter
{
    protected override string EncounterTitle => "地精投矛手与盗贼";
    protected override IReadOnlyList<MonsterModel> Formation => [Spearman,Thief];
}

public sealed class VillageBullEncounter : VillageEncounter
{
    protected override string EncounterTitle => "公牛";
    protected override IReadOnlyList<MonsterModel> Formation => [ModelDb.Monster<VillageBull>()];
}

public sealed class VillageBull : VillageMonster
{
    public override int MinInitialHp => ToughHp(69,73);
    public override int MaxInitialHp => ToughHp(71,75);
    public override List<(string,string)> Localization =>
        [("name","公牛"),("moves.CHARGE.title","冲锋"),("moves.HORNS.title","顶撞")];
    public override Task AfterAddedToRoom() => Apply<VillageBullRage>(1);
    public override async Task BeforeCombatStart()
    {
        var players=CombatState.Players.Where(p=>p.Creature.IsAlive).ToArray();
        if (players.Length==0) return;
        var owner=players[Rng.NextInt(players.Length)];
        await CardPileCmd.AddGeneratedCardToCombat(CombatState.CreateCard<VillageRedCloth>(owner),PileType.Hand,null);
    }
    private int HornDamage => Deadly(10,11);
    protected override MonsterMoveStateMachine GenerateMoveStateMachine() => Cycle(
        new MoveState("CHARGE",_=>Attack(7,animation:"VillageCharge"),new SingleAttackIntent(7)),
        new MoveState("HORNS",_=>Attack(HornDamage,animation:"VillageHorns"),new SingleAttackIntent(HornDamage)));
}

public sealed class VillageBullRage : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => VillageArt.Icon("bull");
    public override string CustomBigIconPath => CustomPackedIconPath;
    private const string Text="对手持[gold]红布[/gold]的玩家造成双倍攻击伤害。若该玩家完全格挡攻击，公牛眩晕1回合。";
    public override List<(string,string)> Localization => [("title","斗牛"),("description",Text),("smartDescription",Text)];
    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy) =>
        card is VillageRedCloth && (oldPileType == PileType.Hand || card.Pile?.Type == PileType.Hand)
            ? Owner.GetCreatureNode()?.UpdateIntent(CombatState.PlayerCreatures) ?? Task.CompletedTask
            : Task.CompletedTask;
    public override decimal ModifyDamageMultiplicative(Creature? target,decimal amount,ValueProp props,
        Creature? dealer,CardModel? cardSource,CardPlay? cardPlay) =>
        dealer==Owner && props.IsPoweredAttack() && target?.Player is { } p &&
                HasCloth(p) ? 2m : 1m;

    private static bool HasCloth(Player player) => PileType.Hand.GetPile(player).Cards.Any(c=>c is VillageRedCloth);

    public override Task AfterDamageReceived(PlayerChoiceContext context, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (dealer != Owner || !props.IsPoweredAttack() || !result.WasFullyBlocked || result.BlockedDamage <= 0 ||
            target.Player is not { } player || !HasCloth(player) || !Owner.IsAlive || Owner.IsStunned)
            return Task.CompletedTask;
        return CreatureCmd.Stun(Owner, Owner.Monster!.NextMove.Id == "CHARGE" ? "HORNS" : "CHARGE");
    }
}

public sealed class VillageRedCloth() : VillageLootCard(1,CardType.Status,CardRarity.Status,TargetType.Self,"red_cloth")
{
    public override int MaxUpgradeLevel => 0;
    public override bool CanBeGeneratedByModifiers => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];
    public override List<(string,string)> Localization => [("title","红布"),("description","将此牌放入抽牌堆。多人时，改为放入随机玩家的抽牌堆或手牌。无法被消耗。")];
    protected override CardLocation GetResultLocationForCardPlay()
    {
        var players=Owner.Creature.CombatState!.Players.Where(p=>p.Creature.IsAlive).ToArray();
        if (players.Length<2) return new(Owner,PileType.Draw,CardPilePosition.Random);
        var rng=Owner.RunState.Rng.CombatCardSelection;
        var target=players[rng.NextInt(players.Length)];
        return rng.NextInt(2)==0 ? new(target,PileType.Draw,CardPilePosition.Random) : new(target,PileType.Hand,CardPilePosition.Bottom);
    }
    protected override Task ResolveLoot(PlayerChoiceContext context,CardPlay play) => Task.CompletedTask;
}

[HarmonyPatch(typeof(CardCmd),nameof(CardCmd.Exhaust))]
internal static class VillageClothRetention
{
    private static bool Prefix(CardModel card,ref Task<CardPileAddResult?> __result)
    {
        if (card is not VillageRedCloth) return true;
        __result=Task.FromResult<CardPileAddResult?>(null);
        return false;
    }
}
