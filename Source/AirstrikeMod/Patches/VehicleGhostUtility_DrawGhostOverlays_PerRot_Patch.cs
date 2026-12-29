using System.Collections.Generic;
using HarmonyLib;
using SmashTools;
using UnityEngine;
using Vehicles;
using Verse;

namespace AirstrikeMod.Patches
{
    /// <summary>Mirrors Vehicle Framework's DrawData overload, which every ghost path funnels into, adding the per-rotation overlay offset.</summary>
    [HarmonyPatch(typeof(VehicleGhostUtility), nameof(VehicleGhostUtility.DrawGhostOverlays),
        new[] { typeof(VehicleGhostUtility.DrawData), typeof(Graphic), typeof(float), typeof(Rot8?) },
        new[] { ArgumentType.Ref, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal })]
    internal static class VehicleGhostUtility_DrawGhostOverlays_PerRot_Patch
    {
        private delegate IEnumerable<(Graphic graphic, float rotation)> GhostOverlaysFor(VehicleDef vehicleDef, Color ghostColor);

        private delegate void DrawTurrets(in VehicleGhostUtility.DrawData data);

        private static readonly GhostOverlaysFor GhostGraphicOverlaysFor = AccessTools.MethodDelegate<GhostOverlaysFor>(
            AccessTools.Method(typeof(VehicleGhostUtility), "GhostGraphicOverlaysFor"));

        private static readonly DrawTurrets DrawGhostTurretTextures = AccessTools.MethodDelegate<DrawTurrets>(
            AccessTools.Method(typeof(VehicleGhostUtility), "DrawGhostTurretTextures"));

        [HarmonyPrefix]
        private static bool Prefix(ref VehicleGhostUtility.DrawData data, Graphic baseGraphic, float angle, Rot8? baseRot)
        {
            var vehicleDef = data.vehicleDef;
            var overlays = vehicleDef.drawProperties?.overlays;
            if (overlays == null || !HasPerRot(overlays)) return true;

            var rot = (Rot4)(baseRot ?? data.rot);
            var loc = data.DrawPos;
            if (!Mathf.Approximately(angle, 0f))
            {
                var offset = baseGraphic.DrawOffset(rot).RotatedBy(angle);
                if ((Rot4)data.rot == Rot4.East) offset *= -1f;
                loc += offset;
            }

            var orientation = data.rot.AsInt;
            var index = 0;
            foreach (var entry in GhostGraphicOverlaysFor(vehicleDef, data.ghostColor))
            {
                var overlayAngle = angle + entry.rotation;
                if (index < overlays.Count
                    && overlays[index].data.graphicData is GraphicDataOverlayPerRot perRot
                    && perRot.OffsetFor(orientation) is { } perRotOffset)
                    DrawAtExactLoc(entry.graphic, loc + perRotOffset, rot, vehicleDef, data.vehicle, overlayAngle);
                else
                    entry.graphic.DrawWorker(loc, rot, vehicleDef, data.vehicle, overlayAngle);
                index++;
            }

            DrawGhostTurretTextures(in data);
            return false;
        }

        private static bool HasPerRot(List<GraphicOverlay> overlays)
        {
            for (var i = 0; i < overlays.Count; i++)
                if (overlays[i].data.graphicData is GraphicDataOverlayPerRot) return true;
            return false;
        }

        private static void DrawAtExactLoc(Graphic graphic, Vector3 loc, Rot4 rot, ThingDef def, Thing thing, float extraRotation)
        {
            var mesh = graphic.MeshAt(rot);
            var quat = Quaternion.AngleAxis(rot.AsAngle, Vector3.up);
            if (extraRotation != 0f) quat *= Quaternion.Euler(Vector3.up * extraRotation);
            if (graphic.data is { addTopAltitudeBias: true })
                quat *= Quaternion.Euler(Vector3.left * 2f);
            var mat = graphic.MatAt(rot, thing);
            Graphics.DrawMesh(mesh, loc, quat, mat, 0);
            graphic.ShadowGraphic?.DrawWorker(loc, rot, def, thing, extraRotation);
        }
    }
}
