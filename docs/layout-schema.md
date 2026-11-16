# Layout schema and construction reports

The writer emits **version 20** for layouts containing a canvas moved away from its original grid centre, **version 19** for other layouts with landscape canvases, and **version 18** for layouts without them. Versions 1–14 use the Garage, and version 15 adds the `attic` and `garden` room IDs. Version 16 saves `roomYawRadians` as one of four quarter-turn orientations. Older versions default to zero. Rotation applies to the room around the centred baseboard. Root `units` is `mm`. Board width and depth must each be finite, at least 300 mm, and at most the corresponding dimension of the rotated room minus 500 mm. Board thickness remains 12 mm and leg height 1000 mm. Every authoritative numeric geometry value is a double written with invariant-culture round-trip (`R`) formatting. Rotations are radians unless a field explicitly says degrees. No rendered transform is serialized.

Track, electrical, stock, coupling and fitting schemas retain their previous fields and validation. Versions 1–4 receive zero fitting adjustments and default fitting settings. Version 5 adds fitting profiles and reciprocal adjustments; version 6 adds planning; version 7 adds scenery. Loading never refits track. Existing legacy turnout geometry remains loadable.

## 3D track paths (version 9)

Each track pose stores `xMm`, `yMm`, and `zMm`. The `yMm` coordinate is the elevation of the authored start, before any joint extension. Versions 1–8 load with `yMm = 0`.

## Vertical profiles (version 10)

An optional `grade` object on a straight or curve stores `riseMm`, `startGrade`, and `endGrade`. Grades are signed rise/run ratios in the authored direction. For example, `0.03` is a 3% rise. A cubic profile interpolates height over the existing horizontal route, with those slopes at the ends. Omitting the object keeps the piece level at its saved height, as in version 9.

Track cursors measure developed 3D distance. Rail positions, wheelsets, and endpoint tangents use the same path, while the catalogue dimensions and plan footprint are retained. Construction CSV reports the catalogue length in `length_mm` and the developed route length, including joint extensions, in `fitted_route0_length_mm`.

Joins require matching 3D positions and opposing outward tangents. Fitting keeps authored elevations and grade profiles fixed. At a sloping seam, the height difference and existing slope determine the only allowable longitudinal gap. Existing saves load with their recorded adjustments.

The optional `supportSleeperInterval` is 30 on shallow runs and defaults to 24 when absent. Supports are derived from the sleeper stations and links when the layout loads. See [graded construction](construction-experience.md#graded-construction) for the placement rules.

## Flex track (version 11)

Flex records use `specId: flex` and `geometryId: flex-cubic-v1`. The `flex` object stores `startHandleMm`, `exitControlXMm`, `exitControlZMm`, `endXMm`, and `endZMm` in the local start tangent frame. The four Bézier control points are the local origin, `(0, startHandleMm)`, the exit control, and the end. The reader reconstructs the same curve, validates cut length and curvature, and restores both reciprocal links. The geometry stays level at `yMm`.

Construction CSV includes the cut length in `length_mm`, the developed length including any joint extensions in `fitted_route0_length_mm`, and the five flex control coordinates in separate columns. `flex_minimum_radius_mm` is blank for a straight. The planning report groups flex pieces by cut length.

## Rolling stock (version 12)

Every locomotive and unpowered vehicle stores its catalogue `kind`. Each `bogies` entry keeps `wheels`, `offsetMm`, and `axleSpacingMm`, and adds `pivoting` and `wheelRadiusMm`. Fixed groups support one to four axles. Pivoting groups support one to three axles, including single-axle steam pilot trucks. Versions 1–11 restore the original locomotive and wagon kinds with fixed groups and 6.5 mm wheel radii. Vehicle metadata comes from its catalogue definition.

## Railway accessories (versions 13–14)

Buffer stops and snapped signals store a track ID, route, direction, and developed distance. Signals also store their side and facing. Version 13 buffer port references migrate to equivalent endpoint distances. Existing free signals retain their positions. A signal stores its aspect: semaphore Stop and Clear are 0 and 1, while light signal Stop, Caution, and Clear are 0 through 2. Both accessories use the scenic geometry snapshot. Camera follow is temporary workshop state.

## Scenery (version 8)

Each `scenics` entry has a unique `id`, `definitionId`, `xMm`, `zMm`, `yawRadians`, `baseMm` and `geometry` snapshot. Base elevation is measured above the board and must be finite, 0–3000 mm. Pose and rotated footprint must fit the board. Legacy overlaps are retained on import; new placements reject platform intersections.

Version 17 level crossings use the scenic rail mount for their primary straight and store `crossingClosed` for the road state. Double crossings also store the second straight's stable ID as `crossingCompanion`. Both tracks must remain aligned at the same elevation.

Version 18 integrated crossings set `crossingOwnsTracks`. Their one or two full-length rails use ordinary track records and have independent reciprocal links. The crossing owns the rails for moving and deleting the complete assembly. Earlier scenic crossings retain their original attachment semantics.

`geometry` contains `geometryId`, `label`, `category`, `visualKind`, `socketType`, `widthMm`, `heightMm`, `lengthMm`, and `sockets`. Width/length are positive and at most 5500 mm; height is positive and at most 3000 mm. Supported primitive kinds are those used by the catalogue. Empty `socketType` denotes a non-platform prop for placement support/overlap policy; individual sockets carry their own compatibility data.

Each socket has a unique nonempty `id`, nonempty `type` and `accepts`, local `xMm`/`zMm`, and `outwardRadians`. There may be at most 32 sockets. Coordinates and orientation must be finite, and socket positions must lie within the authored footprint. Compatibility requires `source.accepts == target.type` and `target.accepts == source.type`. IDs, geometry dimensions and sockets are restored from the snapshot. A later catalogue change cannot silently resize or reconnect a saved object.

Version 7 entries without snapshots use the immutable `primitive-v1` catalogue. Upgrading writes these old dimensions and sockets explicitly; it does not substitute current prototypes.

## Measurements (version 8)

`measurements` contains at most 10,000 annotations. IDs must be nonblank and unique within the measurement collection. Labels must be nonblank and at most 512 characters; JSON control characters are escaped. Each annotation stores `a` and `b` as flat prefixed fields:

| Suffix | Meaning |
|---|---|
| `Kind` | `point`, `distance`, or `endpoint` |
| `Track` | Stable track ID, or empty for a fixed point |
| `Route` | Physical analytic path index; zero for fixed points |
| `Endpoint` | Physical endpoint index for an endpoint anchor; otherwise -1 |
| `DistanceMm` | Nonnegative analytic route distance, within the referenced route |
| `Xmm`, `Zmm` | Last resolved double position, refreshed in the saved snapshot |

Fixed points have empty track IDs, route zero and distance zero. Track references and routes must exist. Endpoint anchors must identify the route's toe or heel, and their stored distance must equal zero or the fitted route length respectively. Invalid references, kinds, indices, nonfinite values or inconsistent metadata reject the import before it replaces the current session.

Endpoint anchors resolve the physical endpoint after movement or fitting. Distance anchors retain their route-distance intent; if an edit shortens the route, resolution clamps to the new end and the next save records that effective distance. Track deletion first detaches affected anchors to their latest resolved positions. Undo restores the original references. Version 6/7 anchors at exact route boundaries migrate to endpoint anchors; interior anchors remain distance anchors. Missing legacy track references detach to their stored fallback point. Version 8 imports reject missing references instead of hiding corruption.

`diagnostics.trackThresholdMm` and `edgeThresholdMm` remain finite, nonnegative advisory thresholds.

## CSV bundle

Both export entry points produce `layout-planning.csv` and companion `-tracks`, `-measurements`, `-scenics`, and `-advisories` CSVs in the layout directory. Header Export CSV also retains `garage-construction.csv`. Each file is atomically replaced; replacement of the entire bundle is not transactional if disk IO fails midway. Reports are materialized before writing. CSV text fields are quoted with doubled embedded quotes; numeric output is unrounded invariant `R` text.

- **Track construction:** existing per-piece geometry/topology/fitting columns remain unchanged.
- **Planning summary (9 columns):** track quantity; nominal length per piece; explicitly labelled mean fitted through and branch lengths; radius (or gauge on `scale_gauge` rows); total fitting adjustment. `summary_total` rows hold whole-layout authored/fitted lengths in the length column. Board rows contain dimensions; count rows use quantity; the fitting-budget row is a minimum, not a total. Through/branch totals include all physical routes, not just the selected turnout route.
- **Measurements (17 columns):** annotation ID/label, distance in mm and both anchors' kinds, track IDs, route/endpoint, effective route distance and resolved X/Z millimetres.
- **Scenics (15 columns):** instance ID, definition and geometry IDs, label/category, quantity, authored W/H/L in mm, pose X/Z/base in mm, yaw in radians and socket count. `inventory_total` rows group matching definition, geometry ID and dimensions; pose columns are blank. These totals summarize the instance rows and must not be added to them.
- **Advisories (6 columns):** involved track/object IDs, sampled distance and location in mm, and a limitation statement. These are planning hints, not clearance certification.
