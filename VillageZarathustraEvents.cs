using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace VillageAct;

public sealed class VillageRopeDancer : VillageThreeChoiceEvent
{
    protected override string SceneTitle => "走索人";
    protected override string Portrait => "rope_dancer";
    protected override string Story => "两座钟楼之间拉着一根绳索。走索人走到一半，身后的小门忽然开了。一个戴着尖帽的小丑追上来，纵身从她头顶跃过。\n\n绳索猛地一颤，走索人脚下一滑。人群四散，只有你还站在走索人下方。";
    protected override string FirstTitle => "接住她";
    protected override string FirstDescription => "失去[gold]15点生命值[/gold]。从你的牌组中移除1张牌。";
    protected override string SecondTitle => "抢先拉开篷布";
    protected override string SecondDescription => "失去[gold]3点生命值[/gold]。获得[gold]21金币[/gold]。";
    protected override string FirstEnding => "你和她一起摔进了卖布人的摊子。走索人缓过气来，指指你散落一地的牌。\n\n“我第一次上绳时，师父就让我把最碍事的东西丢下去。”";
    protected override string SecondEnding => "几双手赶来帮你撑住篷布。走索人落在布中央，弹起半人高。摊主把今天的第一笔生意分给了你。";
    protected override string LeaveEnding => "你退进钟楼。隔着厚重的木门，你听见了第二声闷响。";
    protected override bool CanChooseFirst => Player.Creature.CurrentHp > 15 && Deck.Any(card => card.IsRemovable);

    protected override async Task<bool> TakeFirst()
    {
        var card = (await CardSelectCmd.FromDeckForRemoval(Player, ChooseCard)).SingleOrDefault();
        if (card == null)
            return false;
        await Damage(15);
        await CardPileCmd.RemoveFromDeck(card);
        return true;
    }

    protected override bool CanChooseSecond => Player.Creature.CurrentHp > 3;
    protected override async Task TakeSecond()
    {
        await Damage(3);
        await PlayerCmd.GainGold(21, Player);
    }
    protected override string ThirdTitle => "向她学艺";
    protected override string ThirdDescription => "失去[gold]45金币[/gold]。将1张[gold]走钢索[/gold]加入你的牌组。";
    protected override string ThirdEnding => "你在绳下张开双臂，走索人落在你肩上。等她能站稳了，便教你在两张长凳间走完第一趟。";
    protected override bool CanChooseThird => Player.Gold >= 45;
    protected override IHoverTip[] ThirdTips => [.. HoverTipFactory.FromCardWithCardHoverTips<VillageTightrope>()];

    protected override async Task TakeThird()
    {
        await Pay(45);
        var card = Player.RunState.CreateCard<VillageTightrope>(Player);
        CardCmd.PreviewCardPileAdd([await CardPileCmd.Add(card, PileType.Deck)], 2f);
    }

}

public sealed class VillageShepherd : VillageThreeChoiceEvent
{
    public override bool IsShared => true;
    protected override string SceneTitle => "牧羊人与蛇";
    protected override string Portrait => "shepherd";
    protected override string Story => "山坡上传来一阵干呕声。一个年轻的牧羊人倒在草地上，嘴里垂着一条黑蛇。\n\n你抓住蛇尾往外拉。蛇纹丝不动，牧羊人的脸却涨得发紫。\n\n“咬！”你冲他喊道。";
    protected override string FirstTitle => "握紧蛇尾";
    protected override string FirstDescription => "失去[gold]6点生命值[/gold]。升级牌组中的1张牌。";
    protected override string SecondTitle => "松手";
    protected override string SecondDescription => "回复[gold]5点生命值[/gold]。";
    protected override string FirstEnding => "蛇身缠上你的手腕。你咬牙攥紧，直到牧羊人一口咬断蛇头。\n\n他站起来，放声大笑。你低头看着手里的牌，忽然也想试试刚才那股狠劲。";
    protected override string SecondEnding => "你松开手。牧羊人咬断蛇头，把它吐在草里。\n\n他笑得直不起腰。你们坐在山坡上，分着喝完了他带来的羊奶。";
    protected override string LeaveEnding => "你沿着山路往下走。身后传来一阵大笑，惊得羊群四散。";
    protected override bool CanChooseFirst => Player.Creature.CurrentHp > 6 && Deck.Any(card => card.IsUpgradable);

    protected override async Task<bool> TakeFirst()
    {
        var card = (await CardSelectCmd.FromDeckForUpgrade(Player, ChooseCard)).SingleOrDefault();
        if (card == null)
            return false;
        await Damage(6);
        CardCmd.Upgrade(card);
        return true;
    }

    protected override Task TakeSecond() => CreatureCmd.Heal(Player.Creature, 5);
    protected override string ThirdTitle => "讨一瓶药酒";
    protected override string ThirdDescription => "失去[gold]15金币[/gold]。获得1瓶[gold]牧羊人的药酒[/gold]。";
    protected override string ThirdEnding => "牧羊人咬断蛇头，笑着拍了拍腰间的酒壶。你才发现他把草药和蛇蜕一起泡在酒里。";
    protected override bool CanChooseThird => Player.Gold >= 15;
    protected override IHoverTip[] ThirdTips => ModelDb.Potion<VillageShepherdTonic>().HoverTips.ToArray();

    protected override async Task TakeThird()
    {
        await Pay(15);
        await VillageEventPotions.Give<VillageShepherdTonic>(Player);
    }

    public override List<(string, string)> Localization =>
    [
        .. base.Localization,
        ("pages.INITIAL.options.FIGHT.title", "拔出蛇"),
        ("pages.INITIAL.options.FIGHT.description", "与毒蛇战斗。胜利后额外获得[gold]15金币[/gold]和1瓶[gold]牧羊人的药酒[/gold]。")
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
        [.. base.GenerateInitialOptions().Take(3), Choice("FIGHT", Fight, ModelDb.Potion<VillageShepherdTonic>().HoverTips.ToArray())];

    private Task Fight()
    {
        EnterCombatWithoutExitingEvent<VillageLoneSnake>(
            [new GoldReward(15, Player), new PotionReward(ModelDb.Potion<VillageShepherdTonic>().ToMutable(), Player)],
            shouldResumeAfterCombat: false);
        return Task.CompletedTask;
    }
}

public sealed class VillageDonkeyFestival : VillageThreeChoiceEvent
{
    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
        base.GenerateInitialOptions().Take(3).ToArray();

    protected override string SceneTitle => "驴子节";
    protected override string Portrait => "donkey_festival";
    protected override string Story => "山洞里点着一排蜡烛。几个衣着考究的人跪在一头驴子面前，轮流向它请教。\n\n“我们该把钱都交给这位旅人吗？”\n\n驴子叫了一声。众人郑重地点头，把钱袋递到你面前。\n\n“你也听见它说‘是’了吧？”";
    protected override string FirstTitle => "点头";
    protected override string FirstDescription => "获得[gold]174金币[/gold]。将1张[gold]凡庸[/gold]加入你的牌组。";
    protected override string SecondTitle => "问它要不要吃草";
    protected override string SecondDescription => "回复[gold]5点生命值[/gold]。";
    protected override string FirstEnding => "你接过钱袋。身后有人问驴子，你是不是个骗子。\n\n它又叫了一声。";
    protected override string SecondEnding => "驴子叫了一声。你把一捆干草递到它嘴边，自己也从桌上拿了块面包。\n\n第一个笑出声的是刚才递钱袋的人。";
    protected override string LeaveEnding => "你走出山洞。驴子还在回答问题。";
    protected override IHoverTip[] FirstTips => [.. HoverTipFactory.FromCardWithCardHoverTips<Normality>()];

    protected override async Task<bool> TakeFirst()
    {
        await PlayerCmd.GainGold(174, Player);
        await CardPileCmd.AddCursesToDeck([ModelDb.Card<Normality>()], Player);
        return true;
    }

    protected override Task TakeSecond() => CreatureCmd.Heal(Player.Creature, 5);
    protected override string ThirdTitle => "买下驴铃";
    protected override string ThirdDescription => "失去[gold]85金币[/gold]。获得[gold]驴铃[/gold]。";
    protected override string ThirdEnding => "“我能买下这只铃铛吗？”驴子叫了一声。你付了钱，解下铃铛。此后每逢它响，众人都要点一次头。";
    protected override bool CanChooseThird => Player.Gold >= 85 && Player.Relics.All(relic => relic is not VillageDonkeyBell);
    protected override IHoverTip[] ThirdTips => [.. HoverTipFactory.FromRelic<VillageDonkeyBell>()];

    protected override async Task TakeThird()
    {
        await Pay(85);
        await RelicCmd.Obtain<VillageDonkeyBell>(Player);
    }

}

