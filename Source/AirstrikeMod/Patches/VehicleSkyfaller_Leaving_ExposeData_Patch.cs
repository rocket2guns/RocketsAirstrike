using HarmonyLib;
using Vehicles;
using Verse;

namespace AirstrikeMod.Patches
{
    /// <summary>Vehicle Framework saves a takeoff's flight path but not its arrival action, which strands a sortie saved during takeoff.</summary>
    [HarmonyPatch(typeof(VehicleSkyfaller_Leaving), nameof(VehicleSkyfaller_Leaving.ExposeData))]
    public static class VehicleSkyfaller_Leaving_ExposeData_Patch
    {
        private const string Label = "rocketsAirstrikeArrivalAction";

        public static void Postfix(VehicleSkyfaller_Leaving __instance)
        {
            var action = __instance.arrivalAction;
            if (Scribe.mode is LoadSaveMode.Saving
                && action?.GetType().Assembly != typeof(ArrivalAction_BombMap).Assembly)
                return;

            Scribe_Deep.Look(ref action, Label);
            if (action != null) __instance.arrivalAction = action;
        }
    }
}
