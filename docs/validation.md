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

