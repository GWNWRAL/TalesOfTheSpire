using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;

namespace VillageAct;

public sealed class VillagePoacher : VillageMonster
{
    private bool _disarmed;
    private bool _loaded;
    public override int MinInitialHp => ToughHp(41, 50);
    public override int MaxInitialHp => ToughHp(44, 53);
    public override List<(string, string)> Localization =>
        [("name", "盗贼先锋"), ("moves.OPENING.title", "火把"), ("moves.TORCH.title", "火把"), ("moves.SHOT.title", "双发"),
         ("moves.RELOAD.title", "装填子弹")];

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var opening = new MoveState("OPENING", BurnPlayers, new StatusIntent(Deadly(2, 3)));
        var torch = new MoveState("TORCH", BurnPlayers, new StatusIntent(Deadly(2, 3)));
        var shot = new MoveState("SHOT", targets => {
            int round=0;
            return DamageCmd.Attack(6).WithHitCount(2).FromMonster(this)
                .WithAttackerAnim("VillageShot", .18f).AfterAttackerAnim(() =>
                    VillageImpact.Shot(Creature,targets,round++)).Execute(null);
        }, new MultiAttackIntent(6, 2));
        var reload = new MoveState("RELOAD", _ => Reload(), new BuffIntent());
        var afterShot = new ConditionalBranchState("AFTER_SHOT");

        opening.FollowUpState = shot;
        shot.FollowUpState = afterShot;
        afterShot.AddState(torch, () => !_disarmed && _loaded);
        afterShot.AddState(reload, () => true);
        torch.FollowUpState = reload;
        reload.FollowUpState = shot;

        return new MonsterMoveStateMachine([opening, torch, shot, reload, afterShot], opening);
    }

    public override Task AfterAddedToRoom() => Apply<VillageDisarm>(1);

    private Task Reload()
    {
        _loaded = true;
        return CreatureCmd.TriggerAnim(Creature, "VillageReload", 0.52f);
    }

    private async Task BurnPlayers(IReadOnlyList<Creature> targets)
    {
        await CreatureCmd.TriggerAnim(Creature, "VillageTorch", 0.22f);
        foreach (var player in targets.Where(target => target.IsAlive).Select(target => target.Player).OfType<Player>())
        {
            var burns = Enumerable.Range(0, Deadly(2, 3)).Select(_ => CombatState.CreateCard<Burn>(player));
            await CardPileCmd.AddGeneratedCardsToCombat(burns, PileType.Hand, null);
        }
    }

    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (creature != Creature || _disarmed || delta >= 0 || creature.CurrentHp * 2 > creature.MaxHp)
            return;

        _disarmed = true;
        if ((NextMove?.Id is "OPENING" or "TORCH") && !IsPerformingMove)
        {
            var next = NextMove.Id == "OPENING" ? "SHOT" : "RELOAD";
            SetMoveImmediate((MoveState)MoveStateMachine!.States[next], true);
        }
        VillageMonsterArt.DropTorch(creature);
        await PowerCmd.Remove<VillageDisarm>(creature);
        if (creature.IsAlive && !creature.IsStunned)
            await CreatureCmd.Stun(creature, NextMove?.Id ?? "SHOT");
        foreach (var player in CombatState.Players.Where(player => player.Creature.IsAlive))
        {
            var deckCard = player.RunState.CreateCard<VillageTorch>(player);
            await CardPileCmd.Add(deckCard, PileType.Deck);
            var handCard = CombatState.CreateCard<VillageTorch>(player);
            handCard.DeckVersion = deckCard;
            await CardPileCmd.AddGeneratedCardToCombat(handCard, PileType.Hand, null);
        }
    }
}

public sealed class VillageGiant : VillageMonster
{
    private bool _blinded;
    public override int MinInitialHp => ToughHp(94, 100);
    public override int MaxInitialHp => MinInitialHp;
    public override List<(string, string)> Localization =>
        [("name", "独眼巨人"), ("moves.CONFUSED.title", "困惑"), ("moves.ROAR.title", "咆哮"), ("moves.SMASH.title", "猛击")];

    public override async Task AfterAddedToRoom()
    {
        await Apply<SlowPower>(1);
        await Apply<VillageSingleEye>(1);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var confused = new MoveState("CONFUSED", _ => Task.CompletedTask, new UnknownIntent());
        var roar = new MoveState("ROAR", _ => Apply<StrengthPower>(1), new BuffIntent());
        var smash = new MoveState("SMASH", _ => Smash(), new MultiAttackIntent(10, 2));
        confused.FollowUpState = roar;
        roar.FollowUpState = smash;
        smash.FollowUpState = roar;
        return new MonsterMoveStateMachine([confused, roar, smash], confused);
    }

    private async Task Smash()
    {
        // Roll once per swing, shared by all targets. Preserve the native multi-hit
        // command when both connect so attack hooks still fire once.
        bool firstMiss = _blinded && RunRng.MonsterAi.NextInt(2) == 0;
        bool secondMiss = _blinded && RunRng.MonsterAi.NextInt(2) == 0;
        if (!firstMiss && !secondMiss)
        {
            await Attack(10, 2, "VillageClub");
            return;
        }
        await Swing(firstMiss);
        if (Creature.IsAlive && CombatState.PlayerCreatures.Any(p => p.IsAlive))
            await Swing(secondMiss);
    }

    private async Task Swing(bool miss)
    {
        if (!miss)
        {
            await Attack(10, 1, "VillageClub");
            return;
        }
        VillageMonsterArt.ShowMiss(Creature);
        await Cmd.CustomScaledWait(.42f, .62f);
    }

    internal Task Blind()
    {
        if (_blinded || !Creature.IsAlive)
            return Task.CompletedTask;
        _blinded = true;
        VillageMonsterArt.CoverEye(Creature, true);
        return CreatureCmd.Stun(Creature, async _ =>
        {
            await Cmd.CustomScaledWait(.35f, .55f);
            VillageMonsterArt.CoverEye(Creature, false);
        }, NextMove.Id);
    }
}

public sealed class VillageGiantEye : VillageMonster
{
    private VillageGiant? _giant;
    public override int MinInitialHp => ToughHp(28, 31);
    public override int MaxInitialHp => MinInitialHp;
    public override List<(string, string)> Localization =>
        [("name", "眼睛"), ("moves.WATCH.title", "注视")];

    public override async Task AfterAddedToRoom()
    {
        _giant = CombatState.Enemies.Select(enemy => enemy.Monster).OfType<VillageGiant>().FirstOrDefault();
        await Apply<MinionPower>(1);
        if (_giant != null)
            VillageBattleArt.AttachEye(_giant.Creature, Creature);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine() =>
        Cycle(new MoveState("WATCH", _ => Task.CompletedTask, new HiddenIntent()));

    public override Task AfterDeath(PlayerChoiceContext context, Creature creature, CardModel? source,
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (wasRemovalPrevented || _giant == null)
            return Task.CompletedTask;
        if (creature == Creature)
            return _giant.Blind();
        return creature == _giant.Creature && Creature.IsAlive ? CreatureCmd.Kill(Creature) : Task.CompletedTask;
    }
}



public sealed class VillageSingleEye : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => VillageArt.Icon("single_eye");
    public override string CustomBigIconPath => CustomPackedIconPath;
    private const string Text = "眼睛被击破时眩晕1回合。此后猛击的每段攻击独立有50%的概率落空。";
    public override List<(string, string)> Localization =>
        [("title", "独眼"), ("description", Text), ("smartDescription", Text)];
}

