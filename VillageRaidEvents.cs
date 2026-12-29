using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace VillageAct;

public sealed class VillageBullEvent : VillageEvent
{
    public override bool IsShared => true;
    public override string CustomInitialPortraitPath => VillageArt.Portrait("bull");
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Loss",0)];
    public override void CalculateVars()
    {
        if (DynamicVars["Loss"].IntValue==0) DynamicVars["Loss"].BaseValue=Rng.NextInt(9,13);
    }
    public override List<(string,string)> Localization =>
    [
        ("title","公牛"),("pages.INITIAL.description","尘土飞扬。一头愤怒的公牛低下犄角，朝你冲来！"),
        ("pages.INITIAL.options.BLOCK.title","抵挡"),("pages.INITIAL.options.BLOCK.description","失去[red]{Loss}点生命值[/red]。"),
        ("pages.INITIAL.options.FIGHT.title","战斗"),("pages.INITIAL.options.FIGHT.description","与公牛战斗。"),
        ("pages.INITIAL.options.RUN.title","逃跑"),("pages.INITIAL.options.RUN.description","有50%的概率安全逃脱，否则将1张[gold]笨拙[/gold]加入牌组。"),
        ("pages.INITIAL.options.LURE.title","引开"),("pages.INITIAL.options.LURE.description","随机移除牌组中的1张牌。"),
        ("pages.BLOCK.description","你被撞得踉跄几步，好在牛角只擦到了肩膀。"),
        ("pages.RUN.description","你翻过栅栏，公牛一头撞进了草垛。"),
        ("pages.TRIP.description","你在篱笆上绊了一跤，狼狈地滚到路边。"),
        ("pages.LURE.description","你把《{CardName}》远远地扔了出去。这招居然奏效了！公牛把《{CardName}》撞得稀碎，你趁机跑了出来。")
    ];
    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        Choice("BLOCK",Player.RunState.Players.All(p=>p.Creature.CurrentHp>DynamicVars["Loss"].IntValue)?Block:null),
        Choice("FIGHT",Fight),Choice("RUN",RunAway,[..HoverTipFactory.FromCardWithCardHoverTips<Clumsy>()]),
        Choice("LURE",Player.RunState.Players.All(p=>PileType.Deck.GetPile(p).Cards.Any(c=>c.IsRemovable))?Lure:null)
    ];
    private async Task Block()
    {
        await Damage(DynamicVars["Loss"].IntValue);
        SetEventFinished(PageDescription("BLOCK"));
    }
    private Task Fight()
    {
        EnterCombatWithoutExitingEvent<VillageBullEncounter>([],false);
        return Task.CompletedTask;
    }
    private async Task RunAway()
    {
        bool trip=Rng.NextInt(2)==0;
        if (trip) await CardPileCmd.AddCursesToDeck([ModelDb.Card<Clumsy>()],Player);
        SetEventFinished(PageDescription(trip?"TRIP":"RUN"));
    }
    private async Task Lure()
    {
        var cards=Deck.Where(c=>c.IsRemovable).ToArray();
        var card=cards[Rng.NextInt(cards.Length)];
        var text=PageDescription("LURE");
        text.Add("CardName",card.Title);
        await CardPileCmd.RemoveFromDeck(card);
        SetEventFinished(text);
    }
}

public sealed class VillageTrapEvent : VillageEvent
{
    public override string CustomInitialPortraitPath => VillageArt.Portrait("trap");
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Loss",0)];
    public override void CalculateVars()
    {
        if (DynamicVars["Loss"].IntValue==0) DynamicVars["Loss"].BaseValue=Rng.NextInt(8,12);
    }
    public override List<(string,string)> Localization =>
    [
        ("title","捕兽夹"),("pages.INITIAL.description","咔嚓！一只锋利的捕兽夹夹住了你的腿。"),
        ("pages.INITIAL.options.PULL.title","强行拔出"),("pages.INITIAL.options.PULL.description","失去[red]{Loss}点生命值[/red]。"),
        ("pages.INITIAL.options.PRY.title","用力撬开"),("pages.INITIAL.options.PRY.description","下场战斗开始时获得3层[gold]虚弱[/gold]。"),
        ("pages.INITIAL.options.WAIT.title","等待救援"),("pages.INITIAL.options.WAIT.description","将1张[gold]睡眠不佳[/gold]加入牌组，3场战斗后移除。"),
        ("pages.INITIAL.options.CARRY.title","带着捕兽夹上路"),("pages.INITIAL.options.CARRY.description","获得遗物[gold]捕兽夹[/gold]。"),
        ("pages.INITIAL.options.HELP.title","救助队友{Slot}"),("pages.INITIAL.options.HELP.description","失去[red]8点生命值[/red]，免除该队友的捕兽夹代价。"),
        ("pages.INITIAL.options.LEAVE.title","离开"),("pages.INITIAL.options.LEAVE.description","不救助队友。"),
        ("pages.HELP.description","附近也传来了金属咬合的声音。你可以帮一位队友脱困。所有人选定后一起结算。"),
        ("pages.INITIAL.options.PENDING.title","等待队友"),("pages.INITIAL.options.PENDING.description","所有人选定后一起结算。"),
        ("pages.PENDING.description","你做出了选择。所有人选定后，获救的队友免除捕兽夹的代价。"),
        ("pages.SAVED.description","队友替你掰开铁齿，你安然脱困。"),
        ("pages.PULL.description","你咬紧牙关，猛地抽出了腿。"),
        ("pages.PRY.description","你用尽全身力气撬开捕兽夹，累得几乎走不动道了。"),
        ("pages.WAIT.description","天快亮时，猎人才赶来松开机关。"),
        ("pages.CARRY.description","你拖着沉重的铁链继续上路。")
    ];
    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        Choice("PULL",Player.Creature.CurrentHp>DynamicVars["Loss"].IntValue?()=>Choose("PULL"):null),
        Choice("PRY",()=>Choose("PRY"),HoverTipFactory.FromPower<WeakPower>(3)),
        Choice("WAIT",()=>Choose("WAIT"),[..HoverTipFactory.FromCardWithCardHoverTips<PoorSleep>()]),
        Choice("CARRY",Player.Relics.Any(r=>r is VillageTrapRelic)?null:()=>Choose("CARRY"),[..HoverTipFactory.FromRelic<VillageTrapRelic>()])
    ];
    private string _cost="";
    private Player? _help;
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<AbstractRoom,Dictionary<Player,VillageTrapEvent>> Groups=new();
    private async Task Choose(string cost)
    {
        _cost=cost;
        var players=Player.RunState.Players;
        if (players.Count(p=>p.Creature.IsAlive)==1)
        {
            await PayCost();
            SetEventFinished(PageDescription(cost));
            return;
        }
        var options=new List<EventOption>();
        foreach (var ally in players.Where(p=>p!=Player))
        {
            var option=Choice("HELP",Player.Creature.CurrentHp>8+(cost=="PULL"?DynamicVars["Loss"].IntValue:0) && ally.Creature.IsAlive?()=>Commit(ally):null);
            option.Title.Add("Slot",Player.RunState.GetPlayerSlotIndex(ally)+1);
            options.Add(option);
        }
        options.Add(Choice("LEAVE",()=>Commit(null)));
        SetEventState(PageDescription("HELP"),options);
    }

    private async Task Commit(Player? ally)
    {
        var room=Player.RunState.CurrentRoom!;
        var group=Groups.GetOrCreateValue(room);
        if (!group.TryAdd(Player,this)) return;
        _help=ally;
        var players=Player.RunState.Players.Where(p=>p.Creature.IsAlive).ToArray();
        if (group.Count<players.Length)
        {
            SetEventState(PageDescription("PENDING"),[Choice("PENDING",null)]);
            return;
        }
        Groups.Remove(room);
        // Resolve reservations in seat order on every peer. Only one rescuer pays per target.
        var saved=new HashSet<Player>();
        foreach (var p in players)
            if (group[p]._help is { } target && saved.Add(target)) await group[p].Damage(8);
        foreach (var p in players)
            if (!saved.Contains(p)) await group[p].PayCost();
        foreach (var p in players)
        {
            var e=group[p];
            if (!e.IsFinished) e.SetEventFinished(e.PageDescription(saved.Contains(p)?"SAVED":e._cost));
        }
    }

    private async Task PayCost()
    {
        switch (_cost)
        {
            case "PULL": await Damage(DynamicVars["Loss"].IntValue); break;
            case "PRY": VillageAftermath.For(Player).Weak+=3; break;
            case "WAIT":
                var card=Player.RunState.CreateCard<PoorSleep>(Player);
                CardCmd.PreviewCardPileAdd([await CardPileCmd.Add(card,PileType.Deck)],1.2f);
                if (Deck.Contains(card)) VillageAftermath.For(Player).Track(card);
                break;
            case "CARRY": await RelicCmd.Obtain<VillageTrapRelic>(Player); break;
        }
    }
}

[Pool(typeof(EventRelicPool))]
public sealed class VillageTrapRelic : CustomRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Event;
    public override string PackedIconPath => VillageArt.Icon("trap");
    protected override string PackedIconOutlinePath => VillageArt.Icon("trap_outline");
    protected override string BigIconPath => PackedIconPath;
    public override List<(string,string)> Localization =>
        [("title","捕兽夹"),("description","战斗开始时，将1张[gold]伤口[/gold]加入你的弃牌堆。"),("flavor","每一步都拖着一串铁链声。")];
    public override async Task BeforeCombatStart()
    {
        var card=Owner.Creature.CombatState!.CreateCard<Wound>(Owner);
        await CardPileCmd.AddGeneratedCardToCombat(card,PileType.Discard,Owner);
    }
}

public sealed class VillageAftermath : ModifierModel, ILocalizationProvider
{
    [SavedProperty] public int Slot {get;set;}
    [SavedProperty] public int Weak {get;set;}
    [SavedProperty] public int Fatigue {get;set;}
    [SavedProperty] public int Nights {get;set;}
    [SavedProperty] public int SleepIndex {get;set;}
    private CardModel? _sleep;
    private Player Affected => RunState.Players[Slot];
    protected override string IconPath => VillageArt.Icon("trap");
    public string LocTable=>"modifiers";
    public List<(string,string)> Localization=>[("title","旅途余波"),("description","记录村落事件尚未结算的战斗效果。")];
    internal static VillageAftermath For(Player player)
    {
        var run=(RunState)player.RunState;
        int slot=run.GetPlayerSlotIndex(player);
        var effect=run.Modifiers.OfType<VillageAftermath>().FirstOrDefault(m=>m.Slot==slot);
        if(effect!=null) return effect;
        effect=(VillageAftermath)ModelDb.Modifier<VillageAftermath>().ToMutable();
        effect.Slot=slot;
        effect.OnRunCreated(run);
        run.AddModifierDebug(effect);
        return effect;
    }
    private IEnumerable<CardModel> SleepCards => PileType.Deck.GetPile(Affected).Cards.Where(c=>c is PoorSleep);
    internal void Track(CardModel card)
    {
        _sleep=card;
        SleepIndex=SleepCards.TakeWhile(c=>c!=card).Count();
        Nights=3;
    }
    public override Task BeforeCardRemoved(CardModel card)
    {
        if(Nights>0 && card.Owner==Affected && card is PoorSleep)
        {
            _sleep??=SleepCards.ElementAtOrDefault(SleepIndex);
            if(card==_sleep) Nights=0;
            else if(SleepCards.TakeWhile(c=>c!=_sleep).Contains(card)) SleepIndex--;
        }
        return Task.CompletedTask;
    }
    public override async Task BeforeCombatStart()
    {
        var context=new ThrowingPlayerChoiceContext();
        if (Weak>0) await PowerCmd.Apply<WeakPower>(context,Affected.Creature,Weak,null,null);
        if (Fatigue>0) await PowerCmd.Apply<StrengthPower>(context,Affected.Creature,-Fatigue,null,null);
        Weak=Fatigue=0;
    }
    public override async Task AfterCombatEnd(CombatRoom room)
    {
        if (Nights<=0 || --Nights>0) return;
        var card=_sleep??SleepCards.ElementAtOrDefault(SleepIndex);
        if (card!=null && SleepCards.Contains(card)) await CardPileCmd.RemoveFromDeck(card);
    }
}