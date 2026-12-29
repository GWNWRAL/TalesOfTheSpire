using BaseLib.Abstracts;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.ValueProps;

namespace VillageAct;

public sealed class VillageKnight : VillageMonster
{
    private int StrikeDamage => Deadly(16, 17);
    private int ComboDamage => Deadly(3, 4);
    public override int MinInitialHp => ToughHp(80, 88);
    public override int MaxInitialHp => MinInitialHp;
    public override float HpBarSizeReduction => 45f;
    protected override string VisualsPath => SceneHelper.GetScenePath("creature_visuals/flail_knight");
    public override CreatureAnimator GenerateAnimator(MegaSprite controller) =>
        ModelDb.Monster<FlailKnight>().GenerateAnimator(controller);

    public override List<(string, string)> Localization =>
        [("name", "骑士"), ("moves.STRIKE.title", "挥击"), ("moves.COMBO.title", "三连击")];

    public override async Task AfterAddedToRoom()
    {
        await Apply<PlatingPower>(Deadly(8, 9));
        await Apply<VillageMountedFallPower>(1);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine() => Cycle(
        new MoveState("STRIKE", _ => Attack(StrikeDamage, animation: "RamAttack"), new SingleAttackIntent(StrikeDamage)),
        new MoveState("COMBO", _ => Attack(ComboDamage, 3, "FlailAttack"), new MultiAttackIntent(ComboDamage, 3)));
}

public sealed class VillageHorse : VillageMonster
{
    private Creature? _rider;
    private int _riderStrength;
    private int _riderGuard;
    private int _guardRound;
    private int GuardAmount => Deadly(6, 7);
    private int KickDamage => Deadly(10, 12);
    public override int MinInitialHp => ToughHp(43, 47);
    public override int MaxInitialHp => MinInitialHp;
    protected override string VisualsPath => SceneHelper.GetScenePath("creature_visuals/mawler");
    public override CreatureAnimator GenerateAnimator(MegaSprite controller) =>
        ModelDb.Monster<Mawler>().GenerateAnimator(controller);

    public override List<(string, string)> Localization =>
    [
        ("name", "战马"), ("moves.GUARD.title", "护卫"), ("moves.KICK.title", "踢击"),
        ("moves.RALLY.title", "振奋")
    ];

    private Creature? Rider => _rider is { IsAlive: true } ? _rider : null;

    public override async Task AfterAddedToRoom()
    {
        int partnerIndex = CombatState.Enemies.TakeWhile(enemy => enemy != Creature).Count(enemy => enemy.Monster is VillageHorse);
        _rider = CombatState.Enemies.Where(enemy => enemy.Monster is VillageKnight).ElementAtOrDefault(partnerIndex);
        if (Rider?.GetCreatureNode() is { } knightNode && Creature.GetCreatureNode() is { } horseNode)
            VillageMonsterArt.Mount(knightNode, horseNode);

        await Apply<PlatingPower>(Deadly(6, 7));
        await Apply<MinionPower>(1);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var first = new ConditionalBranchState("CHOOSE_FIRST");
        var rally = new MoveState("RALLY", _ => Rally(), new BuffIntent()) { FollowUpState = first };
        var guard = new MoveState("GUARD", _ => Guard(), new DefendIntent()) { FollowUpState = rally };
        var kick = new MoveState("KICK", _ => Attack(KickDamage), new SingleAttackIntent(KickDamage)) { FollowUpState = rally };
        first.AddState(guard, () => Rider != null);
        first.AddState(kick, () => true);
        return new MonsterMoveStateMachine([first, guard, kick, rally], first);
    }

    private async Task Guard()
    {
        await Block(GuardAmount);
        if (Rider is { } rider)
        {
            int previousBlock = rider.Block;
            await Block(GuardAmount, rider);
            _riderGuard = rider.Block - previousBlock;
            _guardRound = CombatState.RoundNumber;
        }
    }

    private async Task Rally()
    {
        await Apply<StrengthPower>(2);
        if (Rider is { } rider)
        {
            int previousStrength = rider.GetPower<StrengthPower>()?.Amount ?? 0;
            await Apply<StrengthPower>(2, rider);
            _riderStrength += (rider.GetPower<StrengthPower>()?.Amount ?? 0) - previousStrength;
        }
    }

    public override async Task AfterDeath(PlayerChoiceContext choiceContext, Creature creature, CardModel? source,
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (wasRemovalPrevented)
            return;

        if (creature == Creature && Rider is { } rider)
        {
            if (rider.GetCreatureNode() is { } riderNode)
                VillageMonsterArt.Dismount(riderNode, Creature.GetCreatureNode());
            if (_riderStrength > 0)
                await Apply<StrengthPower>(-_riderStrength, rider);
            if (_riderGuard > 0 && CombatState.RoundNumber <= _guardRound + 1)
                await CreatureCmd.LoseBlock(choiceContext, rider, _riderGuard, Creature);
            if (!rider.IsStunned)
                await CreatureCmd.Stun(rider, rider.Monster!.NextMove.Id);
        }

        if (creature == _rider && Creature.IsAlive)
            VillageMonsterArt.ReleaseMount(Creature.GetCreatureNode());

        if (creature == _rider && Creature.IsAlive &&
            NextMove?.Id == "GUARD" && MoveStateMachine is { } machine)
            SetMoveImmediate((MoveState)machine.States["KICK"], forceTransition: true);
    }
}

public sealed class VillageMountedFallPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => VillageArt.Icon("mounted_fall");
    public override string CustomBigIconPath => CustomPackedIconPath;
    public override List<(string, string)> Localization =>
        [("title", "坠落"), ("description", "战马死亡时，骑士眩晕1回合并失去坐骑加成。"),
         ("smartDescription", "战马死亡时，骑士眩晕1回合并失去坐骑加成。")];
}

[HarmonyPatch(typeof(PlatingPower), nameof(PlatingPower.GetScaledAmountForMultiplayer),
    [typeof(ICombatState), typeof(Creature), typeof(decimal), typeof(Creature), typeof(CardModel)])]
internal static class VillagePlating
{
    internal static decimal Scale(decimal baseAmount, int players) =>
        decimal.Ceiling(baseAmount * (1m + 0.25m * Math.Clamp(players - 1, 0, 3)));

    private static void Postfix(ICombatState combatState, decimal amount, Creature target, ref decimal __result)
    {
        if (target.Monster is VillageMonster)
            __result = Scale(amount, combatState.Players.Count);
    }
}

public sealed class VillageLion : VillageMonster
{
    internal const float FallTime = .76f;
    public override float DeathAnimLengthOverride => FallTime;
    private int PounceDamage => Deadly(18, 20);
    private int ClawDamage => Deadly(4, 5);
    public override int MinInitialHp => ToughHp(101, 105);
    public override int MaxInitialHp => ToughHp(104, 105);
    protected override string VisualsPath => SceneHelper.GetScenePath("creature_visuals/mawler");
    public override CreatureAnimator GenerateAnimator(MegaSprite controller) =>
        ModelDb.Monster<Mawler>().GenerateAnimator(controller);

    public override List<(string, string)> Localization =>
        [("name", "狮子"), ("moves.POUNCE.title", "扑击"), ("moves.CLAWS.title", "连爪"), ("moves.ROAR.title", "咆哮")];

    public override Task AfterAddedToRoom() => Apply<PainfulStabsPower>(1);

    protected override MonsterMoveStateMachine GenerateMoveStateMachine() => Cycle(
        new MoveState("POUNCE", _ => Attack(PounceDamage, animation:"VillageBite"), new SingleAttackIntent(PounceDamage)),
        new MoveState("CLAWS", _ => Attack(ClawDamage, 3,"VillageClaws"), new MultiAttackIntent(ClawDamage, 3)),
        new MoveState("ROAR", _ => Roar(), new BuffIntent()));

    private async Task Roar()
    {
        await Apply<VigorPower>(4);
        await Apply<StrengthPower>(2);
        await CreatureCmd.TriggerAnim(Creature,"VillageRoar",.94f);
    }
}

public sealed class VillageGiantSnail : VillageMonster
{
    private bool _hasShelled;
    private bool _inShell;
    private bool _initialArmorGranted;
    private const string Sleep = "SLEEP";
    private const int SlimeDrawCount = 3;
    private const int SlimeDiscardCount = 3;
    private const string Slime = "SLIME";
    private const string Regenerate = "REGENERATE";

    public override int MinInitialHp => ToughHp(256, 271);
    public override int MaxInitialHp => MinInitialHp;
    protected override string VisualsPath => SceneHelper.GetScenePath("creature_visuals/vantom");
    public override CreatureAnimator GenerateAnimator(MegaSprite controller) =>
        ModelDb.Monster<Vantom>().GenerateAnimator(controller);

    public override List<(string, string)> Localization =>
    [
        ("name", "巨大蜗牛"), ("moves.SLEEP.title", "沉睡"), ("moves.SLIME.title", "喷吐黏液"),
        ("moves.STRENGTHEN.title", "蓄力撞击"), ("moves.BASH.title", "触角拍击"),
        ("moves.REGENERATE.title", "再生"), ("moves.FORTIFY.title", "蓄力顶撞"), ("moves.SHELL_SHOVE.title", "翻滚撞击")
    ];

    public override async Task AfterAddedToRoom()
    {
        await Apply<SlowPower>(1);
        await Apply<BarricadePower>(1);
        await Apply<VillageSnailSleepPower>(3);
        await Apply<VillageSnailShellPower>(1);
    }

    public override Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != CombatSide.Player || _initialArmorGranted)
            return Task.CompletedTask;

        _initialArmorGranted = true;
        return GainArmor(30);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var sleep = new MoveState(Sleep, _ => SleepTurn(), new SleepIntent());
        var slime = new MoveState(Slime, _ => AddSlime(), new StatusIntent(SlimeDrawCount + SlimeDiscardCount));
        var strengthen = new MoveState("STRENGTHEN", _ => StrikeAndGrow(10), new SingleAttackIntent(10), new BuffIntent());
        var bash = new MoveState("BASH", _ => Attack(6, 3, "VillageFeelers"), new MultiAttackIntent(6, 3));
        var regen = new MoveState(Regenerate, _ => Apply<RegenPower>(6), new BuffIntent());
        var fortify = new MoveState("FORTIFY", _ => StrikeAndGrow(7), new SingleAttackIntent(7), new BuffIntent());
        var shove = new MoveState("SHELL_SHOVE", _ => Attack(17, animation:"VillageShellRoll"), new SingleAttackIntent(17));
        var wake = new ConditionalBranchState("CHECK_SLEEP");
        wake.AddState(sleep, () => Creature.HasPower<VillageSnailSleepPower>());
        wake.AddState(slime, () => true);

        sleep.FollowUpState = wake;
        slime.FollowUpState = strengthen;
        strengthen.FollowUpState = bash;
        bash.FollowUpState = slime;
        regen.FollowUpState = fortify;
        fortify.FollowUpState = shove;
        shove.FollowUpState = regen;

        return new MonsterMoveStateMachine([sleep, slime, strengthen, bash, regen, fortify, shove, wake], sleep);
    }

    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (creature != Creature || !creature.IsAlive || delta >= 0 || _hasShelled ||
            creature.CurrentHp * 2 >= creature.MaxHp)
            return;

        _hasShelled = true;
        _inShell = true;
        if (Creature.GetPower<VillageSnailSleepPower>() is { } sleep)
            await PowerCmd.Remove(sleep);

        await GainArmor(100 * CombatState.Players.Count);
        VillageMonsterArt.SetSnailShell(Creature, true);
        await InterruptWithStun(Regenerate);
    }

    public override Task AfterBlockBroken(PlayerChoiceContext choiceContext, Creature target, Creature? breaker)
    {
        if (target == Creature && _inShell && Creature.Block == 0)
        {
            _inShell = false;
            VillageMonsterArt.SetSnailShell(Creature, false);
            return InterruptWithStun(Slime);
        }

        return Task.CompletedTask;
    }

    internal Task Wake(bool hit)
    {
        if (!_inShell && Creature.IsAlive && NextMove?.Id == Sleep && !IsPerformingMove)
        {
            if (hit)
                return InterruptWithStun(Slime);
            ChooseMove(Slime);
        }
        return Task.CompletedTask;
    }

    private Task InterruptWithStun(string next)
    {
        if (Creature.IsStunned)
        {
            NextMove.FollowUpState = (MoveState)MoveStateMachine!.States[next];
            return Task.CompletedTask;
        }
        return CreatureCmd.Stun(Creature, next);
    }

    private void ChooseMove(string id)
    {
        if (MoveStateMachine is { } machine)
            SetMoveImmediate((MoveState)machine.States[id], forceTransition: true);
    }

    private Task GainArmor(int amount) =>
        CreatureCmd.GainBlock(Creature, amount, ValueProp.Unpowered, null);

    private async Task SleepTurn()
    {
        if (Creature.GetPower<VillageSnailSleepPower>() is { } sleep)
            await PowerCmd.Decrement(sleep);
    }

    private async Task AddSlime()
    {
        var targets = CombatState.Players.Where(player => player.Creature.IsAlive).ToArray();
        await CreatureCmd.TriggerAnim(Creature, "VillageSlimeSpit", 0.12f);
        foreach (var player in targets)
            VillageCombatEffects.SlimeSpray(Creature, player.Creature);
        await Cmd.CustomScaledWait(0.34f, 0.48f);

        foreach (var player in targets)
        {
            foreach (var (pile, count) in new[] { (PileType.Draw, SlimeDrawCount), (PileType.Discard, SlimeDiscardCount) })
            {
                var cards = Enumerable.Range(0,count).Select(_ => CombatState.CreateCard<Slimed>(player)).ToArray();
                var added = await CardPileCmd.AddGeneratedCardsToCombat(cards,pile,null,
                    pile == PileType.Draw ? CardPilePosition.Random : CardPilePosition.Bottom);
                if (!LocalContext.IsMe(player) || player.Creature.GetVfxContainer() is not { } layer ||
                    Creature.GetCreatureNode() is not { } source) continue;
                int index = 0;
                foreach (var result in added.Where(r => r.success && r.cardAdded.Pile?.Type == pile))
                {
                    var node = MegaCrit.Sts2.Core.Nodes.Cards.NCard.Create(result.cardAdded);
                    if (node == null) continue;
                    layer.AddChild(node);
                    node.UpdateVisuals(pile, CardPreviewMode.Normal);
                    node.GlobalPosition = source.VfxSpawnPosition + new Vector2(-85 - index++ * 85, pile == PileType.Draw ? -32 : 35);
                    node.Scale = Vector2.One * .36f;
                    if (MegaCrit.Sts2.Core.Nodes.Vfx.NCardFlyVfx.Create(node,pile,true,player.Character.TrailPath) is { } flight)
                        layer.AddChild(flight);
                    else node.QueueFree();
                }
            }
        }
    }
    private async Task StrikeAndGrow(int damage)
    {
        await Attack(damage);
        if (Creature.IsAlive) await Apply<StrengthPower>(Deadly(3, 4));
    }
}

[HarmonyPatch(typeof(PowerModel), nameof(PowerModel.GetScaledAmountForMultiplayer))]
internal static class VillageSnailRegenScaling
{
    private static void Postfix(PowerModel __instance, ICombatState combatState, Creature? applier,
        decimal amount, Creature target, ref decimal __result)
    {
        if (__instance is RegenPower && target.Monster is VillageGiantSnail && applier == target)
            __result = amount * combatState.Players.Count;
    }
}

public sealed class VillageSnailSleepPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => ModelDb.Power<AsleepPower>().PackedIconPath;
    public override string CustomBigIconPath => ModelDb.Power<AsleepPower>().ResolvedBigIconPath;
    public override List<(string, string)> Localization =>
        [("title", "沉睡"), ("description", "跳过行动。受到生命值伤害时苏醒并眩晕1回合。"),
         ("smartDescription", "跳过行动。受到生命值伤害时苏醒并眩晕1回合。")];

    private bool _wokenByDamage;

    public override Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != Owner || result.UnblockedDamage <= 0 || !target.IsAlive)
            return Task.CompletedTask;
        _wokenByDamage = true;
        return PowerCmd.Remove(this);
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        return oldOwner.Monster is VillageGiantSnail snail ? snail.Wake(_wokenByDamage) : Task.CompletedTask;
    }
}

public sealed class VillageSnailShellPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => VillageArt.Icon("snail_shell");
    public override string CustomBigIconPath => CustomPackedIconPath;
    public override List<(string, string)> Localization =>
        [("title", "缩壳"), ("description", "生命值首次低于一半时缩壳并获得格挡，格挡耗尽时破壳。缩壳和破壳时各眩晕1回合。"),
         ("smartDescription", "生命值首次低于一半时缩壳并获得格挡，格挡耗尽时破壳。缩壳和破壳时各眩晕1回合。")];
}

