using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Relics;

namespace VillageAct;

public sealed class VillageJuniper : VillageEvent
{
    private const int SongMaxHp = 3;
    private const int SongHeal = 18;
    private RelicModel? _offering;
    public override string CustomInitialPortraitPath => VillageArt.Portrait("juniper");
    protected override IEnumerable<DynamicVar> CanonicalVars => [new StringVar("Offering", "")];

    public override List<(string, string)> Localization =>
    [
        ("title", "杜松树"),
        ("pages.INITIAL.description", "枝头有一只奇怪的鸟唱着：\n\n[gold]我的母亲砍下了我的头，\n我的父亲吃掉了我的肉，\n我的妹妹埋好我的遗骨，\n在那高大的杜松树下。[/gold]\n\n[shake][red]啾！啾！啾！[/red][/shake]\n[gold]你们再也没办法找到比我更漂亮的鸟儿了！[/gold]"),
        ("pages.INITIAL.options.BONES.title", "寻找它的尸首"),
        ("pages.INITIAL.options.BONES.description", "失去[gold]23点生命值[/gold]。获得[gold]红头骨[/gold]。"),
        ("pages.INITIAL.options.SONG.title", "让小鸟再唱一遍"),
        ("pages.INITIAL.options.SONG.description", $"失去[gold]{{Offering}}[/gold]。增加[gold]{SongMaxHp}点最大生命值[/gold]，额外回复[gold]{SongHeal}点生命值[/gold]。"),
        ("pages.INITIAL.options.EGG.title", "寻找鸟蛋"),
        ("pages.INITIAL.options.EGG.description", "将1张[gold]多尼斯鸟蛋[/gold]加入你的牌组。"),
        ("pages.INITIAL.options.LEAVE.title", "离开"),
        ("pages.INITIAL.options.LEAVE.description", "继续前进。"),
        ("pages.BONES.description", "树根下有个用丝绸包裹的小包。你伸手去够，尖利的树枝划开了手臂。包里躺着一只红色的头骨。"),
        ("pages.SONG.description", "鸟儿叼走了你的礼物。第二遍唱到妹妹时，树下忽然飘起一阵清香，你的伤口也渐渐愈合了。"),
        ("pages.EGG.description", "你拨开一丛杜松枝，发现一枚温热的蛋。鸟儿停下歌声，歪着头看你把它裹进斗篷。"),
        ("pages.LEAVE.description", "你走了很远，仍能听见那只鸟在唱歌。")
    ];

    public override void CalculateVars()
    {
        if (_offering != null)
            return;
        var candidates = Player.Relics.Where(relic => relic.Rarity != RelicRarity.Rare &&
            relic.GetType().Assembly == typeof(RelicModel).Assembly && !relic.IsUsedUp && !relic.IsMelted &&
            !relic.SpawnsPets && (relic.IsTradable || relic.Rarity is RelicRarity.Starter or RelicRarity.Ancient)).ToArray();
        var preferred = candidates.Where(relic => relic.Rarity is not (RelicRarity.Ancient or RelicRarity.Starter)).ToArray();
        if (preferred.Length > 0)
            candidates = preferred;
        if (candidates.Length > 0)
            _offering = candidates[Rng.NextInt(candidates.Length)];

        ((StringVar)DynamicVars["Offering"]).StringValue = _offering?.Title.GetFormattedText() ?? "可交换的遗物";
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        Choice("BONES", Player.Creature.CurrentHp > 23 && Player.Relics.All(relic => relic is not RedSkull) ? Bones : null,
            [.. HoverTipFactory.FromRelic<RedSkull>()]),
        Choice("SONG", _offering != null ? Song : null, _offering == null ? Array.Empty<IHoverTip>() : HoverTipFactory.FromRelic(_offering).ToArray()),
        Choice("EGG", !Player.HasEventPet() && !Deck.Any(card => card is ByrdonisEgg) ? Egg : null,
            [.. HoverTipFactory.FromCardWithCardHoverTips<ByrdonisEgg>()]),
        Choice("LEAVE", Leave)
    ];

    private async Task Bones()
    {
        await Damage(23);
        await RelicCmd.Obtain<RedSkull>(Player);
        SetEventFinished(PageDescription("BONES"));
    }

    private async Task Song()
    {
        await RelicCmd.Remove(_offering!);
        await CreatureCmd.GainMaxHp(Player.Creature, SongMaxHp);
        await CreatureCmd.Heal(Player.Creature, SongHeal);
        SetEventFinished(PageDescription("SONG"));
    }

    private async Task Egg()
    {
        var egg = Player.RunState.CreateCard<ByrdonisEgg>(Player);
        CardCmd.PreviewCardPileAdd([await CardPileCmd.Add(egg, PileType.Deck)], 2f);
        SetEventFinished(PageDescription("EGG"));
    }
}


