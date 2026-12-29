using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Vehicles;
using Verse;

namespace AirstrikeMod
{
    /// <summary>A jumper under canopy; drafts player colonists and rolls the landing injury on touchdown.</summary>
    public class ParadropSkyfaller : AirdropSkyfaller
    {
        private const float DRIFT_DEGREES = 12f;
        private const int MIN_DESCENT_TICKS = 60;

        public float injuryChance;
        public FloatRange injuryDamage;

        private static readonly List<Pawn> Landing = new();

        public static bool TryFindLandingCell(IntVec3 center, Map map, int radius, out IntVec3 cell)
        {
            var count = GenRadial.NumCellsInRadius(Mathf.Clamp(radius, 0, GenRadial.MaxRadialPatternRadius - 1f));
            for (var i = 0; i < count; i++)
            {
                var candidate = center + GenRadial.RadialPattern[i];
                if (!CanLandAt(candidate, map)) continue;
                cell = candidate;
                return true;
            }
            cell = IntVec3.Invalid;
            return false;
        }

        private static bool CanLandAt(IntVec3 cell, Map map) =>
            cell.InBounds(map) && cell.Standable(map) && !cell.Roofed(map) && !cell.Fogged(map)
            && cell.GetEdifice(map) == null;

        public static void Drop(Pawn pawn, IntVec3 cell, Map map, float altitude, float injuryChance,
            FloatRange injuryDamage)
        {
            var def = AirstrikeDefOf.ROCKET_Paratrooper;
            var chute = (ParadropSkyfaller)ThingMaker.MakeThing(def);
            chute.injuryChance = injuryChance;
            chute.injuryDamage = injuryDamage;
            chute.innerContainer.TryAddOrTransfer(pawn, false);
            chute.angle = Rand.Range(-DRIFT_DEGREES, DRIFT_DEGREES);
            GenSpawn.Spawn(chute, cell, map);
            // SpawnSetup rolls the def's range; the canopy has to open at the aircraft's drawn height instead.
            chute.ticksToImpact = Mathf.Max(MIN_DESCENT_TICKS,
                Mathf.RoundToInt(altitude / Mathf.Max(0.001f, def.skyfaller.speed)));
        }

        protected override void SpawnThings()
        {
            Landing.Clear();
            for (var i = 0; i < innerContainer.Count; i++)
                if (innerContainer[i] is Pawn pawn)
                    Landing.Add(pawn);

            base.SpawnThings();

            for (var i = 0; i < Landing.Count; i++)
                Touchdown(Landing[i]);
            Landing.Clear();
        }

        private void Touchdown(Pawn pawn)
        {
            if (!pawn.Spawned || pawn.Dead) return;
            if (injuryChance > 0f && Rand.Chance(injuryChance)) Injure(pawn);
            if (pawn.Dead || pawn.Downed) return;
            if (pawn.IsColonistPlayerControlled && pawn.drafter != null)
                pawn.drafter.Drafted = true;
        }

        private void Injure(Pawn pawn)
        {
            BodyPartRecord leg = null;
            var seen = 0;
            foreach (var part in pawn.health.hediffSet.GetNotMissingParts(
                         BodyPartHeight.Undefined, BodyPartDepth.Outside, BodyPartTagDefOf.MovingLimbCore))
            {
                seen++;
                if (Rand.Chance(1f / seen)) leg = part;
            }

            pawn.TakeDamage(new DamageInfo(DamageDefOf.Blunt, injuryDamage.RandomInRange, 0f, -1f, null, leg));
            if (pawn.Faction == Faction.OfPlayer)
                Messages.Message("ROCKET_ParadropInjured".Translate(pawn.LabelShort), pawn,
                    MessageTypeDefOf.NegativeEvent);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref injuryChance, nameof(injuryChance));
            Scribe_Values.Look(ref injuryDamage, nameof(injuryDamage));
        }
    }
}
