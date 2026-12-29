using System.Reflection;
using BaseLib.Abstracts;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.sts2.Core.Nodes.TopBar;

namespace VillageAct;

public sealed class VillageCoachman : VillageEvent
{
    public override bool IsShared => true;
    public override string CustomInitialPortraitPath => VillageArt.Portrait("coachman");
    public override List<(string, string)> Localization =>
    [
        ("title", "马车夫"), ("pages.INITIAL.description", "一辆马车在岔路口停下，马蹄踩进泥里。车夫掀开布帘，给你看车上空出的位置。\n\n“村里的小路我都认识。坐一程，还是把车包到出村？”"),
        ("pages.INITIAL.options.RIDE.title", "搭一程"), ("pages.INITIAL.options.RIDE.description", "失去[gold]35金币[/gold]。下次选路时，可以进入下一层的任意房间。"),
        ("pages.INITIAL.options.CHARTER.title", "包下马车"), ("pages.INITIAL.options.CHARTER.description", "失去[gold]125金币[/gold]。本幕每次选路时，都可以进入下一层的任意房间。"),
        ("pages.INITIAL.options.LEAVE.title", "离开"), ("pages.INITIAL.options.LEAVE.description", "离开。"),
        ("pages.RIDE.description", "你爬上后座。车夫拨开路边的树枝，驶进一条地图上看不见的小路。"),
        ("pages.CHARTER.description", "车夫收好金币，约定你每到一处都在外面等你，直到你走出村落。"),
        ("pages.LEAVE.description", "你摇摇头，给马车让出路。马铃一路响远了。")
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        Choice("RIDE", Player.RunState.Players.All(player => player.Gold >= 35) ? () => Book(false) : null),
        Choice("CHARTER", Player.RunState.Players.All(player => player.Gold >= 125) ? () => Book(true) : null),
        Choice("LEAVE", Leave)
    ];

    private async Task Book(bool charter)
    {
        await Pay(charter ? 125 : 35);
        VillageCoachTravel.Book((RunState)Player.RunState, charter);
        SetEventFinished(PageDescription(charter ? "CHARTER" : "RIDE"));
    }
}

public sealed class VillageCoachTravel : ModifierModel, ILocalizationProvider
{
    internal const string TopBarIconName = "VillageCoachTravelIcon";
    private static readonly MethodInfo SetModifiers = AccessTools.PropertySetter(typeof(RunState), nameof(RunState.Modifiers));
    [SavedProperty] public int Act { get; set; }
    [SavedProperty] public int Floor { get; set; }
    [SavedProperty] public bool Charter { get; set; }
    protected override string IconPath => VillageArt.Icon("coach_travel");
    public string LocTable => "modifiers";
    public List<(string, string)> Localization =>
        [("title", "马车"), ("description", "可以无视当前路线，在下一层选择房间。")];

    internal static void Book(RunState run, bool charter)
    {
        var travel = run.Modifiers.OfType<VillageCoachTravel>().FirstOrDefault();
        if (travel == null)
        {
            travel = (VillageCoachTravel)ModelDb.Modifier<VillageCoachTravel>().ToMutable();
            travel.OnRunCreated(run);
            SetModifiers.Invoke(run, new object[] { run.Modifiers.Append(travel).ToArray() });
        }
        travel.Act = run.CurrentActIndex;
        travel.Floor = run.ActFloor;
        travel.Charter = charter;
        travel.RefreshIcon();
    }

    public override bool ShouldAllowFreeTravel() =>
        RunState.CurrentActIndex == Act && (Charter || RunState.ActFloor == Floor);

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        RefreshIcon();
        return Task.CompletedTask;
    }

    private void RefreshIcon()
    {
        var topBar = NRun.Instance?.GlobalUi.TopBar;
        if (topBar?.GetNodeOrNull<Control>("%Modifiers") is not { } container)
            return;

        bool active = ShouldAllowFreeTravel();
        var icon = container.GetNodeOrNull<NTopBarModifier>(TopBarIconName);
        if (active && icon == null && NTopBarModifier.Create(this) is { } created)
        {
            container.AddChild(created);
            icon = created;
        }
        if (icon == null)
            return;
        icon.Visible = active;
        container.Visible = container.GetChildren().OfType<Control>().Any(child => child.Visible);
        topBar.UpdateNavigation();
    }
}

[HarmonyPatch(typeof(NTopBarModifier), nameof(NTopBarModifier._Ready))]
internal static class VillageCoachIcon
{
    private static void Postfix(NTopBarModifier __instance, ModifierModel ____modifier)
    {
        if (____modifier is VillageCoachTravel travel)
        {
            __instance.Name = VillageCoachTravel.TopBarIconName;
            __instance.Visible = travel.ShouldAllowFreeTravel();
        }
    }
}

public sealed class VillageMarket : VillageEvent
{
    private static readonly string[] Goods = ["RELIC", "WUPPY", "EAT", "CARDS", "POTION", "REMOVE"];
    private string[]? _offers;
    private HashSet<string> _purchased = null!;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("MealHeal", 0)];
    public override void CalculateVars()
    {
        if (_offers != null)
            return;
        var available = Goods.ToList();
        _offers = new string[3];
        for (int i = 0; i < _offers.Length; i++)
        {
            int index = Rng.NextInt(available.Count);
            _offers[i] = available[index];
            available.RemoveAt(index);
        }
        _purchased = [];
        DynamicVars["MealHeal"].BaseValue = Math.Round(Player.Creature.MaxHp * 0.25m, MidpointRounding.AwayFromZero);
    }
    public override string CustomInitialPortraitPath => VillageArt.Portrait("market");
    public override List<(string, string)> Localization =>
    [
        ("title", "集市"), ("pages.INITIAL.description", "摊贩用箱子支起桌面，锅盖随着蒸汽跳动。一个人向你兜售包在布里的遗物，旁边还有只瓦皮正扒着围栏张望。\n\n你停下来看看还有什么能买。"),
        ("pages.INITIAL.options.RELIC.title", "购买遗物"), ("pages.INITIAL.options.RELIC.description", "失去[gold]100金币[/gold]。随机获得1个[gold]普通遗物[/gold]。"),
        ("pages.INITIAL.options.WUPPY.title", "领走瓦皮"), ("pages.INITIAL.options.WUPPY.description", "失去[gold]90金币[/gold]。获得1只拥有[gold]60点生命值[/gold]的瓦皮。"),
        ("pages.INITIAL.options.EAT.title", "买一顿热饭"), ("pages.INITIAL.options.EAT.description", "失去[gold]15金币[/gold]。回复[gold]{MealHeal}点生命值[/gold]。"),
        ("pages.INITIAL.options.CARDS.title", "购买卡牌"), ("pages.INITIAL.options.CARDS.description", "失去[gold]20金币[/gold]。获得1次[gold]卡牌奖励[/gold]。"),
        ("pages.INITIAL.options.POTION.title", "购买药水"), ("pages.INITIAL.options.POTION.description", "失去[gold]30金币[/gold]。随机获得1瓶[gold]药水[/gold]。"),
        ("pages.INITIAL.options.REMOVE.title", "删除卡牌"), ("pages.INITIAL.options.REMOVE.description", "失去[gold]85金币[/gold]。从牌组中移除1张牌。"),
        ("selection.remove", "选择一张要移除的牌。"),
        ("pages.INITIAL.options.LEAVE.title", "离开"), ("pages.INITIAL.options.LEAVE.description", "结束逛集市。"),
        ("pages.RELIC.description", "摊贩当着你的面解开布包。遗物沉甸甸地落进掌心，你把它收好，继续看下一摊。"),
        ("pages.WUPPY.description", "围栏刚一打开，瓦皮就钻到了你腿边。它认准你的脚步，跟你往下一摊走。"),
        ("pages.EAT.description", "你在摊前把那碗热汤喝了个干净。老板接过空碗，隔壁的叫卖声还没停。"),
        ("pages.CARDS.description", "摊主把三张牌摊在桌上。你看完后，她将余下的牌收回木盒。"),
        ("pages.POTION.description", "你从一排裹着厚纸的瓶子里挑了一瓶。拧开瓶盖，一股气味扑面而来。"),
        ("pages.REMOVE.description", "摊主把那张牌撕成两半，扔进了炉火。"),
        ("pages.LEAVE.description", "你走出摊棚，叫卖声和锅里的响动渐渐落在身后。")
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        var options = new List<EventOption>();
        foreach (var key in _offers!)
        {
            Func<Task>? action = key switch
            {
                "RELIC" when Player.Gold >= 100 => BuyRelic,
                "WUPPY" when Player.Gold >= 90 && Player.Relics.All(relic => !relic.AddsPet) => BuyWuppy,
                "EAT" when Player.Gold >= 15 => Eat,
                "CARDS" when Player.Gold >= 20 => BuyCards,
                "POTION" when Player.Gold >= 30 => BuyPotion,
                "REMOVE" when Player.Gold >= 85 && Deck.Any(card => card.IsRemovable) => RemoveCard,
                _ => null
            };
            options.Add(Choice(key, _purchased.Contains(key) ? null : action));
        }
        options.Add(Choice("LEAVE", Leave));
        return options;
    }

    private async Task BuyRelic()
    {
        await Pay(100);
        await RelicCmd.Obtain(RelicFactory.PullNextRelicFromFront(Player, RelicRarity.Common).ToMutable(), Player);
        Refresh("RELIC");
    }

    private async Task BuyWuppy()
    {
        await Pay(90);
        var wuppy = (Wuppy)ModelDb.Relic<Wuppy>().ToMutable();
        wuppy.MaxHp = wuppy.CurrentHp = 60;
        await RelicCmd.Obtain(wuppy, Player);
        Refresh("WUPPY");
    }

    private async Task Eat()
    {
        await Pay(15);
        await CreatureCmd.Heal(Player.Creature, DynamicVars["MealHeal"].IntValue);
        Refresh("EAT");
    }

    private async Task BuyCards()
    {
        await Pay(20);
        var reward = new CardReward(CardCreationOptions.ForRoom(Player, RoomType.Monster), 3, Player);
        reward.Populate();
        if (!await reward.SelectUnsynchronized())
            reward.OnSkipped();
        Refresh("CARDS");
    }

    private async Task BuyPotion()
    {
        await Pay(30);
        await VillageEventPotions.Give(PotionFactory.CreateRandomPotionOutOfCombat(Player, Rng).ToMutable(), Player);
        Refresh("POTION");
    }

    private async Task RemoveCard()
    {
        var prefs = new CardSelectorPrefs(new LocString("events", Id.Entry + ".selection.remove"), 1);
        var card = (await CardSelectCmd.FromDeckForRemoval(Player, prefs)).SingleOrDefault();
        if (card == null)
        {
            SetEventState(PageDescription("INITIAL"), GenerateInitialOptions());
            return;
        }
        await Pay(85);
        await CardPileCmd.RemoveFromDeck(card);
        Refresh("REMOVE");
    }

    private void Refresh(string page)
    {
        _purchased.Add(page);
        SetEventState(PageDescription(page), GenerateInitialOptions());
    }
}

public sealed class VillageHighwayRobbers : VillageEvent
{
    internal const int Bounty = 30;
    private const int Toll = 20;
    private const decimal DetourHpFraction = 0.22m;
    private int DetourHpLoss => (int)Math.Round(Player.Creature.CurrentHp * DetourHpFraction, MidpointRounding.AwayFromZero);
    public override bool IsShared => true;
    public override string CustomInitialPortraitPath => VillageArt.Portrait("roadblock");
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("HpLoss", 0)];
    public override List<(string, string)> Localization =>
    [
        ("title", "拦路劫匪"), ("pages.INITIAL.description", "两名盗贼把一杆横木架在路中央。一个伸出手讨钱，另一个望着你的武器。\n\n你往旁边看了看。荆棘丛后面隐约还有条路。"),
        ("pages.INITIAL.options.PAY.title", "交钱通过"), ("pages.INITIAL.options.PAY.description", "失去[gold]20金币[/gold]。"),
        ("pages.INITIAL.options.FIGHT.title", "闯过路障"), ("pages.INITIAL.options.FIGHT.description", $"与2名盗贼战斗。每击败1名盗贼，额外获得[gold]{Bounty}金币[/gold]。"),
        ("pages.INITIAL.options.DETOUR.title", "从荆棘丛绕行"), ("pages.INITIAL.options.DETOUR.description", "失去[gold]{HpLoss}点生命值[/gold]。"),
        ("pages.PAY.description", "盗贼数过钱，用靴尖把横木踢到一边。你走过去时，他已经在等下一位旅人了。"),
        ("pages.DETOUR.description", "你侧身钻过荆棘。等重新踏上大路时，衣袖上已经多了几道血痕。")
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        DynamicVars["HpLoss"].BaseValue = DetourHpLoss;
        return
        [
            Choice("PAY", Player.RunState.Players.All(player => player.Gold >= Toll) ? PayToll : null),
            Choice("FIGHT", Fight),
            Choice("DETOUR", Detour)
        ];
    }

    private async Task PayToll()
    {
        await Pay(Toll);
        SetEventFinished(PageDescription("PAY"));
    }

    private Task Fight()
    {
        EnterCombatWithoutExitingEvent<VillageHighwayRobbersEncounter>(Array.Empty<Reward>(), shouldResumeAfterCombat: false);
        return Task.CompletedTask;
    }

    private async Task Detour()
    {
        int amount = DynamicVars["HpLoss"].IntValue;
        if (amount > 0)
            await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), Player.Creature, amount,
                ValueProp.Unpowered | ValueProp.Unblockable, null, null);
        SetEventFinished(PageDescription("DETOUR"));
    }
}
