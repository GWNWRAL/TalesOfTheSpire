using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Rooms;

namespace VillageAct;

public sealed class VillageBanditKing : VillageMonster
{
    private int SwipeDamage => Deadly(8, 10);
    private const int RobDamage = 3;
    public override int MinInitialHp => ToughHp(179, 186);
    public override int MaxInitialHp => MinInitialHp;
    protected override string VisualsPath => SceneHelper.GetScenePath("creature_visuals/thieving_hopper");
    public override CreatureAnimator GenerateAnimator(MegaSprite controller) =>
        ModelDb.Monster<ThievingHopper>().GenerateAnimator(controller);
    public override List<(string, string)> Localization =>
    [
        ("name", "盗王"), ("moves.SWIPE.title", "顺手牵羊"), ("moves.ROB.title", "夺取遗物"),
        ("moves.REINFORCE.title", "招募盗贼"), ("moves.REPLACE_BAG.title", "取来新袋子"), ("moves.RALLY.title", "提振士气")
    ];

    private VillageKingBag? Bag => CombatState.Enemies.Where(enemy => enemy.IsAlive)
        .Select(enemy => enemy.Monster).OfType<VillageKingBag>().FirstOrDefault();

    private bool HasBandit => CombatState.Enemies.Any(enemy => enemy.IsAlive && enemy.Monster is VillageBandit);

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var swipe = new MoveState("SWIPE", Swipe, new SingleAttackIntent(SwipeDamage), new CardDebuffIntent());
        var rob = new MoveState("ROB", Rob, new MultiAttackIntent(RobDamage, 2), new DebuffIntent());
        var rally = new MoveState("RALLY", _ => Rally(), new BuffIntent()) { FollowUpState = swipe };
        var reinforce = new MoveState("REINFORCE", _ => Replace<VillageBandit>(), new SummonIntent()) { FollowUpState = rally };
        var replaceBag = new MoveState("REPLACE_BAG", _ => Replace<VillageKingBag>(), new SummonIntent()) { FollowUpState = rally };
        var check = new ConditionalBranchState("CHECK_BANDIT");
        check.AddState(replaceBag, () => Bag == null);
        check.AddState(rally, () => HasBandit);
        check.AddState(reinforce, () => true);
        swipe.FollowUpState = rob;
        rob.FollowUpState = check;
        return new MonsterMoveStateMachine([swipe, rob, rally, reinforce, replaceBag, check], swipe);
    }

    private Dictionary<Type, Godot.Vector2> _slots = null!;

    public override Task AfterAddedToRoom()
    {
        _slots = [];
        return Task.CompletedTask;
    }

    public override Task AfterDeath(PlayerChoiceContext context, Creature creature, CardModel? source,
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (!wasRemovalPrevented && creature.Monster is VillageBandit or VillageKingBag &&
            VillageBattleArt.GetPosition(creature) is { } position)
            _slots[creature.Monster.GetType()] = position;
        return Task.CompletedTask;
    }

    private async Task Replace<T>() where T : VillageMonster
    {
        var replacement = (MonsterModel)ModelDb.Monster<T>().ToMutable();
        if (_slots.TryGetValue(typeof(T), out var position))
            VillageBattleArt.StageMinion(replacement, position);
        await CreatureCmd.Add(replacement, CombatState);
    }

    private async Task Swipe(IReadOnlyList<Creature> targets)
    {
        await Attack(SwipeDamage,animation:"VillageCut");
        if (!Creature.IsAlive || Bag is not { } bag)
            return;

        bool stole = false;
        foreach (var player in LivingPlayers(targets))
        {
            var eligible = CardPile.GetCards(player, PileType.Draw, PileType.Discard)
                .Where(card => card.DeckVersion != null && card.Rarity != CardRarity.Quest).ToArray();
            if (eligible.Length == 0)
                continue;

            int best = eligible.Min(CardPriority);
            var card = RunRng.CombatCardSelection.NextItem(eligible.Where(card => CardPriority(card) == best));
            if (card == null)
                continue;
            await bag.HoldCard(card);
            VillageTheftArt.Card(card, bag.Creature);
            stole = true;
        }
        if (stole)
            await VillageTheftArt.FinishSwipe(Creature, isCard: true);
    }

    private async Task Rob(IReadOnlyList<Creature> targets)
    {
        await Attack(RobDamage, 2,"VillageRiposte");
        if (!Creature.IsAlive || Bag is not { } bag)
            return;

        bool stole = false;
        foreach (var player in LivingPlayers(targets))
        {
            var eligible = VillageRelicLock.Candidates(player, dominion: false);
            if (eligible.Length == 0 || RunRng.MonsterAi.NextItem(eligible) is not { } relic)
                continue;
            bag.HoldRelic(relic);
            VillageTheftArt.Relic(relic, bag.Creature);
            stole = true;
        }
        if (stole)
            await VillageTheftArt.FinishSwipe(Creature, isCard: false);
    }

    private static IEnumerable<Player> LivingPlayers(IEnumerable<Creature> targets) =>
        targets.Where(target => target.IsAlive).Select(target => target.Player).OfType<Player>();

    private static int CardPriority(CardModel card)
    {
        if (card.Enchantment is Imbued || card.Rarity == CardRarity.Ancient)
            return 3;

        return card.Rarity switch
        {
            CardRarity.Uncommon => 0,
            CardRarity.Common or CardRarity.Rare or CardRarity.Event => 1,
            CardRarity.Basic => 2,
            _ => 4
        };
    }

    private async Task Rally()
    {
        await Apply<StrengthPower>(1);
        await Apply<VigorPower>(3);
    }
}

public sealed class VillageBandit : VillageMonster
{
    private int StrikeDamage => Deadly(6, 7);
    public override int MinInitialHp => ToughHp(45, 47);
    public override int MaxInitialHp => ToughHp(47, 49);
    public override List<(string, string)> Localization =>
        [("name", "盗贼"), ("moves.STRIKE.title", "袭击")];

    public override async Task AfterAddedToRoom()
    {
        await Apply<MinionPower>(1);
        await Apply<TerritorialPower>(1);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine() =>
        Cycle(new MoveState("STRIKE", _ => Attack(StrikeDamage), new SingleAttackIntent(StrikeDamage)));
}

public sealed class VillageKingBag : VillageMonster
{
    private List<CardModel> _cards = null!;
    private List<VillageRelicLock> _relics = null!;
    public override int MinInitialHp => ToughHp(36, 38);
    public override int MaxInitialHp => MinInitialHp;
    protected override string VisualsPath => SceneHelper.GetScenePath("creature_visuals/twig_slime_s");
    public override CreatureAnimator GenerateAnimator(MegaSprite controller) =>
        ModelDb.Monster<TwigSlimeS>().GenerateAnimator(controller);
    public override List<(string, string)> Localization =>
        [("name", "盗王的袋子"), ("moves.DEFEND.title", "护住赃物"),
         ("moves.BRACE.title", "扎紧袋口"), ("moves.THORNS.title", "长出荆棘")];

    public override async Task AfterAddedToRoom()
    {
        _cards = [];
        _relics = [];
        Creature.GetCreatureNode()?.SetScaleAndHue(0.7f, 0f);
        await Apply<MinionPower>(1);
        await Apply<ThornsPower>(1);
        await Apply<VillageContainmentPower>(1);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine() =>
        Cycle(new MoveState("DEFEND", _ => Block(5), new DefendIntent()),
            new MoveState("BRACE", _ => Block(7), new DefendIntent()),
            new MoveState("THORNS", _ => Apply<ThornsPower>(1), new BuffIntent()));

    public override Task AfterDamageReceived(PlayerChoiceContext context, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if(target==Creature && target.IsAlive && (result.UnblockedDamage>0 || result.BlockedDamage>0))
            target.GetCreatureNode()?.SetAnimationTrigger("VillageBagImpact");
        return Task.CompletedTask;
    }

    internal async Task HoldCard(CardModel card)
    {
        var oldPile = card.Pile!.Type;
        // The native removal command permanently marks cards as removed from the combat state.
        // Keep this instance registered so it can rejoin its owner's hand.
        card.RemoveFromCurrentPile();
        _cards.Add(card);
        await Hook.AfterCardChangedPiles(card.Owner.RunState, CombatState, card, oldPile, null);
    }

    internal void HoldRelic(RelicModel relic)
    {
        // The combat hook iterator already excludes melted relics. Keep the same
        // relic instance and its counters so restoring it never reruns acquisition.
        _relics.Add(new VillageRelicLock(relic));
    }

    internal IEnumerable<IHoverTip> LootTips =>
        _cards.Select(card => HoverTipFactory.FromCard(card))
            .Concat(_relics.SelectMany(item => HoverTipFactory.FromRelic(item.Relic)));

    public override Task AfterDeath(PlayerChoiceContext choiceContext, Creature creature, CardModel? source,
        bool wasRemovalPrevented, float deathAnimLength) =>
        !wasRemovalPrevented && creature == Creature ? ReleaseLoot(restoreCards: true) : Task.CompletedTask;

    public override Task AfterCombatEnd(CombatRoom room) => ReleaseLoot(restoreCards: false);

    private async Task ReleaseLoot(bool restoreCards)
    {
        foreach (var relic in _relics)
            relic.Restore();
        _relics.Clear();

        var cards = _cards.ToArray();
        _cards.Clear();
        if (restoreCards)
        {
            foreach (var card in cards.Where(card => card.Owner.Creature.IsAlive))
                await CardPileCmd.Add(card, PileType.Hand);
        }
    }
}

public sealed class VillageContainmentPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => VillageArt.Icon("containment");
    public override string CustomBigIconPath => CustomPackedIconPath;
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        Owner.Monster is VillageKingBag bag ? bag.LootTips : [];
    public override List<(string, string)> Localization =>
        [("title", "容纳"), ("description", "击败袋子，取回遗物，失窃的牌回到原主手中。"),
         ("smartDescription", "击败袋子，取回遗物，失窃的牌回到原主手中。")];
}
