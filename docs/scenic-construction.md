# Scenic construction

Scenics opens categories for Trees, Foliage, People, Sheds, Platforms, Buildings and Trackside. Each category opens a scrolling object picker; there is no filtering. Track selection also scrolls. All objects remain primitive workshop prototypes.

Drag a new object or drag an existing selection. Q/R rotates by 22.5 degrees; Escape cancels. Platforms and ramps need at least 25 mm between their footprint and the modeled outer rail edge; too-close placement or movement is rejected with a reason. Hold Shift during placement or movement to align the scenic object's long axis to the nearest analytic track route and move it along that route with the cursor. The nearest route point is refined in double millimetres; turnouts test every physical route. The scenic centre is offset by half its authored width, half the track gauge, the modeled 1.2 mm rail-head outer extent, and the 25 mm gap. The preview shows this gap and route in the status line. Without Shift, socket snapping works as before. Each accepted placement or move consumes one history entry. Previewing and rejected placements create none. Existing scenery stays unchanged in the authoritative session during a move preview. Commit validates the proposed pose against the current board and objects again.

## Socket placement

Each geometry definition has explicit socket IDs, local double-millimetre positions, outward double-radian orientations, a socket type and an accepted type. Compatibility is bilateral: both sockets must accept the other's type. IDs are stable within the saved geometry. The service works for arbitrary socket arrays, not just two platform ends.

The nearest proposed object origin within 80 mm is offered, with ties preferring the smallest rotation from the requested orientation. The source and target socket positions coincide and their outward orientations oppose. The status line identifies source socket, target object/socket, yaw in radians and readiness or rejection reason. Facing chevrons mark the pair; amber means ready and red means rejected. An occupied nearest socket is reported rather than silently choosing a different socket. Releasing rechecks target identity, compatibility, position, orientation, height, occupancy, board bounds and platform overlap.

Current straight platforms have `rear` and `front` sockets. Ramps have only `high-end` at local +Z; their low end cannot join another module. Current platform sockets use the `platform-80x14` compatibility profile. Legacy 45 mm-high platforms retain their older sockets and do not snap to 14 mm-high modules.

Board validation uses rotated rectangular footprints. A separating-axis test rejects overlapping platform sections but permits touching edges. Other scenery may intentionally overlap platforms. Placing a prop with its origin over a straight platform sets its base elevation to that platform's top. This is placement assistance, not a support constraint: props do not follow a moved/deleted platform, ramps do not support automatic elevation, and overhang is allowed. Socket relationships are inferred from poses; there are no persistent scenic connections or scenic group movement.

## Dimensions and saved geometry

New `primitive-v2` models use the following authored model dimensions, in millimetres (width × height × length). They are approximate OO-scale workshop props, not manufacturer product measurements or clearance-certified assets. The intended figure scale is 1:76.2: a 23 mm standing figure represents about 1.75 m. Track gauge remains separate and does not enter scenic snapping.

| Prototype | W × H × L / mm |
|---|---|
| Round / tall tree | 90 × 260 × 90 / 75 × 340 × 75 |
| Bush / hedge | 30 × 20 × 25 / 15 × 25 × 100 |
| Standing / seated person | 6 × 23 × 6 / 7 × 16 × 8 |
| Single / double / freight shed | 180 × 110 × 240 / 300 × 120 × 300 / 220 × 100 × 280 |
| Straight / ramp platform | 80 × 14 × 300 / 80 × 14 × 150 |
| Shelter / ticket office | 45 × 35 × 65 / 60 × 45 × 70 |
| House / shop | 100 × 110 × 90 / 100 × 80 × 90 |
| Water tower / coal box / diesel pump | 60 × 100 × 60 / 45 × 18 × 35 / 10 × 25 × 10 |

The platform arrangement follows the requested straight-section/end-slope modular pattern familiar from Hornby platforms; these dimensions are deliberately generic prototypes, not exact product counterparts. Curved platforms remain out of scope. Shed geometry is a blockout, not an operational interior.

Version 8 introduced embedded dimensions, primitive kind, geometry ID and every socket's authored geometry/compatibility. Loading uses this snapshot, never current catalogue dimensions. Version 7 scenery migrates using the frozen `primitive-v1` definitions, including its oversized figures, 45 mm platforms and two-ended ramps. Version 9 retains those snapshots while adding track elevation. See [the schema](layout-schema.md).

## Limits

Scenic snapping is independent of track topology and electrical state. It does not fit or deform scenery. General scenery collision, foundations, persistent support relationships, grouped stations and vehicle swept-volume clearance are not implemented. Platform-to-track advisories are explained in [Layout Review](layout-review.md).
