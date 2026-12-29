using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Potions;

namespace VillageAct;

public abstract class VillageSideEvent : VillageEvent
{
    protected abstract string SceneTitle { get; }
    protected abstract string Portrait { get; }
    protected abstract string Story { get; }
    protected abstract string FirstTitle { get; }
    protected abstract string FirstDescription { get; }
    protected abstract string SecondTitle { get; }
    protected abstract string SecondDescription { get; }
    protected abstract string FirstEnding { get; }
    protected abstract string SecondEnding { get; }
    protected abstract string LeaveEnding { get; }
    protected virtual IHoverTip[] FirstTips => [];
    protected virtual IHoverTip[] SecondTips => [];
    protected virtual bool CanChooseFirst => true;
    protected virtual bool CanChooseSecond => true;
    public override string CustomInitialPortraitPath => VillageArt.Portrait(Portrait);
    public override List<(string, string)> Localization =>
    [
        ("title", SceneTitle), ("pages.INITIAL.description", Story),
        ("pages.INITIAL.options.FIRST.title", FirstTitle), ("pages.INITIAL.options.FIRST.description", FirstDescription),
        ("pages.INITIAL.options.SECOND.title", SecondTitle), ("pages.INITIAL.options.SECOND.description", SecondDescription),
        ("pages.INITIAL.options.LEAVE.title", "离开"), ("pages.INITIAL.options.LEAVE.description", "继续前进。"),
        ("pages.FIRST.description", FirstEnding), ("pages.SECOND.description", SecondEnding),
        ("pages.LEAVE.description", LeaveEnding), ("selection.choose", "从你的牌组中选择1张牌。")
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
        [Choice("FIRST", CanChooseFirst ? () => Resolve(true) : null, FirstTips),
         Choice("SECOND", CanChooseSecond ? () => Resolve(false) : null, SecondTips), Choice("LEAVE", Leave)];

    protected abstract Task<bool> TakeFirst();
    protected abstract Task TakeSecond();
    protected CardSelectorPrefs ChooseCard => new(new LocString("events", Id.Entry + ".selection.choose"), 1);
    protected Task AddInjury() => CardPileCmd.Add(Player.RunState.CreateCard<Injury>(Player), MegaCrit.Sts2.Core.Entities.Cards.PileType.Deck);

    protected virtual LocString SecondResult() => PageDescription("SECOND");

    private async Task Resolve(bool first)
    {
        if (first)
        {
            if (!await TakeFirst())
            {
                SetEventState(PageDescription("INITIAL"), GenerateInitialOptions());
                return;
            }
        }
        else
            await TakeSecond();
        SetEventFinished(first ? PageDescription("FIRST") : SecondResult());
    }
}

public abstract class VillageThreeChoiceEvent : VillageSideEvent
{
    protected abstract string ThirdTitle { get; }
    protected abstract string ThirdDescription { get; }
    protected abstract string ThirdEnding { get; }
    protected virtual IHoverTip[] ThirdTips => [];
    protected virtual bool CanChooseThird => true;
    protected abstract Task TakeThird();

    public override List<(string, string)> Localization =>
    [
        .. base.Localization,
        ("pages.INITIAL.options.THIRD.title", ThirdTitle),
        ("pages.INITIAL.options.THIRD.description", ThirdDescription),
        ("pages.THIRD.description", ThirdEnding)
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        var options = base.GenerateInitialOptions().ToList();
        options.Insert(2, Choice("THIRD", CanChooseThird ? ResolveThird : null, ThirdTips));
        return options;
    }

    private async Task ResolveThird()
    {
        await TakeThird();
        SetEventFinished(PageDescription("THIRD"));
    }
}

public sealed class VillageAbandonedForge : VillageSideEvent
{
    private const int UpgradePrice = 35;
    private const int RandomUpgradeCount = 3;
    protected override string SceneTitle => "荒废铁匠铺";
    protected override string Portrait => "forge";
    protected override string Story => "铁匠铺的门敞着，炉子里还埋着红炭。铁砧旁的钳子留在原处，人却不见了。\n\n你听见隔壁院子有人清嗓子。趁炉火还在，你也可以自己拿起锤子。";
    protected override string FirstTitle => "找人锻造";
    protected override string FirstDescription => $"失去[gold]{UpgradePrice}金币[/gold]。升级牌组中的1张牌。";
    protected override string SecondTitle => "自己动手";
    protected override string SecondDescription => $"随机升级牌组中至多[gold]{RandomUpgradeCount}张牌[/gold]。将1张[gold]受伤[/gold]加入你的牌组。";
    protected override string FirstEnding => "隔壁的铁匠擦着手赶来。他先拨亮炉火，再替你把那张牌仔细锻过一遍。";
    protected override string SecondEnding => "铁锤落得很准，你却忘了戴手套。等牌冷下来，你手背上的烫伤还在疼。";
    protected override string LeaveEnding => "你把钳子挂回墙上，带上门，让余火自己熄灭。";
    protected override IHoverTip[] SecondTips => [.. HoverTipFactory.FromCardWithCardHoverTips<Injury>()];
    protected override bool CanChooseFirst => Player.Gold >= UpgradePrice && CanChooseSecond;
    protected override bool CanChooseSecond => Deck.Any(card => card.IsUpgradable);

    public override List<(string, string)> Localization =>
    [
        .. base.Localization,
        ("pages.INITIAL.options.SEARCH.title", "翻查"),
        ("pages.INITIAL.options.SEARCH.description", "获得[gold]弯曲铁钳[/gold]。将1张[gold]愚行[/gold]加入你的牌组。"),
        ("pages.SEARCH.description", "你从炉灰里翻出一把弯了的铁钳。钳口咬住牌角，居然严丝合缝。")
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        var options = base.GenerateInitialOptions().ToList();
        options.Insert(2, Choice("SEARCH", Player.Relics.Any(relic => relic is VillageWarpedTongs) ? null : Search,
            [.. HoverTipFactory.FromRelic<VillageWarpedTongs>(), .. HoverTipFactory.FromCardWithCardHoverTips<Folly>()]));
        return options;
    }

    private async Task Search()
    {
        await RelicCmd.Obtain<VillageWarpedTongs>(Player);
        await CardPileCmd.AddCursesToDeck([ModelDb.Card<Folly>()], Player);
        SetEventFinished(PageDescription("SEARCH"));
    }

    protected override async Task<bool> TakeFirst()
    {
        var card = (await CardSelectCmd.FromDeckForUpgrade(Player, ChooseCard)).SingleOrDefault();
        if (card == null)
            return false;
        await Pay(UpgradePrice);
        VillageHammer.ForgeCards();
        CardCmd.Upgrade(card);
        return true;
    }

    protected override async Task TakeSecond()
    {
        var cards = Deck.Where(card => card.IsUpgradable).ToList();
        int upgradeCount = Math.Min(RandomUpgradeCount, cards.Count);
        if (upgradeCount > 0) VillageHammer.ForgeCards();
        for (int i = 0; i < upgradeCount; i++)
        {
            int index = Rng.NextInt(cards.Count);
            CardCmd.Upgrade(cards[index]);
            cards.RemoveAt(index);
        }
        await AddInjury();
    }
}

public sealed class VillageOldWell : VillageSideEvent
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("WellGold", 0)];
    public override void CalculateVars()
    {
        if (DynamicVars["WellGold"].IntValue == 0)
            DynamicVars["WellGold"].BaseValue = Rng.NextInt(35, 46);
    }

    protected override string SceneTitle => "旧井";
    protected override string Portrait => "well";
    protected override string Story => "井口的木板断了一半。守井的人把一瓶发光的清水放在绳桶旁，问你要不要买。\n\n你俯身往下看，井壁的缝里还卡着一只钱袋。";
    protected override string FirstTitle => "喝井水";
    protected override string FirstDescription => "失去[gold]15金币[/gold]。回复[gold]8点生命值[/gold]。";
    protected override string SecondTitle => "买清水";
    protected override string SecondDescription => "失去[gold]26金币[/gold]。获得1瓶[gold]发光水[/gold]。";
    protected override string FirstEnding => "水又清又凉。你把空瓶放回井沿，守井人替你收进了篮子。";
    protected override string SecondEnding => "守井人塞紧瓶口。你把它放进包里，淡淡的光还透过布料照在手背上。";
    protected override string LeaveEnding => "你从井沿退开，不再打那根旧绳的主意。";
    protected override bool CanChooseFirst => Player.Gold >= 15;
    protected override bool CanChooseSecond => Player.Gold >= 26;
    protected override IHoverTip[] SecondTips => ModelDb.Potion<GlowwaterPotion>().HoverTips.ToArray();
    public override List<(string, string)> Localization =>
    [
        .. base.Localization,
        ("pages.INITIAL.options.DIVE.title", "下井捞钱"),
        ("pages.INITIAL.options.DIVE.description", "失去[gold]7点生命值[/gold]。获得[gold]{WellGold}金币[/gold]。"),
        ("pages.DIVE.description", "你拉出了钱袋。爬上来时，井绳勒得手掌发疼，你坐在井沿上缓了好一会儿。")
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        var options = base.GenerateInitialOptions().ToList();
        options.Insert(2, Choice("DIVE", Player.Creature.CurrentHp > 7 ? Dive : null));
        return options;
    }

    protected override async Task<bool> TakeFirst()
    {
        await Pay(15);
        await CreatureCmd.Heal(Player.Creature, 8);
        return true;
    }
    protected override async Task TakeSecond()
    {
        await Pay(26);
        await VillageEventPotions.Give<GlowwaterPotion>(Player);
    }

    private async Task Dive()
    {
        await Damage(7);
        await PlayerCmd.GainGold(DynamicVars["WellGold"].IntValue, Player);
        SetEventFinished(PageDescription("DIVE"));
    }
}

public sealed class VillageBeekeeper : VillageThreeChoiceEvent
{
    private const int WorkReward = 135;
    protected override string SceneTitle => "采蜜人";
    protected override string Portrait => "beekeeper";
    protected override string Story => "树荫下摆着几排蜂箱。采蜜人一手压着箱盖，一手往空瓶里灌蜜。\n\n“这蜜提神。”她指了指还在响的蜂箱，“要是肯帮我搬几个，我也付工钱。”";
    protected override string FirstTitle => "买提神蜜";
    protected override string FirstDescription => "失去[gold]35金币[/gold]。获得1瓶[gold]能量药水[/gold]。";
    protected override string SecondTitle => "帮忙搬蜂箱";
    protected override string SecondDescription => $"获得[gold]{WorkReward}金币[/gold]。将1张[gold]受伤[/gold]加入你的牌组。";
    protected override string FirstEnding => "采蜜人塞紧瓶口，擦掉瓶壁上的蜜，叮嘱你带到需要提神的时候再喝。";
    protected override string SecondEnding => "最后一只蜂箱落了地。她付清工钱，又从你手背上拔掉了几根蜂刺。";
    protected override string LeaveEnding => "你走出树荫，等蜂鸣远了才加快脚步。";
    protected override IHoverTip[] FirstTips => ModelDb.Potion<EnergyPotion>().HoverTips.ToArray();
    protected override IHoverTip[] SecondTips => [.. HoverTipFactory.FromCardWithCardHoverTips<Injury>()];
    protected override bool CanChooseFirst => Player.Gold >= 35;
    protected override async Task<bool> TakeFirst()
    {
        await Pay(35);
        await VillageEventPotions.Give<EnergyPotion>(Player);
        return true;
    }
    protected override async Task TakeSecond()
    {
        await PlayerCmd.GainGold(WorkReward, Player);
        await AddInjury();
    }
    protected override string ThirdTitle => "买一块蜂蜡";
    protected override string ThirdDescription => "失去[gold]15金币[/gold]。获得1瓶[gold]格挡药水[/gold]。";
    protected override string ThirdEnding => "她把蜂蜡化开，倒进瓶里。冷却后的药液在瓶壁上凝成一层硬壳。";
    protected override bool CanChooseThird => Player.Gold >= 15;
    protected override IHoverTip[] ThirdTips => ModelDb.Potion<BlockPotion>().HoverTips.ToArray();

    protected override async Task TakeThird()
    {
        await Pay(15);
        await VillageEventPotions.Give<BlockPotion>(Player);
    }

}

public sealed class VillageGranary : VillageThreeChoiceEvent
{
    private const int StolenGold = 145;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Wages",0)];
    public override void CalculateVars()
    {
        if (DynamicVars["Wages"].IntValue==0) DynamicVars["Wages"].BaseValue=Rng.NextInt(18,32);
    }
    protected override string SceneTitle => "旧粮仓";
    protected override string Portrait => "granary";
    protected override string Story => "粮仓里只剩几个半空的麻袋。老人弯腰拖着其中一袋，没看见钱从围裙口袋里滑了出来。\n\n门旁钉着一块木牌，说村里正凑钱补粮。";
    protected override string FirstTitle => "捡走钱币";
    protected override string FirstDescription => $"获得[gold]{StolenGold}金币[/gold]。将1张[gold]羞耻[/gold]加入你的牌组。";
    protected override string SecondTitle => "资助买粮";
    protected override string SecondDescription => "失去[gold]30金币[/gold]。获得[gold]4点最大生命值[/gold]。";
    protected override string FirstEnding => "你捡起地上的钱。出门时，身后传来老人翻找口袋的窸窣声。";
    protected override string SecondEnding => "老人收下钱，请你吃了碗热粥。他把买粮的钱单独包好，放进了上锁的木箱。";
    protected override string LeaveEnding => "你把门边倒着的木凳扶正，沿着粮仓外的小路离开。";
    protected override IHoverTip[] FirstTips => [.. HoverTipFactory.FromCardWithCardHoverTips<Shame>()];
    protected override bool CanChooseSecond => Player.Gold >= 30;
    protected override async Task<bool> TakeFirst()
    {
        await PlayerCmd.GainGold(StolenGold, Player);
        await CardPileCmd.AddCursesToDeck([ModelDb.Card<Shame>()], Player);
        return true;
    }
    protected override async Task TakeSecond()
    {
        await Pay(30);
        await CreatureCmd.GainMaxHp(Player.Creature, 4);
    }
    protected override string ThirdTitle => "帮老人搬粮";
    protected override string ThirdDescription => "获得[gold]{Wages}金币[/gold]。下场战斗开始时失去[red]1点力量[/red]。";
    protected override string ThirdEnding => "你把所有麻袋都搬上木架，又把钱还给老人。他从围裙口袋里数出几枚工钱。你筋疲力尽，心里却很满足。";

    protected override async Task TakeThird()
    {
        await PlayerCmd.GainGold(DynamicVars["Wages"].IntValue, Player);
        VillageAftermath.For(Player).Fatigue++;
    }

}

public sealed class VillageRoadsideShrine : VillageThreeChoiceEvent
{
    private const int RemovalHpCost = 15;
    protected override string SceneTitle => "路边神龛";
    protected override string Portrait => "shrine";
    protected override string Story => "岔路口立着一座矮石龛，供盘上压着一卷红绳。有人在石壁上刻下几行字，教旅人把放不下的东西缚在绳上。\n\n旁边还挂着用油纸包好的药膏。";
    protected override string FirstTitle => "留下牵挂";
    protected override string FirstDescription => $"失去[gold]{RemovalHpCost}点生命值[/gold]。从牌组中移除1张牌。";
    protected override string SecondTitle => "求一份药膏";
    protected override string SecondDescription => "失去[gold]41金币[/gold]。回复[gold]18点生命值[/gold]。";
    protected override string FirstEnding => "你把选出的牌系上红绳，在指尖划开一道小口。你转身时，供盘上只剩一截解开的绳子。";
    protected override string SecondEnding => "你在供盘里放下金币，用药膏包好伤口。随着你走远，疼痛也一点点退了。";
    protected override string LeaveEnding => "你避开供盘旁的泥水，把歪倒的油灯扶回原位。";
    protected override bool CanChooseFirst => Player.Creature.CurrentHp > RemovalHpCost && Deck.Any(card => card.IsRemovable);
    protected override bool CanChooseSecond => Player.Gold >= 41;
    protected override async Task<bool> TakeFirst()
    {
        var card = (await CardSelectCmd.FromDeckForRemoval(Player, ChooseCard)).SingleOrDefault();
        if (card == null)
            return false;
        await Damage(RemovalHpCost);
        await CardPileCmd.RemoveFromDeck(card);
        return true;
    }
    protected override async Task TakeSecond()
    {
        await Pay(41);
        await CreatureCmd.Heal(Player.Creature, 18);
    }
    protected override string ThirdTitle => "为红绳打结";
    protected override string ThirdDescription => "失去[gold]25金币[/gold]。随机升级牌组中的1张牌。";
    protected override string ThirdEnding => "你学着石壁上的图样打好绳结。绳子一收紧，背包里便传来一声轻响。";
    protected override bool CanChooseThird => Player.Gold >= 25 && Deck.Any(card => card.IsUpgradable);

    protected override async Task TakeThird()
    {
        await Pay(25);
        var cards = Deck.Where(card => card.IsUpgradable).ToArray();
        CardCmd.Upgrade(cards[Rng.NextInt(cards.Length)]);
    }

}
