using BaseLib.Abstracts;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.ValueProps;

namespace VillageAct;

public sealed class VillageWitchEncounter : VillageEncounter
{
    protected override string EncounterTitle => "女巫";
    protected override IReadOnlyList<MonsterModel> Formation => [ModelDb.Monster<VillageWitch>()];
}

public sealed class VillageWitch : VillageMonster
{
    public override int MinInitialHp => ToughHp(56,59);
    public override int MaxInitialHp => ToughHp(58,61);
    public override List<(string,string)> Localization =>
        [("name","女巫"),("moves.CHANT.title","咏唱咒语"),("moves.FIRE.title","火球术"),
         ("moves.ICE.title","冰锥术"),("moves.STORM.title","雷暴术"),("moves.PHASE.title","虚化")];
    public override Task AfterAddedToRoom() => Apply<IntangiblePower>(1);

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var chant = new MoveState("CHANT",async _ =>
        {
            VillageSpellArt.Enchant(Creature,false);
            await Apply<VillageMagic>(20);
            await Cmd.CustomScaledWait(.28f,.52f);
        },new BuffIntent());
        var roll = new RandomBranchState("SPELL");
        var fire = new MoveState("FIRE",targets=>Spell(targets,"FIRE",Deadly(14,16)),new SingleAttackIntent(Deadly(14,16)),new StatusIntent(2));
        var ice = new MoveState("ICE",targets=>Spell(targets,"ICE",Deadly(5,6)),new MultiAttackIntent(Deadly(5,6),3),new DebuffIntent());
        var storm = new MoveState("STORM",targets=>Spell(targets,"STORM",Deadly(17,19)),new SingleAttackIntent(Deadly(17,19)),new BuffIntent());
        // Intangible decrements at the end of every enemy turn, including this one.
        var phase = new MoveState("PHASE",async _=>
        {
            VillageSpellArt.Enchant(Creature,true);
            await Apply<IntangiblePower>(2);
            await Cmd.CustomScaledWait(.24f,.42f);
        },new BuffIntent());
        chant.FollowUpState = roll;
        foreach (var move in new[]{fire,ice,storm})
        {
            roll.AddBranch(move,0,int.MaxValue,()=>1f);
            move.FollowUpState = phase;
        }
        phase.FollowUpState = chant;
        return new MonsterMoveStateMachine([chant,roll,fire,ice,storm,phase],chant);
    }

    private async Task Spell(IReadOnlyList<Creature> targets,string kind,int damage)
    {
        int index=0;
        var rig=Creature.GetCreatureNode() is { } node?VillageMonsterArt.RigFor(node):null;
        try
        {
            rig?.AimStaff(kind,targets.FirstOrDefault(t=>t.IsAlive)?.GetCreatureNode()?.VfxSpawnPosition);
            await Cmd.CustomScaledWait(.23f,.41f);
            await DamageCmd.Attack(damage).WithHitCount(kind=="ICE"?3:1).FromMonster(this)
                .WithNoAttackerAnim()
                .BeforeDamage(()=>VillageSpellArt.Cast(Creature,targets,kind,index++))
                .Execute(null);
        }
        finally { rig?.LowerStaff(); }
        if (kind=="STORM")
        {
            bool first = !Creature.HasPower<GalvanicPower>();
            await Apply<GalvanicPower>(3);
            if (first && Creature.GetPower<GalvanicPower>() is { } power) await power.BeforeCombatStart();
            return;
        }
        foreach (var target in targets.Where(t=>t.IsAlive && t.IsPlayer))
        {
            if (kind=="ICE") await Apply<VillageFreeze>(2,target);
            else await CardPileCmd.AddGeneratedCardsToCombat(Enumerable.Range(0,2)
                .Select(_=>CombatState.CreateCard<Burn>(target.Player!)),PileType.Discard,null);
        }
    }

}

public abstract class VillageStatus(string title,string art,string effect,string? smartEffect=null) : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => VillageArt.Icon(art=="ice" ? "freeze" : art=="disarm" ? art : "loot_"+art);
    public override string CustomBigIconPath => CustomPackedIconPath;
    public override List<(string,string)> Localization =>
        [("title",title),("description",effect),("smartDescription",smartEffect ?? effect)];
}

public sealed class VillageDisarm() : VillageStatus("缴械","disarm","生命值降至一半或更低时，掉落火把并眩晕1回合。")
{
    public override PowerStackType StackType => PowerStackType.Single;
}

public sealed class VillageMagic() : VillageStatus("魔法增幅","storm","每层使魔法伤害和格挡提高1%。","魔法伤害与格挡提高{Amount}%。")
{
    public override string CustomPackedIconPath => VillageArt.Icon("magic_circle");
    public override decimal ModifyDamageMultiplicative(Creature? target,decimal amount,ValueProp props,
        Creature? dealer,CardModel? cardSource,CardPlay? cardPlay) =>
        dealer==Owner && props.IsPoweredAttack()?1+Amount/100m:1;
    public override decimal ModifyBlockMultiplicative(Creature target,decimal block,ValueProp props,
        CardModel? cardSource,CardPlay? cardPlay) =>
        target==Owner && props.IsPoweredCardOrMonsterMoveBlock()?1+Amount/100m:1;
}

public sealed class VillageFreeze() : VillageStatus("冻结","ice","接下来抽到的{Amount}张牌无法打出，获得保留，并在下回合解冻。")
{
    public override PowerType Type => PowerType.Debuff;
    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext,CardModel card,bool fromHandDraw)
    {
        if (card.Owner.Creature!=Owner || Amount<=0) return;
        if (!Owner.HasPower<VillageFrozen>())
            await PowerCmd.Apply<VillageFrozen>(choiceContext,Owner,1,Owner,null);
        Owner.GetPower<VillageFrozen>()?.Hold(card);
        await PowerCmd.Apply<VillageFreeze>(choiceContext,Owner,-1,null,null);
    }
}

public sealed class VillageFrozen() : VillageStatus("冰封","ice","被冻结的牌下回合开始时解冻。")
{
    private HashSet<CardModel>? _locked;
    public override PowerStackType StackType => PowerStackType.Single;
    internal void Hold(CardModel card)
    {
        card.GiveSingleTurnRetain();
        if (card.Keywords.Contains(CardKeyword.Unplayable)) return;
        (_locked ??= []).Add(card);
        card.AddKeyword(CardKeyword.Unplayable);
    }
    public override async Task BeforeSideTurnStart(PlayerChoiceContext context,CombatSide side,
        IReadOnlyList<Creature> participants,ICombatState combatState)
    {
        if (!participants.Contains(Owner)) return;
        await PowerCmd.Remove<VillageFrozen>(Owner);
    }
    public override Task AfterRemoved(Creature oldOwner)
    {
        if (_locked!=null)
            foreach (var card in _locked) card.RemoveKeyword(CardKeyword.Unplayable);
        return Task.CompletedTask;
    }
}