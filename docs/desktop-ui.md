# Desktop UI reorganisation

The workshop uses a compact uGUI/TMP shell at a 1920 × 1080 reference resolution, scaled by width. Runtime construction lives in `Assets/Railway/UI/RailwayHud.Desktop.cs`, alongside the existing HUD partial files. The running Editor imports the scripts; no scene or prefab YAML edits are required.

## Tool layout

The left rail is ordered Room, Board, Track, Power, Rolling Stock, Planning, Jobs. Each tool opens one scrollable flyout. Clicking the active tool again or pressing its close button collapses the flyout. The rail also scrolls when the window is short. Scenics includes the Landscape Canvas editor for terrain sculpting, track embankments, side slopes, canvas movement and terrain export; see [landscaping.md](landscaping.md).

Room retains garage selection, templates and history capacity. Board owns dimensions and physical fitting limits, with a shortcut from Room. Track retains Straight/Curve/Point filtering, search, recent parts, continuation/entry controls and exact pose. Power retains placement and feeder actions. Rolling Stock retains locomotives, wagons and ramps. Planning retains measurements, clearance thresholds/findings and report export. Jobs lists operating jobs and shows ordered objectives as the player completes them. Existing internal `Stock` and `Plan` tab names remain accepted by `ShowTab`.

The bottom dock holds controller cycling, direction, rotary throttle, electrical telemetry, selected point state/power, three view modes and top/reset/zoom camera controls. Point status remains available regardless of the selected catalogue filter or open tool. The header holds undo/redo, save/load/export and the layout summary. The camera viewport uses the space between the rail/flyout, header and dock, and expands when the flyout closes.

## Named layouts

Save creates a named layout the first time. Later saves overwrite the active name. Ctrl+click Save opens the naming dialog to create a separate save and makes it active after the save succeeds. Names are trimmed, limited to 64 characters and unique without regard to letter case. Load opens the saved-layout list; selecting a row loads that layout as an undoable edit. Escape or Cancel closes either dialog without changing the active save.

Named save records are stored beneath `Application.persistentDataPath/Layouts/SavedLayouts`. The inner layout data remains the versioned layout schema described in [layout-schema.md](layout-schema.md); saving a name does not change its precision or layout format. The former `garage-layout.json` is shown as “Garage layout” and remains loadable. Saving while that legacy layout is active updates that save in place using the named-save record format.

## Operating jobs

Jobs are data definitions with an embedded layout snapshot, stock and track role IDs, and an ordered list of conditions. The simulator loads the snapshot for a job and advances the visible checklist when the specified operation is complete. The first job uses the saved “Job 1 - Simple Shunting” layout; it preserves the four wagons and their initial couplings. Its checks cover point routes, consist membership, point clearance, wagon placement on through-track, ramp uncoupling and locomotive clearance. See [operating-jobs.md](operating-jobs.md) for the job data format and the current condition types.

Navigation is presentation state and consumes no layout history. Board, fitting, construction, controller and template actions retain their existing model/history handlers. The template modal continues to pause train motion and block background mouse and keyboard controls. No packages, generated art or geometry profiles were introduced.

## Rotary pointer

The unrotated needle extends upward from the dial centre. The existing rotation maps 0% to the lower-left end of the notched arc, 50% to its upper midpoint and 100% to the lower-right end. Pointer input subtracts the RectTransform rectangle centre before calculating its angle, so non-centred UI pivots do not offset click/drag values. Input and needle rotation remain presentation boundaries; throttle remains a double and each completed gesture retains one history entry.

## Verification — 9 November 2026

The figures below are the UI milestone results from that date. See [validation.md](validation.md) for the latest full-project suite totals.

Unity 6000.6.6f1 and CLI 1.0.0-beta.17. Compilation completed with no errors or warnings. All eight existing verification suites passed: 583 core, 251 editing/coupling, 617 turnout, 128 conduction display, 610 template, 290 fitting, 1,340 construction and 11 planning assertions, totalling **3,830**.

The temporary live HUD smoke check passed 79 assertions covering all six flyouts, collapsing/reopening, persistent dock visibility, navigation without history/model changes, board edits and undo/redo, templates, three-port siding joins, point switching, catalogue search/recent, cancelled construction previews, planning mode, views/camera, powered coupled stock, modal pause/keyboard blocking, one EventSystem and rail pointer raycasts. All six panels were checked for truncated TMP text at the desktop Game view size; none was found. A further 13 checks verified pointer direction and clicking at 0/50/100%, centred dragging and one history entry per gesture. The final HUD smoke check passed again after the dial correction.

Frames advanced in Play mode (including frame counter 3,584 → 3,588 in the final server-side wait). The final current console reported zero errors and no compilation failure; one unrelated Unity account API/network warning remained. Captures and temporary verification scripts are under ignored `Artifacts/` and `Temp/UIUpdate/`. Inspected captures include `Artifacts/ui-desktop-final.png`, `Artifacts/ui-desktop-board.png` and `Artifacts/ui-desktop-templates.png`. Test layouts were confined to Play mode and discarded on exit; the original Game view maximisation state was restored.

Snapping feedback and broader planning-list refinements remain separate work. This milestone reorganises existing tools rather than changing layout geometry or simulation behaviour.
