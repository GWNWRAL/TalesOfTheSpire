using BaseLib.Abstracts;
using HarmonyLib;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rewards;

namespace VillageAct;

public abstract class VillageEvent : CustomEventModel
{
    protected VillageEvent() : base(autoAdd: false) { }

    protected Player Player => Owner!;
    protected IReadOnlyList<CardModel> Deck => PileType.Deck.GetPile(Player).Cards;

    protected EventOption Choice(string key, Func<Task>? action, params IHoverTip[] tips) =>
        new(this, action, $"{Id.Entry}.pages.INITIAL.options.{key}", tips);

    protected Task Pay(int gold) => PlayerCmd.LoseGold(gold, Player, GoldLossType.Spent);
    protected Task Damage(int amount) =>
        CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), Player.Creature, amount, ValueProp.Unpowered, null, null);

    protected Task Leave()
    {
        SetEventFinished(PageDescription("LEAVE"));
        return Task.CompletedTask;
    }
}


public sealed class VillageSevenSamurai : VillageEvent
{
    private const int NegotiationCost = 25;
    public override bool IsShared => true;
    public override string CustomInitialPortraitPath => VillageArt.Portrait("seven_samurai");
    public override List<(string, string)> Localization =>
    [
        ("title", "七武士"),
        ("pages.INITIAL.description", "一伙盗贼正在洗劫村庄。一个老人被打倒在地，弯刀已经举过他的头顶。"),
        ("pages.INITIAL.options.FIGHT.title", "挺身而出"),
        ("pages.INITIAL.options.FIGHT.description", "与2名盗贼战斗。获胜后额外获得1件[gold]遗物[/gold]。"),
        ("pages.INITIAL.options.NEGOTIATE.title", "与盗贼交涉"),
        ("pages.INITIAL.options.NEGOTIATE.description", "最多失去[gold]25金币[/gold]。"),
        ("pages.INITIAL.options.LEAVE.title", "无视"),
        ("pages.INITIAL.options.LEAVE.description", "将1张[gold]愧疚[/gold]加入你的牌组。"),
        ("pages.INITIAL.options.LOOT.title", "洗劫村民"),
        ("pages.INITIAL.options.LOOT.description", "将1张[gold]羞耻[/gold]加入你的牌组。获得1瓶[gold]自酿酒[/gold]和[gold]95金币[/gold]。"),
        ("pages.LOOT.description", "你拿走了酒和钱袋。老人默默地捡起地上的门板。"),
        ("pages.NEGOTIATE.description", "领头的盗贼掂了掂钱袋，吹声口哨，叫同伙让开。老人扶着门板向你点了点头。"),
        ("pages.LEAVE.description", "你低下头加快了脚步，身后的呼救声却一直跟着你。")
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        Choice("FIGHT", Fight),
        Choice("NEGOTIATE", Negotiate),
        Choice("LEAVE", WalkAway, [.. HoverTipFactory.FromCardWithCardHoverTips<Guilty>()]),
        Choice("LOOT", Loot, [.. HoverTipFactory.FromCardWithCardHoverTips<Shame>(),
            .. ModelDb.Potion<VillageHomemadeWine>().HoverTips])
    ];

    private Task Fight()
    {
        EnterCombatWithoutExitingEvent<VillageSevenSamuraiEncounter>(
            [new RelicReward(Player)],
            shouldResumeAfterCombat: false);
        return Task.CompletedTask;
    }

    private async Task Negotiate()
    {
        await PlayerCmd.LoseGold(Math.Min(NegotiationCost, Player.Gold), Player);
        SetEventFinished(PageDescription("NEGOTIATE"));
    }

    private async Task Loot()
    {
        await CardPileCmd.AddCursesToDeck([ModelDb.Card<Shame>()], Player);
        await PlayerCmd.GainGold(95, Player);
        await VillageEventPotions.Give<VillageHomemadeWine>(Player);
        SetEventFinished(PageDescription("LOOT"));
    }

    private async Task WalkAway()
    {
        await CardPileCmd.AddCursesToDeck([ModelDb.Card<Guilty>()], Player);
        SetEventFinished(PageDescription("LEAVE"));
    }
}

public sealed class VillageKnightAndWindmill : VillageEvent
{
    public override string CustomInitialPortraitPath => VillageArt.Portrait("knight_and_windmill");
    public override List<(string, string)> Localization =>
    [
        ("title", "骑士和风车"),
        ("pages.INITIAL.description", "风车吱呀作响，一名骑士举着长枪拦在路上。\n\n“看它那四条胳膊！”他压下面罩，催马向前。叶片的影子掠过你们脚边。"),
        ("pages.INITIAL.options.HELP.title", "与骑士并肩"),
        ("pages.INITIAL.options.HELP.description", "将1张[gold]受伤[/gold]加入你的牌组。获得[gold]勇气投石索[/gold]。"),
        ("pages.INITIAL.options.PERSUADE.title", "劝骑士停手"),
        ("pages.INITIAL.options.PERSUADE.description", "将1张[gold]悔恨[/gold]加入你的牌组。获得[gold]骇人头盔[/gold]。"),
        ("pages.INITIAL.options.MILL.title", "帮磨坊主停下风车"),
        ("pages.INITIAL.options.MILL.description", "失去[gold]5点生命值[/gold]。获得[gold]40金币[/gold]。"),
        ("pages.INITIAL.options.LEAVE.title", "离开"),
        ("pages.INITIAL.options.LEAVE.description", "离开。"),
        ("pages.HELP.description", "你把骑士从叶片下拖了出来，手臂挨了一下。他解下腰间的投石索，郑重地递给你。"),
        ("pages.PERSUADE.description", "他循着你的手指看向转轴，终于垂下了长枪。他把头盔留给你，牵马走了。"),
        ("pages.MILL.description", "你和磨坊主合力拉下制动杆。木柄震得你虎口发麻。骑士向你致敬，磨坊主则付了你一笔工钱。"),
        ("pages.LEAVE.description", "你从路边绕过去。身后传来一声撞响，随后是骑士若无其事的咳嗽。")
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        Choice("HELP", HasRelic<SlingOfCourage>() ? null : Help,
            [.. HoverTipFactory.FromCardWithCardHoverTips<Injury>(), .. HoverTipFactory.FromRelic<SlingOfCourage>()]),
        Choice("PERSUADE", HasRelic<IntimidatingHelmet>() ? null : Persuade,
            [.. HoverTipFactory.FromCardWithCardHoverTips<Regret>(), .. HoverTipFactory.FromRelic<IntimidatingHelmet>()]),
        Choice("MILL", Player.Creature.CurrentHp > 5 ? StopMill : null),
        Choice("LEAVE", Leave)
    ];

    private async Task StopMill()
    {
        await Damage(5);
        await PlayerCmd.GainGold(40, Player);
        SetEventFinished(PageDescription("MILL"));
    }

    private bool HasRelic<T>() where T : RelicModel => Player.Relics.Any(relic => relic is T);

    private async Task Help()
    {
        var injury = Player.RunState.CreateCard<Injury>(Player);
        CardCmd.PreviewCardPileAdd([await CardPileCmd.Add(injury, PileType.Deck)], 2f);
        await RelicCmd.Obtain<SlingOfCourage>(Player);
        SetEventFinished(PageDescription("HELP"));
    }

    private async Task Persuade()
    {
        await CardPileCmd.AddCursesToDeck([ModelDb.Card<Regret>()], Player);
        await RelicCmd.Obtain<IntimidatingHelmet>(Player);
        SetEventFinished(PageDescription("PERSUADE"));
    }
}

public sealed class VillageFriendlyVillager : VillageEvent
{
    private const int MealMaxHp = 3;
    private const int MinStolenGold = 125;
    private const int MaxStolenGold = 165;
    public override string CustomInitialPortraitPath => VillageArt.Portrait("friendly_villager");
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("StolenGold", 0)];
    public override List<(string, string)> Localization =>
    [
        ("title", "热情的村民"),
        ("pages.INITIAL.description", "天快黑了，一位村民推开门，招呼你进屋歇脚。\n\n桌上摆着炖菜、面包和一瓶自酿酒。他转身去搬椅子，窗台上的钱袋就在你手边。"),
        ("pages.INITIAL.options.EAT.title", "享受美食"),
        ("pages.INITIAL.options.EAT.description", $"获得[gold]{MealMaxHp}点最大生命值[/gold]。"),
        ("pages.INITIAL.options.DRINK.title", "痛饮美酒"),
        ("pages.INITIAL.options.DRINK.description", "获得药水[gold]自酿酒[/gold]。"),
        ("pages.INITIAL.options.BREAD.title", "购买面包"),
        ("pages.INITIAL.options.BREAD.description", "失去[gold]125金币[/gold]。获得[gold]面包[/gold]。"),
        ("pages.INITIAL.options.STEAL.title", "偷走钱财"),
        ("pages.INITIAL.options.STEAL.description", "获得[gold]{StolenGold}金币[/gold]。将1张[gold]羞耻[/gold]加入你的牌组。"),
        ("pages.EAT.description", "炖菜的热气扑在脸上。你吃完最后一口，帮主人把空碗端回厨房。"),
        ("pages.DRINK.description", "村民替你把酒瓶封严。“留到路上冷的时候喝。”"),
        ("pages.BREAD.description", "他用干净的布把面包包好。走出门时，隔着布还能摸到热气。"),
        ("pages.STEAL.description", "你把钱袋藏进斗篷。主人在门口送你，还叮嘱你记得走大路。")
    ];

    public override void CalculateVars()
    {
        var stolenGold = DynamicVars["StolenGold"];
        if (stolenGold.IntValue == 0)
            stolenGold.BaseValue = Rng.NextInt(MinStolenGold, MaxStolenGold + 1);
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        Choice("EAT", Eat),
        Choice("DRINK", Drink, ModelDb.Potion<VillageHomemadeWine>().HoverTips.ToArray()),
        Choice("BREAD", Player.Gold >= 125 && Player.Relics.All(relic => relic is not Bread) ? BuyBread : null,
            HoverTipFactory.FromRelic<Bread>().ToArray()),
        Choice("STEAL", Steal, HoverTipFactory.FromCardWithCardHoverTips<Shame>().ToArray())
    ];

    private async Task Eat()
    {
        await CreatureCmd.GainMaxHp(Player.Creature, MealMaxHp);
        SetEventFinished(PageDescription("EAT"));
    }

    private async Task Drink()
    {
        await VillageEventPotions.Give<VillageHomemadeWine>(Player);
        SetEventFinished(PageDescription("DRINK"));
    }

    private async Task BuyBread()
    {
        await Pay(125);
        await RelicCmd.Obtain<Bread>(Player);
        SetEventFinished(PageDescription("BREAD"));
    }

    private async Task Steal()
    {
        int gold = DynamicVars["StolenGold"].IntValue;
        await CardPileCmd.AddCursesToDeck([ModelDb.Card<Shame>()], Player);
        await PlayerCmd.GainGold(gold, Player);
        SetEventFinished(PageDescription("STEAL"));
    }
}

public sealed class VillagePainter : VillageEvent
{
    private const int PaintingPrice = 93;
    private const int EnchantPrice = 40;
    private const int CopyPrice = 125;

    public override string CustomInitialPortraitPath => VillageArt.Portrait("painter");
    public override List<(string, string)> Localization =>
    [
        ("title", "没耳朵的画家"),
        ("pages.INITIAL.description", "一位少了半边耳朵的画家坐在路边，正赶着在天黑前画完最后一片树影。\n\n他看了看你手里的牌，用画笔敲敲调色盘。“给我一张，我能在上面画点什么。”"),
        ("pages.INITIAL.options.BUY.title", "购买画作《{PaintingTitle}》"),
        ("pages.INITIAL.options.BUY.description", $"失去[gold]{PaintingPrice}金币[/gold]。获得[gold]《{{PaintingTitle}}》[/gold]。"),
        ("pages.INITIAL.options.ENCHANT.title", "请他在牌上作画"),
        ("pages.INITIAL.options.ENCHANT.description", "失去[gold]40金币[/gold]。为牌组中的1张牌施加[gold]绘画[/gold]。该牌的能量费用减少1，打出后消耗。"),
        ("pages.INITIAL.options.COPY.title", "临摹卡牌"),
        ("pages.INITIAL.options.COPY.description", $"失去[gold]{CopyPrice}金币[/gold]。复制牌组中的1张牌。"),
        ("pages.INITIAL.options.LEAVE.title", "离开"),
        ("pages.INITIAL.options.LEAVE.description", "离开。"),
        ("pages.BUY.description", "他等颜料稍干，才把画卷起来，又用一根旧绳仔细绑好。"),
        ("pages.ENCHANT.description", "画家落下最后一笔，吹了吹牌角。“带走吧，别碰湿的地方。”"),
        ("pages.COPY.description", "他把两张牌并排摆开。连原牌边角的磨痕，他也照着画了出来。"),
        ("pages.LEAVE.description", "你没有打搅他。走远之前，你回头看见他还在调同一种蓝色。"),
        ("selection.copy", "选择一张牌进行临摹。")
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        var options = new List<EventOption>();
        RelicModel[] paintings =
        [
            ModelDb.Relic<VillageSunflowers>(), ModelDb.Relic<VillageSelfPortrait>(),
            ModelDb.Relic<VillageArles>(), ModelDb.Relic<VillageStarryNight>()
        ];
        var available = paintings.Where(relic => (relic is not VillageStarryNight || Player.Character is Regent)
            && Player.Relics.All(owned => owned.Id != relic.Id)).ToArray();

        if (available.Length > 0 && Rng.NextItem(available) is { } painting)
        {
            string key = $"{Id.Entry}.pages.INITIAL.options.BUY";
            var title = L10NLookup(key + ".title");
            var description = L10NLookup(key + ".description");
            title.Add("PaintingTitle", painting.Title.GetFormattedText());
            description.Add("PaintingTitle", painting.Title.GetFormattedText());
            Func<Task>? buy = Player.Gold >= PaintingPrice ? () => Buy(painting) : null;
            options.Add(new EventOption(this, buy, title, description, key, HoverTipFactory.FromRelic(painting)));
        }

        var painted = ModelDb.Enchantment<VillagePainted>();
        options.Add(Choice("ENCHANT", Player.Gold >= EnchantPrice && Deck.Any(painted.CanEnchant) ? Enchant : null,
            HoverTipFactory.FromEnchantment(painted).ToArray()));
        options.Add(Choice("COPY", Player.Gold >= CopyPrice && Deck.Count > 0 ? Copy : null));
        options.Add(Choice("LEAVE", Leave));
        return options;
    }

    private async Task Buy(RelicModel painting)
    {
        await Pay(PaintingPrice);
        await RelicCmd.Obtain(painting.ToMutable(), Player);
        SetEventFinished(PageDescription("BUY"));
    }

    private async Task Enchant()
    {
        var enchantment = ModelDb.Enchantment<VillagePainted>();
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.EnchantSelectionPrompt, 1);
        var card = (await CardSelectCmd.FromDeckForEnchantment(Player, enchantment, 1, prefs)).SingleOrDefault();
        if (card == null)
            return;

        await Pay(EnchantPrice);
        CardCmd.Enchant<VillagePainted>(card, 1);
        SetEventFinished(PageDescription("ENCHANT"));
    }

    private async Task Copy()
    {
        var prefs = new CardSelectorPrefs(new LocString("events", Id.Entry + ".selection.copy"), 1);
        var card = (await CardSelectCmd.FromDeckGeneric(Player, prefs)).SingleOrDefault();
        if (card == null)
            return;

        await Pay(CopyPrice);
        var copy = Player.RunState.CloneCard(card);
        CardCmd.PreviewCardPileAdd([await CardPileCmd.Add(copy, PileType.Deck)], 2f);
        SetEventFinished(PageDescription("COPY"));
    }
}
