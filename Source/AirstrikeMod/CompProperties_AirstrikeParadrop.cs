using Verse;

namespace AirstrikeMod
{
    public class CompProperties_AirstrikeParadrop : CompProperties_AirstrikeBase
    {
        /// <summary>Cells between consecutive jumpers along the drop line.</summary>
        public int dropSpacingCells = 3;

        /// <summary>How far from the scattered drop point a jumper may be moved to find a standable, unroofed cell.</summary>
        public int landingSearchRadius = 12;

        /// <summary>Per-jumper chance of a landing injury before pilot skill is applied.</summary>
        public float injuryChance = 0.08f;

        /// <summary>Fraction of injuryChance removed at full pilot ability.</summary>
        public float skillInjuryReduction = 0.75f;

        public FloatRange injuryDamage = new FloatRange(4f, 9f);

        public CompProperties_AirstrikeParadrop()
        {
            compClass = typeof(CompAirstrikeParadrop);
        }
    }
}
