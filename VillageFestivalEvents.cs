using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;

namespace VillageAct;

public abstract class VillageTorchEvent : VillageEvent
{
    protected async Task TakeTorches(int count)
    {
        var cards = Enumerable.Range(0, count).Select(_ => Player.RunState.CreateCard<VillageTorch>(Player)).ToArray();
        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(cards, PileType.Deck), 1.5f);
        SetEventFinished(PageDescription(count == 1 ? "TORCH" : "BUNDLE"));
    }
}

public sealed class VillageRanger : VillageTorchEvent
{
    public override string CustomInitialPortraitPath => VillageArt.Portrait("ranger");
    public override List<(string, string)> Localization =>
    [
        ("title", "巡山人"),
        ("pages.INITIAL.description", "山路上，一点火光停在岔路口。披着绿斗篷的老人正往树上刻一道箭头。\n\n山下传来鼓声。他停刀听了一会儿。\n\n“火把节开场了。等最后一个赶路的过去，我也该回家了。”"),
        ("pages.INITIAL.options.TORCH.title", "讨要火把"),
        ("pages.INITIAL.options.TORCH.description", "获得1张[gold]火把[/gold]。"),
        ("pages.TORCH.description", "老人从背囊里抽出一支火把，凑到自己的火上。\n\n“过了石桥再往左拐。要是看见第二座桥，就回来找我。”"),
        ("pages.INITIAL.options.WATCH.title", "替他值夜"),
        ("pages.INITIAL.options.WATCH.description", "失去[red]5点生命值[/red]。获得[gold]40金币[/gold]。"),
        ("pages.WATCH.description", "老人把工钱塞进你手里，下山的脚步比鼓点还快。\n\n天亮时，你总算知道他为什么穿着那么厚的斗篷了。"),
        ("pages.INITIAL.options.LEAVE.title", "问个路"),
        ("pages.INITIAL.options.LEAVE.description", "离开。"),
        ("pages.LEAVE.description", "“跟着鼓声走。”\n\n你走出老远，听见他在身后喊：“那边是回声！”"),
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        Choice("TORCH", ()=>TakeTorches(1), [.. HoverTipFactory.FromCardWithCardHoverTips<VillageTorch>()]),
        Choice("WATCH", Watch),
        Choice("LEAVE", Leave),
    ];

    private async Task Watch()
    {
        await Damage(5);
        await PlayerCmd.GainGold(40, Player);
        SetEventFinished(PageDescription("WATCH"));
    }
}

public sealed class VillageTorchFestival : VillageTorchEvent
{
    public override string CustomInitialPortraitPath => VillageArt.Portrait("festival");
    public override List<(string, string)> Localization =>
    [
        ("title", "火把节"),
        ("pages.INITIAL.description", "每当山路上亮起一点火光，广场上的人就举起火把，齐声欢呼。\n\n“在等谁？”你问。\n\n“谁都等。”戴花冠的姑娘往旁边挪了挪，给你腾出个位置。"),
        ("pages.INITIAL.options.TORCH.title", "接过火把"),
        ("pages.INITIAL.options.TORCH.description", "获得1张[gold]火把[/gold]。"),
        ("pages.TORCH.description", "你把火把举过头顶。山坡上，那点小小的火光也跟着晃了两下。"),
        ("pages.INITIAL.options.BUNDLE.title", "抱走一捆"),
        ("pages.INITIAL.options.BUNDLE.description", "获得3张[gold]火把[/gold]。"),
        ("pages.BUNDLE.description", "“一支照脚下，一支照前头。”\n\n你问第三支怎么算。姑娘笑了。“留给下一个问路的呀。”"),
        ("pages.INITIAL.options.REST.title", "围炉歇脚"),
        ("pages.INITIAL.options.REST.description", "回复[green]4点生命值[/green]。"),
        ("pages.REST.description", "有人把一只烤得裂了皮的土豆递给你。等它凉到能入口，你的靴子也烤干了。"),
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        Choice("TORCH", ()=>TakeTorches(1), [.. HoverTipFactory.FromCardWithCardHoverTips<VillageTorch>()]),
        Choice("BUNDLE", ()=>TakeTorches(3), [.. HoverTipFactory.FromCardWithCardHoverTips<VillageTorch>()]),
        Choice("REST", Rest),
    ];

    private async Task Rest()
    {
        await CreatureCmd.Heal(Player.Creature, 4);
        SetEventFinished(PageDescription("REST"));
    }
}

public sealed class VillageArmory : VillageEvent
{
    public override string CustomInitialPortraitPath => VillageArt.Portrait("armory");
    public override List<(string, string)> Localization =>
    [
        ("title", "武器库"),
        ("pages.INITIAL.description", "武器库的门虚掩着。看守在门上钉了张字条。\n\n“去广场听一曲。守夜的，自己挑一件。”\n\n左边的架子上摆着村里收缴的战利品。右边架子上那件东西，倒像是哪个异乡人留下的。门外的鼓声越来越快。"),
        ("pages.INITIAL.options.LOCAL.title", "取走{A}"),
        ("pages.INITIAL.options.LOCAL.description", "获得[gold]{A}[/gold]。"),
        ("pages.LOCAL.description", "你刚把战利品收好，身后的木架便吱呀响了一声。你赶紧扶住它，直到曲子奏完。"),
        ("pages.INITIAL.options.FOREIGN.title", "取走{B}"),
        ("pages.INITIAL.options.FOREIGN.description", "获得[gold]{B}[/gold]。"),
        ("pages.FOREIGN.description", "标签上写满了你不认识的字。好在背面还画了几幅小人，教你怎么用它。"),
        ("pages.INITIAL.options.BOTH.title", "手快全拿"),
        ("pages.INITIAL.options.BOTH.description", "获得[gold]{A}[/gold]和[gold]{B}[/gold]。"),
        ("pages.BOTH.description", "一手一件，刚好赶上最后一声鼓响。\n\n身后传来看守的声音。“好！再来一曲！”"),
        ("pages.INITIAL.options.LEAVE.title", "离开"),
        ("pages.INITIAL.options.LEAVE.description", "什么也不拿。"),
        ("pages.LEAVE.description", "你随手把门带上。风一吹，它又开了。难怪看守只敢去听一曲。"),
    ];

    private CardModel? _local, _foreign;

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        var local = _local ??= Rng.NextItem(VillageLootLibrary.Drops)!;
        var foreign = _foreign ??= Rng.NextItem(ModelDb.AllCharacters
            .Where(c => c.Id != Player.Character.Id && c.CardPool.Id != Player.Character.CardPool.Id)
            .SelectMany(c => c.CardPool.GetUnlockedCards(Player.UnlockState, Player.RunState.CardMultiplayerConstraint))
            .Where(c => c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare)
            .DistinctBy(c => c.Id).OrderBy(c => c.Id.Entry, StringComparer.Ordinal).ToArray())!;

        EventOption Offer(string key, params CardModel[] cards)
        {
            string prefix = $"{Id.Entry}.pages.INITIAL.options.{key}";
            var title = L10NLookup(prefix + ".title");
            var description = L10NLookup(prefix + ".description");
            foreach (var text in new[] { title, description })
            {
                text.Add("A", local.Title);
                text.Add("B", foreign.Title);
            }
            return new EventOption(this, () => Take(key, cards), title, description, prefix,
                [.. cards.Select(c => HoverTipFactory.FromCard(c))]);
        }

        return [Offer("LOCAL", local), Offer("FOREIGN", foreign), Offer("BOTH", local, foreign), Choice("LEAVE", Leave)];
    }

    private async Task Take(string key, CardModel[] choices)
    {
        var cards = choices.Select(c => Player.RunState.CreateCard(c, Player)).ToArray();
        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(cards, PileType.Deck), 1.5f);
        SetEventFinished(PageDescription(key));
    }
}
