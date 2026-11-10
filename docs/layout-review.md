# Layout Review

The Planning panel previews a measurement after its first point is set. Its line follows the cursor, displays the current double-precision distance, and marks a snapped endpoint or baseboard edge in amber. Endpoints and board edges snap within 25 mm. Escape cancels an unfinished measurement, then exits measurement mode on the next press. Closing the Planning panel or opening another tool exits measurement mode.

Measurements and advisory clearance findings appear in a scrollable list without a fixed item cap. Selecting a finding highlights its involved track and marks the finding location on the layout. Clearance values describe sampled track centreline proximity, not rolling-stock clearance.

The planning CSV keeps the authored catalogue length separate from fitted through and branch route lengths. The summary includes authored length, fitted through length, and fitted branch route length as separate totals. All record rows share the nine-column header and numeric geometry values use invariant round-trip formatting.

## Verification — 10 November 2026

`PlanningVerification.RunAll()` passes **12 assertions**, covering analytic measurements, version 6 round-trip, version 5 migration, diagnostics, and exported report fields. Live Editor checks populated 10 measurements and 307 clearance findings and confirmed the review lists exposed every row. Leaving Planning mode by switching to Track succeeded. A generated report had zero rows with an incorrect field count. The Unity Editor reported no compile failure or current console errors. Temporary Play mode test layouts were discarded on exit.
