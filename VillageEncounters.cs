using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Dread;
using MegaCrit.Sts2.Core.Rooms;

namespace VillageAct;

public abstract class VillageEncounter : EncounterModel, ILocalizationProvider
{
    protected abstract string EncounterTitle { get; }
    protected abstract IReadOnlyList<MonsterModel> Formation { get; }
    internal IReadOnlyList<MonsterModel> MonstersInFormation => Formation;
    public override RoomType RoomType => RoomType.Monster;
    public override IEnumerable<MonsterModel> AllPossibleMonsters => Formation.Distinct();
    public string LocTable => "encounters";
    public List<(string, string)> Localization =>
        [("title", EncounterTitle), ("loss", "你败给了{encounter}。")];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters() =>
        Formation.Select(monster => ((MonsterModel)monster.ToMutable(), (string?)null)).ToArray();

    protected static MonsterModel Crow => ModelDb.Monster<VillageCrow>();
    protected static MonsterModel Scarecrow => ModelDb.Monster<VillageScarecrow>();
    protected static MonsterModel Thief => ModelDb.Monster<VillageThief>();
    protected static MonsterModel Goblin => ModelDb.Monster<VillageGoblin>();
    protected static MonsterModel Spearman => ModelDb.Monster<VillageSpearman>();
}

public abstract class VillageWeakEncounter : VillageEncounter
{
    public override bool IsWeak => true;
}

public sealed class VillageTwoCrows : VillageWeakEncounter
{
    protected override string EncounterTitle => "双鸦";
    protected override IReadOnlyList<MonsterModel> Formation => [Crow, Crow];
}

public sealed class VillageScarecrowCrow : VillageWeakEncounter
{
    protected override string EncounterTitle => "稻草人与乌鸦";
    protected override IReadOnlyList<MonsterModel> Formation => [Scarecrow, Crow];
}


public sealed class VillageLoneGoblin : VillageWeakEncounter
{
    protected override string EncounterTitle => "独行狡诈地精";
    protected override IReadOnlyList<MonsterModel> Formation => [Goblin];
}

public sealed class VillageScarecrowThief : VillageEncounter
{
    protected override string EncounterTitle => "稻草人与盗贼";
    protected override IReadOnlyList<MonsterModel> Formation => [Scarecrow, Thief];
}

public sealed class VillageCrowsScarecrow : VillageEncounter
{
    protected override string EncounterTitle => "鸦群与稻草人";
    protected override IReadOnlyList<MonsterModel> Formation => [Crow, Scarecrow, Crow];
}

public sealed class VillageTwoGoblins : VillageEncounter
{
    protected override string EncounterTitle => "狡诈地精搭档";
    protected override IReadOnlyList<MonsterModel> Formation => [Goblin, Goblin];
}

public sealed class VillageThreeCrows : VillageEncounter
{
    protected override string EncounterTitle => "三只乌鸦";
    protected override IReadOnlyList<MonsterModel> Formation => [Crow, Crow, Crow];
}

public sealed class VillageGoblinThief : VillageEncounter
{
    protected override string EncounterTitle => "狡诈地精与盗贼";
    protected override IReadOnlyList<MonsterModel> Formation => [Goblin, Thief];
}

public sealed class VillageScarecrowGoblin : VillageEncounter
{
    protected override string EncounterTitle => "稻草人与狡诈地精";
    protected override IReadOnlyList<MonsterModel> Formation => [Scarecrow, Goblin];
}

public sealed class VillageLoneBoar : VillageWeakEncounter
{
    protected override string EncounterTitle => "独行野猪";
    protected override IReadOnlyList<MonsterModel> Formation => [ModelDb.Monster<VillageBoar>()];
}
public sealed class VillageLoneSnake : VillageWeakEncounter
{
    protected override string EncounterTitle => "伏地毒蛇";
    protected override IReadOnlyList<MonsterModel> Formation => [ModelDb.Monster<VillageSnake>()];
}

public abstract class VillageFieldEncounter : VillageEncounter
{
    protected static MonsterModel Boar => ModelDb.Monster<VillageBoar>();
    protected static MonsterModel Snake => ModelDb.Monster<VillageSnake>();
    protected static MonsterModel Large => ModelDb.Monster<VillageLargeHaystack>();
    protected static MonsterModel Hay => ModelDb.Monster<VillageHaystack>();
}

public sealed class VillageBoarScarecrow : VillageFieldEncounter
{
    protected override string EncounterTitle => "野猪与稻草人";
    protected override IReadOnlyList<MonsterModel> Formation => [Boar, Scarecrow];
}
public sealed class VillageBoarSnake : VillageFieldEncounter
{
    protected override string EncounterTitle => "野猪与毒蛇";
    protected override IReadOnlyList<MonsterModel> Formation => [Boar, Snake];
}
public sealed class VillageLoneSpearman : VillageWeakEncounter
{
    protected override string EncounterTitle => "地精投矛手";
    protected override IReadOnlyList<MonsterModel> Formation => [Spearman];
}
public sealed class VillageBoarSpearman : VillageFieldEncounter
{
    protected override string EncounterTitle => "野猪与地精投矛手";
    protected override IReadOnlyList<MonsterModel> Formation => [Boar, Spearman];
}
public sealed class VillageGoblinSpearman : VillageEncounter
{
    protected override string EncounterTitle => "狡诈地精与地精投矛手";
    protected override IReadOnlyList<MonsterModel> Formation => [Goblin, Spearman];
}
public sealed class VillageTwoSpearmen : VillageEncounter
{
    protected override string EncounterTitle => "双投矛手";
    protected override IReadOnlyList<MonsterModel> Formation => [Spearman, Spearman];
}
public sealed class VillageScarecrowSnake : VillageFieldEncounter
{
    protected override string EncounterTitle => "毒蛇与稻草人";
    protected override IReadOnlyList<MonsterModel> Formation => [Snake, Scarecrow];
}
public sealed class VillageTwoHaystacks : VillagePairedHaystacks
{
    protected override string EncounterTitle => "两个干草堆";
    protected override IReadOnlyList<MonsterModel> Formation => [Hay, Large];
}

public abstract class VillagePairedHaystacks : VillageFieldEncounter
{

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        var formations = ModelDb.Act<Village>().AllEncounters.OfType<VillageEncounter>()
            .Where(encounter => encounter.RoomType == RoomType.Monster && !encounter.IsWeak)
            .Select(encounter => encounter.MonstersInFormation)
            .Where(formation => formation.Count == 2 && formation.All(VillageHaystack.CanHide))
            .ToArray();
        // If no pair qualifies, each stack uses its normal individual pool.
        if (formations.Length == 0) return base.GenerateMonsters();
        var formation = formations[Rng.NextInt(formations.Length)];
        var monsters = base.GenerateMonsters();
        int index = 0;
        foreach (var (monster, _) in monsters)
            if (monster is VillageHaystack haystack) haystack.Hide(formation[index++]);
        return monsters;
    }
}
public sealed class VillageBoarHaystack : VillageFieldEncounter
{
    protected override string EncounterTitle => "野猪与大干草堆";
    protected override IReadOnlyList<MonsterModel> Formation => [Boar, Large];
}
public sealed class VillageGoblinHaystack : VillageFieldEncounter
{
    protected override string EncounterTitle => "狡诈地精与干草堆";
    protected override IReadOnlyList<MonsterModel> Formation => [Goblin, Hay];
}
public sealed class VillageSnakeHaystack : VillageFieldEncounter
{
    protected override string EncounterTitle => "毒蛇与大干草堆";
    protected override IReadOnlyList<MonsterModel> Formation => [Snake, Large];
}

public sealed class VillageHighwayRobbersEncounter : VillageEncounter
{
    protected override string EncounterTitle => "拦路劫匪";
    protected override IReadOnlyList<MonsterModel> Formation => [Thief, Thief];
}

public sealed class VillageMercenaryEncounter : VillageEncounter
{
    protected override string EncounterTitle => "佣兵";
    protected override IReadOnlyList<MonsterModel> Formation => [ModelDb.Monster<VillageMercenary>()];
}

public sealed class VillageBlacksmithEncounter : VillageEncounter
{
    public override RoomType RoomType => RoomType.Elite;
    protected override string EncounterTitle => "癫狂铁匠";
    protected override IReadOnlyList<MonsterModel> Formation => [ModelDb.Monster<VillageBlacksmith>()];
}

public sealed class VillageSevenSamuraiEncounter : VillageEncounter
{
    protected override string EncounterTitle => "来犯的盗贼";
    protected override IReadOnlyList<MonsterModel> Formation => [Thief, Thief];
}

public sealed class VillageMountedKnightEncounter : VillageEncounter
{
    public override RoomType RoomType => RoomType.Elite;
    protected override string EncounterTitle => "骑士与马";
    protected override IReadOnlyList<MonsterModel> Formation =>
        [ModelDb.Monster<VillageKnight>(), ModelDb.Monster<VillageHorse>()];
}

public sealed class VillageLionEncounter : VillageEncounter
{
    public override RoomType RoomType => RoomType.Elite;
    protected override string EncounterTitle => "狮子";
    protected override IReadOnlyList<MonsterModel> Formation => [ModelDb.Monster<VillageLion>()];
}

public abstract class VillageBossEncounter() : CustomEncounterModel(RoomType.Boss, autoAdd: false), ILocalizationProvider
{
    protected abstract string BossArt { get; }
    protected abstract string EncounterTitle { get; }
    protected abstract IReadOnlyList<MonsterModel> Formation { get; }
    public override bool IsValidForAct(ActModel act) => act is Village;
    public override string BossNodePath => VillageArt.Root + "icons/map_" + BossArt;
    public override string CustomRunHistoryIconPath => VillageArt.Icon(BossArt);
    public override string CustomRunHistoryIconOutlinePath => VillageArt.Icon(BossArt + "_outline");
    public override IEnumerable<MonsterModel> AllPossibleMonsters => Formation;
    public string LocTable => "encounters";
    public List<(string, string)> Localization =>
        [("title", EncounterTitle), ("loss", "你败给了{encounter}。")];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters() =>
        Formation.Select(monster => ((MonsterModel)monster.ToMutable(), (string?)null)).ToArray();
}

public sealed class VillageGiantSnailEncounter : VillageBossEncounter
{
    protected override string BossArt => "snail_boss";
    protected override string EncounterTitle => "巨大蜗牛";
    protected override IReadOnlyList<MonsterModel> Formation => [ModelDb.Monster<VillageGiantSnail>()];
    public override DominionModel GetDominion() => ModelDb.Dominion<VillageSnailDominion>();
}

public sealed class VillageBanditKingEncounter : VillageBossEncounter
{
    protected override string BossArt => "king_boss";
    protected override string EncounterTitle => "盗王";
    protected override IReadOnlyList<MonsterModel> Formation =>
        [ModelDb.Monster<VillageBandit>(), ModelDb.Monster<VillageBanditKing>(), ModelDb.Monster<VillageKingBag>()];
    public override DominionModel GetDominion() => ModelDb.Dominion<VillageBanditDominion>();
}

public sealed class VillageEvilWindmillEncounter : VillageBossEncounter
{
    protected override string BossArt => "windmill_boss";
    protected override string EncounterTitle => "邪恶风车";
    protected override IReadOnlyList<MonsterModel> Formation => [ModelDb.Monster<VillageEvilWindmill>()];
    public override DominionModel GetDominion() => ModelDb.Dominion<VillageWindmillDominion>();
}

public sealed class VillageLonePoacher : VillageWeakEncounter
{
    protected override string EncounterTitle => "盗贼先锋";
    protected override IReadOnlyList<MonsterModel> Formation => [ModelDb.Monster<VillagePoacher>()];
}

public sealed class VillagePoacherThief : VillageEncounter
{
    protected override string EncounterTitle => "盗贼先锋与盗贼";
    protected override IReadOnlyList<MonsterModel> Formation => [ModelDb.Monster<VillagePoacher>(), Thief];
}

public sealed class VillagePoacherHaystack : VillagePairedHaystacks
{
    protected override string EncounterTitle => "盗贼先锋与两座大干草堆";
    protected override IReadOnlyList<MonsterModel> Formation =>
        [ModelDb.Monster<VillagePoacher>(), ModelDb.Monster<VillageLargeHaystack>(), ModelDb.Monster<VillageLargeHaystack>()];
}

public sealed class VillageCyclopsEncounter : VillageEncounter
{
    protected override string EncounterTitle => "独眼巨人";
    protected override IReadOnlyList<MonsterModel> Formation =>
        [ModelDb.Monster<VillageGiant>(), ModelDb.Monster<VillageGiantEye>()];
}

