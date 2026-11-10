# Validation — 3 November 2026

Environment: Windows, Unity 6000.6.6f1, URP 17.6.0, Input System 1.20.0, uGUI 2.6.0. Unity CLI updated to 1.0.0-beta.16. Existing project and installed packages were retained; TMP essentials were imported non-interactively through the installed TMPro.TMP_PackageResourceImporter API.

## Core verification

Final run of ModelRailway.Editor.RailwayVerification.RunAll(): **PASS, 583 assertions**.

- Authored 168/335 mm straight lengths and 16.5 mm gauge.
- All six radius/angle variants form closed circles.
- Circle endpoint coincidence within 1e-8 mm, and repeated multi-lap traversal.
- A perturbed final curve snaps and independently connects both ends.
- Reversed end-to-end joins preserve traversal direction and invert local rail polarity.
- Disconnected circuits remain off; opposing controllers trip; compatible supplies work; Off disconnects.
- Both open ends stop the locomotive with all wheels on rail.
- Two- and four-wheel bogie definitions and rejection of unsupported wheel counts.
- Axles follow the analytic circular spline through piece boundaries.
- Width, depth, every track X/Z/yaw, controller data and locomotive cursor survive JSON save/load bit-for-bit.
- Reciprocal endpoint topology survives save/load.
- CSV retains full round-trip numeric text; invalid units are rejected.

The first persistence regression deliberately failed on raw 64-bit equality using Unity JsonUtility. Its reader was replaced with .NET DataContractJsonSerializer. The final suite passes raw bit equality.

## Live Editor checks

- Garage scene exists and is the enabled build scene.
- Exactly one saved scene camera exists when stopped.
- Edit-mode workshop preview renders; it is hidden in Play.
- One EventSystem and a populated uGUI/TMP catalogue and controller HUD.
- Optional starter circle: eight connected pieces, eight joins, one controller, one locomotive.
- Regular Play mode observed advancing by 903 frames between probes; final live probe exceeded 39,000 frames/ticks.
- At 40% throttle, speed settled at 104 mm/s; at 60%, 156 mm/s. Every circle piece received the same signed normalized voltage.
- Rendered axle position errors compared with the authoritative curve samples were 0 metres at float presentation precision for both axles.
- The Off UI button stopped the motor.
- Synthetic Input System keyboard events exercised Space (stop), Tab (active controller), V (diagnostic view), A (left direction) and Up (increased throttle). The temporary keyboard was removed and the original device restored.
- A second controller was placed through the production placement/commit path. Tab selected the first controller and exactly its 3D outline was active. The test controller was removed afterward.
- Full session JSON was written and reloaded under Artifacts; eight tracks, one controller and one locomotive recovered.
- Final console query: no compilation failure and zero errors. An existing Unity AI account/network warning remained.
- No visible Renderer used Default-Material.
- Captures inspected at 1280 × 720: empty workshop, physical running circle, and electrical conduction. Header, numeric fields, catalogue, control direction buttons, percent dial, active controller and help footer were visible.

The first Play session was stuck at frame 2. Manual frame stepping verified movement while diagnosing it. After the saved scene camera/preview update and a fresh Play session, regular real-time advancement worked. Earlier CLI calls also hit port changes during domain reload; final commands targeted the Editor PID. No Unity bug report or logs were uploaded.

## Artifacts and final state

Ignored local artifacts include:
- Artifacts/workshop-edit-preview.png
- Artifacts/workshop-final.png
- Artifacts/workshop-conduction-final.png
- Artifacts/play-layout-roundtrip.json

Play mode was stopped after testing. Garage.unity remains open with its saved camera and workshop preview. The temporary auto-tick and run-background overrides were removed; the project itself allows background running.

Player executable builds, mobile platforms and hardware controller input were not tested. Verification covers Editor runtime and the precision/core model. Electrical current is the documented ideal DC plus estimated motor load model.

Visual implementation followed the requested primitive scope: warm hardwood, sage locomotive, charcoal/cream UI, amber active selection and garage daylight. UI routing and uGUI guidance were used, along with the Unity CLI play-mode verification reference. Craft references consulted for palette and primitive presentation: art-direction.md and placeholder-assets.md; no additional art, audio, services or packages were introduced.

Unity documentation consulted: GameObject.CreatePrimitive for 6000.6 and the uGUI multiple-resolution canvas guidance. Dimensional primary-source links are in README.md.


## Scenic construction and planning deliverables — 10 November 2026

All three milestones were implemented and checked in order. The editing-reliability milestone passed its footprint/occupancy/anchor core checks and live resize, reload, dynamic field focus and 30-row list checks before scenic construction began. Scenic construction passed its proposal/commit, legacy geometry and station-history checks, plus all eight existing suites, before planning deliverables began.

Final full core regression run: **3,962 assertions passed**.

| Suite | Assertions |
|---|---:|
| RailwayVerification | 583 |
| RailwayFeatureVerification | 251 |
| TurnoutVerification | 617 |
| ConductionViewVerification | 128 |
| TemplateVerification | 610 |
| TrackFittingVerification | 290 |
| ConstructionVerification | 1,340 |
| PlanningVerification | 12 |
| ScenicPlanningVerification | 21 |
| PlanningDeliverablesVerification | 110 |

Unity CLI compilation completed with zero errors and zero warnings. No packages were added. The retained tests cover rotated rectangular footprints, platform contact/overlap, occupied sockets, isolated and stale proposals, high-end-only ramps, intentional platform props, legacy geometry preservation, exact save/load, fitting/movement anchors, import rejection, quoted CSV field counts and full-precision values.

`ScenicPlanningLiveVerification.Station()` passed **32 assertions**, exercising a station beside the shunting oval, scenery rotation and existing-object movement, preview isolation, occupied-socket commit rejection, cancel, undo/redo, rejected/accepted board resizing, actual Save/Load commands, and all six output CSV paths. The original save file was restored in a finally block. The fixture was run again successfully after improving the socket marker material.

Additional live checks passed:

- A 31-measurement Planning list reached its final rows; its content bounds expanded correctly.
- A generated measurement-label field held focus. Queued D, Delete, R, U, T and Up-arrow keys did not change the layout/controller snapshot while frames advanced.
- A powered locomotive and two coupled wagons moved on the analytic oval. Frame and simulation counters advanced from **5,612 to 7,225**; every vehicle remained occupiable and both couplings remained present.
- Moving then deleting an isolated referenced track preserved the annotation's latest position. Undo restored its reference and redo restored the fixed point. This check is retained as `DeletionAnchors()`.
- Close captures of accepted and occupied socket proposals were inspected. Lit line rendering initially obscured the marker; it was changed to an unlit material with shadows disabled and checked again. The source/target IDs, yaw and rejection reason remain in the status line.
- Console queries from the baseline cursor returned no new errors; final ground truth showed zero current console errors and warnings. Earlier failed test-fixture entries remain in the Editor's historical log and were not presented as new application errors.

Local captures (ignored): `Temp/milestone-one.png`, `Temp/milestone-two-station.png`, `Temp/final-planning.png`, `Temp/final-socket-feedback.png`, `Temp/final-ready-socket.png`. Temporary Play layouts were discarded on exit. Library, Temp, Logs and Artifacts remain ignored; nothing was committed or pushed.

Remaining limits: scenic geometry is primitive and approximate. Scenic connections/support relationships and group movement are not persistent; props stay where placed when supporting platforms move. Automatic support height applies to straight platforms only. General scenery collision and vehicle swept-volume clearance are not implemented. Platform advisories use 5 mm centreline sampling with up to 2.5 mm minimum-distance uncertainty, ignore height/gauge/vehicle envelope and do not certify clearance. Individual CSV files are replaced atomically, but the whole bundle is not transactional across disk failures. Very large lists are scrollable but not virtualized.
