# Editing and shunting update — 4 November 2026

## Implemented behavior

- Mouse-wheel sensitivity is 0.005, five times the original 0.001. Both it and the undo limit are serialized in Garage.unity and editable on RailwaySimulator.
- Click selects and highlights without moving. Ctrl-click toggles membership. A five-pixel mouse threshold starts a drag.
- Track drags operate on the union of selected connected circuits in double millimetres/radians. Internal topology stays intact. Attached rolling stock and ramps follow their track cursors; controllers stay board-mounted unless moved themselves. Exact pose editing also moves the circuit.
- First Delete detaches connected selected track from unselected neighbours and preserves selected internal joins; a second Delete removes the objects. Held catalogue previews cancel without changing committed layout/history. Existing held stock cancels its move and deletes normally. Track deletion clears feeders and removes affected stock/ramps/mechanical links.
- LayoutHistory stores bounded before/after transactions, default 10. Ctrl+Z, Ctrl+Y, Ctrl+Shift+Z and header buttons expose undo/redo. A complete movement or throttle gesture is one edit. Cancel/no-op does not consume history; editing after undo clears redo. The Room tab changes capacity.
- Open mineral wagon and covered goods van have four wheels, distinct primitive bodies and 36/42 mm wheelbases. The locomotive keeps its 32 mm wheelbase.
- Primitive tension-lock loops, hooks and lifting pins are shown at both ends. Compatible free hooks latch when they meet on a connected route. Mechanical links preserve spacing and body orientation, including reversed stock, and propagate motion through a train. Every axle is checked before the consist moves; a blocked axle stops the whole train.
- A 40 mm ramp attaches to sufficiently long straight track. U or the Stock button toggles it. Slack/stopped hooks lift on a raised ramp; pulling hooks retain tension. Temporary buffer contacts allow pushing while hooks are raised, and hooks re-engage after moving clear. Stops remove tension in this simplified mechanical model.
- Version 2 JSON adds wagons, ramp measurements/state, coupling endpoint IDs, load state and vehicle speeds. Version 1 layouts still load. All geometric values and history snapshots retain invariant round-trip double formatting and the .NET reader.
- Stock → Build a shunting demo creates a closed oval, locomotive, both wagons, controller and lowered ramp. It requires an empty board of at least 1700 × 1100 mm; the default board fits.

## Verification

Unity 6000.6.6f1, CLI 1.0.0-beta.16, existing URP/Input System/uGUI packages. No packages added.

Core checks: **583 original assertions + 251 new assertions = 834 passed**. New suite is RailwayFeatureVerification.RunAll (menu Railway → Verify editing and coupling).

The new checks cover complete connected movement, multi-component union, precise rollback, boundary-only detachment, history capacity/order/branching/no-ops, both wagon types, reversed coupling ends, push/pull orientation, fixed spacing, whole-train open-end stopping, ramp placement constraints, loaded ramp passage, slack release, stationary uncoupled wagons, buffer compression, re-coupling and bit-exact new/legacy persistence.

Live Play-mode checks used actual Input System mouse/key events and production UI handlers:

- Click highlighted one track with no held object/history change. Ctrl-click selected a second piece.
- Delete retained all 12 pieces while reducing joins from 12 to 10; the selected internal join remained reciprocal. Second Delete removed the two pieces. Keyboard Ctrl+Z/Ctrl+Y restored/reapplied the edit; two undos restored the entire serialized pre-detach layout exactly.
- A mouse drag of one selected track moved every piece of the 12-piece circuit by the same double delta, carrying stock on its cursors. One history entry was recorded. The Undo button restored the original JSON exactly.
- U raised the ramp under stopped hooks and released the locomotive. At 20% throttle it pulled away at 52 mm/s while wagon positions stayed unchanged. Lowering the ramp and reversing re-coupled the train and pushed both wagons at -52 mm/s. Every vehicle remained occupiable on the analytic rails.
- Delete removed a held wagon preview without changing committed layout or history. Deleting a held existing locomotive removed its couplings; undo restored the complete prior JSON.
- The Room undo-limit input/button changed capacity to four and trimmed history; default ten was restored afterward.
- Live zoom measurement: approximately 4.999999 times the original exponential response (float camera precision).
- Full shunting state was written/read under ignored Artifacts and serialized back identically, including wagons, hooks, speeds and ramp state.
- The corrected demo was checked for board fit and two connected endpoints on every piece. The first captured demo exposed an incorrectly directed semicircle; its start side was corrected before final validation.
- Runtime advanced beyond 117,000 frames. No console errors or compilation failures. An existing Unity AI account/network warning remains. A TMP ellipsis-glyph warning encountered during checks was addressed by using explicit truncation.

The new buffer-contact regression caught separation dropping below the required buffer spacing during raised-ramp pushing. Contact maintenance now uses the driving intention propagated through coupled stock, rather than relative velocities that become equal during pushing; the release/push/re-couple regression passes.

Temporary synthetic mouse/keyboard devices were removed, original devices restored, and the temporary Editor input routing was reverted. Play was stopped and auto-tick disabled. Garage remains open with the saved camera/preview. Scene save also serialized Unity's automatically added URP additional-light component on the preview daylight.

Screenshots and JSON under ignored Artifacts include selection-and-history.png, tension-lock-closeup.png, uncoupling-operation.png and shunting-roundtrip.json. No player executable or external service was deployed. README.md and AGENTS.md describe the new workflow and precision rules.

The coupling/ramp design uses the tension-lock family as requested. [PECO's ST271 page](https://peco-uk.com/products/st271-peco-oo-ho-uncoupler-for-tension-lock-couplings) identifies the matching real-world uncoupler family. Generic wagon dimensions and the 40 mm ramp length are prototype-authored values, not claimed measurements of a commercial product.
