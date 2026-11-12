# Model Railway Workshop

A Unity 3D model railway planning and analogue running prototype, with circuit editing, undo/redo, tension-lock coupling and shunting. Built in Unity **6000.6.6f1**, URP 17.6, Input System 1.20 and uGUI/TMP. Workshop, track, controllers and rolling stock use primitive/procedural geometry.

## Run

Open **Assets/Railway/Scenes/StartMenu.unity** and press **Play**. Choose **New Game** to pick the Garage (5 × 6 m), Attic (3 × 6 m), or Garden (8 × 8 m) and enter baseboard dimensions in millimetres. **Load Game** opens a named save in its saved room.

In the workshop, press **Esc** or use the menu button in the top right to pause. The pause menu contains **Save**, **Save As**, **Load**, **New**, and **Exit**. The **Room** panel rotates the room in 90° steps around the fixed baseboard.

The saved camera and workshop preview also render while Play is stopped. Play creates the interactive workshop. Choose Garage under **Room**, then enter board width/depth in **Board**, in **millimetres**. The 12 mm hardwood top sits on four 1000 mm corner legs at the room centre.

The desktop UI has a compact left icon rail: **Room, Board, Track, Power, Rolling Stock, Planning**. Click a tool to open its panel; click it again or use **×** to close it and enlarge the workspace. Panels scroll in shorter windows. Scenics opens category and scrolling object pickers; Landscaping remains a future slot. The bottom dock always shows the active controller, rotary throttle, selected point status, view modes and camera controls. **Next [Tab]** cycles controllers; **Top**, **Reset** and **Zoom ±** complement the existing camera shortcuts. Save/load/export and undo/redo remain in the header. See [desktop UI notes and validation](docs/desktop-ui.md).

For a quick demonstration, choose **Room → Templates → Starter Circle**. This places eight Radius 2 double curves, one controller and one locomotive. Choose Right and increase the dial to run. The modal also offers the existing shunting oval and turnout junction, plus three new loops with sidings. See [all six templates](docs/templates.md).

## Build and operate

- Drag a catalogue item onto the board and release. You can also click an item and click/release at its destination.
- **Continuous laying:** click a free endpoint in Track, choose a part, then click the board or press **Enter** repeatedly. **F** reverses/cycles entry ports; **C** chooses branch continuation independently of the operational point. **Esc** exits while keeping committed pieces. **E** toggles extension mode. Each placement is undoable.
- Search catalogue labels/dimensions, scroll through matching parts, or select **Recent**. New parts include 38/670 mm straights and R572 curves at 22.5/45 degrees.
- **Planning:** the Planning panel previews measurements between board points, with visible endpoint/edge snapping within 25 mm and Escape cancellation. Measurements follow moved track, appear in the workshop, and can be renamed or removed. Scroll through all saved measurements and advisory clearances, then select a finding to locate it on the layout. The report CSV separates authored length from fitted route lengths. Version 8 preserves explicit measurement anchors and scenic geometry; versions 1–7 still load. See [Layout Review](docs/layout-review.md).
- **Scenics:** place primitive objects from category pickers. Platforms offer visible socket proposals with occupied/overlap rejection; ramps connect only at the high end. Q/R rotates and Escape cancels. Saved geometry is independent of later catalogue changes. See [scenic construction and dimension audit](docs/scenic-construction.md).
- Both new-track placement modes preview exact/fitted/rejected joints without changing the layout. **G** toggles intentionally disconnected placement. [Construction Experience 2.0](docs/construction-experience.md) describes controls, validation and tests.
- Filter the Track catalogue with **Straight / Curve / Point**. Turnouts include small and large sizes in both hands, using the current OO planning system.
- **Q / R** rotate a track preview by 22.5°. Bring an endpoint within 25 mm of a free compatible endpoint, then release. All final endpoints are checked, so the last piece closes a loop.
- **Click** highlights an object. **Ctrl-click** adds/removes objects from the selection. Clicking alone does not move it; a drag starts after a five-pixel threshold.
- Drag existing track to move its entire connected circuit. Multiple selected circuits move together. Stock and ramps anchored to those tracks follow them; board-mounted controllers remain where placed. **Q / R** rotates the complete track group.
- The first **Delete** detaches selected connected track from its unselected neighbours while preserving joins within the selection. The next Delete removes it. Isolated track, controllers, stock and ramps delete immediately. Delete also cancels a held catalogue item or deletes an existing held object.
- Track deletion removes attached ramps and affected rolling stock, clears feeder references and drops invalid mechanical links. Detachment is blocked if a wheelset straddles a boundary join; move it clear first.
- Select track and use **Exact pose** for numeric X/Z millimetres and yaw degrees; the connected circuit follows the selected piece's exact pose.
- From Power, drag an analogue controller onto the board. Select **Connect feeder**, then click track. No wire geometry is shown.
- **Tab** cycles the active controller; the active physical controller has an amber outline.
- **A / Space / D** choose Left / Off / Right. **Up / Down** change throttle. The clickable rotary dial covers 270° from 0 to 100%.
- Drag the 0-4-0 locomotive, open mineral wagon or covered goods van from Stock onto clear track. **F** reverses placement direction. Both wheelsets must fit on connected rails; overlapping placement is rejected.
- Compatible tension-lock ends couple when brought together. Wagons follow the locomotive along the connected splines in either direction, including reversed vehicles. A blocked wheelset stops the whole train.
- Drag an **uncoupling ramp** onto straight track. Select it and press **U**, or use the Stock button, to raise/lower it. Stop slack couplings over the raised ramp to release them. Pull away to leave wagons behind. Loaded hooks stay coupled while being pulled over a ramp; buffers can still push with hooks lifted, and hooks re-engage after leaving the ramp.
- **V** toggles the abstract view; **B** switches its connections/conduction layer. The View button cycles physical, connections and conduction.
- Click a laid point and press **U**, or use the point-state button, to switch through/branch. The same key still toggles ramps. Occupied points are locked until the full stock/coupling footprint clears. All three endpoints can snap regardless of switch state.
- **RMB** orbits, **MMB** pans, mouse wheel zooms, **T** toggles top view, **Home** resets, **Esc** cancels placement.
- Existing operation bindings can be changed on the scene's RailwaySimulator component. Construction uses E, Enter, F, C and G. Runtime keyboard handling pauses while any text field is focused.
- **Save**, **Load**, **Export CSV**, or **Ctrl+S**. Load restores layout/stock/throttle and puts controllers in Off.
- **Follow train** in the camera dock zooms to a locomotive. Use **Train** arrows to change consists and **Vehicle** arrows to move within a consist. Zoom and right mouse orbit still work while following. Middle mouse pan, **Top**, **Reset**, and **Stop follow** release the camera.
- **Track > Track Accessories** has buffer stops. Drag one onto a straight or curve, anywhere along the rail including the endpoints. It moves with the track.
- **Power > Signals** has semaphore and three-aspect light signals. Aim beside the track to snap on that side, and press **F** to reverse the signal before placement. The preview checks room for stock, including curve overhang. Select a placed signal and press **U** to cycle its indication.
- Catalogue tools stay ready after each successful placement. Click to place another, choose another item, or press **Esc** to finish.
- **Ctrl+Z** undoes; **Ctrl+Y** or **Ctrl+Shift+Z** redoes. Header buttons expose the same actions. History defaults to **10** completed edits; change the limit on the Room tab or the RailwaySimulator component. A complete drag or dial gesture is one edit. New edits discard the redo branch; cancelled drags and no-ops do not consume history.
- Mouse-wheel zoom has five times its initial sensitivity. `zoomSensitivity` is configurable on RailwaySimulator (default 0.005).

Default bindings are shared by controllers and act on the active one. The configuration object is separate from controller/electrical data.

For the shunting example, choose **Room → Templates → Shunting Oval**, also available through the Rolling Stock panel's Templates shortcut. It creates a closed oval, loco, both wagons, controller and a lowered ramp under the first coupling. Select the ramp and press U while stopped, then D and increase throttle to pull the locomotive away. Lower the ramp and reverse to re-couple. The normal 1800 × 1200 mm board fits it.

For points, choose **Room → Templates → Turnout Junction**. It connects all three legs of a small RH turnout, with a train and controller on the approach. Choose the route with U before running. The three siding-loop templates test small RH, small LH and large LH/RH turnouts in closed running circuits. A wrongly set trailing route blocks the train instead of derailing it.

**A small turnout replaces a Single Straight through its straight route or a Radius 2 Single Curve through its branch.** It does not replace an R1 curve. See the [full curve-compatibility and geometry report](docs/turnouts.md).

Templates replace the current layout as one undoable edit. The board grows to the advertised minimum if needed; Undo restores its previous dimensions and contents. New controllers start Off. While the modal is open, trains pause and workshop controls are blocked; **Close** or **Esc** dismisses it.

Undo/redo records explicit editing operations, controller direction/throttle gestures, board changes and layout loading. Autonomous train travel is not recorded every frame. Snapshots include vehicle positions, speeds, coupling load state and ramps; motion resumes according to restored controller settings. History itself is session-local and is not saved to the layout file.

## Precision and construction data

**One Unity unit = one metre. Authoritative model data uses double-precision millimetres and radians.**

Track dimensions, origin X/Z, yaw, analytic spline evaluation, endpoint snapping, graph traversal, wheelset offsets and persisted layout coordinates use `double` and `System.Math`. Unity `Vector3`, `Quaternion`, `Transform` and float values are used only for rendering and pointer/camera input. A rendered transform is never read back to obtain a layout pose.

A drag starts with the screen ray's available precision. Snapped poses are calculated from the authored dimensions in doubles. Use the exact pose fields when entering measured coordinates.

Layout JSON writes every double with invariant-culture round-trip (`R`) numeric formatting. It uses the .NET DataContract JSON reader: a bit-exact regression test caught Unity JsonUtility changing the last bits of certain double values, so it is deliberately excluded from layout persistence. Each track stores stable ID, authored dimensions, gauge, exact pose and reciprocal endpoint references. Version 2 added wagons, bogies, speeds, couplings and ramps. Version 3 added point geometry/handedness, selected route, third connection and vehicle path IDs. **Version 4** adds a versioned geometry profile and explicit branch tangent length. Versions 1–3 still load; earlier turnouts retain their exact authored footprints as load-only legacy profiles. Import validates references, dimensions, bounds, wheel placement and mechanical links. Undo snapshots use the same format.

Save location: `Application.persistentDataPath/Layouts/garage-layout.json`.
Construction export: `Application.persistentDataPath/Layouts/garage-construction.csv`.
Planning export also writes measurement, scenic inventory and advisory companion CSVs with explicit units and full precision. See [version 8 schema and reports](docs/layout-schema.md).
On Windows this is normally `%USERPROFILE%/AppData/LocalLow/ModelRailwaySimulator/Model Railway Workshop/Layouts/`. The exact path appears in the status message.

CSV contains unrounded origin and endpoint coordinates, yaw radians, gauge, centreline length, radius, angle and endpoint connections. Appended point columns include the third endpoint/link, hand, selected path, lead/offset, modeled branch radius/length and frog type. Geometry profile and branch tangent length are included; each physical endpoint is exported independently. The origin is the baseboard centre: +X right, +Z toward the back wall. Board dimensions, 12 mm thickness and 1000 mm legs are recorded in JSON. UI labels may round; numeric exports do not.

Finite IEEE 754 doubles are used; circular trigonometry has normal double-precision numerical error. Exact fitting/placement geometry uses a 1e-8 mm numerical tolerance; regression checks verify authored closed circles within 0.00000001 mm. Rendering does not determine join accuracy. Save cancels an unfinished drag so only committed pieces enter the file.

## Track catalogue

In-game names are generic. OO uses 1:76.2 scale and **16.5 mm** rail gauge. Scale ratio and rail gauge are separate definitions.

The catalogue now follows **Hornby OO** dimensions. Existing straight and radius 1–3 curve dimensions already matched this basis. New turnouts use the standard and express footprints, with generic Small/Large labels; the former medium size is no longer offered.

See [the complete part/counterpart table](docs/track-catalogue.md) for every available piece, manufacturer codes, sources and scope. The small turnout replaces a **168 mm Single Straight** through its straight route and a **438 mm Radius 2 Single Curve** through its branch. It does not replace a first-radius curve. The large turnout has a 245 mm through route and a R852/11.25° arc plus tangent extension.

Dimensions remain authored doubles. Published nominal measurements are preserved without stretching geometry to force joins: for example, 335 mm is not exactly twice 168 mm. See [turnout compatibility and precision notes](docs/turnouts.md).

## Simulation and extension points

- **Core/LayoutModel.cs**: scale definitions, track catalogue, analytic geometry interface, double poses, reciprocal endpoint topology, closest-point selection and orientation-aware traversal.
- **Core/ElectricalModel.cs**: `IElectricalSystem`, first implementation `AnalogueDcSystem`, controller state, bogie definitions and constrained locomotive model.
- **Core/CouplingModel.cs**: tension-lock connections, slack/tension state, uncoupling ramps, temporary buffer contacts and whole-consist movement.
- **Core/LayoutEditing.cs**: rigid double-precision circuit operations and bounded transactional history.
- **Core/TurnoutOperations.cs**: turnout occupancy/overhang protection and switching. TrackCursor carries route identity through the multi-port graph; electrical state is solved per route bus.
- **Core/LayoutTemplates.cs**: shared template catalogue and double-precision builders for six validated layouts.
- **Core/LayoutPersistence.cs**: versioned JSON, validation and construction CSV. New schema versions should use explicit migrations.
- **Presentation/**: float/metre views of authoritative models.
- **UI/**: catalogue, room/board configuration, dial and numeric pose editing.
- **RailwaySimulator.cs** and its partial source files: selection, placement, editing transactions and simulation orchestration; configurable keyboard bindings.
- **Editor/**: scene creation and core verification.

The initial electrical model is ideal two-rail DC. Connected rails carry normalized signed voltage, including orientation changes at reversed joins. The HUD shows a nominal 12 V maximum and a simplified 0.25 A × throttle motor load estimate per locomotive. Animated conduction markers distinguish an energized unloaded circuit from one with a locomotive load. Opposing supplies, mismatched voltages or inconsistent rail polarity fault and de-energize the whole connected component; centre Off disconnects a supply. Resistance, feeder drop and detailed motor current curves can be added in another electrical system.

Insulated-frog points route the common toe to the selected heel; inactive heels remain isolated from it and can be independently back-fed. A modeled 6 mm dead-frog interval is bridged by available axle pickups. The electrical graph follows selected route buses; the physical movement graph includes all connected legs. No extra frog wiring/polarity control is required in this model.

The Rolling Stock panel includes fixed-wheelbase wagons and coaches, a long bogie coach, Bo-Bo and Co-Co diesels and electrics, steam engines from 0-4-0 to 4-8-2, and separate three- and four-axle tenders with a tension lock at each end. Their dimensions, clearance widths and heights, minimum radii and weights are generic OO prototype values. The minimum radius applies to placement and movement, including the active route through a turnout. Clearance dimensions describe the body envelope above the rail. Weight is stored as catalogue data for future gradient modelling.

Individual wheelsets follow the analytic path. A pivoting bogie takes its direction from the chord between its outer axles, and a two-bogie body follows the chord between its pivots. Tension-lock couplings and 40 mm uncoupling ramps keep the existing consist rules. A train stops as a unit when its wheelsets run out of rail or reach a curve below its minimum radius.

Adding another scale means defining its identity, ratio and gauge, then authoring catalogue dimensions and stock. Gauge/scale compatibility is checked at connections. Digital controllers should implement another electrical system, rather than modifying analogue direction/throttle semantics. Geometry, physical ports, selected paths and electrical route buses are distinct so further trackwork can extend them.

Derailment, digital control, scenery catalogues and a resistive circuit solver are not included. Other coupling families can add another coupling-system implementation; the current solver implements tension locks only.

## Verification

Use **Railway → Verify core systems** in the Unity menu, or invoke `ModelRailway.Editor.RailwayVerification.RunAll()` via the Unity CLI skill.

The original verification passes 583 assertions covering precision, geometry, traversal and electrical behavior. **Railway → Verify editing and coupling** (`RailwayFeatureVerification.RunAll`) adds 251 assertions for rigid circuit movement, detachment, bounded undo/redo, wagons, reversed hooks, whole-train constraints, raised-ramp release, buffer compression, re-coupling and versioned persistence. Live mouse/key checks are recorded in `docs/editing-coupling.md`.

**Railway → Verify turnouts** (`TurnoutVerification.RunAll`) adds 617 assertions covering all four current point footprints and six legacy profiles, three-ended snapping, active/trailing routes, electrical isolation, frog pickups, stock protection, complete trains, persistence/history and curve compatibility. Total: **1,451 assertions**. Live turnout checks and research provenance are in [docs/turnouts.md](docs/turnouts.md).

**Railway → Verify layout templates** (`TemplateVerification.RunAll`) adds 610 assertions for board fit, reciprocal connections, complete circuits, selected siding routes, electrical conduction, full-lap coupled running, exact persistence and undo: **2,061 total**. Modal and replacement checks are recorded in [docs/templates.md](docs/templates.md).

**Railway → Verify conduction display** (`ConductionViewVerification.RunAll`) adds 128 assertions using actual TrackView renderers: both hands and sizes, both switch positions, isolated and loop back-feeds, terminal-only inactive voltage, selected-route animation and Off. It also covers a sole straight-heel feeder with an open common toe and a locomotive on the branch, reconnecting that feeder to the common input, and retaining the corrected isolation after save/load. The inactive-path animation regression fails before the fix and passes afterward. Combined total: **2,189 assertions**. Live U-key verification on the express oval confirmed that a back-fed through route retained 0.6 voltage while its indicator stopped and the selected branch indicator ran. Current console errors/warnings were zero; inspected captures are `Artifacts/conduction-through-fixed.png` and `Artifacts/conduction-branch-fixed.png`.

Validation notes and captures are in `Artifacts/` (ignored by Git). See `docs/validation.md` for the checked behavior and Editor-specific limitations.

## Working conventions

Read **AGENTS.md** before editing. Git uses branch `main`, with [the project repository](https://github.com/KallumTanton/modelrailwaysimulator) as `origin`. Unity-generated Library, Temp, Logs, UserSettings, build output and Artifacts are ignored.


### Physical track fitting

Small nominal loop mismatches can be distributed across eligible joints, with configurable defaults of **0.25 mm per joint** and **2 mm per connected circuit**. Change the defaults in **Board > Physical Track Fitting**, also linked from Room. Authored track dimensions remain unchanged; fitted joint geometry and profiles persist in version 5 layouts, with versions 1–4 still loadable. See [the fitting documentation](docs/track-fitting.md).
