using System;
using System.Collections.Generic;
using UnityEngine;
using Vehicles;
using Verse;

namespace AirstrikeMod
{
    public class CompAirstrikeParadrop : CompAirstrikeBase
    {
        public CompProperties_AirstrikeParadrop Props => (CompProperties_AirstrikeParadrop)props;

        private static Texture2D _icon;
        private static Texture2D Icon =>
            _icon ??= ContentFinder<Texture2D>.Get("UI/ButtonParadrop", reportFailure: false)
                      ?? BaseContent.BadTex;

        private List<Pawn> jumpers = new();
        private Action _startDelegate;

        public override bool RequiresOrdinance => false;

        protected override int RequiredShells => 0;
        protected override OrdinancePattern Pattern => OrdinancePattern.Paradrop;

        public static bool CanJump(VehicleRoleHandler handler, Pawn pawn) =>
            !handler.RequiredForMovement && pawn is { Dead: false, Downed: false };

        public bool IsJumper(Pawn pawn) => jumpers.Contains(pawn);

        public void SetJumper(Pawn pawn, bool jumping)
        {
            if (!jumping) jumpers.Remove(pawn);
            else if (!jumpers.Contains(pawn)) jumpers.Add(pawn);
        }

        public void SetAllJumpers(bool jumping)
        {
            jumpers.Clear();
            if (!jumping) return;
            var handlers = Vehicle.handlers;
            for (var h = 0; h < handlers.Count; h++)
            {
                var seated = handlers[h].thingOwner;
                for (var i = 0; i < seated.Count; i++)
                    if (CanJump(handlers[h], seated[i]))
                        jumpers.Add(seated[i]);
            }
        }

        /// <summary>Drops selections that left the aircraft, moved to a pilot seat or can no longer jump; returns how many remain.</summary>
        public int PruneJumpers()
        {
            for (var i = jumpers.Count - 1; i >= 0; i--)
                if (!CanStillJump(jumpers[i]))
                    jumpers.RemoveAt(i);
            return jumpers.Count;
        }

        private bool CanStillJump(Pawn pawn)
        {
            if (pawn == null) return false;
            var handlers = Vehicle.handlers;
            for (var h = 0; h < handlers.Count; h++)
                if (handlers[h].thingOwner.Contains(pawn))
                    return CanJump(handlers[h], pawn);
            return false;
        }

        private List<Pawn> JumpersInSeatOrder()
        {
            var ordered = new List<Pawn>(jumpers.Count);
            var handlers = Vehicle.handlers;
            for (var h = 0; h < handlers.Count; h++)
            {
                var seated = handlers[h].thingOwner;
                for (var i = 0; i < seated.Count; i++)
                    if (jumpers.Contains(seated[i]))
                        ordered.Add(seated[i]);
            }
            return ordered;
        }

        private float ResolveInjuryChance()
        {
            if (!AirstrikeMod.Settings.paradropInjuries) return 0f;
            var kept = 1f - Mathf.Clamp01(Props.skillInjuryReduction) * BestTargetingAbility();
            return Mathf.Clamp01(Props.injuryChance * kept);
        }

        protected override Gizmo BuildStrikeGizmo()
        {
            var gizmo = BuildLaunchGizmo(
                label: "ROCKET_Paradrop".Translate(),
                topIcon: Icon,
                requiredShells: 0,
                onClick: _startDelegate ??= () => PickDestinationMap(StartTargeting));
            if (gizmo is Command { Disabled: false } command && PruneJumpers() == 0)
                command.Disable("ROCKET_ParadropNoJumpers".Translate());
            return gizmo;
        }

        protected override string TranslateStrikeDesc() => "ROCKET_ParadropDesc".Translate();

        protected override void ConfigureArrival(ArrivalAction_BombMap arrival)
        {
            arrival.jumpers = JumpersInSeatOrder();
            arrival.jumperInjuryChance = ResolveInjuryChance();
            arrival.jumperInjuryDamage = Props.injuryDamage;
            arrival.jumperLandingRadius = Props.landingSearchRadius;
        }

        protected override void StartTargeting(Map destMap)
        {
            if (Find.Targeter.IsTargeting || LandingTargeter.Instance.IsTargeting
                || BombingRunTargeter.Instance.IsTargeting)
                return;
            var count = PruneJumpers();
            if (count == 0) return;

            var originalMap = Current.Game.CurrentMap;
            if (Current.Game.CurrentMap != destMap)
                Current.Game.CurrentMap = destMap;

            SetTargetingCursor("ROCKET_SelectTargetParadrop".Translate());

            BombingRunTargeter.Instance.BeginTargeting(
                vehicle: Vehicle,
                map: destMap,
                ordinance: null,
                dropCount: count,
                maxChain: 1,
                action: segments =>
                {
                    CursorLabel.Clear();
                    LaunchStrike(destMap, segments, originalMap);
                },
                targetValidator: t => t.Cell.InBounds(destMap)
                                      && !Ext_Vehicles.IsRoofRestricted(Vehicle.VehicleDef, t.Cell, destMap),
                actionWhenFinished: () =>
                {
                    CursorLabel.Clear();
                    RestoreCurrentMap(originalMap);
                },
                mouseAttachment: Icon,
                spacingCells: Props.dropSpacingCells);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Collections.Look(ref jumpers, nameof(jumpers), LookMode.Reference);
            if (Scribe.mode is LoadSaveMode.PostLoadInit)
            {
                jumpers ??= new List<Pawn>();
                jumpers.RemoveAll(static pawn => pawn == null);
            }
        }
    }
}
