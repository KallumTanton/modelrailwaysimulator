# Desktop UI reorganisation

The workshop uses a compact uGUI/TMP shell at a 1920 × 1080 reference resolution, scaled by width. Runtime construction lives in `Assets/Railway/UI/RailwayHud.Desktop.cs`, alongside the existing HUD partial files. The running Editor imports the scripts; no scene or prefab YAML edits are required.

## Tool layout

The left rail is ordered Room, Board, Track, Power, Rolling Stock, Planning. Each tool opens one scrollable flyout. Clicking the active tool again or pressing its close button collapses the flyout. The rail also scrolls when the window is short. Scenics and Landscaping are labelled inactive future slots.

Room retains garage selection, templates and history capacity. Board owns dimensions and physical fitting limits, with a shortcut from Room. Track retains Straight/Curve/Point filtering, search, recent parts, continuation/entry controls and exact pose. Power retains placement and feeder actions. Rolling Stock retains locomotives, wagons and ramps. Planning retains measurements, clearance thresholds/findings and report export. Existing internal `Stock` and `Plan` tab names remain accepted by `ShowTab`.

The bottom dock holds controller cycling, direction, rotary throttle, electrical telemetry, selected point state/power, three view modes and top/reset/zoom camera controls. Point status remains available regardless of the selected catalogue filter or open tool. The header holds undo/redo, save/load/export and the layout summary. The camera viewport uses the space between the rail/flyout, header and dock, and expands when the flyout closes.

Navigation is presentation state and consumes no layout history. Board, fitting, construction, controller and template actions retain their existing model/history handlers. The template modal continues to pause train motion and block background mouse and keyboard controls. No packages, generated art, geometry profiles or persistence changes were introduced.

## Rotary pointer

The unrotated needle extends upward from the dial centre. The existing rotation maps 0% to the lower-left end of the notched arc, 50% to its upper midpoint and 100% to the lower-right end. Pointer input subtracts the RectTransform rectangle centre before calculating its angle, so non-centred UI pivots do not offset click/drag values. Input and needle rotation remain presentation boundaries; throttle remains a double and each completed gesture retains one history entry.

## Verification — 9 November 2026

Unity 6000.6.6f1 and CLI 1.0.0-beta.17. Compilation completed with no errors or warnings. All eight existing verification suites passed: 583 core, 251 editing/coupling, 617 turnout, 128 conduction display, 610 template, 290 fitting, 1,340 construction and 11 planning assertions, totalling **3,830**.

The temporary live HUD smoke check passed 79 assertions covering all six flyouts, collapsing/reopening, persistent dock visibility, navigation without history/model changes, board edits and undo/redo, templates, three-port siding joins, point switching, catalogue search/recent, cancelled construction previews, planning mode, views/camera, powered coupled stock, modal pause/keyboard blocking, one EventSystem and rail pointer raycasts. All six panels were checked for truncated TMP text at the desktop Game view size; none was found. A further 13 checks verified pointer direction and clicking at 0/50/100%, centred dragging and one history entry per gesture. The final HUD smoke check passed again after the dial correction.

Frames advanced in Play mode (including frame counter 3,584 → 3,588 in the final server-side wait). The final current console reported zero errors and no compilation failure; one unrelated Unity account API/network warning remained. Captures and temporary verification scripts are under ignored `Artifacts/` and `Temp/UIUpdate/`. Inspected captures include `Artifacts/ui-desktop-final.png`, `Artifacts/ui-desktop-board.png` and `Artifacts/ui-desktop-templates.png`. Test layouts were confined to Play mode and discarded on exit; the original Game view maximisation state was restored.

Snapping feedback and broader planning-list refinements remain separate work. This milestone reorganises existing tools rather than changing layout geometry or simulation behaviour.
