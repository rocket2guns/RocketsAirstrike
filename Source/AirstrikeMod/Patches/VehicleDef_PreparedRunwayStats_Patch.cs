using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Vehicles;
using Verse;

namespace AirstrikeMod.Patches
{
    [HarmonyPatch(typeof(VehicleDef), nameof(VehicleDef.SpecialDisplayStats))]
    internal static class VehicleDef_PreparedRunwayStats_Patch
    {
        private static StatCategoryDef _runwayCategory;
        private static StatCategoryDef RunwayCategory =>
            _runwayCategory ??= DefDatabase<StatCategoryDef>.GetNamedSilentFail("ROCKET_Runway");

        [HarmonyPostfix]
        private static IEnumerable<VehicleStatDrawEntry> Postfix(
            IEnumerable<VehicleStatDrawEntry> values, VehicleDef __instance)
        {
            foreach (var entry in values) yield return entry;

            CompProperties_PreparedRunway props = null;
            if (__instance.comps != null)
            {
                foreach (var t in __instance.comps)
                {
                    if (t is not CompProperties_PreparedRunway p) continue;
                    props = p;
                    break;
                }
            }
            if (props == null) yield break;

            var category = RunwayCategory;
            if (category == null) yield break;

            yield return new VehicleStatDrawEntry(
                category,
                "ROCKET_RunwayInfo_RequiresHeavy_Label".Translate(),
                props.requiresHeavy ? "Yes".Translate() : "No".Translate(),
                "ROCKET_RunwayInfo_RequiresHeavy_Desc".Translate(),
                50);

            if (!props.requiredTerrain.NullOrEmpty())
            {
                yield return new VehicleStatDrawEntry(
                    category,
                    "ROCKET_RunwayInfo_RequiredTerrain_Label".Translate(),
                    JoinTerrainLabels(props.requiredTerrain),
                    "ROCKET_RunwayInfo_RequiredTerrain_Desc".Translate(),
                    49);
            }

            var excludedJoined = JoinExcluded(props.excludedTerrain, props.excludedDesignators);
            if (excludedJoined != null)
            {
                yield return new VehicleStatDrawEntry(
                    category,
                    "ROCKET_RunwayInfo_ExcludedTerrain_Label".Translate(),
                    excludedJoined,
                    "ROCKET_RunwayInfo_ExcludedTerrain_Desc".Translate(),
                    48);
            }
        }

        private static string JoinExcluded(
            List<TerrainDef> terrains, List<DesignatorDropdownGroupDef> designators)
        {
            var hasTerrains = !terrains.NullOrEmpty();
            var hasDesignators = !designators.NullOrEmpty();
            if (!hasTerrains && !hasDesignators) return null;

            var size = 1;
            if (hasDesignators) size += JoinedLength(designators);
            if (hasTerrains) size += JoinedLength(terrains);
            var sb = new SpanBuilder(size <= CharBuffer._1024 ? stackalloc char[CharBuffer._1024] : new char[size]);
            var first = true;
            if (hasDesignators) AppendLabels(ref sb, designators, ref first);
            if (hasTerrains) AppendLabels(ref sb, terrains, ref first);
            return sb.ToString();
        }

        private static string JoinTerrainLabels(List<TerrainDef> defs)
        {
            var size = JoinedLength(defs) + 1;
            var sb = new SpanBuilder(size <= CharBuffer._1024 ? stackalloc char[CharBuffer._1024] : new char[size]);
            var first = true;
            AppendLabels(ref sb, defs, ref first);
            return sb.ToString();
        }

        private const string SEPARATOR = ", ";

        private static int JoinedLength<T>(List<T> defs) where T : Def
        {
            var length = 0;
            for (var i = 0; i < defs.Count; i++)
            {
                string label = defs[i].LabelCap;
                length += SEPARATOR.Length + (label?.Length ?? 0);
            }
            return length;
        }

        private static void AppendLabels<T>(ref SpanBuilder sb, List<T> defs, ref bool first) where T : Def
        {
            for (var i = 0; i < defs.Count; i++)
            {
                string label = defs[i].LabelCap;
                if (!first) sb.Append(SEPARATOR);
                sb.Append(label);
                first = false;
            }
        }
    }
}
