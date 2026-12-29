using RimWorld;
using Vehicles;
using Verse;

namespace AirstrikeMod
{
    /// <summary>Animates a bomb falling from origin to destination, then runs ExplosionFx at impact instead of the wrapped projectile's Launch path.</summary>
    public class ProjectileSkyfaller_AirstrikeBomb : ProjectileSkyfaller
    {
        public ThingDef ordinance;

        protected override void Impact()
        {
            var map = Map;
            var pos = Position;
            var pp = ordinance?.projectileWhenLoaded?.projectile;
            if (pp == null || !pos.InBounds(map))
            {
                Destroy();
                return;
            }

            ExplosionFx.Trigger(ordinance.projectileWhenLoaded, pp, pos, map, caster);
            Destroy();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref ordinance, nameof(ordinance));
        }
    }
}
