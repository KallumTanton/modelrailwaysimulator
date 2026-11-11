# Operating jobs

An operating job pairs a fixed layout snapshot with an ordered set of conditions. The snapshot makes a job self-contained: later changes to a named workshop layout do not change the job. The first definition is `Assets/Resources/Jobs/job1-simple-shunting.json`; its companion layout snapshot is `job1-simple-shunting-layout.json`.

## Definition format

Definitions use JSON and load from `Resources/Jobs`. The `id`, `title`, `description`, `layoutResource`, `locomotiveId`, `pointId`, `wagonIds`, and `straightTrackIds` fields identify the job and its roles. Each `steps` entry has a stable `id`, player-facing `instruction`, a `condition`, and any condition-specific references. IDs refer to the entities in that definition's layout snapshot, not the user's currently loaded workshop layout.

Supported conditions are:

| Condition | Required data | Completion rule |
|---|---|---|
| `point_route` | `targetId`, `route` | The referenced point selects the route. |
| `consist_complete` | `targetId`, `stockIds` | The locomotive is directly coupled to one listed wagon, and every listed vehicle is connected to the locomotive. |
| `point_clear` | `targetId`, `stockIds` | The listed complete consist no longer occupies or overhangs the point. |
| `consist_clear` | `targetId`, `stockIds`, `trackIds` | Every listed vehicle is on one of the specified approach tracks and the consist no longer occupies or overhangs the point. |
| `stock_on_tracks` | `stockIds`, `trackIds` | Every listed vehicle's analytic cursor is on one of the listed tracks. |
| `ramp_raised` | `targetId` | The referenced uncoupling ramp is raised. |
| `loco_detached` | `targetId`, `stockIds` | The locomotive is separate, and the listed wagons remain connected as a group. |
| `loco_clear` | `targetId`, `relatedId`, `trackIds` | The locomotive is on a listed track and no longer occupies or overhangs the referenced point. |

Conditions are checked in order. A finished step stays complete for the current run. Job progress is runtime state; starting the job again resets progress and reloads its layout snapshot. The current interface supports starting the bundled jobs and following their checklists. A player-facing job authoring and sharing tool remains future work.

## Job 1 — Simple Shunting

The saved layout contains one locomotive, four open wagons, one point and one uncoupling ramp. Three wagons start coupled together; the fourth is positioned for the locomotive's pickup. The job requires the player to set the siding route, couple the locomotive directly to any listed wagon and connect all four wagons into one consist. A low-throttle approach of about 15% is recommended but is not required. The remaining steps clear the point, set the through route, spot the wagons on the through straight, raise the uncoupler, release the locomotive while retaining the wagon group, then back the locomotive clear of both siding approaches.

Track and stock locations use saved track IDs and analytic cursor ownership; the job system does not inspect rendered transforms.
