using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using RimWorld.Planet;
using SmashTools.Targeting;
using UnityEngine;
using Vehicles;
using Vehicles.World;
using Verse;

namespace AirstrikeMod
{
    public abstract class CompAirstrikeBase : VehicleComp
    {
        public CompProperties_AirstrikeBase BaseProps => (CompProperties_AirstrikeBase)props;

        private ThingDef selectedOrdinance;
        private bool showAllOrdinance = true;

        private GizmoBuffer _gizmoBuffer = new();
        private Command_AirstrikeLaunch _launchCommand;
        private Action _hoverDelegate;
        private LaunchRestriction _hoverRestriction;
        private DescKey _descKey;
        private string _descText;
        private ReasonKey _reasonKey;
        private string _reasonText;

        private static readonly FieldInfo SubGraphicsField = typeof(Graphic_Collection)
            .GetField("subGraphics", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly Dictionary<ThingDef, Texture2D> _singleVariantCache = new();
        protected static Texture2D GetSingleVariantIcon(ThingDef def)
        {
            if (def == null) return null;
            if (_singleVariantCache.TryGetValue(def, out var cached))
                return cached ?? def.uiIcon;
            Texture2D tex = null;
            if (def.graphic is Graphic_Collection coll
                && SubGraphicsField?.GetValue(coll) is Graphic[] { Length: > 0 } subs)
            {
                tex = subs[0].MatSingle?.mainTexture as Texture2D;
            }
            _singleVariantCache[def] = tex;
            return tex ?? def.uiIcon;
        }

        private const float ABSOLUTE_MAX_SCATTER = 16f;
        public const float XP_PER_MUNITION = 50f;

        private static readonly (float minAbility, string labelKey, string hex)[] RatingBuckets =
        {
            (1.00f, "ROCKET_Rating_Excellent", "#4CFF4C"),
            (0.75f, "ROCKET_Rating_Good", "#2E9E2E"),
            (0.50f, "ROCKET_Rating_Average", "#E0E040"),
            (0.25f, "ROCKET_Rating_Poor", "#E08040"),
            (0.00f, "ROCKET_Rating_VeryPoor", "#E04040"),
        };

        private const int NO_RATING_BUCKET = -1;

        private enum PilotBlock : byte
        {
            None,
            NoPilots,
            ZeroManipulation,
            SkillRequired,
        }

        private enum ReasonKind : byte
        {
            None,
            PilotSkill,
            NeedShells,
            NotEnoughFuel,
        }

        private readonly struct DescKey : IEquatable<DescKey>
        {
            private readonly LanguageKey _language;
            private readonly bool _blocked;
            private readonly int _bucket;

            public DescKey(LanguageKey language, bool blocked, int bucket)
            {
                _language = language;
                _blocked = blocked;
                _bucket = bucket;
            }

            public bool Equals(DescKey other) =>
                _language.Equals(other._language) && _blocked == other._blocked && _bucket == other._bucket;
        }

        private readonly struct ReasonKey : IEquatable<ReasonKey>
        {
            private readonly LanguageKey _language;
            private readonly ReasonKind _kind;
            private readonly int _required;
            private readonly int _have;
            private readonly ThingDef _def;
            private readonly float _cost;

            public ReasonKey(LanguageKey language, ReasonKind kind, int required, int have, ThingDef def, float cost)
            {
                _language = language;
                _kind = kind;
                _required = required;
                _have = have;
                _def = def;
                _cost = cost;
            }

            public bool Equals(ReasonKey other) =>
                _language.Equals(other._language) && _kind == other._kind && _required == other._required
                && _have == other._have && _def == other._def && _cost.Equals(other._cost);
        }

        public (Pawn pilot, float ability) BestPilotAndAbility()
        {
            var pilots = Vehicle.PawnsByHandlingType[HandlingType.Movement];
            if (pilots == null || pilots.Count == 0) return (null, 0f);

            var skill = BaseProps.requiredSkill;
            if (skill == null) return (pilots[0], 1f);

            Pawn best = null;
            var bestLevel = -1;
            for (var i = 0; i < pilots.Count; i++)
            {
                var p = pilots[i];
                var record = p.skills?.GetSkill(skill);
                if (record == null || record.TotallyDisabled) continue;
                if (record.Level > bestLevel)
                {
                    best = p;
                    bestLevel = record.Level;
                }
            }
            if (best == null) return (null, 0f);
            return (best, Mathf.Clamp01(bestLevel / 20f));
        }

        protected float BestTargetingAbility() => BestPilotAndAbility().ability;

        private static float ResolveScatterFloat(float baseScatter, float skillScatter, float ability,
            float flyAltitude)
        {
            var floor = Mathf.Max(0f, baseScatter);
            var ceiling = Mathf.Min(flyAltitude, ABSOLUTE_MAX_SCATTER);
            if (skillScatter <= 0f) return Mathf.Min(floor, ceiling);
            var deficit = 1f - Mathf.Clamp01(ability);
            return Mathf.Min(floor + skillScatter * deficit, ceiling);
        }

        protected float ResolveBombScatter()
        {
            return ResolveScatterFloat(
                BaseProps.scatter, BaseProps.skillScatter,
                BestTargetingAbility(), BaseProps.flyAltitude);
        }

        protected int ResolveStrafingSpread(int baseSpread)
        {
            return Mathf.RoundToInt(ResolveScatterFloat(
                baseSpread, BaseProps.skillScatter,
                BestTargetingAbility(), BaseProps.flyAltitude));
        }

        protected void SetTargetingCursor(string firstLine)
        {
            CursorLabel.Current = firstLine;
            var (rating, color) = TargetingRating();
            CursorLabel.SecondLine = BuildAccuracyText(rating, color);
        }

        private const string SKILL_HIGHLIGHT_HEX = "#bb8f04";

        private static string BuildAccuracyText(string rating, Color color)
        {
            var heading = "ROCKET_TargetingAccuracy".Translate().RawText;
            var hex = ColorUtility.ToHtmlStringRGB(color);
            var size = Length(heading) + Length(hex) + Length(rating) + 32;
            var sb = new SpanBuilder(size <= CharBuffer._512 ? stackalloc char[CharBuffer._512] : new char[size]);
            sb.Append(heading);
            sb.Append(": <color=#");
            sb.Append(hex);
            sb.Append('>');
            sb.Append(rating);
            sb.Append("</color>");
            return sb.ToString();
        }

        private string BuildRequiredSkillText()
        {
            var skill = BaseProps.requiredSkill;
            if (skill == null) return null;
            var skillLabel = skill.LabelCap.RawText;
            var size = Length(skillLabel) + 32;
            var sb = new SpanBuilder(size <= CharBuffer._256 ? stackalloc char[CharBuffer._256] : new char[size]);
            sb.Append("<color=");
            sb.Append(SKILL_HIGHLIGHT_HEX);
            sb.Append('>');
            sb.Append(skillLabel);
            sb.Append("</color>");
            return "ROCKET_RequiredSkillLine".Translate(sb.ToString()).RawText;
        }

        private string BuildDesc(bool blocked, int bucket)
        {
            var strikeDesc = TranslateStrikeDesc();
            var skillText = BuildRequiredSkillText();
            string accuracyText = null;
            if (ShowsTargetingAccuracy)
            {
                if (blocked)
                {
                    accuracyText = BuildAccuracyText("ROCKET_Rating_None".Translate(), Color.red);
                }
                else
                {
                    var (rating, color) = RatingFor(bucket);
                    accuracyText = BuildAccuracyText(rating, color);
                }
            }

            var size = Length(strikeDesc) + Length(skillText) + Length(accuracyText) + 8;
            var sb = new SpanBuilder(size <= CharBuffer._1024 ? stackalloc char[CharBuffer._1024] : new char[size]);
            sb.Append(strikeDesc);
            if (skillText != null)
            {
                sb.Append("\n\n");
                sb.Append(skillText);
            }
            if (accuracyText != null)
            {
                sb.Append("\n\n");
                sb.Append(accuracyText);
            }
            return sb.ToString();
        }

        private static int Length(string text) => text?.Length ?? 0;

        private string CachedDesc(PilotBlock pilotBlock)
        {
            var showsAccuracy = ShowsTargetingAccuracy;
            var blocked = showsAccuracy && pilotBlock is not PilotBlock.None;
            var bucket = showsAccuracy && !blocked ? RatingBucket() : NO_RATING_BUCKET;
            var key = new DescKey(LanguageKey.Current, blocked, bucket);
            if (_descText != null && key.Equals(_descKey)) return _descText;
            _descKey = key;
            _descText = BuildDesc(blocked, bucket);
            return _descText;
        }

        /// <summary>Whether the gizmo description carries the targeting-accuracy line.</summary>
        protected virtual bool ShowsTargetingAccuracy => true;

        private int RatingBucket()
        {
            var ability = BestTargetingAbility();
            for (var i = 0; i < RatingBuckets.Length; i++)
            {
                if (ability >= RatingBuckets[i].minAbility) return i;
            }
            return NO_RATING_BUCKET;
        }

        private static (string label, Color color) RatingFor(int bucket)
        {
            if (bucket < 0)
                return (RatingBuckets[RatingBuckets.Length - 1].labelKey.Translate(), Color.red);
            var b = RatingBuckets[bucket];
            ColorUtility.TryParseHtmlString(b.hex, out var col);
            return (b.labelKey.Translate(), col);
        }

        protected (string label, Color color) TargetingRating() => RatingFor(RatingBucket());

        private PilotBlock EvaluatePilots(out int bestLevel)
        {
            bestLevel = -1;
            var pilots = Vehicle.PawnsByHandlingType[HandlingType.Movement];
            if (pilots == null || pilots.Count == 0) return PilotBlock.NoPilots;

            var allZeroManip = true;
            for (var i = 0; i < pilots.Count; i++)
            {
                var manip = pilots[i].health?.capacities?.GetLevel(PawnCapacityDefOf.Manipulation) ?? 0f;
                if (manip > 0f) { allZeroManip = false; break; }
            }
            if (allZeroManip) return PilotBlock.ZeroManipulation;

            var skill = BaseProps.requiredSkill;
            if (skill == null || BaseProps.requiredSkillLevel <= 0) return PilotBlock.None;

            for (var i = 0; i < pilots.Count; i++)
            {
                var record = pilots[i].skills?.GetSkill(skill);
                if (record == null || record.TotallyDisabled) continue;
                if (record.Level > bestLevel) bestLevel = record.Level;
            }
            return bestLevel < BaseProps.requiredSkillLevel ? PilotBlock.SkillRequired : PilotBlock.None;
        }

        private string PilotBlockReason(PilotBlock pilotBlock, int bestLevel)
        {
            if (pilotBlock is PilotBlock.NoPilots) return "ROCKET_NoPilots".Translate();
            if (pilotBlock is PilotBlock.ZeroManipulation) return "ROCKET_PilotZeroManipulation".Translate();
            return CachedReason(ReasonKind.PilotSkill, BaseProps.requiredSkillLevel, bestLevel, null, 0f);
        }

        private string CachedReason(ReasonKind kind, int required, int have, ThingDef def, float cost)
        {
            var key = new ReasonKey(LanguageKey.Current, kind, required, have, def, cost);
            if (_reasonText != null && key.Equals(_reasonKey)) return _reasonText;
            _reasonKey = key;
            _reasonText = kind switch
            {
                ReasonKind.PilotSkill => "ROCKET_PilotSkillRequired".Translate(
                    required, BaseProps.requiredSkill.LabelCap, Mathf.Max(0, have)),
                ReasonKind.NeedShells => "ROCKET_NeedShellsHave".Translate(required, def.label, have),
                _ => "ROCKET_NotEnoughFuel".Translate(cost.ToString("0")),
            };
            return _reasonText;
        }

        public ThingDef SelectedOrdinance
        {
            get => Primary.selectedOrdinance;
            set => Primary.selectedOrdinance = value;
        }

        public bool ShowAllOrdinance
        {
            get => Primary.showAllOrdinance;
            set => Primary.showAllOrdinance = value;
        }

        /// <summary>Appends the vehicle-wide ordinance list, first-seen order, without duplicates.</summary>
        public void GetAvailableOrdinance(List<ThingDef> results)
        {
            var comps = Vehicle.AllComps;
            for (var i = 0; i < comps.Count; i++)
            {
                if (comps[i] is not CompAirstrikeBase b) continue;
                var list = b.BaseProps.ordinance;
                if (list == null) continue;
                for (var j = 0; j < list.Count; j++)
                {
                    var def = list[j];
                    if (def == null || results.Contains(def)) continue;
                    results.Add(def);
                }
            }
        }

        public bool HasAvailableOrdinance()
        {
            var comps = Vehicle.AllComps;
            for (var i = 0; i < comps.Count; i++)
            {
                if (comps[i] is CompAirstrikeBase b
                    && b.BaseProps.ordinance is { Count: > 0 })
                    return true;
            }
            return false;
        }

        private CompAirstrikeBase Primary
        {
            get
            {
                if (field != null) return field;
                var comps = Vehicle.AllComps;
                for (var i = 0; i < comps.Count; i++)
                    if (comps[i] is CompAirstrikeBase b)
                        return field = b;
                return field = this;
            }
        }

        protected float ResolvedFuelCost => ComputeFuelCost(Vehicle.Map);

        protected abstract Gizmo BuildStrikeGizmo();
        protected abstract string TranslateStrikeDesc();
        protected abstract void StartTargeting(Map destMap);
        protected abstract int RequiredShells { get; }
        protected abstract OrdinancePattern Pattern { get; }

        /// <summary>Lets a strike mode attach its own payload to the arrival action before launch.</summary>
        protected virtual void ConfigureArrival(ArrivalAction_BombMap arrival)
        {
        }

        /// <summary>Strike modes that pick from the OrdinanceDef cargo list.</summary>
        public virtual bool RequiresOrdinance => true;

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (_gizmoBuffer.Enumerating) _gizmoBuffer = new GizmoBuffer();
            var gizmos = _gizmoBuffer;
            gizmos.Clear();
            foreach (var g in base.CompGetGizmosExtra())
                gizmos.Add(g);
            if (Vehicle.Faction != Faction.OfPlayer) return gizmos;
            if (!RequiresOrdinance)
            {
                gizmos.Add(BuildStrikeGizmo());
                return gizmos;
            }
            var sel = SelectedOrdinance;
            if (sel == null) return gizmos;
            var allowed = BaseProps.ordinance;
            if (allowed != null && allowed.Contains(sel))
                gizmos.Add(BuildStrikeGizmo());
            return gizmos;
        }

        protected float ComputeFuelCost(Map destMap, int passCount = 1)
        {
            var launcher = Vehicle.CompVehicleLauncher;
            if (launcher == null || Vehicle.CompFueledTravel == null) return 0f;
            var n = Mathf.Max(1, passCount);
            var buzzCost = launcher.FuelNeededToLaunchAtDist(Find.WorldGrid.AverageTileSize)
                           * AirstrikeMod.Settings.fuelScale;
            if (destMap == null || destMap == Vehicle.Map) return buzzCost * n;
            return launcher.FuelNeededToLaunchAtDist(destMap.Tile) * 2f + buzzCost * n;
        }

        /// <summary>Refreshes and returns this comp's single reused command; it runs every frame the vehicle is selected.</summary>
        protected Gizmo BuildLaunchGizmo(string label, Texture2D topIcon,
            int requiredShells, Action onClick, bool useSingleVariantIcon = false,
            ThingDef ammoOverrideDef = null, int ammoOverrideCount = 0,
            Texture2D iconUnderlayOverride = null)
        {
            var launcherComp = Vehicle.CompVehicleLauncher;
            var fuelComp = Vehicle.CompFueledTravel;
            var fuel = fuelComp?.Fuel ?? 0f;
            var cost = ResolvedFuelCost;
            var notEnoughFuel = fuelComp != null && fuel < cost;
            var sel = SelectedOrdinance;
            var ordnanceMode = RequiresOrdinance;
            var countInCargo = ordnanceMode && sel != null ? CountInCargo(sel) : 0;
            var ammoInCargo = ammoOverrideDef != null ? CountInCargo(ammoOverrideDef) : 0;
            var pilotBlock = EvaluatePilots(out var bestLevel);

            var cmd = _launchCommand ??= new Command_AirstrikeLaunch();
            cmd.defaultLabel = label;
            cmd.defaultDesc = CachedDesc(pilotBlock);
            cmd.icon = topIcon;
            cmd.iconUnderlay = iconUnderlayOverride ?? (useSingleVariantIcon
                ? GetSingleVariantIcon(sel)
                : sel?.uiIcon);
            cmd.action = onClick;
            cmd.mouseOver = null;
            cmd.Disabled = false;
            cmd.disabledReason = null;

            if (launcherComp == null)
            {
                cmd.Disable("ROCKET_NoLauncherComp".Translate());
                return cmd;
            }

            _hoverRestriction = launcherComp.launchProtocol?.LaunchProperties?.restriction;
            if (Vehicle.Spawned && _hoverRestriction != null)
                cmd.mouseOver = _hoverDelegate ??= DrawHoverRestriction;

            if (!Vehicle.Drafted)
                cmd.Disable("ROCKET_VehicleNotStarted".Translate());
            else if (pilotBlock is not PilotBlock.None)
                cmd.Disable(PilotBlockReason(pilotBlock, bestLevel));
            else if (!launcherComp.CanLaunchWithCargoCapacity(out var launchReason))
                cmd.Disable(launchReason);
            else if (ordnanceMode && sel == null)
                cmd.Disable("ROCKET_SelectOrdinanceFirst".Translate());
            else if (ordnanceMode && countInCargo < requiredShells)
                cmd.Disable(CachedReason(ReasonKind.NeedShells, requiredShells, countInCargo, sel, 0f));
            else if (ammoOverrideDef != null && ammoInCargo < ammoOverrideCount)
                cmd.Disable(CachedReason(ReasonKind.NeedShells, ammoOverrideCount, ammoInCargo, ammoOverrideDef, 0f));
            else if (notEnoughFuel)
                cmd.Disable(CachedReason(ReasonKind.NotEnoughFuel, 0, 0, null, cost));

            return cmd;
        }

        private void DrawHoverRestriction()
        {
            _hoverRestriction?.DrawRestrictionsTargeter(
                Vehicle, Vehicle.Map, Vehicle.Position, Vehicle.Rotation);
        }

        protected void PickDestinationMap(Action<Map> onPicked)
        {
            var maps = Find.Maps;
            if (maps == null || maps.Count <= 1)
            {
                onPicked(Vehicle.Map);
                return;
            }

            var options = new List<FloatMenuOption>(maps.Count);
            for (var i = 0; i < maps.Count; i++)
            {
                var map = maps[i];
                if (map?.Parent == null) continue;
                options.Add(BuildMapOption(map, onPicked));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private FloatMenuOption BuildMapOption(Map destMap, Action<Map> onPicked)
        {
            var sameMap = destMap == Vehicle.Map;
            var launcher = Vehicle.CompVehicleLauncher;
            var fuelComp = Vehicle.CompFueledTravel;
            var fuel = fuelComp?.Fuel ?? 0f;
            var fuelCost = ComputeFuelCost(destMap);
            var notEnoughFuel = fuelComp != null && fuel < fuelCost;

            var tileDist = 0;
            var outOfRange = false;
            if (!sameMap && launcher != null)
            {
                tileDist = Mathf.RoundToInt(
                    Find.WorldGrid.ApproxDistanceInTiles(Vehicle.Map.Tile, destMap.Tile));
                outOfRange = launcher.MaxLaunchDistance > 0 && tileDist > launcher.MaxLaunchDistance;
            }

            var detail = sameMap
                ? "ROCKET_ThisMap".Translate().Resolve()
                : "ROCKET_MapDistanceFuel".Translate(
                    tileDist, fuelCost.ToString("0")).Resolve();
            var label = "ROCKET_MapOptionLabel".Translate(
                destMap.Parent.LabelCap, detail).Resolve();
            string disableReason = null;
            if (outOfRange)
                disableReason = "ROCKET_OutOfRange".Translate();
            else if (notEnoughFuel)
                disableReason = "ROCKET_NeedsFuel".Translate(fuelCost.ToString("0"));
            if (disableReason != null)
                label = "ROCKET_MapOptionDisabled".Translate(label, disableReason).Resolve();

            Action action = disableReason == null ? (() => onPicked(destMap)) : null;
            return new FloatMenuOption(label, action);
        }

        protected void LaunchStrike(Map destMap, List<BombingSegment> segments,
            Map originalMap, StrafingPayload strafing = null)
        {
            OnTargetsChosen(destMap, segments, Vehicle.Position,
                Vehicle.Rotation, strafing);
            RestoreCurrentMap(originalMap);
        }

        protected static void RestoreCurrentMap(Map originalMap)
        {
            if (originalMap != null && Current.Game.CurrentMap != originalMap)
                Current.Game.CurrentMap = originalMap;
        }

        private void OnTargetsChosen(Map destMap, List<BombingSegment> segments,
            LocalTargetInfo landingTarget, Rot4 landingRot, StrafingPayload strafing)
        {
            if (segments == null || segments.Count == 0) return;

            var totalBombs = 0;
            for (var i = 0; i < segments.Count; i++)
                totalBombs += segments[i].bombCells?.Count ?? 0;
            if (totalBombs == 0) return;

            var sel = SelectedOrdinance;
            if (RequiresOrdinance)
            {
                if (sel == null)
                {
                    Messages.Message("ROCKET_NoOrdinanceSelected".Translate(),
                        MessageTypeDefOf.RejectInput, false);
                    return;
                }

                if (!ConsumeFromCargo(sel, totalBombs))
                {
                    Messages.Message(
                        "ROCKET_NeedShells".Translate(totalBombs, sel.label),
                        MessageTypeDefOf.RejectInput, false);
                    return;
                }
            }
            else if (strafing != null && strafing.ammoDef != null && strafing.ammoCount > 0)
            {
                var totalAmmo = strafing.ammoCount * segments.Count;
                if (!ConsumeFromCargo(strafing.ammoDef, totalAmmo))
                {
                    Messages.Message(
                        "ROCKET_NeedShells".Translate(totalAmmo, strafing.ammoDef.label),
                        MessageTypeDefOf.RejectInput, false);
                    return;
                }
            }

            var crossMap = destMap != Vehicle.Map;
            var originMapParent = Vehicle.Map.Parent;
            var destMapParent = destMap.Parent;
            var inPlace = BaseProps.inPlaceSortie && !crossMap;

            Vehicle.CompFueledTravel?.ConsumeFuel(ComputeFuelCost(destMap, segments.Count));

            var pilots = Vehicle.PawnsByHandlingType[HandlingType.Movement];
            for (var i = 0; i < pilots.Count; i++)
                pilots[i].records.Increment(AirstrikeDefOf.RocketsAirstrike_SortiesFlown);
            var (chosenPilot, _) = BestPilotAndAbility();

            BombingSpeedManager.MarkFast(Vehicle, Vehicle.Rotation);

            var resolvedScatter = ResolveBombScatter();
            var resolvedStrafingSpread = strafing != null
                ? ResolveStrafingSpread(strafing.spreadCells)
                : 0;

            var arrival = new ArrivalAction_BombMap(
                Vehicle,
                destMapParent,
                segments: segments,
                pattern: Pattern,
                returnCell: landingTarget.Cell,
                returnRot: landingRot,
                bombingSkyfallerDef: BaseProps.skyfallerBombing
                                     ?? Vehicle.CompVehicleLauncher.Props.skyfallerStrafing,
                ordinance: sel,
                scatter: resolvedScatter,
                originMapParent: crossMap ? originMapParent : null,
                flyAltitude: BaseProps.flyAltitude,
                sortieSpeedMultiplier: BaseProps.sortieSpeedMultiplier,
                bombFireSound: BaseProps.bombFireSound,
                chosenPilot: chosenPilot,
                xpSkill: BaseProps.requiredSkill,
                strafingProjectileDef: strafing?.projectileDef,
                strafingLeadCells: strafing?.leadCells ?? 0,
                strafingFireSound: strafing?.fireSound,
                strafingBulletsPerRound: strafing?.bulletsPerRound ?? 1,
                strafingSpreadCells: resolvedStrafingSpread,
                strafingFireOriginOffset: strafing?.fireOriginOffset ?? 3,
                strafingRunWidth: strafing?.runWidth ?? 1,
                inPlaceAnchor: inPlace ? Vehicle.Position : (IntVec3?)null,
                inPlaceForward: inPlace ? Vehicle.Rotation : (Rot4?)null,
                hoverApproachCells: BaseProps.hoverApproachCells,
                hoverTakeoffTicks: BaseProps.hoverTakeoffTicks,
                hoverLandingTicks: BaseProps.hoverLandingTicks);
            ConfigureArrival(arrival);

            if (inPlace)
            {
                LaunchHover(arrival);
                return;
            }

            var targetData = new TargetData<GlobalTargetInfo>();
            targetData.targets.Add(new GlobalTargetInfo(destMap.Tile));

            Vehicle.CompVehicleLauncher.Launch(targetData, arrival);
        }

        protected void LaunchHover(IHoverArrival arrival)
        {
            var launcher = Vehicle.CompVehicleLauncher;
            launcher.inFlight = true;

            var skyfaller = (VehicleSkyfaller_HoverLaunch)
                VehicleSkyfallerMaker.MakeSkyfaller(AirstrikeDefOf.ROCKET_HoverLaunch, Vehicle);
            skyfaller.arrivalAction = (VehicleArrivalAction)arrival;
            skyfaller.createWorldObject = false;

            GenSpawn.Spawn(skyfaller, Vehicle.Position, Vehicle.Map, Vehicle.Rotation);
        }

        public int CountInCargo(ThingDef def)
        {
            if (def == null) return 0;
            var container = Vehicle.inventory?.innerContainer;
            if (container == null) return 0;
            var total = 0;
            var n = container.Count;
            for (var i = 0; i < n; i++)
            {
                var t = container[i];
                if (t.def == def) total += t.stackCount;
            }
            return total;
        }

        private bool ConsumeFromCargo(ThingDef def, int count)
        {
            if (def == null || count <= 0) return false;
            if (CountInCargo(def) < count) return false;

            var container = Vehicle.inventory?.innerContainer;
            if (container == null) return false;

            var remaining = count;
            for (var i = container.Count - 1; i >= 0 && remaining > 0; i--)
            {
                var t = container[i];
                if (t.def != def || t.stackCount <= 0) continue;

                var take = Math.Min(remaining, t.stackCount);
                var piece = t.SplitOff(take);
                if (piece != null && !piece.Destroyed)
                    piece.Destroy(DestroyMode.Vanish);
                remaining -= take;
            }
            return remaining == 0;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            // Only the primary's value is read at runtime; secondaries scribe null.
            Scribe_Defs.Look(ref selectedOrdinance, nameof(selectedOrdinance));
            Scribe_Values.Look(ref showAllOrdinance, nameof(showAllOrdinance), true);
        }
    }

    /// <summary>Reusable gizmo sequence that enumerates itself; a second enumeration started while one is open gets a private copy.</summary>
    internal sealed class GizmoBuffer : IEnumerable<Gizmo>, IEnumerator<Gizmo>
    {
        private readonly List<Gizmo> _items = new();
        private int _index;

        public bool Enumerating { get; private set; }

        public Gizmo Current => _items[_index];

        object IEnumerator.Current => Current;

        public void Clear() => _items.Clear();

        public void Add(Gizmo gizmo) => _items.Add(gizmo);

        public IEnumerator<Gizmo> GetEnumerator()
        {
            if (Enumerating) return new List<Gizmo>(_items).GetEnumerator();
            Enumerating = true;
            _index = -1;
            return this;
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public bool MoveNext()
        {
            if (++_index < _items.Count) return true;
            Enumerating = false;
            return false;
        }

        public void Reset() => _index = -1;

        public void Dispose() => Enumerating = false;
    }
}
