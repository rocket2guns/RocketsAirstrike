using HarmonyLib;
using SmashTools.Rendering;
using UnityEngine;
using Vehicles;
using Vehicles.Rendering;

namespace AirstrikeMod.Patches
{
    [HarmonyPatch(typeof(GraphicOverlay), "ParallelGetPreRenderResults")]
    internal static class GraphicOverlay_ParallelGetPreRenderResults_PerRot_Patch
    {
        [HarmonyPostfix]
        private static void Postfix(GraphicOverlay __instance, in TransformData transformData,
            ref PreRenderResults __result)
        {
            if (__instance?.data?.graphicData is not GraphicDataOverlayPerRot perRot) return;
            if (!__result.draw) return;

            var offset = perRot.OffsetFor(transformData.orientation.AsInt);

            if (!offset.HasValue) return;

            var v = offset.Value;
            var effectiveRotation = transformData.rotation;

            if (transformData.orientation.AsInt == 3
                && __instance.Vehicle?.VehicleDef?.graphicData?.Graphic is Graphic_Rgb bodyG
                && bodyG.WestFlipped && !bodyG.EastRotated)
            {
                effectiveRotation = -effectiveRotation;
            }

            if (effectiveRotation != 0f)
            {
                v = Quaternion.AngleAxis(effectiveRotation, Vector3.up) * v;
            }
            var pos = transformData.position + v;
            pos.y = __result.position.y;
            __result.position = pos;
        }
    }
}
