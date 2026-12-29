using System.Collections.Generic;
using RimWorld;
using Vehicles;
using Verse;

namespace AirstrikeMod
{
    /// <summary>Shared properties for all airstrike-mode comps. Not referenced directly from XML; concrete subclasses set <c>compClass</c>.</summary>
    public abstract class CompProperties_AirstrikeBase : VehicleCompProperties
    {
        public ThingDef skyfallerBombing;

        /// <summary>ThingDefs this comp can drop as ordinance.</summary>
        public List<ThingDef> ordinance;

        /// <summary>Per-bomb random offset radius in cells. 0 = perfectly accurate.</summary>
        public float scatter = 0f;

        /// <summary>Additional scatter potential applied based on pilot targeting ability.</summary>
        public float skillScatter = 0f;

        /// <summary>Skyfaller draw altitude during the buzz.</summary>
        public float flyAltitude = 6f;

        /// <summary>Per-sortie flight-speed multiplier on the vehicle's FlightSpeed; &lt;1 slows the whole sortie (spline traversal and legacy single-pass progress).</summary>
        public float sortieSpeedMultiplier = 1f;

        /// <summary>One-shot sound at the aircraft's position per munition released; bombing/single-strike only (strafing uses its own fireSound). Null = silent.</summary>
        public SoundDef bombFireSound;

        /// <summary>Skill one pilot needs to operate this comp; also drives accuracy (level → 0..1 ability) and receives per-drop XP. Null = no requirement, full ability, no XP.</summary>
        public SkillDef requiredSkill;

        /// <summary>Minimum level the best pilot must have in <see cref="requiredSkill"/> for launch to be allowed. Ignored when <see cref="requiredSkill"/> is null.</summary>
        public int requiredSkillLevel = 0;

        /// <summary>Same-map VTOL hover-launch/landing. Cross-map sorties unaffected.</summary>
        public bool inPlaceSortie = false;

        /// <summary>In-place spline forward/behind anchor distance. Larger = wider arcs.</summary>
        public int hoverApproachCells = 5;

        public int hoverTakeoffTicks = 90;
        public int hoverLandingTicks = 90;
    }
}
