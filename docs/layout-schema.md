# Layout schema and construction reports

The writer emits **version 9**. Versions 1–8 remain readable. Root `units` is `mm`, `room` is `garage`; width/depth are finite and within the garage limits. Board thickness remains 12 mm and leg height 1000 mm. Every authoritative numeric geometry value is a double written with invariant-culture round-trip (`R`) formatting. Rotations are radians unless a field explicitly says degrees. No rendered transform is serialized.

Track, electrical, stock, coupling and fitting schemas retain their previous fields and validation. Versions 1–4 receive zero fitting adjustments and default fitting settings. Version 5 adds fitting profiles and reciprocal adjustments; version 6 adds planning; version 7 adds scenery. Loading never refits track. Existing legacy turnout geometry remains loadable.

## 3D track paths (version 9)

Each track pose stores `xMm`, `yMm`, and `zMm`; Y is elevation. The core path API returns double-precision 3D positions and unit tangents in local track coordinates, then applies the track's planar origin, yaw, and elevation. Current catalogue geometry remains flat at local Y=0, so `yMm` is a rigid height for the whole piece and does not yet describe grades. Versions 1–8 load with `yMm = 0`.

Connected endpoints must coincide in 3D position and have opposing 3D directions. Physical track fitting can adjust only longitudinal joint clearance; it cannot bridge a height difference. Track construction CSV now includes 3D track origins and endpoint coordinates. Grade profiles, vertical transitions, and 3D clearance analysis are future work.

## Scenery (version 8)

Each `scenics` entry has a unique `id`, `definitionId`, `xMm`, `zMm`, `yawRadians`, `baseMm` and `geometry` snapshot. Base elevation is measured above the board and must be finite, 0–3000 mm. Pose and rotated footprint must fit the board. Legacy overlaps are retained on import; new placements reject platform intersections.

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
