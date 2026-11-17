# Construction Experience 2.0

## Build continuously

Place the first piece with the existing catalogue drag/drop workflow. In the Track tab, click a free endpoint marker to extend it, or select a track and choose **Extend [E]**. Choose a catalogue part: its preview aligns from double-precision endpoint geometry. Click the board away from another free endpoint, or press **Enter**, to place it. The same part and entry port remain selected for the next placement.

**F / Entry** cycles the new part's entry port. On ordinary track this reverses it end-for-end, changing curve direction. On turnouts it cycles toe (0), through heel (1) and branch heel (2). A turnout entered at its toe continues through by default; one entered at either heel continues from the toe. **C / Branch** changes the preferred continuation before placing a turnout, or switches to the other free heel of the last placed turnout. This construction choice never operates the electrical switch; **U** still operates the selected laid point with its normal occupancy protection. Any free endpoint can be selected manually, including a turnout's unused leg.

When the chosen continuation closes onto existing track, automatic advance stops. Another free endpoint can start the next run. **Esc / E** exits and removes only the preview. Every successful placement is one undo transaction; rejection and cancellation add none. Undo/redo exits construction and restores the current versioned layout snapshot. Trains pause while construction is active, just as during a held placement, and resume when it ends.

Open endpoints are muted markers, the active endpoint is amber, and intended targets are cyan or red when rejected. The footer reports exact, physically fitted, disconnected or rejected placement and the reason. Choose **G / Disconnected placement** to deliberately place separate track with snapping and connections disabled; G restores connection mode. From continuous construction, G returns the selected part to ordinary free placement. This option remains selected until toggled; the Track panel shows its state.

Drag/drop still supports Q/R rotation and automatic alignment. New track uses the same validation/commit service in both modes. Existing circuit dragging, detachment, numeric pose editing and deletion keep their original transactions. Feeder, controller, stock, coupling, ramp, operational turnout and template controls remain available.

## Catalogue

Search matches generic labels and physical dimensions, combined with Straight / Curve / Point filtering. Three rows and previous/next pages keep the controls within the sidebar. **Recent** filters to the six most recently successfully placed, unique parts, newest first. Search and category filters still apply. Previewing a part does not add it to Recent. Recent choices and construction intent are session-local, not saved layout data.

Four additions have separate stable IDs: `s38` (38 mm Short Straight), `s670` (670 mm Long Straight), `r4-22` and `r4-45` (572 mm radius, 22.5 and 45 degrees). Existing definitions are unchanged. See [the catalogue table and manufacturer sources](track-catalogue.md).

## Geometry, validation and persistence

`Core/ConstructionCoordinator.cs` owns endpoint intent, entry orientation, continuation, retained selection and successful placement history. `Core/PlacementValidation.cs` is shared by both new-track placement modes. It clones the complete session through the current exact layout serializer, adds the proposed piece, establishes exact joints first and calls the existing `TrackFitting.TryConnect` for non-exact seams. Intended free, facing endpoints within the existing 25 mm capture distance are checked. Angle, elevation, compatibility, board, joint/circuit fitting and existing stock constraints can reject the entire placement, including its primary exact connection. Intentionally disconnected placement bypasses endpoint connections, not board validation.

The preview never writes live poses, links, stock cursors, electrical state or history. Commit reevaluates against the current session, then applies the accepted geometry/topology and fitting cursor remapping to existing model objects. Snapshot/pose caching avoids repeated solver work for an unchanged preview. Runtime view meshes remain float/metre presentation only.

The solver, nominal dimensions and explicit joint allowances are unchanged. Current play-testing defaults are **1 mm per eligible joint and 10 mm total throughout a connected circuit**, configurable from Room and through track-system/catalogue/component profile assignments. No larger geometric connection tolerance was introduced. Save/load does not refit. CSV retains full precision and fitting metadata. Version 9 added track elevation; later schema versions preserve it. Versions 1–20 remain supported.

The construction validator checks endpoint joins and raised track clearance. It does not rotate or stretch track to compensate for angular mismatch. General track-body collision and automatic route finding are separate concerns.

## Graded construction

Choose a free endpoint and a straight or curve. The bottom toolbar offers **Increase**, **Shallow Increase**, **Level**, **Shallow Decrease**, and **Decrease**. The normal and shallow targets are 3% and 2%. The new piece inherits the endpoint's height and slope. Short pieces can take several placements to reach the chosen slope. **Level** eases toward a zero slope at the resulting height.

The preview shows the end height and slope. It rejects a run below the board, above the 80 mm pier limit, or into a point away from board level. A sampled clearance check requires 60 mm between track levels where raised routes overlap in plan. This allowance covers the current stock envelope and track structure.

The support plan follows connected runs and uses the same sleeper stations as the track view. Normal and shallow modes use 24 and 30 sleeper intervals respectively. Level continuations inherit the preceding spacing. Piers shift away from a lower running path, so a crossing may leave a longer unsupported span. Spacing rebuilds from the saved track geometry and topology. Landscape terrain can replace covered elevation supports when it is formed beneath selected track. The spacing and height reference is the [elevated track support set](https://uk.hornby.com/products/elevated-track-support-set-r909).

## Elevate existing track

Select a level straight or curve. Ctrl-click to add pieces that join it and share its height, then choose **Elevate selected track** in the Track panel. The bottom toolbar starts with a 5 mm raise. Use **−5 mm / +5 mm** to adjust the preview, and choose a **Normal** or **Shallow** approach. The selected pieces stay level. Unselected straights and curves form the approaches back to their fixed connections. Turnouts stay fixed and can bound an approach.

Move trains clear of the selection and its approaches before applying. The preview rejects an edit if either approach is too short or a crossing would lose clearance. Feeders stay on the same tracks, and ramps and measurement anchors keep their positions along the layout plan. Apply commits the entire preview in one undo step. Escape cancels it.

## Manual flex track

Choose **Flex track** in the Track panel and click a free level endpoint. Move the pointer to shape the piece. **Q / R** turn a free exit in 5° steps. Aim at a compatible free endpoint at the same height to match its position and direction, or hold **Shift** to keep the exit free. Click the board or press **Enter** to lay the preview. A free exit becomes the start of the next piece. A joined exit ends the run.

The toolbar shows the cut length and tightest radius. The prototype accepts cuts from 38 to 900 mm and a minimum radius of 371 mm. It checks board bounds and clearance before placing the whole piece as one undo entry. Raised level pieces inherit the start height and support spacing. The curve is saved per piece so its shape and cut length survive reload and export.

## Verification

Unity 6000.6.6f1, Unity CLI 1.0.0-beta.17. All seven suites pass: 583 original, 251 editing/coupling, 617 turnout, 610 template, 128 conduction, 290 fitting and **1,313 construction assertions; 3,792 total**.

`ConstructionVerification.RunAll()` covers both ordinary ends and the full source/target turnout port matrix, both curve orientations, through/branch continuation without operating points, retained selection, individual undo/redo, cancellation, deleted endpoints, exact fourth-radius circles, fitting rejection without partial topology mutation, explicit disconnected placement, board limits, non-mutating preview/commit agreement, dimension search, recency, all new geometry, version-9 round trips and a powered coupled train on the fitted oval.

The Play-mode smoke test builds the 1,006/1,005 mm oval through production construction and catalogue UI handlers, chooses a turnout branch for a siding, manually resumes the through endpoint, reverses the curve preview, then closes the main circuit. It verifies search/recent controls, closing-piece undo/redo and preview cancellation before placing a controller, locomotive, coupled wagon and siding ramp through their existing workflows. The 16-piece/16-joint layout uses approximately 1.0828427124 mm total joint adjustment, below both configured limits. Live power is 6 V at 50% throttle; the coupled train runs at 130 mm/s with valid analytic wheel positions. This is automated Editor Play-mode interaction, not a human mouse playtest.

Game-view captures and the round-trip layout are under ignored `Artifacts/construction-*`. The first capture exposed a clipped exact-pose button; the sidebar was compacted and captured again. The repeated live run advanced from frame 2,282 through 17,514 and resumed train movement after preview cancellation. Current console errors, warnings and compilation errors were zero. Inspected captures are `construction-conduction-final.png` and `construction-preview-final.png`; `construction-final.json` round-trips exactly. Unity was left stopped and temporary input settings/devices and auto-tick were restored. Synthetic keyboard-event injection was inconclusive in this Editor session; the equivalent branch, entry reversal and cancellation production handlers were exercised successfully. No player executable or hardware keyboard playtest was performed.
