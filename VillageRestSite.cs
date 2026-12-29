using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace VillageAct;

[HarmonyPatch(typeof(NRestSiteRoom), nameof(NRestSiteRoom._Ready))]
internal static class VillageRestSite
{
    // The game already mirrors players 2 and 4. Keep those seats on the right of the fire.
    private static readonly Vector2[] SeatPositions =
    [
        new(474, 721), new(1394, 721),
        new(709, 591), new(1159, 591)
    ];

    private static void Postfix(NRestSiteRoom __instance, IRunState ____runState)
    {
        if (____runState.Act is not Village)
            return;

        for (int i = 0; i < __instance.Characters.Count; i++)
            __instance.Characters[i].GetParent<Control>().Position = SeatPositions[i];
    }
}
