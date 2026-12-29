# Paradrop

## Goal

An opt-in sortie that flies an aircraft along a player-drawn line and drops selected passengers by parachute, one per drop point, then returns and lands like a bombing run. It works on the home map and across maps.

## Player flow

1. Passengers board an aircraft that has the paradrop comp.
2. The new **Paradrop** tab lists everyone aboard, grouped by seat, with a checkbox per pawn. Pilots are listed but greyed out.
3. The **Paradrop** gizmo opens the same map picker and line targeter as the bombing run. The line has one drop point per selected jumper.
4. The aircraft takes off, flies the line, and each jumper leaves at their drop point under a parachute.
5. Jumpers land, colonists drafted. The aircraft returns to its landing spot with the pilots and anyone not selected.

## Decisions

| Topic | Decision |
|---|---|
| Who can jump | Any pawn aboard that is not in a seat with the `Movement` handling type and is not downed. Selection is per pawn. |
| Targeting | One line, jumpers evenly spaced in tab order. No Shift+click chaining. |
| Bad landing cells | The line is rejected if a drop point is out of bounds or under a roof the aircraft cannot overfly. At drop time each jumper lands on the nearest standable, unroofed cell. |
| Risk | A small chance of a landing injury per jumper, reduced by pilot skill. A mod setting turns it off. |
| Scatter | Same scatter and skill scaling as bombs. |
| First aircraft | Vanilla Vehicles Expanded Smuggler (1 pilot, 3 passengers), patched in `1.7/Patches/Vehicle_Patches.xml`. |
| Versions | 1.7 only. The 1.6 folder stays frozen. |

## Design

### Reuse

- **Flight:** `VehicleSkyfaller_Bombing` and `ArrivalAction_BombMap` unchanged in shape. A new `OrdinancePattern.Paradrop` routes `FireAtCell` to a new `DropJumper(cell)` instead of `DropBomb`.
- **Targeting:** `BombingRunTargeter`, called with `dropCount` = number of selected jumpers, `maxChain` = 1 and no ordinance. Spacing comes from a new `dropSpacingCells` property because there is no explosion radius to derive it from.
- **Parachute:** Vehicle Framework's `AirdropSkyfaller` class and its abstract `AerialVehicleAirdrop` def, which already draw the pawn, canopy, ropes and shadow. The mod adds its own `ROCKET_Paratrooper` def on top so descent height matches the aircraft. No new art for the descent.

### New pieces

- `CompProperties_AirstrikeParadrop` / `CompAirstrikeParadrop : CompAirstrikeBase`
  - `RequiresOrdinance` is false; `Pattern` is `Paradrop`; `RequiredShells` is 0.
  - Properties: `dropSpacingCells` (default 3), `injuryChance` (default 0.08), `skillInjuryFactor` (how far pilot skill reduces it), plus the inherited skill, scatter, altitude and speed fields.
  - Holds `List<Pawn> jumpers`, saved by reference. Entries that are no longer aboard or have moved to a pilot seat are pruned when the tab draws and at launch.
  - The gizmo is disabled with a reason when no jumper is selected.
- `ITab_Vehicle_Paradrop`
  - Injected by the existing `VehicleDef.ResolveReferences` patch when the def has the paradrop comp. That patch also stops adding the Ordinance tab for paradrop-only aircraft.
  - Rows are built into reused lists; labels are cached per pawn. No per-frame allocation.
- `VehicleSkyfaller_Bombing.DropJumper(cell)`
  - Takes the next jumper from a saved list, applies scatter, finds the landing cell, removes them from the vehicle with `VehiclePawn.RemovePawn`, and spawns a `ParadropSkyfaller`. A jumper with no landing cell in range stays aboard.
  - If the pawn is gone, dead or downed by then, the drop point is skipped.
- `ParadropSkyfaller : AirdropSkyfaller`
  - The thing class of `ROCKET_Paratrooper`. Carries the resolved injury chance and damage, drafts player colonists and rolls the landing injury on touchdown. No Harmony patch or tracking set is needed.
- Text and icon
  - Language keys for the tab, gizmo, description, disable reasons, injury message and setting.
  - `Textures/UI/ButtonParadrop.png`, matching the four existing button icons.

### Data flow

`CompAirstrikeParadrop.jumpers` → copied into `ArrivalAction_BombMap` at launch → copied into `VehicleSkyfaller_Bombing` on arrival → consumed one per drop point. Both carriers save the list by reference; the pawns stay deep-saved inside the vehicle until they jump.

## Risks

- **Removing a pawn from an unspawned vehicle.** `DisembarkPawn` refuses when the vehicle is not spawned, so the drop uses `RemovePawn`. This is the least certain step and is the first thing to prove in the game.
- **Saving mid-drop.** A jumper under canopy is inside a normal skyfaller and should save; the mod's own tracking set and jumper lists need a reload test at takeoff, mid-line and during descent.
- **Vehicle Framework changes.** The parachute class and abstract def are public in VF 1.7 but are new there; a rename would break the mod's def at load.
- **Cross-map drops onto hostile maps.** Jumpers arrive without the aircraft. This is intended; the README will say so.

## Out of scope

- Cargo and supply drops.
- Chained lines and single-point drops.
- Paradrop from the hover-launch path (Mosquito and other helicopters).
- Passenger seats on the mod's own aircraft.
- A 1.6 build.

## Verification

Extend the throwaway harness to spawn a crewed Smuggler with three passengers and run:

1. Same-map drop of three jumpers: all three land spawned, drafted, within scatter of their drop points; the aircraft lands with only the pilot aboard.
2. Partial selection (one of three): two passengers return with the aircraft.
3. Line under a roofed area: jumpers land on the nearest unroofed cells.
4. Injury chance forced to 1 and to 0.
5. Save and reload at takeoff, mid-line and during descent: totals match an uninterrupted run and nobody is lost.
6. The existing seven-sortie regression still passes with unchanged timings.

The tab layout, the canopy rendering and the icon need to be checked by eye.
