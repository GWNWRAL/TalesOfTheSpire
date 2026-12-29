using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Cards;

using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

namespace VillageAct;

public abstract class VillageMonster : MonsterModel, ILocalizationProvider
{
    public abstract List<(string, string)> Localization { get; }
    public override float DeathAnimLengthOverride => 0.45f;

    // Temporary combat visuals use an installed game scene.
    protected override string VisualsPath => SceneHelper.GetScenePath("creature_visuals/nibbit");
    public override CreatureAnimator GenerateAnimator(MegaSprite controller) =>
        ModelDb.Monster<Nibbit>().GenerateAnimator(controller);

    public override Task AfterDeath(PlayerChoiceContext context, Creature creature, CardModel? source,
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (creature != Creature || wasRemovalPrevented || CombatState.RunState.CurrentRoom is not CombatRoom room)
            return Task.CompletedTask;

        if (this is VillageCrow && CrowRolls.TryGetValue(room,out _)) return Task.CompletedTask;
        if (this is VillageCrow) CrowRolls.Add(room,new object());
        foreach (var player in CombatState.Players)
        {
            if (this is VillageThief && room.Encounter is VillageHighwayRobbersEncounter)
                room.AddExtraReward(player, new GoldReward(VillageHighwayRobbers.Bounty, player));

            var card = RollLoot(player);
            if (card == null)
                continue;
            room.AddExtraReward(player, new SpecialCardReward(card, player));
        }
        return Task.CompletedTask;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CombatRoom,object> CrowRolls = new();

    private CardModel? RollLoot(Player player)
    {
        var rng = player.PlayerRng.Rewards;
        return this switch
        {
            VillageCrow when rng.NextInt(100) < 50 => player.RunState.CreateCard<VillageFeather>(player),
            VillageScarecrow when rng.NextInt(100) < 40 => player.RunState.CreateCard<VillageStrawHat>(player),
            VillageWitch => rng.NextInt(3) switch
            {
                0 => player.RunState.CreateCard<VillageFireball>(player),
                1 => player.RunState.CreateCard<VillageIcicle>(player),
                _ => player.RunState.CreateCard<VillageTempest>(player)
            },
            VillageGoblin when rng.NextInt(100) < 30 => player.RunState.CreateCard<VillageDagger>(player),
            VillageSpearman when rng.NextInt(100) < 30 => player.RunState.CreateCard<VillageJavelin>(player),
            VillagePoacher when rng.NextInt(100) < 50 => player.RunState.CreateCard<VillagePistol>(player),
            VillageSnake => player.RunState.CreateCard<VillageVenomGland>(player),
            VillageMercenary => rng.NextInt(3) switch
            {
                0 => player.RunState.CreateCard<VillageScimitar>(player),
                1 => player.RunState.CreateCard<VillageMercenaryShield>(player),
                _ => player.RunState.CreateCard<VillageMercenaryTonic>(player)
            },
            VillageKnight => rng.NextInt(2)==0 ? player.RunState.CreateCard<VillageSaddle>(player) : player.RunState.CreateCard<VillageKnightLance>(player),
            VillageLion => rng.NextInt(2)==0 ? player.RunState.CreateCard<VillageMantle>(player) : player.RunState.CreateCard<VillageLionClaw>(player),
            VillageBlacksmith => rng.NextInt(2)==0 ? player.RunState.CreateCard<VillageTongs>(player) : player.RunState.CreateCard<VillageSmithHammer>(player),
            _ => null
        };
    }

    protected static int ToughHp(int normal, int ascended) =>
        AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, ascended, normal);

    protected static int Deadly(int normal, int ascended) =>
        AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, ascended, normal);

    protected Task Attack(int damage, int hits = 1, string animation = "Attack") =>
        DamageCmd.Attack(damage).WithHitCount(hits).FromMonster(this)
            .WithAttackerAnim(animation, animation switch {
                "VillageBite"=>.29f, "VillageClaws"=>.21f,
                "VillageCharge" or "VillageHorns"=>.34f,
                "VillageClub"=>.39f, "VillageCut"=>.29f, "VillageRiposte"=>.24f,
                _=>.15f
            }).WithHitFx("vfx/vfx_attack_slash").Execute(null);

    protected Task Block(int amount, Creature? target = null)
    {
        AnimateBuff();
        return CreatureCmd.GainBlock(target ?? Creature, amount, ValueProp.Move, null);
    }

    protected Task Apply<T>(int amount, Creature? target = null) where T : PowerModel
    {
        AnimateBuff();
        return PowerCmd.Apply<T>(new ThrowingPlayerChoiceContext(), target ?? Creature, amount, Creature, null);
    }

    private void AnimateBuff()
    {
        if (IsPerformingMove)
            Creature.GetCreatureNode()?.SetAnimationTrigger("Cast");
    }

    protected static MonsterMoveStateMachine Cycle(params MoveState[] moves)
    {
        for (int i = 0; i < moves.Length; i++)
            moves[i].FollowUpState = moves[(i + 1) % moves.Length];
        return new MonsterMoveStateMachine(moves, moves[0]);
    }
}

public sealed class VillageCrow : VillageMonster
{
    private const string Recovery = "RECOVER";
    private static readonly int[][] NormalOrders = [[0, 1, 2], [1, 0, 2], [2, 0, 1], [2, 1, 0]];
    private int[]? _normalOrder;
    private int _normalTurn;
    private int _recoveries;
    private bool _flutterStunPending;
    private const int PeckDamage = 3;
    private int InitialFlutter => 3 + 2 * (CombatState.Players.Count - 1);
    protected override string VisualsPath => SceneHelper.GetScenePath("creature_visuals/byrdonis");
    public override CreatureAnimator GenerateAnimator(MegaSprite controller) =>
        ModelDb.Monster<Byrdonis>().GenerateAnimator(controller);

    public override int MinInitialHp => ToughHp(27, 28);
    public override int MaxInitialHp => ToughHp(29, 30);
    public override float HpBarSizeReduction => 0f;

    public override List<(string, string)> Localization =>
    [
        ("name", "乌鸦"), ("moves.PECK.title", "啄击"), ("moves.SWOOP.title", "俯冲"),
        ("moves.FLUTTER.title", "振翅蓄势"), ("moves.RECOVER.title", "重新振翅")
    ];

    public override Task AfterAddedToRoom()
    {
        // SetScaleAndHue updates the hitbox and targeting reticle together with the sprite.
        Creature.GetCreatureNode()?.SetScaleAndHue(.55f, 0f);
        return Apply<FlutterPower>(InitialFlutter);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var peck = new MoveState("PECK", _ => NormalMove(() => Attack(PeckDamage, 2)),
            new MultiAttackIntent(PeckDamage, 2));
        var swoop = new MoveState("SWOOP", _ => NormalMove(() => Attack(7)), new SingleAttackIntent(7));
        var flutter = new MoveState("FLUTTER", _ => NormalMove(Flutter), new BuffIntent());
        var recover = new MoveState(Recovery, _ => Recover(), new BuffIntent());

        var next = new ConditionalBranchState("CHOOSE_NEXT");
        var normalMoves = new[] { peck, swoop, flutter };
        var order = _normalOrder ?? NormalOrders[0];
        if (_normalOrder == null && IsMutable && Rng != null)
        {
            var usedOrders = CombatState.Enemies.Select(enemy => enemy.Monster).OfType<VillageCrow>()
                .Where(crow => crow != this).Select(crow => crow._normalOrder).OfType<int[]>();
            var available = NormalOrders.Except(usedOrders).ToArray();
            if (available.Length > 0 && (!available.Contains(order) || Rng.NextInt(2) == 0))
                order = available[Rng.NextInt(available.Length)];
            _normalOrder = order;
        }
        next.AddState(recover, () => Creature.GetPower<FlutterPower>() == null);
        for (int i = 0; i < normalMoves.Length; i++)
        {
            int index = i;
            next.AddState(normalMoves[i], () => order[_normalTurn] == index);
        }

        foreach (var move in normalMoves.Append(recover))
            move.FollowUpState = next;

        return new MonsterMoveStateMachine([peck, swoop, flutter, recover, next], normalMoves[order[0]]);
    }

    internal Task StunAfterLosingFlutter()
    {
        if (!Creature.IsAlive || NextMove == null)
            return Task.CompletedTask;

        if (IsPerformingMove)
        {
            _flutterStunPending = true;
            return Task.CompletedTask;
        }

        if (Creature.IsStunned && !NextMove.CanTransitionAway)
        {
            NextMove.FollowUpState = (MoveState)MoveStateMachine!.States[Recovery];
            return Task.CompletedTask;
        }

        return CreatureCmd.Stun(Creature, Recovery);
    }

    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Enemy || !_flutterStunPending)
            return Task.CompletedTask;

        _flutterStunPending = false;
        return StunAfterLosingFlutter();
    }

    private Task NormalMove(Func<Task> perform)
    {
        _normalTurn = (_normalTurn + 1) % NormalOrders[0].Length;
        return perform();
    }

    private async Task Flutter()
    {
        await Apply<FlutterPower>(1);
        await Apply<StrengthPower>(1);
        await PlayRapidFlutter();
    }

    private async Task Recover()
    {
        await Apply<FlutterPower>(InitialFlutter + _recoveries++);
        await CreatureCmd.TriggerAnim(Creature,"VillageTakeOff",.56f);
    }

    private Task PlayRapidFlutter() => CreatureCmd.TriggerAnim(Creature, "VillageFlutter", 0.58f);
}

// The native power's last stack casts its owner to ThievingHopper. Only replace
// that step on village crows, keeping the native damage rule, tooltip and icon.
[HarmonyLib.HarmonyPatch(typeof(FlutterPower), nameof(FlutterPower.AfterDamageReceived))]
internal static class CrowLanding
{
    private static bool Prefix(FlutterPower __instance, Creature target, DamageResult result,
        ValueProp props, ref Task __result)
    {
        if (target.Monster is not VillageCrow crow || target != __instance.Owner || __instance.Amount != 1 ||
            result.UnblockedDamage <= 0 || !props.IsPoweredAttack()) return true;
        __result = Land(__instance, crow);
        return false;
    }

    private static async Task Land(FlutterPower power, VillageCrow crow)
    {
        await PowerCmd.Decrement(power);
        if (power.Amount > 0 || !crow.Creature.IsAlive) return;
        crow.Creature.GetCreatureNode()?.SetAnimationTrigger("VillageKnockDown");
        await crow.StunAfterLosingFlutter();
    }
}

// InitialFlutter already accounts for party size, and the buff move always adds one.
[HarmonyLib.HarmonyPatch(typeof(PowerModel), nameof(PowerModel.GetScaledAmountForMultiplayer))]
internal static class CrowStacks
{
    private static bool Prefix(PowerModel __instance, Creature target, decimal amount, ref decimal __result)
    {
        if (__instance is not FlutterPower || target.Monster is not VillageCrow) return true;
        __result = amount;
        return false;
    }
}
public sealed class VillageScarecrow : VillageBurnable
{
    public override Task AfterAddedToRoom() => Apply<VillageHatPower>(2);

    private bool? _trainsFirst;
    private int GuardAmount => Deadly(11, 12);
    private int StrikeDamage => Deadly(8, 9);
    public override int MinInitialHp => ToughHp(38, 40);
    public override int MaxInitialHp => ToughHp(41, 43);
    public override List<(string, string)> Localization =>
    [
        ("name", "稻草人"), ("moves.GUARD.title", "护卫"),
        ("moves.STRIKE.title", "挥击"), ("moves.TRAIN.title", "整装")
    ];

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var guard = new MoveState("GUARD", _ => Guard(), new DefendIntent());
        var strike = new MoveState("STRIKE", _ => Attack(StrikeDamage), new SingleAttackIntent(StrikeDamage));
        var train = new MoveState("TRAIN", _ => Train(), new BuffIntent());
        if (IsMutable && Rng != null)
            _trainsFirst ??= Rng.NextInt(2) == 0;
        return _trainsFirst == true ? Cycle(train, guard, strike) : Cycle(guard, strike, train);
    }

    private Task Guard()
    {
        var ally = CombatState.Enemies.Where(enemy => enemy != Creature && enemy.IsAlive)
            .MinBy(enemy => enemy.CurrentHp);
        return Block(GuardAmount, ally);
    }

    private async Task Train()
    {
        await Apply<StrengthPower>(3);
        await Apply<DexterityPower>(3);
    }
}

public sealed class VillageThief : VillageMonster
{
    private int JabDamage => Deadly(6, 7);
    private int RobDamage => Deadly(7, 8);
    public override int MinInitialHp => ToughHp(45, 47);
    public override int MaxInitialHp => ToughHp(47, 49);
    public override List<(string, string)> Localization =>
    [
        ("name", "盗贼"), ("moves.JAB.title", "抢劫"), ("moves.ROB.title", "洗劫"),
        ("moves.ROB_AGAIN.title", "再度洗劫"), ("moves.ESCAPE.title", "逃跑")
    ];

    public override async Task AfterAddedToRoom()
    {
        await Apply<VillageEscapePower>(1);
        Creature.GetPower<VillageEscapePower>()?.Start(4, tickAfterEnemyTurn: false);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var escape = new MoveState("ESCAPE", _ => VillageActionEffects.Flee(Creature), new EscapeIntent());
        var third = new MoveState("ROB_AGAIN", targets => Rob(4, targets, 2), new MultiAttackIntent(4, 2))
            { FollowUpState = escape };
        var second = new MoveState("ROB", targets => Rob(RobDamage, targets), new SingleAttackIntent(RobDamage))
            { FollowUpState = third };
        var first = new MoveState("JAB", targets => Rob(JabDamage, targets), new SingleAttackIntent(JabDamage))
            { FollowUpState = second };
        escape.FollowUpState = escape;
        return new MonsterMoveStateMachine([first, second, third, escape], first);
    }

    private async Task Rob(int damage, IReadOnlyList<Creature> targets, int hits = 1)
    {
        await Attack(damage, hits);
        if (Creature.IsAlive && Creature.GetPower<VillageEscapePower>() is { } loot)
        {
            await loot.Steal(targets, 10);
            loot.Advance();
        }
    }
}

public sealed class VillageGoblin : VillageMonster
{
    private bool? _opensWithCunning;
    private int FlurryDamage => Deadly(5, 6);
    public override int MinInitialHp => ToughHp(53, 56);
    public override int MaxInitialHp => ToughHp(58, 61);
    public override List<(string, string)> Localization =>
    [
        ("name", "狡诈地精"), ("moves.FLURRY.title", "连击"),
        ("moves.CUNNING.title", "狡诈"), ("moves.AMBUSH.title", "出其不意")
    ];

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var flurry = new MoveState("FLURRY", _ => Attack(FlurryDamage, 2), new MultiAttackIntent(FlurryDamage, 2));
        var cunning = new MoveState("CUNNING", _ => PrepareAmbush(), new DefendIntent(), new BuffIntent());
        var ambush = new MoveState("AMBUSH", Ambush, new UnknownIntent());
        if (!_opensWithCunning.HasValue && IsMutable && Rng != null)
        {
            var partner = CombatState.Enemies.Select(enemy => enemy.Monster).OfType<VillageGoblin>()
                .FirstOrDefault(goblin => goblin != this && goblin._opensWithCunning.HasValue);
            _opensWithCunning = !partner?._opensWithCunning ?? (Rng.NextInt(3) == 0);
        }
        var escape = new MoveState("ESCAPE", _ => VillageActionEffects.Flee(Creature), new EscapeIntent());
        var afterFlurry = NextOrEscape("AFTER_FLURRY", cunning, escape);
        var afterCunning = NextOrEscape("AFTER_CUNNING", ambush, escape);
        var afterAmbush = NextOrEscape("AFTER_AMBUSH", flurry, escape);
        flurry.FollowUpState = afterFlurry;
        cunning.FollowUpState = afterCunning;
        ambush.FollowUpState = afterAmbush;
        escape.FollowUpState = escape;
        return new MonsterMoveStateMachine(
            [flurry, cunning, ambush, escape, afterFlurry, afterCunning, afterAmbush],
            _opensWithCunning == true ? cunning : flurry);
    }

    private ConditionalBranchState NextOrEscape(string id, MoveState next, MoveState escape)
    {
        var branch = new ConditionalBranchState(id);
        branch.AddState(escape, () => Creature.GetPower<VillageEscapePower>() is { Turns: <= 1 });
        branch.AddState(next, () => true);
        return branch;
    }

    private async Task PrepareAmbush()
    {
        await Block(Deadly(8, 10));
        Creature.GetCreatureNode()?.SetAnimationTrigger("VillageSmokeThrow");
        VillageCombatEffects.Throw(Creature, Creature, new Godot.Color("554b61"), smoke: true);
        await Cmd.CustomScaledWait(0.28f, 0.34f);
        await Apply<VillageCunningPower>(1);
    }

    private async Task Ambush(IReadOnlyList<Creature> targets)
    {
        int choice = RunRng.MonsterAi.NextInt(Creature.HasPower<VillageEscapePower>() ? 5 : 6);
        switch (choice)
        {
            case 0:
                await Attack(Deadly(10, 12));
                break;
            case 1:
                await Attack(FlurryDamage, 2);
                break;
            case 2:
                await Block(11);
                break;
            case 3:
                await Apply<StrengthPower>(2);
                break;
            case 4:
                foreach (var target in targets.Where(target => target.IsAlive && target.IsPlayer))
                    await Apply<VulnerablePower>(2, target);
                break;
            case 5:
                await Attack(3, 3);
                if (Creature.IsAlive && targets.Any(target => target.IsAlive && target.Player is { Gold: > 0 }))
                {
                    await Apply<VillageEscapePower>(1);
                    if (Creature.GetPower<VillageEscapePower>() is { } loot)
                    {
                        loot.Start(5, tickAfterEnemyTurn: true);
                        await loot.Steal(targets, 20);
                    }
                }
                break;
        }
    }
}

public sealed class VillageEscapePower : CustomPowerModel
{
    private Dictionary<Player, int> _stolen = null!;
    private int? _skippedRound;
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => ModelDb.Power<ThieveryPower>().PackedIconPath;
    public override string CustomBigIconPath => ModelDb.Power<ThieveryPower>().ResolvedBigIconPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Turns", 0), new DynamicVar("Gold", 0)];
    public int Turns => DynamicVars["Turns"].IntValue;
    public override int DisplayAmount => Turns;
    public override List<(string, string)> Localization =>
    [
        ("title", "准备逃跑"),
        ("description", "倒计时结束后逃跑。击败它可在战斗奖励中取回金币。"),
        ("smartDescription", "{Turns}个敌方回合后逃跑。已偷走{Gold}金币。击败它可在战斗奖励中取回金币。")
    ];

    internal void Start(int turns, bool tickAfterEnemyTurn)
    {
        _stolen = [];
        _skippedRound = tickAfterEnemyTurn ? CombatState.RoundNumber : null;
        DynamicVars["Turns"].BaseValue = turns;
        InvokeDisplayAmountChanged();
    }

    internal async Task Steal(IEnumerable<Creature> targets, int amount)
    {
        foreach (var player in targets.Where(target => target.IsAlive).Select(target => target.Player).OfType<Player>())
        {
            int stolen = Math.Min(player.Gold, amount);
            if (stolen <= 0)
                continue;
            VillageTheftArt.Gold(player.Creature);
            await PlayerCmd.LoseGold(stolen, player, GoldLossType.Stolen);
            _stolen[player] = _stolen.GetValueOrDefault(player) + stolen;
            DynamicVars["Gold"].BaseValue += stolen;
        }
    }

    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy && _skippedRound.HasValue && CombatState.RoundNumber > _skippedRound && participants.Contains(Owner))
            Advance();
        return Task.CompletedTask;
    }

    internal void Advance()
    {
        if (Turns > 1)
        {
            DynamicVars["Turns"].BaseValue--;
            InvokeDisplayAmountChanged();
        }
    }

    public override Task AfterDeath(PlayerChoiceContext choiceContext, Creature creature, CardModel? source,
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (creature != Owner || wasRemovalPrevented || CombatState.RunState.CurrentRoom is not CombatRoom room)
            return Task.CompletedTask;

        foreach (var (player, amount) in _stolen)
        {
            room.AddExtraReward(player, new GoldReward(amount, player, wasGoldStolenBack: true));
            player.RunState.CurrentMapPointHistoryEntry?.GetEntry(player.NetId).MarkLootReturned(amount);
        }
        _stolen.Clear();
        return Task.CompletedTask;
    }
}

public sealed class VillageCunningPower : CustomPowerModel
{
    private int _appliedRound;
    private Godot.Node? _smoke;
    public override string CustomPackedIconPath => VillageArt.Icon("cunning");
    public override string CustomBigIconPath => CustomPackedIconPath;
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _appliedRound = CombatState.RoundNumber;
        _smoke ??= VillageCombatEffects.Smoke(Owner);
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        if (Godot.GodotObject.IsInstanceValid(_smoke))
            _smoke!.QueueFree();
        _smoke = null;
        return Task.CompletedTask;
    }

    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants) =>
        side == CombatSide.Enemy && participants.Contains(Owner) && CombatState.RoundNumber > _appliedRound
            ? PowerCmd.Decrement(this)
            : Task.CompletedTask;
    public override List<(string, string)> Localization =>
    [
        ("title", "狡诈"), ("description", "隐藏狡诈地精接下来的行动。"),
        ("smartDescription", "隐藏狡诈地精接下来的行动。")
    ];
}





