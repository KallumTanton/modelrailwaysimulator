# Layout Review

The Planning panel previews a measurement after its first point is set. Its line follows the cursor, displays a double-precision distance, and marks a snapped endpoint or baseboard edge in amber. Endpoints and board edges snap within 25 mm. Escape cancels an unfinished measurement, then exits measuring on the next press. Closing Planning or opening another tool exits measurement mode.

Measurements and advisory findings share a scrollable list. The content height grows with the rows and scrolling clamps to its bounds. Active text fields, including generated measurement labels and clearance thresholds, suppress workshop keyboard shortcuts. Rows are not rebuilt while a text field is focused.

## Anchor behavior

Track endpoint anchors retain an explicit physical endpoint and route identity, so they follow movement, rotation and physical joint fitting. Distance anchors retain an analytic route distance; if the route becomes shorter, the effective position clamps to its end. Fixed board points remain at their original X/Z when the board is resized. Deleting referenced track detaches the annotation to its last resolved double position. Undo restores the reference; redo restores the detached position. Saved snapshots record resolved fallback positions. Malformed current-format references, routes, distances, duplicate IDs and labels are rejected on import. See [schema and migration rules](layout-schema.md).

## Proximity advisories

Selecting a finding selects the involved track/object and marks its location. Track-to-track diagnostics retain their existing sampled-centreline behavior. Platform advisories sample every analytic track route at intervals no greater than **5 mm** and measure each sample to the platform's rotated rectangular footprint. A reported zero means a sample is within the footprint; otherwise the value is a planar centreline-to-footprint gap.

The reported minimum can exceed the true minimum by up to **2.5 mm**, so the threshold query includes that uncertainty. Both active and inactive turnout paths are inspected. Height, rail gauge, vehicle width, bogie geometry, overhang and swept paths are not assessed. These are useful placement hints, **not vehicle-clearance certification**. The same limitations accompany exported findings.

## Reports

Planning Export writes the track summary and companion track-construction, measurement, scenic-inventory and advisory CSVs. Header Export CSV also preserves the original construction export. Every numeric geometry value uses invariant round-trip formatting without display rounding. Headers state millimetres/radians; per-piece nominal lengths, mean fitted lengths, summary totals and inventory totals are distinguished. See [the report schema](layout-schema.md#csv-bundle).

## Verification

The retained suites are `PlanningVerification`, `ScenicPlanningVerification` and `PlanningDeliverablesVerification`. Live commands in `ScenicPlanningLiveVerification` exercise actual workshop placement, movement, resize, history, file save/load/export, long-list bounds, dynamic text focus and powered coupled stock. Run them only in a disposable Play session; the station fixture replaces the temporary runtime layout and restores the previous save file after its file round-trip check.

Evidence and remaining limits are recorded in [validation](validation.md). Scenic construction and prototype dimension choices are described [separately](scenic-construction.md).
