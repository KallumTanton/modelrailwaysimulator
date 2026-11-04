# Model Railway Workshop

A Unity 3D model railway planning and analogue running prototype. Built in Unity **6000.6.6f1**, URP 17.6, Input System 1.20 and uGUI/TMP. All workshop, track, controller and locomotive geometry is primitive/procedural.

## Run

Open **Assets/Railway/Scenes/Garage.unity** and press **Play**.

The saved camera and workshop preview also render while Play is stopped. Play creates the interactive workshop. On the Room tab choose Garage and enter board width/depth in **millimetres**. The 12 mm hardwood top sits on four 1000 mm corner legs at the room centre.

For a quick demonstration, choose **Room → Build a starter circle** on an empty board. This places eight Radius 2 double curves, one controller and one locomotive. Choose Right and increase the dial to run.

## Build and operate

- Drag a catalogue item onto the board and release. You can also click an item and click/release at its destination.
- **Q / R** rotate a track preview by 22.5°. Bring an endpoint within 25 mm of a free compatible endpoint, then release. Both final endpoints are checked, so the last piece closes a loop.
- Pick up existing track, controllers or the locomotive to move them. Track in an occupied connected component is protected; return rolling stock to the catalogue before changing it.
- Select track and use **Exact pose** for numeric X/Z millimetres and yaw degrees. **Delete** removes selected unoccupied track.
- From Power, drag an analogue controller onto the board. Select **Connect feeder**, then click track. No wire geometry is shown.
- **Tab** cycles the active controller; the active physical controller has an amber outline.
- **A / Space / D** choose Left / Off / Right. **Up / Down** change throttle. The clickable rotary dial covers 270° from 0 to 100%.
- Drag the 0-4-0 locomotive from Stock onto track. **F** reverses its placement direction. Both wheelsets must fit on connected rails.
- **V** toggles the abstract view; **B** switches its connections/conduction layer. The View button cycles physical, connections and conduction.
- **RMB** orbits, **MMB** pans, mouse wheel zooms, **T** toggles top view, **Home** resets, **Esc** cancels placement.
- Bindings can be changed on the scene's RailwaySimulator component. Runtime keyboard handling pauses while editing a numeric field.
- **Save**, **Load**, **Export CSV**, or **Ctrl+S**. Load restores layout/stock/throttle and puts controllers in Off.

Default bindings are shared by controllers and act on the active one. The configuration object is separate from controller/electrical data.

## Precision and construction data

**One Unity unit = one metre. Authoritative model data uses double-precision millimetres and radians.**

Track dimensions, origin X/Z, yaw, analytic spline evaluation, endpoint snapping, graph traversal, wheelset offsets and persisted layout coordinates use `double` and `System.Math`. Unity `Vector3`, `Quaternion`, `Transform` and float values are used only for rendering and pointer/camera input. A rendered transform is never read back to obtain a layout pose.

A drag starts with the screen ray's available precision. Snapped poses are calculated from the authored dimensions in doubles. Use the exact pose fields when entering measured coordinates.

Layout JSON writes every double with invariant-culture round-trip (`R`) numeric formatting. It uses the .NET DataContract JSON reader: a bit-exact regression test caught Unity JsonUtility changing the last bits of certain double values, so it is deliberately excluded from layout persistence. Each track stores stable ID, authored dimensions, gauge, exact pose and explicit reciprocal endpoint references. Import validates those references, dimensions, bounds and wheel placement before replacing the current layout.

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
- **Core/LayoutPersistence.cs**: versioned JSON, validation and construction CSV. New schema versions should use explicit migrations.
- **Presentation/**: float/metre views of authoritative models.
- **UI/**: catalogue, room/board configuration, dial and numeric pose editing.
- **RailwaySimulator.cs**: placement and simulation orchestration; configurable keyboard bindings.
- **Editor/**: scene creation and core verification.

The initial electrical model is ideal two-rail DC. Connected rails carry normalized signed voltage, including orientation changes at reversed joins. The HUD shows a nominal 12 V maximum and a simplified 0.25 A × throttle motor load estimate per locomotive. Animated conduction markers distinguish an energized unloaded circuit from one with a locomotive load. Opposing supplies, mismatched voltages or inconsistent rail polarity fault and de-energize the whole connected component; centre Off disconnects a supply. Resistance, feeder drop and detailed motor current curves can be added in another electrical system.

The prototype locomotive is a primitive 0-4-0 tank engine with one four-wheel bogie definition, a 32 mm axle spacing and a configurable speed response. Each axle independently samples the analytic connected spline; wheel centres follow the two rail centrelines. Two-wheel and four-wheel bogies can be combined through data. Motion stops at the furthest pose that keeps every axle on available track. Derailment is intentionally absent.

Adding another scale means defining its identity, ratio and gauge, then authoring catalogue dimensions and stock. Gauge/scale compatibility is checked at connections. Digital controllers should implement another electrical system, rather than modifying analogue direction/throttle semantics. Track geometry and endpoint topology are distinct so switches and additional routes can be introduced later.

No points/switches, coupling, derailment, digital control, scenery catalogue or resistive circuit solver are included in this iteration.

## Verification

Use **Railway → Verify core systems** in the Unity menu, or invoke `ModelRailway.Editor.RailwayVerification.RunAll()` via the Unity CLI skill.

The verification covers authored dimensions, all six complete curve circles, two-end snap closure, multiple laps, reversed endpoint traversal and polarity, disconnected circuits, controller conflicts, centre-off, open-end stopping, two/four-wheel bogies, continuous spline following, bit-exact double JSON round trips and full-precision CSV.

Validation notes and captures are in `Artifacts/` (ignored by Git). See `docs/validation.md` for the checked behavior and Editor-specific limitations.

## Working conventions

Read **AGENTS.md** before editing. Git is initialized on branch `main`; Unity-generated Library, Temp, Logs, UserSettings, build output and Artifacts are ignored. No remote or commit is created.

