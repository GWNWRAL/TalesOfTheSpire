using BaseLib.Config;
using HarmonyLib;
using System.Reflection.Emit;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;

namespace VillageAct;

public sealed class VillageSettings : SimpleModConfig
{
    public static bool 必定出现村落 { get; set; } = true;
}

[HarmonyPatch(typeof(ActModel), nameof(ActModel.GenerateRooms), [typeof(Rng), typeof(UnlockState), typeof(bool), typeof(bool)])]
internal static class VillageEventPool
{
    private static void Postfix(ActModel __instance)
    {
        if (__instance is Village)
            foreach (var shared in ModelDb.AllSharedEvents)
                __instance.RemoveEventFromSet(shared);
    }
}

[HarmonyPatch(typeof(ActModel), nameof(ActModel.GenerateRooms), [typeof(Rng), typeof(UnlockState), typeof(bool), typeof(bool)])]
internal static class VillageEncounterWeight
{
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var add = AccessTools.Method(typeof(GrabBag<EncounterModel>), nameof(GrabBag<EncounterModel>.Add));
        var addWeighted = AccessTools.Method(typeof(VillageEncounterWeight), nameof(AddEncounter));
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(add))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = addWeighted;
            }
            yield return instruction;
        }
    }

    private static void AddEncounter(GrabBag<EncounterModel> bag, EncounterModel encounter, double weight) =>
        bag.Add(encounter, encounter is VillageMercenaryEncounter ? weight * 1.5 : weight);
}

[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyNextEvent))]
internal static class VillageSavedEventPool
{
    private static void Postfix(IRunState runState, ref EventModel __result)
    {
        if (runState.Act is not Village village || village.AllEvents.Contains(__result))
            return;
        var pool = village.AllEvents.Where(model => model.IsAllowed(runState)).ToArray();
        var unvisited = runState is RunState state
            ? pool.Where(model => !state.VisitedEventIds.Contains(model.Id)).ToArray()
            : pool;
        if (unvisited.Length > 0)
            pool = unvisited;
        if (pool.Length > 0)
            __result = pool[runState.ActFloor % pool.Length];
    }
}

[ModInitializer(nameof(Initialize))]
public static class VillageMod
{
    public static void Initialize()
    {
        ModConfigRegistry.Register("VillageAct", new VillageSettings());
        new Harmony("TalesOfTheSpire").PatchAll(typeof(VillageMod).Assembly);
    }
}

[HarmonyPatch(typeof(ActModel), nameof(ActModel.GetRandomList))]
internal static class VillageRandomActSelection
{
    private static void Postfix(ref IEnumerable<ActModel> __result)
    {
        if (VillageSettings.必定出现村落)
            __result = ReplaceFirstAct(__result);
    }

    internal static IReadOnlyList<ActModel> ReplaceFirstAct(IEnumerable<ActModel> acts) =>
        acts.Select(act => act.Index == 0 ? ModelDb.Act<Village>() : act).ToArray();
}

[HarmonyPatch(typeof(ActModel), nameof(ActModel.GetDefaultList))]
internal static class VillageDefaultActSelection
{
    private static void Postfix(ref IReadOnlyList<ActModel> __result)
    {
        if (VillageSettings.必定出现村落)
            __result = VillageRandomActSelection.ReplaceFirstAct(__result);
    }
}
