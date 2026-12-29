using BaseLib.Abstracts;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;

namespace VillageAct;

public sealed class VillageSpearman : VillageMonster
{
    public override int MinInitialHp => ToughHp(42, 44);
    public override int MaxInitialHp => ToughHp(45, 47);
    public override List<(string, string)> Localization =>
    [
        ("name", "地精投矛手"), ("moves.THROW.title", "投矛"), ("moves.PIERCE.title", "突刺"),
        ("moves.DOUBLE.title", "连刺"), ("moves.PREPARE.title", "蓄力")
    ];

    public override Task AfterAddedToRoom() => Apply<VillageAim>(1);

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var first = new MoveState("THROW", targets => ThrowSpear(targets, 8), new SingleAttackIntent(8));
        var second = new MoveState("PIERCE", targets => ThrowSpear(targets, 11), new SingleAttackIntent(11));
        var third = new MoveState("DOUBLE", targets => ThrowSpear(targets, 4, 2), new MultiAttackIntent(4, 2));
        var fourth = new MoveState("PREPARE", Prepare, new SingleAttackIntent(5), new BuffIntent());
        // Offset the two four-move cycles by half a cycle, including after the opener.
        if (IsMutable && Rng != null && CombatState.Encounter is VillageTwoSpearmen)
        {
            var lead = CombatState.Enemies.FirstOrDefault(enemy => enemy.Monster is VillageSpearman);
            return lead == null || lead.Monster == this
                ? Cycle(first, second, third, fourth)
                : Cycle(third, fourth, first, second);
        }
        return IsMutable && Rng != null && Rng.NextInt(2) == 1
            ? Cycle(second, third, fourth, first)
            : Cycle(first, second, third, fourth);
    }

    private Task ThrowSpear(IReadOnlyList<Creature> targets, int damage, int hits = 1) =>
        DamageCmd.Attack(damage).WithHitCount(hits).FromMonster(this).WithAttackerAnim("VillageSpearThrow", 0.19f)
            .AfterAttackerAnim(() => VillageCombatEffects.ThrowSpear(Creature, targets))
            .WithHitFx("vfx/vfx_dramatic_stab", null, "blunt_attack.mp3").Execute(null);

    private async Task Prepare(IReadOnlyList<Creature> targets)
    {
        await ThrowSpear(targets, 5);
        if (Creature.IsAlive)
            await Apply<StrengthPower>(2);
    }
}

public sealed class VillageAim : CustomPowerModel
{
    private const string AimDescription = "瞄准一张手牌，这张牌在手上时伤害+50%。";
    private Dictionary<Player, CardModel> _marks = null!;
    private HashSet<Player> _flushed = null!;
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => VillageArt.Icon("aim");
    public override string CustomBigIconPath => CustomPackedIconPath;
    public override List<(string, string)> Localization =>
        [("title", "瞄准"), ("description", AimDescription), ("smartDescription", AimDescription)];

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _marks = [];
        _flushed = [];
        return Task.CompletedTask;
    }

    private bool CanAim => Owner.IsAlive && Owner.Monster?.IntendsToAttack == true;
    internal bool Marks(CardModel card) => _marks?.ContainsValue(card) == true && CanAim;

    internal void OnMoveChanged()
    {
        if (_marks == null)
            return;
        foreach (var card in _marks.Values)
            VillageAimArt.Refresh(card);
    }

    public override Task AfterPlayerTurnStartLate(PlayerChoiceContext context, Player player)
    {
        ClearMark(player);
        return TryAim(player);
    }

    private Task TryAim(Player player)
    {
        if (!CanAim || !player.Creature.IsAlive || _marks.ContainsKey(player))
            return Task.CompletedTask;
        var playable = PileType.Hand.GetPile(player).Cards.Where(card => card.CanPlay()).ToArray();
        if (playable.Length == 0)
            return Task.CompletedTask;

        var card = playable[Owner.Monster!.Rng.NextInt(playable.Length)];
        _marks[player] = card;
        return Refresh(card);
    }

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        bool inHand = card.Pile?.Type == PileType.Hand;
        if (Marks(card) && (oldPileType == PileType.Hand || inHand))
            return Refresh(card);

        // If the opening hand had no legal target, wait for the first playable card.
        if (inHand && card.Owner.PlayerCombatState?.Phase == PlayerTurnPhase.Play)
            return TryAim(card.Owner);
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayedLate(PlayerChoiceContext context, CardPlay cardPlay) =>
        cardPlay.Player.PlayerCombatState?.Phase == PlayerTurnPhase.Play
            ? TryAim(cardPlay.Player) : Task.CompletedTask;

    public override Task AfterFlush(PlayerChoiceContext context, Player player,
        IReadOnlyCollection<CardModel> flushedCards, IReadOnlyCollection<CardModel> retainedCards)
    {
        // The mandatory hand flush must not cancel an attack that was already aimed.
        if (_marks.TryGetValue(player, out var card) && flushedCards.Contains(card))
        {
            _flushed.Add(player);
            return Refresh(card);
        }
        return Task.CompletedTask;
    }

    private Task Refresh(CardModel card)
    {
        VillageAimArt.Refresh(card);
        return Owner.GetCreatureNode()?.UpdateIntent(CombatState.PlayerCreatures) ?? Task.CompletedTask;
    }

    private void ClearMark(Player player)
    {
        _flushed.Remove(player);
        if (_marks.Remove(player, out var card))
            VillageAimArt.Refresh(card);
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        foreach (var player in _marks.Keys.ToArray())
            ClearMark(player);
        return Task.CompletedTask;
    }

    public override Task AfterDeath(PlayerChoiceContext context, Creature creature, CardModel? source,
        bool wasRemovalPrevented, float deathAnimLength) =>
        creature == Owner && !wasRemovalPrevented ? AfterRemoved(creature) : Task.CompletedTask;

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (dealer != Owner || target?.Player is not { } player || !props.IsPoweredAttack() ||
            _marks?.TryGetValue(player, out var card) != true || !CanAim)
            return 1m;
        return card?.Pile?.Type == PileType.Hand || _flushed.Contains(player) ? 1.5m : 1m;
    }

    public override Task AfterSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants) =>
        side == CombatSide.Enemy ? AfterRemoved(Owner) : Task.CompletedTask;
}

public sealed class VillageBoar : VillageMonster
{
    private int GoreDamage => Deadly(9, 10);
    public override int MinInitialHp => ToughHp(55, 58);
    public override int MaxInitialHp => ToughHp(58, 61);
    public override List<(string, string)> Localization =>
        [("name", "野猪"), ("moves.GORE.title", "冲撞")];

    public override async Task AfterAddedToRoom()
    {
        await Apply<TerritorialPower>(1);
        await Apply<ImbalancedPower>(1);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine() =>
        Cycle(new MoveState("GORE", _ => Attack(GoreDamage,animation:"VillageCharge"), new SingleAttackIntent(GoreDamage)));
}

public sealed class VillageSnake : VillageMonster
{
    private bool? _spitsFirst;
    private const int BiteDamage = 3;
    public override int MinInitialHp => ToughHp(30, 32);
    public override int MaxInitialHp => ToughHp(33, 35);
    public override List<(string, string)> Localization =>
        [("name", "毒蛇"), ("moves.BITE.title", "撕咬"), ("moves.SPIT.title", "喷射毒液")];

    public override async Task AfterAddedToRoom()
    {
        await Apply<VillageVenomFangs>(2);
        await Apply<SlipperyPower>(1);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var bite = new MoveState("BITE", _ => DamageCmd.Attack(BiteDamage).WithHitCount(2)
            .FromMonster(this).WithAttackerAnim("VillageSnakeBite", .125f)
            .WithHitVfxNode(VillageActionEffects.Bite)
            .BeforeDamage(() => Cmd.CustomScaledWait(.05f,.10f)).Execute(null), new MultiAttackIntent(BiteDamage, 2));
        var spit = new MoveState("SPIT", Spit, new CardDebuffIntent());
        if (!_spitsFirst.HasValue && IsMutable && Rng != null)
        {
            var partner = CombatState.Enemies.Select(enemy => enemy.Monster).OfType<VillageSnake>()
                .FirstOrDefault(snake => snake != this && snake._spitsFirst.HasValue);
            _spitsFirst = !partner?._spitsFirst ?? Rng.NextInt(2) == 0;
        }
        return _spitsFirst == true ? Cycle(spit, bite) : Cycle(bite, spit);
    }

    private async Task Spit(IReadOnlyList<Creature> targets)
    {
        await CreatureCmd.TriggerAnim(Creature, "Cast", 0.2f);
        foreach (var target in targets.Where(target => target.IsAlive && target.Player != null))
        {
            await SprayVenom(target);
            var player = target.Player!;
            await CardPileCmd.AddGeneratedCardsToCombat(
                [CombatState.CreateCard<Toxic>(player), CombatState.CreateCard<Toxic>(player)], PileType.Hand, null);
        }
    }

    private async Task SprayVenom(Creature target)
    {
        if (Creature.GetCreatureNode() is not { } source || target.GetCreatureNode() is not { } destination ||
            target.GetVfxContainer() is not { } container)
            return;
        var spray = new Line2D { Width = 10, DefaultColor = new Color("a9d462"), Antialiased = true,
            BeginCapMode=Line2D.LineCapMode.Round, EndCapMode=Line2D.LineCapMode.Round };
        container.AddChild(spray);
        var head = source.Visuals.GetNode<Sprite2D>("%Visuals");
        var rect = head.GetRect();
        var start = spray.ToLocal(head.ToGlobal(rect.Position+rect.Size*new Vector2(.18f,.30f)));
        var end = spray.ToLocal(destination.VfxSpawnPosition);
        Vector2 Arc(float u) => start.Lerp(end,u)+Vector2.Up*(380*u*(1-u));
        var points = new Vector2[16];
        var taper = new Curve();
        taper.AddPoint(new Vector2(0,.1f));
        taper.AddPoint(new Vector2(.8f,.72f));
        taper.AddPoint(new Vector2(1,1));
        spray.WidthCurve=taper;
        float progress=0;
        spray.Draw+=()=>
        {
            for(int i=0;i<10;i++)
            {
                float u=progress-i*.043f;
                if(u<=0 || u>=1) continue;
                var drop=Arc(u)+Vector2.Down*(u*(i%3-1)*43+u*u*i*6);
                spray.DrawCircle(drop,2+i%4,new Color("d2f981"));
            }
        };
        var tween = spray.CreateTween();
        tween.TweenMethod(Callable.From<float>(amount =>
        {
            progress=amount;
            for (int i=0;i<points.Length;i++)
                points[i]=Arc(Mathf.Clamp(amount-.43f*(1-i/15f),0,1));
            spray.Points=points;
            spray.QueueRedraw();
        }),0f,1.43f,.37);
        tween.Parallel().TweenCallback(Callable.From(() =>
        {
            if (NPoisonImpactVfx.Create(target) is { } effect)
                container.AddChild(effect);
        })).SetDelay(.26);
        tween.TweenProperty(spray, "modulate:a", 0f, 0.19);
        tween.TweenCallback(Callable.From(spray.QueueFree));
        await Cmd.CustomScaledWait(0.20f, 0.28f);
    }
}

public sealed class VillageVenomFangs : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => VillageArt.Icon("venom_fangs");
    public override string CustomBigIconPath => CustomPackedIconPath;
    public override List<(string, string)> Localization =>
        [("title", "毒牙"), ("description", "每次造成未被格挡的攻击伤害时，施加2层中毒。"),
         ("smartDescription", "每次造成未被格挡的攻击伤害时，施加2层中毒。")];

    public override Task AfterDamageGiven(PlayerChoiceContext context, Creature? dealer, DamageResult result,
        ValueProp props, Creature target, CardModel? cardSource) =>
        dealer == Owner && target.Side != Owner.Side && target.IsAlive &&
        result.UnblockedDamage > 0 && props.IsPoweredAttack()
            ? PowerCmd.Apply<PoisonPower>(context, target, 2, Owner, null)
            : Task.CompletedTask;
}

public abstract class VillageBurnable : VillageMonster
{
    internal bool Burned { get; private set; }
    public override float DeathAnimLengthOverride => Burned ? VillageHayFire.Duration : base.DeathAnimLengthOverride;

    internal async Task BurnAway()
    {
        if (!Creature.IsAlive) return;
        Burned = true;
        try { await CreatureCmd.Kill(Creature); }
        finally { if (Creature.IsAlive) Burned = false; }
    }
}

public class VillageHaystack : VillageBurnable
{
    private MonsterModel? _hiddenMonster;
    private bool _revealing;
    internal bool IsLarge => this is VillageLargeHaystack;
    public override int MinInitialHp => ToughHp(10, 11);
    public override int MaxInitialHp => ToughHp(11, 12);
    public override List<(string, string)> Localization =>
        [("name", "干草堆"), ("moves.REVEAL.title", "破堆而出")];

    public override async Task AfterAddedToRoom()
    {
        _hiddenMonster ??= Rng.NextInt(IsLarge ? 4 : 6) switch
        {
            0 => ModelDb.Monster<VillageBoar>(),
            1 => ModelDb.Monster<VillageSnake>(),
            2 => ModelDb.Monster<VillageThief>(),
            3 => ModelDb.Monster<VillageGoblin>(),
            4 => ModelDb.Monster<VillageCrow>(),
            _ => ModelDb.Monster<VillageScarecrow>()
        };
        await Apply<VillageConcealment>(IsLarge ? 3 : 1);
    }

    internal static bool CanHide(MonsterModel monster) =>
        monster is not (VillageHaystack or VillageGiant or VillageGiantEye or VillageBull or VillageWitch);

    internal void Hide(MonsterModel monster) => _hiddenMonster = CanHide(monster) ? monster : null;

    protected override MonsterMoveStateMachine GenerateMoveStateMachine() =>
        Cycle(new MoveState("REVEAL", _ => Reveal(), new SummonIntent()));

    protected Task Reveal()
    {
        _revealing = true;
        return CreatureCmd.Kill(Creature);
    }

    public override async Task AfterDeath(PlayerChoiceContext context, Creature creature, CardModel? source,
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (creature != Creature || wasRemovalPrevented || Burned || _hiddenMonster is not { } model)
            return;

        var replacement = (MonsterModel)model.ToMutable();
        VillageBattleArt.StageHaystackReplacement(creature, replacement);
        var hidden = await CreatureCmd.Add(replacement, CombatState);
        if (!_revealing)
        {
            await CreatureCmd.Stun(hidden, hidden.Monster!.NextMove.Id);
            return;
        }
        await CreatureCmd.GainBlock(hidden, IsLarge ? Deadly(10, 11) : Deadly(7, 9), ValueProp.Unpowered, null);
        if (IsLarge)
            await Apply<StrengthPower>(2, hidden);
    }
}

public sealed class VillageLargeHaystack : VillageHaystack
{
    public override int MinInitialHp => ToughHp(23, 25);
    public override int MaxInitialHp => ToughHp(24, 26);
    public override List<(string, string)> Localization =>
        [("name", "大干草堆"), ("moves.WAIT.title", "潜伏"), ("moves.WAIT_AGAIN.title", "潜伏"), ("moves.REVEAL.title", "破堆而出")];

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var first = new MoveState("WAIT", _ => PowerCmd.Decrement(Creature.GetPower<VillageConcealment>()!), new UnknownIntent());
        var second = new MoveState("WAIT_AGAIN", _ => PowerCmd.Decrement(Creature.GetPower<VillageConcealment>()!), new UnknownIntent());
        var third = new MoveState("REVEAL", _ => Reveal(), new SummonIntent());
        return Cycle(first, second, third);
    }
}

public sealed class VillageConcealment : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => VillageArt.Icon("containment");
    public override string CustomBigIconPath => CustomPackedIconPath;
    public override List<(string, string)> Localization =>
        [("title", "藏匿"), ("description", "倒计时结束后苏醒并获得格挡。提前击破大干草堆则眩晕。"),
         ("smartDescription", "{Amount}回合后苏醒并获得格挡。提前击破大干草堆则眩晕。")];
}




