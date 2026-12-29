using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Dread;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

namespace VillageAct;

public abstract class VillageDominion : DominionModel, ILocalizationProvider
{
    protected abstract string Effect { get; }
    public string LocTable => "ascension";
    public List<(string, string)> Localization => [("description", Effect)];
    public override LocString Description => new(LocTable, Id.Entry + ".description");
}

public sealed class VillageSnailDominion : VillageDominion
{
    private ICombatState? _appliedCombat;
    protected override string Effect => "战斗开始时，每位玩家将1张黏液洗入抽牌堆。所有敌人获得7格挡。";

    public override async Task BeforeSideTurnStart(PlayerChoiceContext context, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != CombatSide.Player || _appliedCombat == combatState)
            return;
        _appliedCombat = combatState;
        foreach (var enemy in combatState.Enemies.Where(enemy => enemy.IsAlive))
            await CreatureCmd.GainBlock(enemy, 7, ValueProp.Unpowered, null);
        foreach (var player in combatState.Players.Where(player => player.Creature.IsAlive))
        {
            var card = combatState.CreateCard<Slimed>(player);
            await CardPileCmd.AddGeneratedCardsToCombat([card], PileType.Draw, null, CardPilePosition.Random);
        }
    }
}

public sealed class VillageBanditDominion : VillageDominion
{
    private List<VillageRelicLock>? _disabled;
    private ICombatState? _appliedCombat;
    protected override string Effect => "战斗前偷走每位玩家的[blue]1[/blue]件遗物。";

    public override Task BeforeRoomEntered(AbstractRoom room)
    {
        if (room is not CombatRoom combat || combat.CombatState != _appliedCombat)
        {
            Restore();
            _appliedCombat = null;
        }
        if (room is CombatRoom entering) Disable(entering.CombatState);
        return Task.CompletedTask;
    }

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is CombatRoom combat)
            Disable(combat.CombatState);
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(PlayerChoiceContext context, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == CombatSide.Player)
            Disable(combatState);
        return Task.CompletedTask;
    }

    private void Disable(ICombatState combatState)
    {
        // His own encounter uses ROB and the destructible bag exclusively.
        if (combatState.Encounter is VillageBanditKingEncounter ||
            combatState.Enemies.Any(e=>e.Monster is VillageBanditKing))
        {
            Restore();
            _appliedCombat=combatState;
            return;
        }
        if (combatState == _appliedCombat)
            return;
        _appliedCombat = combatState;
        Restore();
        _disabled = [];
        foreach (var player in RunState!.Players)
        {
            var eligible = VillageRelicLock.Candidates(player, dominion: true);
            if (eligible.Length == 0)
                continue;
            var relic = eligible[RunState!.Rng.Niche.NextInt(eligible.Length)];
            _disabled.Add(new VillageRelicLock(relic));
        }
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        Restore();
        return Task.CompletedTask;
    }

    private void Restore()
    {
        if (_disabled == null)
            return;
        foreach (var relic in _disabled)
            relic.Restore();
        _disabled.Clear();
    }
}

public sealed class VillageWindmillDominion : VillageDominion
{
    protected override string Effect => "战斗开始时，所有玩家获得3层顺风和3层虚弱，或3层逆风和3层易伤。";

    protected override async Task AfterPlayersEnteredCombat(IReadOnlyList<Player> players)
    {
        var context = new ThrowingPlayerChoiceContext();
        bool thiefPresent = players.FirstOrDefault()?.Creature.CombatState?.Enemies
            .Any(enemy => enemy.IsAlive && enemy.Monster is VillageThief or VillageBandit) == true;
        bool tailwind = thiefPresent || RunState!.Rng.Niche.NextInt(2) == 0;
        foreach (var player in players.Where(player => player.Creature.IsAlive))
        {
            var target = player.Creature;
            if (tailwind)
            {
                await PowerCmd.Apply<VillageTailwindPower>(context, target, 3, null, null);
                await PowerCmd.Apply<WeakPower>(context, target, 3, null, null);
            }
            else
            {
                await PowerCmd.Apply<VillageHeadwindPower>(context, target, 3, null, null);
                await PowerCmd.Apply<VulnerablePower>(context, target, 3, null, null);
            }
        }
    }
}

