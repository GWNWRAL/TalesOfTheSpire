using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;

namespace VillageAct;

// One cue per move, independent of the number of targets and hits. Native
// damage, block and theft feedback still plays at the moment of contact.
[HarmonyPatch(typeof(MonsterModel), nameof(MonsterModel.PerformMove))]
internal static class VillageActionSounds
{
    private const string Enemy = "event:/sfx/enemy/enemy_attacks/";
    private static void Prefix(MonsterModel __instance)
    {
        if (__instance is not VillageMonster monster || monster.NextMove is not { } move ||
            monster.Creature is not { IsAlive: true, IsStunned: false } creature ||
            creature.GetCreatureNode() == null) return;
        VillageMonsterArt.BeginMove(creature.GetCreatureNode()!,move.Id);
        var cue = Sound(monster,move.Id);
        if (cue != null) SfxCmd.Play(cue.StartsWith("event:/") ? cue : Enemy+cue,.56f);
    }

    private static string? Sound(VillageMonster monster,string move) => (monster,move) switch
    {
        (VillageCrow,"PECK") => "owl_magistrate/owl_magistrate_attack_peck",
        (VillageCrow,"SWOOP") => "owl_magistrate/owl_magistrate_attack_dive",
        (VillageCrow,"RECOVER") => "owl_magistrate/owl_magistrate_take_off",
        (VillageCrow,"FLUTTER") => "thieving_hopper/thieving_hopper_take_off",
        (VillageBlacksmith,"COALS_FIRST" or "COALS_SECOND") => "knowledge_demon/knowledge_demon_flame",
        (VillagePoacher,"OPENING" or "TORCH") => "event:/sfx/characters/attack_fire",
        (VillagePoacher,"SHOT") => "event:/sfx/characters/fool/fool_shot",
        (VillagePoacher,"RELOAD") => "crossbow_ruby_raider/crossbow_ruby_raider_reload",
        (VillageHorse,"KICK") => "waterfall_giant/waterfall_giant_attack_kick",
        (VillageKnight,"STRIKE") => "mechaknight/mechaknight_dash",
        (VillageKnight,"COMBO") => "flail_knight/flail_knight_flail",
        (VillageGiant,"SMASH") => "waterfall_giant/waterfall_giant_attack_stomp",
        (VillageGiant,"ROAR") => "flail_knight/flail_knight_war_chant",
        (VillageLion,"POUNCE") => "the_insatiable/the_insatiable_lunging_bite",
        (VillageLion,"CLAWS") => "decimillipede/decimillipede_attack_triple",
        (VillageEvilWindmill,"HEADWIND" or "TAILWIND") => "living_fog/living_fog_attack_blow",
        (VillageEvilWindmill,"BLADES_AGAINST_WIND" or "BLADES_WITH_WIND") => "axebot/axebot_attack_spin",
        (VillageEvilWindmill,"FORTIFY_WEAK" or "FORTIFY_VULNERABLE") => "axebot/axebot_buff",
        (VillageGiantSnail,"BASH") => "corpse_slugs/corpse_slugs_attack",
        (VillageGiantSnail,"SHELL_SHOVE") => "barricade/living_shield_slam",
        (VillageGiantSnail,"FORTIFY") => "giant_louse/giant_louse_curl",
        (VillageGiantSnail,"STRENGTHEN") => "corpse_slugs/corpse_slugs_ravenous_up_double",
        (VillageBull,"CHARGE" or "HORNS") or (VillageBoar,"GORE") => "ceremonial_beast/ceremonial_beast_plow",
        (VillageSnake,"SPIT") => "workbug_goop/workbug_goop_spit",
        (VillageSnake,"BITE") => "two_tail_rats/two_tail_rats_attack_bite",
        (VillageSpearman,"THROW") => "the_kin_minion/the_kin_minion_boomerang_slash",
        (VillageSpearman,"PIERCE" or "DOUBLE") => "vantom/vantom_inky_lance",
        (VillageGoblin,"FLURRY" or "AMBUSH") => "gremlin_merc/sneaky_gremlin_attack",
        (VillageGoblin,"CUNNING") or (VillageSpearman,"PREPARE") => "gremlin_merc/gremlin_merc_attack_buff",
        (VillageMercenary,"DRINK") => "event:/sfx/heal",
        (VillageMercenary,"CLEAVE") => "spectral_knight/spectral_knight_soul_slash",
        (VillageMercenary,"DAGGERS") or (VillageThief,"JAB") or (VillageBandit,"STRIKE") => "the_kin_minion/the_kin_minion_quick_slash",
        (VillageThief,"ESCAPE") or (VillageGoblin,"ESCAPE") => "thieving_hopper/thieving_hopper_flee_hover",
        (VillageHaystack,"REVEAL") => "burrowing_bug/burrowing_bug_hidden_attack",
        (VillageScarecrow,"STRIKE") => "vine_shambler/vine_shambler_defensive_swipe",
        (VillageScarecrow,"TRAIN") => "phantasmal_gardeners/phantasmal_gardeners_buff",
        (VillageBanditKing,"REINFORCE" or "REPLACE_BAG") => "fogmog/fogmog_summon",
        (VillageBanditKing,"RALLY") or (VillageHorse,"RALLY") => "the_kin_priest/the_kin_priest_rally",
        (VillageHorse,"GUARD") or (VillageScarecrow,"GUARD") or (VillageKingBag,"DEFEND" or "BRACE") => "magi_knight/magi_knight_cast_shield",
        _ => null
    };
}
