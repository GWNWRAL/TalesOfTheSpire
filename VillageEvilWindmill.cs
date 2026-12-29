using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;

namespace VillageAct;

public sealed class VillageEvilWindmill : VillageMonster
{
    private int BladeDamage => Deadly(2, 3);
    public override int MinInitialHp => ToughHp(259, 272);
    public override int MaxInitialHp => MinInitialHp;
    protected override string VisualsPath => SceneHelper.GetScenePath("creature_visuals/mecha_knight");
    public override CreatureAnimator GenerateAnimator(MegaSprite controller) =>
        ModelDb.Monster<MechaKnight>().GenerateAnimator(controller);

    public override List<(string, string)> Localization =>
    [
        ("name", "邪恶风车"),
        ("moves.TAILWIND.title", "顺风"),
        ("moves.BLADES_WITH_WIND.title", "风车叶片"),
        ("moves.FORTIFY_VULNERABLE.title", "布防破绽"),
        ("moves.HEADWIND.title", "逆风"),
        ("moves.BLADES_AGAINST_WIND.title", "风车叶片"),
        ("moves.FORTIFY_WEAK.title", "布防压制")
    ];

    public override async Task BeforeCombatStart()
    {
        foreach (var player in CombatState.Players)
        {
            var pearl = CombatState.CreateCard<VillageWindPearl>(player);
            await CardPileCmd.AddGeneratedCardToCombat(pearl, PileType.Hand, null);
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine() => Cycle(
        new MoveState("HEADWIND", _ => StrengthenAndApplyWind<VillageHeadwindPower>("VillageMillHeadwind"), new BuffIntent(), new DebuffIntent()),
        new MoveState("BLADES_AGAINST_WIND", _ => AttackWithBlades(), new MultiAttackIntent(BladeDamage, 4)),
        new MoveState("FORTIFY_VULNERABLE", _ => FortifyAndDebuff<VulnerablePower>(), new DefendIntent(), new DebuffIntent()),
        new MoveState("TAILWIND", _ => StrengthenAndApplyWind<VillageTailwindPower>("VillageMillTailwind"), new BuffIntent()),
        new MoveState("BLADES_WITH_WIND", _ => AttackWithBlades(), new MultiAttackIntent(BladeDamage, 4)),
        new MoveState("FORTIFY_WEAK", _ => FortifyAndDebuff<WeakPower>(), new DefendIntent(), new DebuffIntent()));

    private async Task StrengthenAndApplyWind<T>(string animation) where T : PowerModel
    {
        Creature.GetCreatureNode()?.SetAnimationTrigger(animation);
        await Apply<StrengthPower>(1);
        await ApplyToPlayers<T>(3);
    }

    private async Task AttackWithBlades()
    {
        await CreatureCmd.TriggerAnim(Creature, "VillageMillBlades", 0.24f);
        await DamageCmd.Attack(BladeDamage).WithHitCount(4).FromMonster(this).WithNoAttackerAnim()
            .WithHitFx("vfx/vfx_attack_slash").Execute(null);
    }

    private async Task FortifyAndDebuff<T>() where T : PowerModel
    {
        await Block(12);
        await ApplyToPlayers<T>(2);
    }

    private async Task ApplyToPlayers<T>(int amount) where T : PowerModel
    {
        foreach (var player in CombatState.Players.Where(player => player.Creature.IsAlive))
            await Apply<T>(amount, player.Creature);
    }
}

public abstract class VillageWindPower : CustomPowerModel
{
    private Godot.Node2D? _wind;
    private int? _appliedEnemyRound;
    protected abstract string WindName { get; }
    protected abstract string Effect { get; }
    protected abstract decimal DamageMultiplier { get; }
    protected abstract bool IsTailwind { get; }
    public override PowerStackType StackType => PowerStackType.Counter;
    public override List<(string, string)> Localization =>
    [
        ("title", WindName),
        ("description", Effect),
        ("smartDescription", Effect)
    ];

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        props.IsPoweredAttack() && dealer != target && (target == Owner || dealer == Owner)
            ? DamageMultiplier
            : 1m;

    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (power == this && amount > 0)
        {
            if (CombatState.CurrentSide == CombatSide.Enemy)
                _appliedEnemyRound = CombatState.RoundNumber;
            if (!Godot.GodotObject.IsInstanceValid(_wind))
                _wind = VillageCombatEffects.StartWind(Owner, IsTailwind);
            if (_wind != null)
                VillageCombatEffects.Gust(_wind, IsTailwind);
        }
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        if (Godot.GodotObject.IsInstanceValid(_wind))
            _wind!.QueueFree();
        _wind = null;
        return Task.CompletedTask;
    }

    public override Task AfterSideTurnEndLate(PlayerChoiceContext choiceContext, CombatSide side,
        IEnumerable<Creature> participants) =>
        side == CombatSide.Enemy && CombatState.RoundNumber != _appliedEnemyRound
            ? PowerCmd.Decrement(this)
            : Task.CompletedTask;
}

public sealed class VillageTailwindPower : VillageWindPower
{
    public override PowerType Type => PowerType.Buff;
    public override string CustomPackedIconPath => VillageArt.Icon("tailwind");
    public override string CustomBigIconPath => CustomPackedIconPath;
    protected override string WindName => "顺风";
    protected override string Effect => "造成和受到的攻击伤害提高[blue]50%[/blue]。敌方回合结束时失去[blue]1[/blue]层。";
    protected override decimal DamageMultiplier => 1.5m;
    protected override bool IsTailwind => true;
}

public sealed class VillageHeadwindPower : VillageWindPower
{
    public override PowerType Type => PowerType.Debuff;
    public override string CustomPackedIconPath => VillageArt.Icon("headwind");
    public override string CustomBigIconPath => CustomPackedIconPath;
    protected override string WindName => "逆风";
    protected override string Effect => "造成和受到的攻击伤害降低[blue]50%[/blue]。敌方回合结束时失去[blue]1[/blue]层。";
    protected override decimal DamageMultiplier => 0.5m;
    protected override bool IsTailwind => false;
}



// Replace the stock act multiplier for the specified monsters. Use the rolled HP before
// multiplayer scaling and keep the game's integer conversion for ascension HP.
[HarmonyLib.HarmonyPatch(typeof(Creature), nameof(Creature.ScaleMonsterHpForMultiplayer))]
internal static class VillagePartyHealth
{
    // Slow adds 10% per prior play. At four plays per player the average
    // multiplier is (19 + 4n)/20, versus 23/20 solo. Cap the HP premium
    // at +100% per player, leaving combat's Slow stacks untouched.
    private static decimal SlowHpMultiplier(int players) =>
        players * Math.Min(2m, (19m + 4m * players) / 23m);

    // Multiplayer Limit Break rewrites playerCount by ref. Consume the host's
    // effective count once, regardless of mod load order. No dependency required.
    [HarmonyLib.HarmonyPriority(HarmonyLib.Priority.Last)]
    [HarmonyLib.HarmonyAfter("STS2-MultiplayerLimitBreak.difficulty_scaling")]
    private static bool Prefix(Creature __instance, int playerCount)
    {
        if (__instance.Monster is not (VillageGiantSnail or VillageGiant or VillageBull) || playerCount <= 1) return true;
        decimal multiplier = __instance.Monster is VillageBull
            ? playerCount+.1m*(playerCount-1)
            : SlowHpMultiplier(playerCount);
        __instance.SetMaxHpInternal(__instance.MaxHp * multiplier);
        __instance.SetCurrentHpInternal(__instance.MaxHp);
        return false;
    }
}
