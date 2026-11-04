# Model Railway Workshop

A Unity 3D model railway planning and analogue running prototype, with circuit editing, undo/redo, tension-lock coupling and shunting. Built in Unity **6000.6.6f1**, URP 17.6, Input System 1.20 and uGUI/TMP. Workshop, track, controllers and rolling stock use primitive/procedural geometry.

## Run

Open **Assets/Railway/Scenes/Garage.unity** and press **Play**.

The saved camera and workshop preview also render while Play is stopped. Play creates the interactive workshop. On the Room tab choose Garage and enter board width/depth in **millimetres**. The 12 mm hardwood top sits on four 1000 mm corner legs at the room centre.

For a quick demonstration, choose **Room → Build a starter circle** on an empty board. This places eight Radius 2 double curves, one controller and one locomotive. Choose Right and increase the dial to run.

## Build and operate

- Drag a catalogue item onto the board and release. You can also click an item and click/release at its destination.
- **Q / R** rotate a track preview by 22.5°. Bring an endpoint within 25 mm of a free compatible endpoint, then release. Both final endpoints are checked, so the last piece closes a loop.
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
- **RMB** orbits, **MMB** pans, mouse wheel zooms, **T** toggles top view, **Home** resets, **Esc** cancels placement.
- Bindings can be changed on the scene's RailwaySimulator component. Runtime keyboard handling pauses while editing a numeric field.
- **Save**, **Load**, **Export CSV**, or **Ctrl+S**. Load restores layout/stock/throttle and puts controllers in Off.
- **Ctrl+Z** undoes; **Ctrl+Y** or **Ctrl+Shift+Z** redoes. Header buttons expose the same actions. History defaults to **10** completed edits; change the limit on the Room tab or the RailwaySimulator component. A complete drag or dial gesture is one edit. New edits discard the redo branch; cancelled drags and no-ops do not consume history.
- Mouse-wheel zoom has five times its initial sensitivity. `zoomSensitivity` is configurable on RailwaySimulator (default 0.005).

Default bindings are shared by controllers and act on the active one. The configuration object is separate from controller/electrical data.

For the shunting example, choose **Stock → Build a shunting demo** on an empty board at least 1700 × 1100 mm. It creates a closed oval, loco, both wagons, controller and a lowered ramp under the first coupling. Select the ramp and press U while stopped, then D and increase throttle to pull the locomotive away. Lower the ramp and reverse to re-couple. The normal 1800 × 1200 mm board fits it.

Undo/redo records explicit editing operations, controller direction/throttle gestures, board changes and layout loading. Autonomous train travel is not recorded every frame. Snapshots include vehicle positions, speeds, coupling load state and ramps; motion resumes according to restored controller settings. History itself is session-local and is not saved to the layout file.

## Precision and construction data

**One Unity unit = one metre. Authoritative model data uses double-precision millimetres and radians.**

Track dimensions, origin X/Z, yaw, analytic spline evaluation, endpoint snapping, graph traversal, wheelset offsets and persisted layout coordinates use `double` and `System.Math`. Unity `Vector3`, `Quaternion`, `Transform` and float values are used only for rendering and pointer/camera input. A rendered transform is never read back to obtain a layout pose.

A drag starts with the screen ray's available precision. Snapped poses are calculated from the authored dimensions in doubles. Use the exact pose fields when entering measured coordinates.

Layout JSON writes every double with invariant-culture round-trip (`R`) numeric formatting. It uses the .NET DataContract JSON reader: a bit-exact regression test caught Unity JsonUtility changing the last bits of certain double values, so it is deliberately excluded from layout persistence. Each track stores stable ID, authored dimensions, gauge, exact pose and explicit reciprocal endpoint references. Version 2 also stores wagon variants, bogies, speeds, tension-lock connections and ramp position/length/state. Version 1 files still load with empty wagon/ramp/coupling collections. Import validates references, dimensions, bounds, wheel placement and mechanical links before replacing the layout. Undo snapshots use the same precision-preserving format.

Save location: `Application.persistentDataPath/Layouts/garage-layout.json`.
Construction export: `Application.persistentDataPath/Layouts/garage-construction.csv`.
On Windows this is normally `%USERPROFILE%/AppData/LocalLow/ModelRailwaySimulator/Model Railway Workshop/Layouts/`. The exact path appears in the status message.

CSV contains unrounded origin and endpoint coordinates, yaw radians, gauge, centreline length, radius, angle and endpoint connections. The origin is the baseboard centre: +X to the right and +Z toward the back wall. Board dimensions, 12 mm thickness and 1000 mm legs are recorded in the JSON. UI labels may round measurements for display; exported numeric values do not.

Finite IEEE 754 doubles are used; circular trigonometry has normal double-precision numerical error. Connection coincidence tolerance is 0.01 mm; regression checks verify authored closed circles within 0.00000001 mm. Rendering does not determine join accuracy. Save cancels an unfinished drag so only committed pieces enter the file.

## Initial catalogue

In-game names are generic. OO uses 1:76.2 scale and **16.5 mm** rail gauge. Scale ratio and rail gauge are separate definitions.

| Generic piece | Authored dimension | Source |
| --- | --- | --- |
| Straight | 168 mm | [PECO ST200](https://peco-uk.com/products/st200-peco-setrack-oo-ho-track-c100-standard-straight) |
| Double straight | 335 mm | [PECO ST201](https://peco-uk.com/products/st201-peco-setrack-oo-ho-track-c100-double-straight) |
| Radius 1 curve / double | 371 mm; 22.5° / 45° | [ST220](https://peco-uk.com/products/st220-peco-setrack-oo-ho-track-c100-no-1-radius-standard-curve), [ST221](https://peco-uk.com/products/st221-peco-setrack-oo-ho-track-c100-no-1-radius-double-curve) |
| Radius 2 curve / double | 438 mm; 22.5° / 45° | [ST225](https://peco-uk.com/products/st225-peco-setrack-oo-ho-track-c100-no-2-radius-standard-curve), [ST226](https://peco-uk.com/products/st226-peco-setrack-oo-ho-track-c100-no-2-radius-double-curve) |
| Radius 3 curve / double | 505 mm; 22.5° / 45° | [ST230](https://peco-uk.com/products/st230-peco-setrack-oo-ho-track-c100-no-3-radius-standard-curve), [ST231](https://peco-uk.com/products/st231-peco-setrack-oo-ho-track-c100-no-3-radius-double-curve) |

Double straight is authored as **335 mm**, not two mathematical 168 mm straights. Curves are exact analytic circular arcs, not sampled render meshes. Sources checked 3 November 2026. Rail/sleeper cross sections and locomotive body details are simplified visual geometry; layout centreline dimensions are the researched planning dimensions.

## Simulation and extension points

- **Core/LayoutModel.cs**: scale definitions, track catalogue, analytic geometry interface, double poses, reciprocal endpoint topology, closest-point selection and orientation-aware traversal.
- **Core/ElectricalModel.cs**: `IElectricalSystem`, first implementation `AnalogueDcSystem`, controller state, bogie definitions and constrained locomotive model.
- **Core/CouplingModel.cs**: tension-lock connections, slack/tension state, uncoupling ramps, temporary buffer contacts and whole-consist movement.
- **Core/LayoutEditing.cs**: rigid double-precision circuit operations and bounded transactional history.
- **Core/LayoutPersistence.cs**: versioned JSON, validation and construction CSV. New schema versions should use explicit migrations.
- **Presentation/**: float/metre views of authoritative models.
- **UI/**: catalogue, room/board configuration, dial and numeric pose editing.
- **RailwaySimulator.cs** and its partial source files: selection, placement, editing transactions and simulation orchestration; configurable keyboard bindings.
- **Editor/**: scene creation and core verification.

The initial electrical model is ideal two-rail DC. Connected rails carry normalized signed voltage, including orientation changes at reversed joins. The HUD shows a nominal 12 V maximum and a simplified 0.25 A × throttle motor load estimate per locomotive. Animated conduction markers distinguish an energized unloaded circuit from one with a locomotive load. Opposing supplies, mismatched voltages or inconsistent rail polarity fault and de-energize the whole connected component; centre Off disconnects a supply. Resistance, feeder drop and detailed motor current curves can be added in another electrical system.

The prototype locomotive is a primitive 0-4-0 tank engine with a 32 mm axle spacing. The open wagon uses a 36 mm wheelbase; the covered van uses 42 mm. They are generic prototype dimensions. Their coupling-centre spans are respectively 100, 90 and 100 mm. The standard tension-lock visual has a loop, lifting hook and ramp pin at each end. Ramps use an authored 40 mm length; this is a prototype design dimension rather than a measured commercial ramp. Stopping removes drawbar tension in this idealized model. Each axle independently follows the analytic spline; consist constraints propagate body orientation and keep coupling separation constant through curves and joins. The complete train stops at the last pose keeping all wheelsets on rails. Two- and four-wheel bogies are supported; derailment is absent.

Adding another scale means defining its identity, ratio and gauge, then authoring catalogue dimensions and stock. Gauge/scale compatibility is checked at connections. Digital controllers should implement another electrical system, rather than modifying analogue direction/throttle semantics. Track geometry and endpoint topology are distinct so switches and additional routes can be introduced later.

No points/switches, derailment, digital control, scenery catalogue or resistive circuit solver are included in this iteration. Other coupling families can add another coupling-system implementation; the current solver implements tension locks only.

## Verification

Use **Railway → Verify core systems** in the Unity menu, or invoke `ModelRailway.Editor.RailwayVerification.RunAll()` via the Unity CLI skill.

The original verification passes 583 assertions covering precision, geometry, traversal and electrical behavior. **Railway → Verify editing and coupling** (`RailwayFeatureVerification.RunAll`) adds 251 assertions for rigid circuit movement, detachment, bounded undo/redo, wagons, reversed hooks, whole-train constraints, raised-ramp release, buffer compression, re-coupling and versioned persistence. Live mouse/key checks are recorded in `docs/editing-coupling.md`.

Validation notes and captures are in `Artifacts/` (ignored by Git). See `docs/validation.md` for the checked behavior and Editor-specific limitations.

## Working conventions

Read **AGENTS.md** before editing. Git is initialized on branch `main`; Unity-generated Library, Temp, Logs, UserSettings, build output and Artifacts are ignored. No remote or commit is created.

