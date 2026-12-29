using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace VillageAct;

public sealed class VillagePotatoEaters : CustomEventModel
{
    public VillagePotatoEaters() : base(false) { }
    public override string CustomInitialPortraitPath => VillageArt.Portrait("potato_eaters");

    public override List<(string, string)> Localization =>
    [
        ("title", "吃土豆的人"),
        ("pages.INITIAL.description", "一盏油灯照着低矮的屋子。几个人围在桌边，把刚出锅的土豆掰开，蘸着盐吃。\n\n靠门的村民挪出一把椅子。炉边还放着一整篮没人照看的土豆。"),
        ("pages.INITIAL.options.BUY.title", "买土豆"),
        ("pages.INITIAL.options.BUY.description", "失去[gold]25金币[/gold]。获得[gold]4点最大生命值[/gold]。"),
        ("pages.INITIAL.options.STEAL.title", "偷土豆"),
        ("pages.INITIAL.options.STEAL.description", "获得[gold]15点最大生命值[/gold]。将1张[gold]羞耻[/gold]加入你的牌组。"),
        ("pages.INITIAL.options.SUPPER.title", "坐下吃饭"),
        ("pages.INITIAL.options.SUPPER.description", "回复[gold]10点生命值[/gold]。"),
        ("pages.BUY.description", "最小的土豆格外甜。你吃完一盘，他们把盐碟往你这边推了推。"),
        ("pages.STEAL.description", "你趁大家低头时提走那篮土豆。跨过门槛，有人从背后问你要不要带点盐。"),
        ("pages.SUPPER.description", "你坐到靠门的位置。每个人都从盘子里分了半个土豆给你，直到你的盘子也堆得满满当当。"),
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        Owner!.Gold >= 25 ? Option(Buy) : LockedOption("BUY"),
        Option(Steal, HoverTipFactory.FromCardWithCardHoverTips<Shame>()),
        Option(Supper)
    ];

    private async Task Buy()
    {
        var player = Owner!;
        await PlayerCmd.LoseGold(25, player);
        await CreatureCmd.GainMaxHp(player.Creature, 4);
        SetEventFinished(PageDescription("BUY"));
    }

    private async Task Steal()
    {
        var player = Owner!;
        await CardPileCmd.AddCursesToDeck([ModelDb.Card<Shame>()], player);
        await CreatureCmd.GainMaxHp(player.Creature, 15);
        SetEventFinished(PageDescription("STEAL"));
    }

    private async Task Supper()
    {
        await CreatureCmd.Heal(Owner!.Creature, 10);
        SetEventFinished(PageDescription("SUPPER"));
    }
}
