using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace VillageAct;

public sealed class VillageFeather() : VillageLootAttack(0, CardRarity.Event, "feather", 2, 0, 2)
{
    public override int MaxUpgradeLevel => 0;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override List<(string,string)> Localization =>
        [("title","鸦羽飞刀"),("description","造成{Damage:diff()}点伤害2次。施加等同于实际伤害的[gold]灾厄[/gold]。使用后从牌组中移除。")];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<DoomPower>()];
    protected override async Task ResolveLoot(PlayerChoiceContext context, CardPlay play)
    {
        var target = play.Target!;
        var attack = DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this,play).Targeting(target)
            .WithHitCount(2).WithHitFx("vfx/vfx_dramatic_stab");
        await attack.Execute(context);
        var amount = attack.Results.SelectMany(hit => hit).Sum(result => result.UnblockedDamage);
        if (target.IsAlive && amount > 0)
            await PowerCmd.Apply<DoomPower>(context,target,amount,Owner.Creature,this);
        await RemoveUsedCard();
    }
}

public abstract class VillageEquipment<T>(string title, string art, string effect, int cost = 1,
    CardRarity rarity = CardRarity.Event) : VillageLootCard(cost, CardType.Power, rarity, TargetType.Self, art)
    where T : PowerModel
{
    public override List<(string,string)> Localization => [("title",title),("description",effect)];
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
    protected override async Task ResolveLoot(PlayerChoiceContext context, CardPlay play)
    {
        if(this is VillageSaddle)
            await PowerCmd.Apply<DexterityPower>(context,Owner.Creature,-1,Owner.Creature,this);
        await PowerCmd.Apply<T>(context,Owner.Creature,this is VillageStrawHat ? DynamicVars["Guard"].IntValue : 1,Owner.Creature,this);
        if(Owner.Creature.GetPower<T>() is VillageEquipmentPower equipment) VillageEquipmentArt.Pulse(equipment);
    }
}

public sealed class VillageStrawHat() : VillageEquipment<VillageHatPower>("草帽","hat",
    "在你的回合开始时，获得{Guard:diff()}点格挡。",1,CardRarity.Event)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Guard",2)];
    protected override void OnUpgrade()=>DynamicVars["Guard"].UpgradeValueBy(1);
}
public sealed class VillageMantle() : VillageEquipment<VillageMantlePower>("狮子披风","mantle",
    "在你的回合开始时，失去1点生命，获得1点[gold]力量[/gold]。",2);
public sealed class VillageSaddle() : VillageEquipment<VillageSaddlePower>("马鞍","saddle",
    "失去1点[gold]敏捷[/gold]。在你的回合开始时，获得1点[gold]敏捷[/gold]。",2);

public abstract class VillageEquipmentPower(string title,string art,string effect) : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => VillageArt.Icon("buff_"+art);
    public override string CustomBigIconPath => CustomPackedIconPath;
    public override List<(string,string)> Localization =>
        [("title",title),("description",effect),("smartDescription",effect)];
    public override Task AfterApplied(Creature? applier,CardModel? cardSource)
    {
        VillageEquipmentArt.Pulse(this);
        return Task.CompletedTask;
    }
    public override async Task AfterSideTurnStart(CombatSide side,IReadOnlyList<Creature> participants,ICombatState combatState)
    {
        if (!participants.Contains(Owner) || !Owner.IsAlive) return;
        if(this is VillageHatPower) VillageSpellArt.Loot("hat",Owner,null);
        else VillageEquipmentArt.Pulse(this);
        Flash();
        await Trigger(new ThrowingPlayerChoiceContext());
    }
    protected abstract Task Trigger(PlayerChoiceContext context);
}

public sealed class VillageHatPower() : VillageEquipmentPower("草帽","hat","回合开始时，每层获得1点格挡。")
{
    protected override Task Trigger(PlayerChoiceContext context) =>
        CreatureCmd.GainBlock(Owner,Amount,ValueProp.Unpowered,null);
}

public sealed class VillageSaddlePower() : VillageEquipmentPower("马鞍","saddle","回合开始时，每层获得1点敏捷。")
{
    protected override Task Trigger(PlayerChoiceContext context) =>
        PowerCmd.Apply<DexterityPower>(context,Owner,Amount,Owner,null);
}

public sealed class VillageMantlePower() : VillageEquipmentPower("狮子披风","mantle","回合开始时，每层失去1点生命并获得1点力量。")
{
    protected override async Task Trigger(PlayerChoiceContext context)
    {
        await CreatureCmd.Damage(context,Owner,Amount,ValueProp.Unblockable|ValueProp.Unpowered,null,null);
        if (Owner.IsAlive) await PowerCmd.Apply<StrengthPower>(context,Owner,Amount,Owner,null);
    }
}

public sealed class VillageTongs() : VillageLootCard(1,CardType.Skill,CardRarity.Event,TargetType.AnyEnemy,"tongs")
{
    public override List<(string,string)> Localization =>
        [("title","灼热铁钳"),("description","给予{IfUpgraded:show:6|5}层[gold]灼烧[/gold]。")];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower(VillageScorch.Model)];
    protected override Task ResolveLoot(PlayerChoiceContext context,CardPlay play) =>
        VillageScorch.Give(context,this,play.Target!,IsUpgraded?6:5);
}

public sealed class VillageFireball() : VillageLootAttack(2,CardRarity.Event,"fireball",12,3)
{
    public override List<(string,string)> Localization =>
        [("title","火球术"),("description","造成{Damage:diff()}点伤害。给予{IfUpgraded:show:4|3}层[gold]灼烧[/gold]。")];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower(VillageScorch.Model)];
    protected override async Task ResolveLoot(PlayerChoiceContext context,CardPlay play)
    {
        await base.ResolveLoot(context,play);
        if (play.Target!.IsAlive) await VillageScorch.Give(context,this,play.Target,IsUpgraded?4:3);
    }
}

public sealed class VillageIcicle() : VillageLootAttack(2,CardRarity.Event,"ice",9,0)
{
    public override List<(string,string)> Localization =>
        [("title","冰锥术"),("description","造成{Damage:diff()}点伤害。生成{IfUpgraded:show:2|1}个[gold]冰霜[/gold]充能球。")];
    protected override async Task ResolveLoot(PlayerChoiceContext context,CardPlay play)
    {
        await base.ResolveLoot(context,play);
        for (int i=0;i<(IsUpgraded?2:1);i++) await OrbCmd.Channel<FrostOrb>(context,Owner);
    }
}

public sealed class VillageTempest() : VillageLootCard(2,CardType.Attack,CardRarity.Event,TargetType.AllEnemies,"storm")
{
    public override List<(string,string)> Localization =>
        [("title","雷暴术"),("description","对所有敌人造成{Damage:diff()}点伤害。生成{IfUpgraded:show:3|2}个[gold]闪电[/gold]充能球。")];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6,ValueProp.Move)];
    protected override async Task ResolveLoot(PlayerChoiceContext context,CardPlay play)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this,play)
            .TargetingAllOpponents(Owner.Creature.CombatState!).WithHitFx("vfx/vfx_attack_lightning").Execute(context);
        for (int i=0;i<(IsUpgraded?3:2);i++) await OrbCmd.Channel<LightningOrb>(context,Owner);
    }
}
