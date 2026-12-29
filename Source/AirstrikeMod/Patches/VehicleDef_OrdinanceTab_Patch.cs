using System;
using System.Collections.Generic;
using HarmonyLib;
using Vehicles;
using Verse;

namespace AirstrikeMod.Patches
{
    /// <summary>Auto-injects the Ordinance and Paradrop tabs onto any VehicleDef whose XML adds a comp that needs them.</summary>
    [HarmonyPatch(typeof(VehicleDef), nameof(VehicleDef.ResolveReferences))]
    internal static class VehicleDef_OrdinanceTab_Patch
    {
        [HarmonyPrefix]
        private static void Prefix(VehicleDef __instance)
        {
            if (__instance.comps == null) return;
            var needsOrdinance = false;
            var needsParadrop = false;
            for (var i = 0; i < __instance.comps.Count; i++)
            {
                var comp = __instance.comps[i];
                if (comp is CompProperties_AirstrikeParadrop) needsParadrop = true;
                else if (comp is CompProperties_AirstrikeBase and not CompProperties_AirstrikeStrafingRun)
                    needsOrdinance = true;
            }
            if (needsOrdinance) AddTab(__instance, typeof(ITab_Vehicle_Ordinance));
            if (needsParadrop) AddTab(__instance, typeof(ITab_Vehicle_Paradrop));
        }

        private static void AddTab(VehicleDef def, Type tab)
        {
            def.inspectorTabs ??= new List<Type>();
            if (!def.inspectorTabs.Contains(tab)) def.inspectorTabs.Add(tab);
        }
    }
}
