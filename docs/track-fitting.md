# Physical track fitting

Track fitting is available through ordinary track placement, connected-circuit movement and exact-pose placement. It handles nominal length differences such as **2 Double Straights + 1 Single Straight + a small turnout through route = 1,006 mm**, opposite **3 Double Straights = 1,005 mm**. The shorter side can take up the difference through small longitudinal joint adjustments; a fit is accepted only if every affected joint and the complete connected circuit satisfy their profiles.

## Limits and configuration

The current play-testing `TrackFittingProfile` defaults are:

| Setting | Default | Meaning |
| --- | --- | --- |
| `longitudinalAdjustmentPerJointMm` | 1 mm | Maximum full separation at one eligible physical joint. |
| `maximumCircuitAdjustmentMm` | 10 mm | Sum of adjustments over the connected physical circuit, counting each reciprocal joint once. |
| `eligible` | true | Both components must allow adjustment at a joint. Exact connections remain possible when fitting is disabled. |

**Board > Physical Track Fitting** exposes both default limits, with a shortcut from Room. Changes are undoable and saved with the layout. Reducing a limit below an existing fit is rejected; it does not silently move or disconnect existing work. Zero disables the corresponding adjustment allowance. Templates retain the current fitting settings.

These are physical millimetres, independent of scale ratio, gauge, renderer units or manufacturer. The 1 mm / 10 mm values are intentional starting points from play testing and may be refined as more layouts are tested; they are not measured product specifications. Track compatibility is still checked by the existing connection layer; fitting does not make incompatible gauges connect.

Each layout owns `layout.fitting`, a `TrackFittingSettings`. Resolution order, highest priority first:

1. `TrackModel.fittingOverride` for an individual placed component.
2. `fitting.components[TrackDefinition.id]` for a component definition.
3. `fitting.catalogues[TrackDefinition.catalogueId]`.
4. `fitting.trackSystems[TrackDefinition.trackSystemId]`.
5. `fitting.defaultProfile`.

For example, configuration code can assign `layout.fitting.catalogues["custom-catalogue"] = new TrackFittingProfile { id = "custom-fitting", longitudinalAdjustmentPerJointMm = 0.2, maximumCircuitAdjustmentMm = 1.5 };`. Component definitions supply their generic catalogue/system identities. The current catalogue uses `standard` for both. Register future definitions and their scale data through the existing catalogue mechanism; the fitting solver itself does not look up scale or gauge.

At a joint the lower of the two resolved per-joint limits applies. The lowest resolved circuit limit among the connected pieces bounds the complete physical component, including inactive turnout branches and every contained loop. Separate, unconnected circuits have independent budgets. Saved fitting profiles retain their configured values.

## Geometry and solver

`Core/TrackFitting.cs` provides the common fitting service. It treats every track piece, including all three ports of a turnout, as a rigid body. Straight length, arc radius/angle, turnout footprint and yaw are never stretched, rounded or reauthored to make a connection. Only double-precision translations and explicit joint allowances change.

The prototype models **non-negative longitudinal joiner clearances**, from zero (fully seated) to the per-joint limit. It can reduce previously allocated clearance back toward zero during a later fit. It does not permit negative overlap, bend curves, change turnout angles, introduce lateral joint offsets, or use angular play. This provides the requested length accommodation without claiming material elasticity or unmeasured mechanical tolerances.

Each joint stores its full adjustment on both reciprocal endpoint records, with exactly equal double values. Each adjacent analytic path owns half the joiner length. The effective connected endpoint is their shared midpoint; the nominal body endpoints remain distinct by the recorded clearance. The presentation draws the short joiner extensions, and traversal includes those lengths, so wheels do not teleport across a geometric gap. Route lengths, nearest-track queries, couplers, ramps, occupied-point checks and frog pickup offsets consume this fitted path. Existing stock and ramps retain their position measured along the authored body when the path's start extension changes.

The solver builds cycle closure equations from a spanning tree over the complete physical component, with both branches of turnouts represented. It uses deterministic double-precision projections to find a feasible set of bounded adjustments satisfying all cycles and the shared circuit budget. It keeps the target piece fixed, proposes translations for the rest, and checks closure to `1e-8` mm, board bounds, stock, couplings and ramps before retaining the result. A rejected proposal restores poses, links, adjustment values and stock/ramp cursors exactly. Iteration and matrix-size limits produce an explicit rejection if a complex case cannot be solved; no approximate connection is committed.

New exact joins use `1e-8` mm geometric tolerance. Ordinary endpoint snapping still captures nearby placement candidates; that capture distance is **not** an allowance for connecting a gap. A fit that cannot satisfy the constraints remains unconnected and reports why. Placement of a piece and any distributed fitting share the existing single undo transaction.

An integrated double level crossing adds a rigid translation constraint between its two rail bodies. If the fit reaches either line, the solver can use eligible joints on both lines while preserving the crossing's authored rail spacing and alignment. The crossing constraint adds no electrical or traversal connection and consumes no joint allowance. Separate physical circuits still have separate budgets until a physical joint connects them.

Level seams can distribute fitting adjustments even in circuits that include gradients. At a sloping seam, the existing height difference and common slope determine the longitudinal clearance. Previously fitted sloping seams keep their saved clearance. The solver retains each piece's authored elevation, grade, and yaw, and checks that every resulting seam closes in 3D. Stock, ramps, and track-anchored measurements follow the developed length of the joiner.

When allowances prevent a fit, the placement message reports the largest joint and highest circuit total from a feasible longitudinal solution. It rounds upward to 0.001 mm so the displayed allowances can be entered directly. The figures describe one workable solution. Angular mismatch, incompatible geometry and unavailable eligible joints can prevent closure regardless of the numerical limits.

Detaching or deleting a joint clears its adjustment on both ends, while preserving internal adjustments in a retained selection. Circuit movement rotates/translates existing fitted geometry rigidly. Reconnecting uses the current total budget, rather than incrementing an allowance each time. Switching a turnout never changes its stored pose, connections or fitting.

## Persistence and exports

Layout version 5 introduced persisted profile assignments, per-instance overrides, generic system/catalogue identities and each port's `jointAdjustmentsMm`. Version 9 added track elevation, and versions 10–20 retain both elevation and fitting data. Dimensions, poses, profiles and adjustments use invariant `R` double formatting and the existing .NET JSON reader. Loading validates eligibility, limits, reciprocal values, effective 3D endpoint closure and the total circuit budget. It restores the recorded solution and does not rerun the solver.

Versions 1–4 still load with zero adjustments and the prototype default profile; versions 1–8 load track elevation as zero. Their original dimensions, origins, links and legacy turnout geometry remain intact. Re-saving selects schema version 18, 19 or 20 according to whether the layout contains terrain and whether a canvas has moved. Existing version 4 geometry/frog metadata remains required and unchanged.

Construction CSV preserves the original authored length/radius/angle columns and adds 3D track poses/endpoints, per-port adjustments, fitted route lengths, profile identity, per-joint limit and circuit limit. Values are exported in millimetres without display rounding. A joint appears at both connected ports, so consumers must count it only once when summing a circuit.

## Verification

Run `ModelRailway.Editor.TrackFittingVerification.RunAll()` or **Railway > Verify physical track fitting**, together with the existing core, editing/coupling, turnout, template and conduction suites.

The fitting suite covers the 1,006/1,005 mm example; exact four-joint capacity; joint and circuit budget rejection; unchanged authored geometry; physical continuity in both directions; full laps and coupled running; reversed joins; multi-loop budgets; repeated reconnection; occupied layouts; atomic failure; component/system/catalogue precedence; different physical gauges and scale ratios; malformed save rejection; legacy versions; bit-exact saves, undo/redo and detached-layout round trips; and exact circles remaining unchanged.

### Latest verification — 17 November 2026

Unity 6000.6.6f1 and Unity CLI 1.0.0-beta.17 compiled the implementation with zero errors or warnings. The fitting suite passes **315 assertions**. See [validation](validation.md) for the current results across all suites.

### Live fitting checks — 8 November 2026

Live Play-mode checks used the production final-piece placement and Room button handlers. The 1,006/1,005 mm example closed with 1.0828427123669342 mm accumulated adjustment and a largest joint of 0.19999999998010018 mm. Placement undo/redo restored the complete before/after JSON exactly. Applying 0.3/2.5 mm limits, undoing to 0.25/2 mm, redoing and rejecting 0.01/0.1 mm limits all behaved correctly.

A coupled locomotive and wagon ran at 104 mm/s on the fitted loop. Frames advanced from 11,226 through 13,804, all wheelsets remained occupiable, and 28 rendered half-joint rail segments were present. One EventSystem was active. The final current Unity console showed zero errors, zero warnings and no compilation failure. The inspected Room and conduction captures are `Artifacts/fitting-room.png` and `Artifacts/fitting-conduction.png`; these and the temporary live verification script are ignored by Git. Play mode was stopped afterwards, restoring the original Garage scene without saving the temporary layout.
