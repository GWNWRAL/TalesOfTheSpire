using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Rewards;


namespace VillageAct;

public sealed class VillageGoldenAxe : VillageThreeChoiceEvent
{
    protected override string SceneTitle => "河底的金斧";
    protected override string Portrait => "golden_axe";
    protected override string Story => "你替樵夫劈柴，手上一滑，斧子飞进了深潭。\n\n水面泛起三圈涟漪。金斧刻着一棵树，银斧上嵌着一弯月亮。最右边的铁斧缺了个口，柄上还缠着你刚系的红布。\n\n“你掉的是哪一把？”水底有人问。";
    protected override string FirstTitle => "指向金斧";
    protected override string FirstDescription => "将1张[gold]金斧+[/gold]和1张[gold]羞耻[/gold]加入你的牌组。";
    protected override string SecondTitle => "指向银斧";
    protected override string SecondDescription => "失去[red]4点生命值[/red]。随机升级牌组中的1张[gold]攻击牌[/gold]。";
    protected override string ThirdTitle => "指向铁斧";
    protected override string ThirdDescription => "获得1张[gold]无休手斧[/gold]。";
    protected override string FirstEnding => "金斧沉甸甸地落进你手里。\n\n“好漂亮的斧子。”樵夫说，“你系在柄上的那块红布呢？”\n\n你低头擦着斧刃，擦了很久。";
    protected override string SecondEnding => "你伸手去摘那弯月亮，掌心一凉。血珠顺着银刃滚进潭里。\n\n银斧化作一道月光，掠过你的兵器。落下的一片树叶碰了碰刃口，无声地分成两半。";
    protected override string ThirdEnding => "你一把攥住那截红布。水底的人轻轻笑了。\n\n上岸后，你刚把铁斧搁在树桩上，它就自己跳起来，劈开了下一根柴。";
    protected override string LeaveEnding => "你没作声。三把斧子慢慢沉了下去，只剩一截红布顺水漂来。";
    protected override IHoverTip[] FirstTips => [.. HoverTipFactory.FromCardWithCardHoverTips<GoldAxe>(upgrade: true), .. HoverTipFactory.FromCardWithCardHoverTips<Shame>()];
    protected override IHoverTip[] ThirdTips => [.. HoverTipFactory.FromCardWithCardHoverTips<ThrummingHatchet>()];
    private static bool CanSharpen(CardModel card) => card.Type == CardType.Attack && card.IsUpgradable;
    protected override bool CanChooseSecond => Player.Creature.CurrentHp > 4 && Deck.Any(CanSharpen);

    protected override async Task<bool> TakeFirst()
    {
        var axe = Player.RunState.CreateCard<GoldAxe>(Player);
        CardCmd.Upgrade(axe);
        await CardPileCmd.AddCursesToDeck([ModelDb.Card<Shame>()], Player);
        CardCmd.PreviewCardPileAdd([await CardPileCmd.Add(axe, PileType.Deck)], 2f);
        return true;
    }

    protected override async Task TakeSecond()
    {
        var card = Rng.NextItem(Deck.Where(CanSharpen).ToArray())!;
        await Damage(4);
        CardCmd.Upgrade(card);
    }

    protected override async Task TakeThird()
    {
        var hatchet = Player.RunState.CreateCard<ThrummingHatchet>(Player);
        CardCmd.PreviewCardPileAdd([await CardPileCmd.Add(hatchet, PileType.Deck)], 2f);
    }
}

public sealed class VillageStoneSoup : VillageThreeChoiceEvent
{
    protected override string SceneTitle => "石头汤";
    protected override string Portrait => "stone_soup";
    protected override string Story => "一个旅人蹲在村口，拿勺子搅着一锅沸水。锅底有块圆石头，碰着锅沿，叮当直响。\n\n“好汤。要是有颗洋葱就更好了。”\n\n一扇窗开了。接着又开了一扇。等你走到锅边，旅人已经在问谁家还有腌肉。";
    protected override string FirstTitle => "买一块腌肉";
    protected override string FirstDescription => "失去[gold]35金币[/gold]。增加[gold]5点最大生命值[/gold]。";
    protected override string SecondTitle => "帮忙添柴";
    protected override string SecondDescription => "回复[gold]10点生命值[/gold]。";
    protected override string FirstEnding => "你捞出石头，把肉切成小块。大家吃完了，旅人把剩下的半锅汤装进你的水囊。";
    protected override string SecondEnding => "你把最后一根柴塞进炉膛。一个孩子给你盛了满满一碗，特地从锅底捞出了那颗洋葱。";
    protected override string LeaveEnding => "你走出村子时，身后有人喊着要往锅里添一把盐。";
    protected override bool CanChooseFirst => Player.Gold >= 35;

    protected override async Task<bool> TakeFirst()
    {
        await Pay(35);
        await CreatureCmd.GainMaxHp(Player.Creature, 5);
        return true;
    }

    protected override Task TakeSecond() => CreatureCmd.Heal(Player.Creature, 10);
    protected override string ThirdTitle => "装一瓶浓汤";
    protected override string ThirdDescription => "失去[gold]18金币[/gold]。获得1瓶[gold]石头浓汤[/gold]。";
    protected override string ThirdEnding => "旅人把锅底最浓的汤舀进陶瓶，连那块圆石头也系在瓶口。下次你也能用它煮上一锅。";
    protected override bool CanChooseThird => Player.Gold >= 18;
    protected override IHoverTip[] ThirdTips => ModelDb.Potion<VillageStoneBroth>().HoverTips.ToArray();

    protected override async Task TakeThird()
    {
        await Pay(18);
        await VillageEventPotions.Give<VillageStoneBroth>(Player);
    }

    public override List<(string, string)> Localization =>
    [
        .. base.Localization,
        ("pages.INITIAL.options.STONE.title", "买下石头"),
        ("pages.INITIAL.options.STONE.description", "失去[gold]126金币[/gold]。获得[gold]意外光滑的石头[/gold]。"),
        ("pages.STONE.description", "你捞出石头，付了钱。它在你掌心滴着水，光滑得像一块琥珀。")
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
        [.. base.GenerateInitialOptions().Take(3), Choice("STONE",
            Player.Gold >= 126 && Player.Relics.All(relic => relic is not OddlySmoothStone) ? BuyStone : null,
            [.. HoverTipFactory.FromRelic<OddlySmoothStone>()])];

    private async Task BuyStone()
    {
        await Pay(126);
        await RelicCmd.Obtain<OddlySmoothStone>(Player);
        SetEventFinished(PageDescription("STONE"));
    }
}

public sealed class VillagePiper : VillageThreeChoiceEvent
{
    protected override string SceneTitle => "哈默尔恩的笛声";
    protected override string Portrait => "piper";
    protected override string Story => "一队老鼠从磨坊里跑出来，排成一列，跟在吹笛人身后。\n\n你背包里也有东西跟着曲子动了起来。";
    protected override string FirstTitle => "请他吹笛";
    protected override string FirstDescription => "失去[gold]50金币[/gold]。从你的牌组中移除1张诅咒牌。";
    protected override string SecondTitle => "倾听笛声";
    protected override string SecondDescription => "随机移除牌组中的1张牌。";
    protected override string FirstEnding => "笛声一响，背包的搭扣弹开了。你看着那张牌跟在最后一只老鼠身后，消失在桥洞里。";
    protected override string SecondEnding => "你听笛声入了迷，不知不觉间，《{LostCard}》从你的背包中悄悄溜走了。";
    protected override string LeaveEnding => "你扣紧背包。直到笛声远去，里面的动静才停下来。";
    protected override bool CanChooseFirst => Player.Gold >= 50 && Deck.Any(IsCurse);
    private static bool IsCurse(CardModel card) => card.Type == CardType.Curse && card.IsRemovable;

    protected override async Task<bool> TakeFirst()
    {
        var card = (await CardSelectCmd.FromDeckForRemoval(Player, ChooseCard, IsCurse)).SingleOrDefault();
        if (card == null)
            return false;
        await Pay(50);
        await CardPileCmd.RemoveFromDeck(card);
        return true;
    }

    protected override bool CanChooseSecond => Deck.Any(card => card.IsRemovable);
    protected override Task TakeSecond()
    {
        var removable = Deck.Where(card => card.IsRemovable).ToArray();
        var removed = removable[Rng.NextInt(removable.Length)];
        _lostCard = removed.Title;
        return CardPileCmd.RemoveFromDeck(removed);
    }
    private string _lostCard = "";
    protected override MegaCrit.Sts2.Core.Localization.LocString SecondResult()
    {
        var result = base.SecondResult();
        result.Add("LostCard",_lostCard);
        return result;
    }
    protected override string ThirdTitle => "买下引鼠笛";
    protected override string ThirdDescription => "失去[gold]85金币[/gold]。获得[gold]引鼠笛[/gold]。";
    protected override string ThirdEnding => "吹笛人示范了两个音。第一个音叫醒老鼠，第二个音叫它们跟上来。你试了试，背包里有张牌探出了头。";
    protected override bool CanChooseThird => Player.Gold >= 85 && Player.Relics.All(relic => relic is not VillageRatFlute);
    protected override IHoverTip[] ThirdTips => [.. HoverTipFactory.FromRelic<VillageRatFlute>()];

    protected override async Task TakeThird()
    {
        await Pay(85);
        await RelicCmd.Obtain<VillageRatFlute>(Player);
    }
}

public sealed class VillageCyclops : VillageThreeChoiceEvent
{
    public override bool IsShared => true;
    protected override string SceneTitle => "无人";
    protected override string Portrait => "cyclops";
    protected override string Story => "你在山洞里躲了一夜。天亮时，独眼巨人挪开洞口的巨石，坐下来摸着每只出洞的羊背。\n\n一只公羊从你身旁经过。它肚皮底下藏着个人。\n\n“快跟上！”那人低声说，“要是他问谁干的，就说是无人。”";
    protected override string FirstTitle => "抓住羊毛";
    protected override string FirstDescription => "失去[gold]8点生命值[/gold]。获得[gold]50金币[/gold]。";
    protected override string SecondTitle => "混进羊群";
    protected override string SecondDescription => "回复[gold]5点生命值[/gold]。";
    protected override string FirstEnding => "你抱紧公羊，后背擦过一路碎石。到了山脚，你才发现羊毛里缠着一只钱袋。";
    protected override string SecondEnding => "你披上羊皮，跟着羊群挤出洞口。山坡上，牧人递给你一碗刚挤的羊奶。";
    protected override string LeaveEnding => "趁巨人低头数羊，你从洞壁的窄缝里钻了出去。";
    protected override bool CanChooseFirst => Player.Creature.CurrentHp > 8;

    protected override async Task<bool> TakeFirst()
    {
        await Damage(8);
        await PlayerCmd.GainGold(50, Player);
        return true;
    }

    protected override Task TakeSecond() => CreatureCmd.Heal(Player.Creature, 5);
    protected override string ThirdTitle => "偷走巨人的酒";
    protected override string ThirdDescription => "失去[gold]5点生命值[/gold]。获得1瓶[gold]自酿酒[/gold]。";
    protected override string ThirdEnding => "你从酒坛里灌满一瓶。巨人听见了水声，伸手一捞，指甲在你背上划出一道长口子。";
    protected override bool CanChooseThird => Player.RunState.Players.All(p => p.Creature.CurrentHp > 5);
    protected override IHoverTip[] ThirdTips => ModelDb.Potion<VillageHomemadeWine>().HoverTips.ToArray();

    protected override async Task TakeThird()
    {
        await Damage(5);
        await VillageEventPotions.Give<VillageHomemadeWine>(Player);
    }

    public override List<(string, string)> Localization =>
    [
        .. base.Localization,
        ("pages.INITIAL.options.FIGHT.title", "迎战独眼巨人"),
        ("pages.INITIAL.options.FIGHT.description", "与独眼巨人战斗。胜利后额外获得2瓶[gold]自酿酒[/gold]和1件普通遗物。")
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
        [.. base.GenerateInitialOptions().Take(3), Choice("FIGHT", Fight, ModelDb.Potion<VillageHomemadeWine>().HoverTips.ToArray())];

    private Task Fight()
    {
        var relic = RelicFactory.PullNextRelicFromFront(Player, RelicRarity.Common).ToMutable();
        EnterCombatWithoutExitingEvent<VillageCyclopsEncounter>(
            [new PotionReward(ModelDb.Potion<VillageHomemadeWine>().ToMutable(), Player),
             new PotionReward(ModelDb.Potion<VillageHomemadeWine>().ToMutable(), Player),
             new RelicReward(relic, Player)], shouldResumeAfterCombat: false);
        return Task.CompletedTask;
    }
}

public sealed class VillageNorthWind : VillageThreeChoiceEvent
{
    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
        base.GenerateInitialOptions().Take(3).ToArray();

    protected override string SceneTitle => "北风与太阳";
    protected override string Portrait => "north_wind";
    protected override string Story => "山路上，北风和太阳正打赌，看谁能让你脱下斗篷。\n\n北风先来。你攥紧领口，迎着风走了几步。风越吹越急，连你腰间的铜钱都在响。\n\n云层后面传来一声轻笑。";
    protected override string FirstTitle => "迎风练习";
    protected override string FirstDescription => "失去[gold]25金币[/gold]。升级牌组中的1张技能牌。";
    protected override string SecondTitle => "脱下斗篷";
    protected override string SecondDescription => "回复[gold]6点生命值[/gold]。";
    protected override string FirstEnding => "你把铜钱抛向空中，练习在风里接住它们。等你能稳稳接住一枚时，已有二十五枚滚下了山坡。";
    protected override string SecondEnding => "阳光落在肩上。你把斗篷铺在草地上，躺下来打了个盹。";
    protected override string LeaveEnding => "你钻进林子，任凭风和太阳在树梢上争个不停。";
    protected override bool CanChooseFirst => Player.Gold >= 25 && Deck.Any(IsSkill);
    private static bool IsSkill(CardModel card) => card.Type == CardType.Skill && card.IsUpgradable;

    protected override async Task<bool> TakeFirst()
    {
        var card = (await CardSelectCmd.FromDeckGeneric(Player, ChooseCard, IsSkill)).SingleOrDefault();
        if (card == null)
            return false;
        await Pay(25);
        CardCmd.Upgrade(card);
        return true;
    }

    protected override Task TakeSecond() => CreatureCmd.Heal(Player.Creature, 6);
    protected override string ThirdTitle => "借北风一用";
    protected override string ThirdDescription => "失去[gold]25金币[/gold]。将1张[gold]北风骤起[/gold]加入你的牌组。";
    protected override string ThirdEnding => "你把一把金币抛上半空，北风将它们卷入云层。你将斗篷一抖，风声就从衣褶里钻了出来。";
    protected override bool CanChooseThird => Player.Gold >= 25;
    protected override IHoverTip[] ThirdTips => [.. HoverTipFactory.FromCardWithCardHoverTips<VillageGust>()];

    protected override async Task TakeThird()
    {
        await Pay(25);
        var card = Player.RunState.CreateCard<VillageGust>(Player);
        CardCmd.PreviewCardPileAdd([await CardPileCmd.Add(card, PileType.Deck)], 2f);
    }
}

