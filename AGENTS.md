# Model Railway Simulator

Use the Unity CLI skill. Pin all Editor commands to this project. Drive scene and asset creation through the running Editor; keep runtime C# in Assets/Railway.

## Units and precision

- One Unity unit is one metre.
- AUTHORITATIVE layout/path coordinates and authored dimensions are double millimetres in world axes X (across), Y (elevation), Z (along the board); rotations are double radians. Legacy planar geometry occupies Y=0. Use System.Math for geometry.
- Unity Transform, Vector3, Mathf, Euler angles and float values are presentation/input boundaries only. NEVER derive saved layout poses, snapping or spline distances from rendered transforms.
- Persist doubles with invariant culture and round-trip formatting (R). Preserve authored dimensions, stable piece IDs and explicit reciprocal endpoint connections.
- Closed circles and save/load must be tested in double precision. Export construction measurements in millimetres without display rounding.
- Gauge and scale are separate data (OO initially 16.5 mm, 1:76.2). Do not hardcode OO into traversal or conduction.

## Architecture

Core owns geometry, topology, electrical state, constrained wheelsets and persistence. Presentation consumes core data; it never owns precision.
Keep each MonoBehaviour in its own identically named file.
Two-rail analogue DC is the first IElectricalSystem. Opposite-polarity supplies fault and de-energize the connected component. Off disconnects the supply.
Endpoint links are reciprocal and orientation-aware; final placement checks both ends to close loops.
Turnouts have three physical endpoints (0 toe, 1 through heel, 2 branch heel) and two route-specific analytic paths. Iterate links.Length, never assume two physical ports. Snap all endpoints independently; switching must not change the stored physical pose or links.
TrackCursor.route identifies the traversed path; route length, direction, pickup voltage and distances must use that path. Closed heels block traversal. Physical circuit movement includes both branches, regardless of selected route.
Track geometry implements ITrackPath3D in local coordinates. World path positions and unit tangents stay double precision through TrackModel and TrackCursor. Track elevation is the authored start height. Optional version 10 grade profiles on straights and curves preserve the catalogue plan footprint and define height and end slopes over it. Track cursors measure developed 3D length. Preserve zero-height migration for layouts before version 9 and level geometry before version 10. The planar fitting solver must leave graded circuits alone.
Points use analogue insulated frogs with switched route buses. Motor power comes from available axle pickups. Lock point changes while any stock footprint or coupler overhang occupies it, including at an inactive heel. U switches selected points and ramps as one history transaction.
Conduction rendering must follow the selected turnout path. A back-fed inactive heel may retain voltage, but cannot animate through the switch; show only its terminal voltage, with its route body grey. Keep active rails above inactive rails at the shared toe. Run ConductionViewVerification for both switch positions, all current profiles and loop/separate-feeder back-feeds.
Current catalogue follows Hornby OO planning dimensions: small turnouts have a 168 mm through route and R438/22.5-degree branch, identical to a single second-radius curve. Large turnouts have a 245 mm through route and R852/11.25-degree arc followed by a tangent extension. Branch and through heels need not share a longitudinal coordinate. See docs/track-catalogue.md and docs/turnouts.md. Preserve older fitted profiles for loading only; never silently reinterpret saved geometry.
All axle contacts stay on analytic track curves. Stop at unconnected ends; do not derail.
Running gear supports up to four fixed axles per group and up to three axles per pivoting bogie. Authored offsets define wheel contacts on the analytic path. Bogie orientation comes from its outer wheel contacts, and two-bogie bodies follow the pivot chord. Persist stock kind and running gear, including pivots and wheel radius. Catalogue clearances and weights are prototype values.
RollingStockModel is the shared model; LayoutSession.Stock includes locomotives and wagons. Never advance a coupled loco independently in the live simulation: CouplingSystem constrains the complete consist and every axle before committing movement.
Tension locks retain load under pulling. Raised ramps lift slack hooks; temporary buffer contacts still transmit compression. Coupler and ramp positions use double analytic route distances, including reversed vehicles.
TrackMovement operates on unions of complete connected components. Preserve internal links when detaching a selection. Click selects; a drag threshold begins movement. Delete detaches connected selections before deleting them.
Record completed user edits with LayoutHistory, using the round-trip layout serializer. Cancelled gestures restore the original snapshot, new branches clear redo, and each drag/throttle gesture consumes one slot. Default history capacity is 10, configurable.
Templates are built in Core/LayoutTemplates.cs using authored double geometry. Room > Templates lists all shared definitions. Loading is one undo transaction including any board enlargement; controllers start Off. The modal blocks background controls and pauses train motion. Keep all three turnout ports connected in siding templates and stock clear of points at startup.
Use only generic catalogue names, identifiers and comments in code. Manufacturer names, product names/codes and counterpart mappings belong exclusively in documentation. Future geometry profiles must have separate stable generic identities and explicit persistence metadata.
Use Unity Input System and uGUI/TMP. Avoid new packages unless needed.

## Visual scope

Primitive workshop geometry with warm hardwood, sage locomotive, charcoal panels, cream text and amber active controls. Daylight through the garage window; readable cutaway room.
Do not add digital systems, derailment, services, monetization or generated art without a request. Turnouts are authorized; preserve generic catalogue labels and Straight/Curve/Point filtering.

## Verification

Compile via Unity CLI; run the core verification method and Play mode smoke checks. Confirm frames advance, zero console errors, inspect a capture.
Test exact loop closure, both-end snapping, reversed connections, multi-controller conflicts, open-end stopping, 2/4-wheel bogies, independent circuits, and bit-exact layout save/load.
Run RailwayFeatureVerification for circuit movement, detached boundary links, undo/redo capacity and branching, reversed wagon coupling, whole-consist stops, ramp slack/tension, buffer pushing and new/legacy persistence. Live-check the demo fits the board and forms a closed circuit.
Run TurnoutVerification for all four current point profiles, every source/target snap port, three-port closure, active/trailing routes, DC isolation/back-feeds, frog pickup, occupancy protection, whole consists, route/port persistence, history and exact curve/straight substitutions. Keep version 1/2/3 layouts loadable and preserve all six older turnout footprints when re-saving in the current format.
Generated Library/Temp/Logs/Artifacts must remain ignored.
Run TemplateVerification for minimum board bounds, reciprocal joins, main-loop closure in both directions, initial stock clearance, selected siding access and DC, full-lap coupled running, exact persistence and undo. Live-check modal opening/closing, paused stock, blocked keyboard/background UI and replacement/board undo/redo.


## Physical track fitting

Use the common TrackFitting service for non-exact closure. TrackFittingProfile defaults are 0.25 mm per eligible joint and 2 mm total per connected physical circuit; both are configurable. The solver operates only in double millimetres, independent of scale/gauge/manufacturer. Keep authored bodies rigid and retain explicit reciprocal joint adjustments, with half the joiner length in each adjacent analytic path. Every loop in a connected component shares the circuit budget. Never replace fitting with a larger geometric connection tolerance. Fitting profiles and adjustments were introduced in version 5; version 9 added track elevation and version 10 adds optional grades. Preserve versions 1–9 and do not refit on load. See docs/track-fitting.md. Run TrackFittingVerification and all existing suites, then live-check Room fitting controls, placement/undo, analytic train movement, advancing frames and a capture.

## Continuous construction

Use ConstructionCoordinator for transient endpoint/entry/continuation intent and PlacementValidation for both new-track placement modes. Preview on isolated session snapshots; never mutate live geometry, stock, electrical state or history. Commit reruns validation and applies a complete accepted proposal. Keep construction continuation separate from selectedRoute. Each successful piece is one history entry; failed/cancelled previews create none. Keep generic IDs and documented manufacturer dimensions. Run ConstructionVerification alongside all existing suites and live-check a fitted oval with siding, branch controls, catalogue search/recent, undo/cancel, powered coupled stock, advancing frames, console and captures. See docs/construction-experience.md.
