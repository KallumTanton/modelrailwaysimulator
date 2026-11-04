# Model Railway Simulator

Use the Unity CLI skill. Pin all Editor commands to this project. Drive scene and asset creation through the running Editor; keep runtime C# in Assets/Railway.

## Units and precision

- One Unity unit is one metre.
- AUTHORITATIVE layout coordinates and authored dimensions are double millimetres; rotations are double radians. Use System.Math for geometry.
- Unity Transform, Vector3, Mathf, Euler angles and float values are presentation/input boundaries only. NEVER derive saved layout poses, snapping or spline distances from rendered transforms.
- Persist doubles with invariant culture and round-trip formatting (R). Preserve authored dimensions, stable piece IDs and explicit reciprocal endpoint connections.
- Closed circles and save/load must be tested in double precision. Export construction measurements in millimetres without display rounding.
- Gauge and scale are separate data (OO initially 16.5 mm, 1:76.2). Do not hardcode OO into traversal or conduction.

## Architecture

Core owns geometry, topology, electrical state, constrained wheelsets and persistence. Presentation consumes core data; it never owns precision.
Keep each MonoBehaviour in its own identically named file.
Two-rail analogue DC is the first IElectricalSystem. Opposite-polarity supplies fault and de-energize the connected component. Off disconnects the supply.
Endpoint links are reciprocal and orientation-aware; final placement checks both ends to close loops.
All axle contacts stay on analytic track curves. Stop at unconnected ends; do not derail.
Only two- and four-wheel bogies are supported. Geometry defines axle offsets.
Use generic catalogue names. PECO dimensions are research provenance, not in-game branding.
Use Unity Input System and uGUI/TMP. Avoid new packages unless needed.

## Visual scope

Primitive workshop geometry with warm hardwood, sage locomotive, charcoal panels, cream text and amber active controls. Daylight through the garage window; readable cutaway room.
Do not add switches, digital systems, derailment, services, monetization or generated art without a request.

## Verification

Compile via Unity CLI; run the core verification method and Play mode smoke checks. Confirm frames advance, zero console errors, inspect a capture.
Test exact loop closure, both-end snapping, reversed connections, multi-controller conflicts, open-end stopping, 2/4-wheel bogies, independent circuits, and bit-exact layout save/load.
Generated Library/Temp/Logs/Artifacts must remain ignored.

