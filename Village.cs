using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Rooms;

namespace VillageAct;

public sealed class Village : CustomActModel, ILocalizationProvider
{
    public Village() : base(1) { }

    private static Overgrowth Template => ModelDb.Act<Overgrowth>();

    public string LocTable => "acts";
    public List<(string, string)> Localization => [("title", "村落")];
    public override IEnumerable<EventModel> AllEvents =>
    [
        ModelDb.Event<VillageRanger>(),
        ModelDb.Event<VillageTorchFestival>(),
        ModelDb.Event<VillageArmory>(),
        ModelDb.Event<VillagePotatoEaters>(),
        ModelDb.Event<VillageKnightAndWindmill>(),
        ModelDb.Event<VillageFriendlyVillager>(),
        ModelDb.Event<VillagePainter>(),
        ModelDb.Event<VillageSevenSamurai>(),
        ModelDb.Event<VillageCoachman>(),
        ModelDb.Event<VillageMarket>(),
        ModelDb.Event<VillageHighwayRobbers>(),
        ModelDb.Event<VillageAbandonedForge>(),
        ModelDb.Event<VillageOldWell>(),
        ModelDb.Event<VillageBeekeeper>(),
        ModelDb.Event<VillageGranary>(),
        ModelDb.Event<VillageRoadsideShrine>(),
        ModelDb.Event<VillageGoldenAxe>(),
        ModelDb.Event<VillageStoneSoup>(),
        ModelDb.Event<VillagePiper>(),
        ModelDb.Event<VillageCyclops>(),
        ModelDb.Event<VillageNorthWind>(),
        ModelDb.Event<VillageRopeDancer>(),
        ModelDb.Event<VillageShepherd>(),
        ModelDb.Event<VillageDonkeyFestival>(),
        ModelDb.Event<VillageTrapEvent>(),
        ModelDb.Event<VillageBullEvent>(),
        ModelDb.Event<VillageJuniper>()
    ];
    public override IEnumerable<EncounterModel> GenerateAllEncounters() =>
    [
        ModelDb.Encounter<VillageTwoCrows>(),
        ModelDb.Encounter<VillageScarecrowCrow>(),
        ModelDb.Encounter<VillageLoneGoblin>(),
        ModelDb.Encounter<VillageLoneBoar>(),
        ModelDb.Encounter<VillageLoneSnake>(),
        ModelDb.Encounter<VillageLoneSpearman>(),
        ModelDb.Encounter<VillageLonePoacher>(),
        ModelDb.Encounter<VillageScarecrowThief>(),
        ModelDb.Encounter<VillageCrowsScarecrow>(),
        ModelDb.Encounter<VillageTwoGoblins>(),
        ModelDb.Encounter<VillageThreeCrows>(),
        ModelDb.Encounter<VillageGoblinThief>(),
        ModelDb.Encounter<VillageScarecrowGoblin>(),
        ModelDb.Encounter<VillageBoarScarecrow>(),
        ModelDb.Encounter<VillageSpearThief>(),
        ModelDb.Encounter<VillageBoarSpearman>(),
        ModelDb.Encounter<VillageGoblinSpearman>(),
        ModelDb.Encounter<VillageTwoSpearmen>(),
        ModelDb.Encounter<VillagePoacherHaystack>(),
        ModelDb.Encounter<VillagePoacherThief>(),
        ModelDb.Encounter<VillageScarecrowSnake>(),
        ModelDb.Encounter<VillageTwoHaystacks>(),
        ModelDb.Encounter<VillageBoarHaystack>(),
        ModelDb.Encounter<VillageGoblinHaystack>(),
        ModelDb.Encounter<VillageSnakeHaystack>(),
        ModelDb.Encounter<VillageMercenaryEncounter>(),
        ModelDb.Encounter<VillageWitchEncounter>(),
        ModelDb.Encounter<VillageBullEncounter>(),
        ModelDb.Encounter<VillageCyclopsEncounter>(),
        // The game builds a bag with one entry for each occurrence.
        ModelDb.Encounter<VillageMercenaryEncounter>(),
        ModelDb.Encounter<VillageWitchEncounter>(),
        ModelDb.Encounter<VillageBullEncounter>(),
        ModelDb.Encounter<VillageCyclopsEncounter>(),
        ModelDb.Encounter<VillageMountedKnightEncounter>(),
        ModelDb.Encounter<VillageLionEncounter>(),
        ModelDb.Encounter<VillageBlacksmithEncounter>(),
        ModelDb.Encounter<VillageGiantSnailEncounter>(),
        ModelDb.Encounter<VillageBanditKingEncounter>(),
        ModelDb.Encounter<VillageEvilWindmillEncounter>()
    ];
    public override IEnumerable<EncounterModel> BossDiscoveryOrder =>
    [
        ModelDb.Encounter<VillageGiantSnailEncounter>(),
        ModelDb.Encounter<VillageBanditKingEncounter>(),
        ModelDb.Encounter<VillageEvilWindmillEncounter>()
    ];

    protected override string CustomMapTopBgPath => VillageArt.Landscape("map_top");
    protected override string CustomMapMidBgPath => VillageArt.Landscape("map_mid");
    protected override string CustomMapBotBgPath => VillageArt.Landscape("map_bottom");
    protected override string CustomRestSiteBackgroundPath => VillageArt.Root + "landscapes/rest.tscn";
    protected override BackgroundAssets CustomGenerateBackgroundAssets(MegaCrit.Sts2.Core.Random.Rng rng) =>
        CreateBattleBackground("square");
    internal BackgroundAssets CreateBattleBackground(string name) =>
        new CustomBackgroundAssets(CustomBackgroundScenePath, [VillageArt.Root + "landscapes/" + name + ".tscn"], null!);
    public override string[] BgMusicOptions => Template.BgMusicOptions;
    public override string[] MusicBankPaths => Template.MusicBankPaths;
    public override string AmbientSfx => Template.AmbientSfx;
    public override string ChestSpineResourcePath => Template.ChestSpineResourcePath;
    public override string ChestSpineSkinNameNormal => Template.ChestSpineSkinNameNormal;
    public override string ChestSpineSkinNameStroke => Template.ChestSpineSkinNameStroke;
    public override string ChestOpenSfx => Template.ChestOpenSfx;
}



