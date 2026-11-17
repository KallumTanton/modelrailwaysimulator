# Validation — 17 November 2026

## Environment and source checks

Unity 6000.6.6f1, Unity CLI 1.0.1, and the project's installed Unity Pipeline package. All Editor commands targeted `C:\Unity\Projects\ModelRailwaySimulator`.

CSharpier formatting and the source documentation linter passed. The linter checked 91 Railway C# files: 1,601 documented declarations, XML parameter/return/value/type-parameter coverage, and no lines over 140 columns. Verification classes remain excluded from XML documentation coverage. See [code maintenance](code-maintenance.md).

Unity CLI strict recompilation completed with **zero errors and zero warnings**.

Track-fitting defaults are 1 mm per joint and 10 mm per connected circuit,
the intentional current play-testing values. The defaults and verification
assertions were strictly recompiled with zero warnings and errors. All 13
assertion suites and the live Play-mode smoke check below passed with these
values.

## Assertion suites

All 13 existing `RunAll()` suites passed in the project's running Unity Editor:

| Suite | Assertions |
|---|---:|
| LandscapeVerification | 24 |
| RailwayVerification | 784 |
| RailwayFeatureVerification | 251 |
| TurnoutVerification | 617 |
| TrackFittingVerification | 315 |
| ConstructionVerification | 1,418 |
| TemplateVerification | 610 |
| ConductionViewVerification | 128 |
| PlanningVerification | 12 |
| PlanningDeliverablesVerification | 110 |
| ScenicPlanningVerification | 128 |
| NamedLayoutStoreVerification | 32 |
| OperatingJobVerification | 12 |
| **Total** | **4,441** |

The suites cover legacy schema migration, exact double persistence, reciprocal track topology, fitting budgets, 3D routes and grades, constrained stock movement, turnouts and electrical isolation, scenery/terrain clearance, construction previews, planning outputs, named saves and operating-job progression.

## Live Editor smoke check

The Editor entered Play mode, switched to the existing workshop scene, and created the existing Starter Circle template. The layout contained eight track pieces; every physical endpoint was linked and every piece fit the board. `Time.frameCount` advanced from 42,728 to 49,887 over two seconds. A 1280 × 720 Game view capture was inspected at `Artifacts/maintenance-workshop.png` (ignored by Git).

Play mode was stopped and the temporary `Run In Background` override was
restored to the project's value. The Editor returned to Ready in edit mode.
The Editor reported no compilation failure and zero warnings. The console query
found no new errors after the successful smoke check; the retained history has
three earlier errors: one Unity Relay connection failure and two failed CLI
command lookups during verification. These entries preceded the successful
smoke check and were not produced by the game code.

## Scope limits

This run verifies Unity Editor compilation, the existing model assertion suites, and the workshop Play-mode smoke check. Standalone player builds, mobile targets and hardware controllers were not exercised. No package was added and no layout or scene change was saved from the Play-mode check.
