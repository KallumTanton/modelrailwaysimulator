# Turnouts: geometry, compatibility and validation

The placement catalogue follows the Hornby OO basis documented in [the part/counterpart table](track-catalogue.md). It offers Small and Large LH/RH Turnouts. Earlier PECO-based geometry is retained solely for loading existing work.

## Small turnout and existing curves

A Small Turnout has two analytic paths starting at the same toe:

- Through: a 168 mm straight. Its centreline, endpoint and exit tangent equal a Single Straight exactly.
- Branch: a 438 mm radius circular arc through 22.5 degrees. Its centreline, path length, endpoint and exit tangent equal a Radius 2 Single Curve, mirrored for LH.

Thus a small turnout can replace a single **second-radius** curve in a circle while preserving the branch connections. It cannot replace a first-radius curve: that curve has a 371 mm radius and different endpoints. A small turnout can also replace a Single Straight while preserving the through connections. The unused third port can receive a siding. All three endpoints participate in snapping, independently of the selected route.

For an LH substitution the ordinary curve can be oriented end-for-end; the regression tests construct both handed circles and traverse them in both directions. Tests also replace two separate curves in the same sixteen-piece circle, check loop closure, conduct DC around the loop and round-trip the entire connected layout.

A double curve equals two matching single arcs. A Double Straight remains the published 335 mm, whereas two 168 mm singles total 336 mm. They are not numerically identical in this planning model. Never compensate by rounding or stretching stored positions.

The small branch heel is at `x = hand * 438 * (1 - cos(pi/8))`, `z = 438 * sin(pi/8)`, about 33.341 mm across and 167.615 mm forward. The straight heel is at `(0, 168)`. They intentionally have different longitudinal coordinates. Forcing both heels onto z = 168 would destroy exact curve substitution.

A matching opposed-point crossover joins at twice the branch-heel coordinates. Its track separation is `2 * 438 * (1 - cos(pi/8))`, about 66.682 mm, compared with the nominal 67 mm difference between the published concentric curve radii. This small catalogue-rounding discrepancy is retained and documented. Exact small-point/second-radius-curve substitution is verified; universal exact closure for every combination of nominal commercial parts is not promised.

## Large turnout

The Large Turnout through route is 245 mm. Its branch starts with a R852 arc turning 11.25 degrees, followed by a tangent extension:

```
a = pi / 16
radius = 852
through = 245
tail = (through - radius * sin(a)) / cos(a)
branchLength = radius * a + tail
heelX = hand * (radius * (1 - cos(a)) + tail * sin(a))
heelZ = through
```

The tail is approximately 80.3264967535694 mm. The full double calculation is stored/exported without that display rounding. The published radius describes the curved section, not the whole turnout. The 11.25-degree figure is the branch exit angle, not a separately measured frog crossing angle.

This turnout is not interchangeable with a 22.5-degree first-, second- or third-radius curve or a 168/335 mm straight. A bare large-radius curve is also shorter than its whole branch because of the tangent extension. The supporting large-radius curve and short tangent are not separate catalogue items in this iteration.

## Operation, electrical routing and stock

Ports are 0 common toe, 1 through heel and 2 branch heel. Route 0 traverses toe/through; route 1 traverses toe/branch. Select a laid point and press **U**, or use the Track panel button. U also operates selected uncoupling ramps. The action is a single undo transaction.

The active toe/heel pair conducts two-rail analogue DC. The inactive heel is isolated from the common toe and can be independently back-fed. A simplified 6 mm insulated-frog interval has no pickup voltage; multiple axle pickups can bridge it. Supply conflicts and orientation reversal use the same route graph as ordinary rails.

In the conduction view, moving indicators and rail colours through a point follow its selected route. An inactive heel can still receive voltage around a loop or from a separate controller. Its terminal rail segments show that voltage, while the disconnected route body remains grey and has no travelling indicator. Active rails render above inactive rails at the shared toe. This distinguishes a live back-fed heel from a conducting path through the switch.

For reliable switched siding power, connect the controller to the common/toe side, or attach its feeder directly to the point using **Power > Connect feeder**, then click the point. A direct point feeder connects to its common input and supplies whichever route is selected. Feeding only the straight heel does not supply the branch when Branch is selected: the controller's side stays live but is isolated from the selected path. This also applies when the point's toe has no attached track. The Track panel's point power readout shows the selected route voltage and warns when an inactive heel is live while the common input is isolated.

The conduction regression suite includes this saved-layout arrangement for every current turnout profile. It checks the unpowered branch locomotive with a heel feeder, powered branch after reconnection to the common input, isolation of the unselected straight, switching power back to Through, matching indicators and save/load of the common feeder. Live checks against a 42-piece saved layout reproduced both stationary locomotives and confirmed both receive drive after the two feeder references are moved to their common point inputs. Layout geometry and vehicle positions need no changes. Ignored captures: `Artifacts/saved-layout-isolated-feed.png` and `Artifacts/saved-layout-common-feed.png`.

A cursor stores its route ID and double path distance. Entry from an inactive heel is blocked. Wheels, bogies and coupled stock follow the selected analytic path; the complete consist stops before an unavailable endpoint. Switching is locked while a vehicle footprint or coupler overhang occupies the point, including overhang at a closed heel. Switching does not alter physical pose or links. Moving a connected circuit includes both branches regardless of switch state.

## Precision and existing layouts

Coordinates and dimensions are authoritative double millimetres, yaw is double radians, and geometry uses System.Math. Only presentation converts to float metres. Port locations come from their respective analytic routes; they are never inferred from rendered meshes.

JSON version 4 adds `geometryId` and `branchTailMm`, preserving radius, angle, handedness, lead, heel offset, route selection and all three reciprocal connections. CSV includes the exact branch endpoint, path length, tangent length and geometry profile. Bit-exact numeric round trips use invariant `R` formatting and the DataContract JSON reader.

Versions 1 and 2 remain supported. Version 3's six old turnout IDs load as `fitted-turnout-v1` profiles with their original authored 185/219/259 mm lengths, 610/914/1524 mm nominal radii, 12-degree exit angles, leads and 25.4 mm heel offsets. These generic load-only definitions preserve poses, stock route distances, links and old geometry; re-saving writes version 4 and retains the legacy profile. Newly placed parts have distinct IDs. There is no automatic geometric conversion of an existing point or its attached layout.

For current profiles the radius is the analytic arc radius. For legacy fitted profiles the nominal radius and reconstructed branch arc radius remain distinct, and the original footprint calculation is retained. Loading still validates authored dimensions, reciprocal links, coincidence, stock fit and profile metadata. Unknown or altered geometry is rejected.

## Verification

`TurnoutVerification.RunAll()` passes 617 assertions for four current profiles, six preserved legacy profiles, all three snap ports, rigid circuit motion, both travel directions, selected/inactive heel entry, DC routing/conflicts, frog pickup, occupancy locks, complete trains, persistence/history and modular substitutions. The current core and editing suites pass 784 and 251 assertions respectively; see [validation](validation.md) for the current combined totals.

Live verification uses **Room > Templates > Turnout Junction**: four connected tracks, one loco, two coupled wagons and an analogue controller. Filter Straight/Curve/Point, select the point and use U to change route, then use D and throttle to drive through it. Clear stock before switching again. CLI verification also checks advancing frames, current console errors and a Game-view capture. See [the additional siding loops](templates.md) for closed circuits with small and large turnouts.

Checked in the running Editor on 4 November 2026: all three point ports connected; all four tracks fit the board; both wagon couplings were retained. The three vehicles traversed the branch and stopped together at its open end with all wheelsets valid. Filters displayed 2/6/4 parts respectively. A synthetic U key event switched the cleared point to Through; undo restored Branch and redo restored Through. Frames advanced from 4,299 to 22,451 during these checks. Current console errors and warnings were both zero. The inspected capture is `Artifacts/modular-turnout-conduction.png` (ignored). Play mode and temporary auto-tick were stopped after verification; the original keyboard device was restored.

## Physical fitting update — 8 November 2026

Nominal authored dimensions above remain unchanged. Explicit longitudinal joint fitting accommodates feasible small loop mismatches without stretching track geometry. Current play-testing defaults are 1 mm per eligible joint and 10 mm total per connected circuit. Version 5 introduced joint allowances and fitting profiles; version 9 added double-precision track elevation. Later schema versions preserve both. See [physical track fitting](track-fitting.md) for bounds, profile assignment, analytic traversal, persistence and verification.
