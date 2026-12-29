using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace VillageAct;

public sealed class VillageMercenary : VillageMonster
{
    private const int DaggerDamage = 3;
    private int BladeDamage => Deadly(12, 13);
    public override int MinInitialHp => ToughHp(61, 64);
    public override int MaxInitialHp => ToughHp(65, 68);
    public override List<(string, string)> Localization =>
        [("name", "佣兵"), ("moves.DAGGERS.title", "飞匕架盾"), ("moves.CLEAVE.title", "大刀斩击"),
         ("moves.DRINK.title", "饮药")];

    public override Task AfterAddedToRoom() => Apply<PlatingPower>(ToughHp(4, 5));

    protected override MonsterMoveStateMachine GenerateMoveStateMachine() => Cycle(
        new MoveState("DAGGERS", ThrowDaggers, new MultiAttackIntent(DaggerDamage, 3), new DefendIntent()),
        new MoveState("CLEAVE", _ => Attack(BladeDamage), new SingleAttackIntent(BladeDamage)),
        new MoveState("DRINK", _ => Drink(), new BuffIntent(), new HealIntent()));

    private async Task ThrowDaggers(IReadOnlyList<Creature> targets)
    {
        foreach (var target in targets.Where(target => target.IsAlive))
            NCombatRoom.Instance?.CombatVfxContainer.AddChildSafely(
                NDaggerSprayFlurryVfx.Create(target, Colors.White, goingRight: false));
        await Attack(DaggerDamage, 3, "VillageDagger");
        await CreatureCmd.GainBlock(Creature, 10, ValueProp.Move, null);
    }

    private async Task Drink()
    {
        Creature.GetCreatureNode()?.SetAnimationTrigger("VillageDrink");
        await Cmd.CustomScaledWait(.23f,.46f);
        var context=new MegaCrit.Sts2.Core.GameActions.Multiplayer.ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<StrengthPower>(context,Creature,2,Creature,null);
        await PowerCmd.Apply<DexterityPower>(context,Creature,2,Creature,null);
        await CreatureCmd.Heal(Creature, 7);
    }
}

public sealed class VillageBlacksmith : VillageMonster
{
    public override int MinInitialHp => ToughHp(126, 131);
    public override int MaxInitialHp => ToughHp(128, 133);
    public override List<(string, string)> Localization =>
        [("name", "癫狂铁匠"), ("moves.COALS_FIRST.title", "炭火飞溅"), ("moves.COALS_SECOND.title", "炭火飞溅"),
         ("moves.HAMMER.title", "敲击")];

    protected override MonsterMoveStateMachine GenerateMoveStateMachine() => Cycle(
        new MoveState("COALS_FIRST", ThrowCoals, new StatusIntent(3)),
        new MoveState("COALS_SECOND", ThrowCoals, new StatusIntent(3)),
        new MoveState("HAMMER", Hammer, new SingleAttackIntent(20), new DebuffIntent()));

    private async Task ThrowCoals(IReadOnlyList<Creature> targets)
    {
        Creature.GetCreatureNode()?.SetAnimationTrigger("VillageCoals");
        foreach (var target in targets.Where(target => target.IsAlive && target.IsPlayer))
            VillageCombatEffects.Throw(Creature, target, Colors.OrangeRed, smoke: false);
        await Cmd.CustomScaledWait(0.24f, 0.32f);
        foreach (var target in targets.Where(target => target.IsAlive && target.IsPlayer))
        {
            var player = target.Player!;
            var burns = Enumerable.Range(0, 3).Select(_ => CombatState.CreateCard<Burn>(player)).ToArray();
            await CardPileCmd.AddGeneratedCardsToCombat(burns, PileType.Hand, null);
        }
    }

    private async Task Hammer(IReadOnlyList<Creature> targets)
    {
        await VillageHammer.Slam(Creature.GetCreatureNode());
        bool forged=false;
        await DamageCmd.Attack(20).FromMonster(this).WithNoAttackerAnim()
            .WithHitFx(VfxCmd.bluntPath).Execute(null);
        foreach (var target in targets.Where(target => target.IsAlive && target.IsPlayer))
        {
            foreach (var card in PileType.Discard.GetPile(target.Player!).Cards.ToArray())
            {
                if (card.Type is not (CardType.Attack or CardType.Skill or CardType.Power or CardType.Status))
                    continue;
                if (card.IsUpgraded) continue;
                if (VillageForcedUpgrade.Upgrade(card) && LocalContext.IsMine(card))
                {
                    forged=true;
                    MegaCrit.Sts2.Core.Nodes.NRun.Instance?.GlobalUi.CardPreviewContainer
                        .AddChildSafely(NCardUpgradeVfx.Create(card));
                }
            }
        }
        if (forged) VillageHammer.ForgeCards();
    }
}
