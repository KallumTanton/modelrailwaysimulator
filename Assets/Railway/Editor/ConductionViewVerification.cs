using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ModelRailway.Editor
{
    public static class ConductionViewVerification
    {
        static int assertions;

        static void Check(bool value, string message)
        {
            assertions++;
            if (!value)
                throw new Exception("Conduction view verification: " + message);
        }

        [MenuItem("Railway/Verify conduction display")]
        public static void RunMenu() => Debug.Log(RunAll());

        public static string RunAll()
        {
            assertions = 0;
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (var spec in RailwayCatalogue.Tracks.Where(t => t.IsPoint))
                    for (int route = 0; route < 2; route++)
                    {
                        var session = TurnoutVerification.Junction(
                            spec.id,
                            out var point,
                            out var incoming,
                            out var through,
                            out var branch
                        );
                        point.selectedRoute = route;
                        var source = new ControllerModel
                        {
                            feeder = incoming,
                            direction = TravelDirection.Right,
                            throttle = 0.6,
                        };
                        var inactive = new ControllerModel
                        {
                            feeder = route == 0 ? branch : through,
                            direction = TravelDirection.Right,
                            throttle = 0.4,
                        };
                        var dc = new AnalogueDcSystem();
                        dc.Solve(session.layout, new[] { source, inactive }, Array.Empty<LocomotiveModel>());
                        Check(
                            Math.Abs(point.Drive(route) - 0.6) < 1e-12
                                && Math.Abs(point.Drive(1 - route) - 0.4) < 1e-12,
                            "independent heel voltage retained"
                        );
                        var root = new GameObject("Conduction verification");
                        SceneManager.MoveGameObjectToScene(root, scene);
                        var view = root.AddComponent<TrackView>();
                        view.Build(point);
                        view.Present(2, false);
                        Check(
                            root.transform.Find("Abstract track/Conduction indicator " + route).gameObject.activeSelf,
                            "selected path animates"
                        );
                        Check(
                            !root
                                .transform.Find("Abstract track/Conduction indicator " + (1 - route))
                                .gameObject.activeSelf,
                            "back-fed inactive path never animates through switch"
                        );
                        var closed = root.GetComponentsInChildren<Renderer>()
                            .Where(r => r.name == "Route " + (1 - route) + " rail conduction")
                            .ToArray();
                        Check(closed.Length > 2, "closed-route rail segments present");
                        Check(
                            closed.Count(r =>
                                r.sharedMaterial.color == Palette.Positive || r.sharedMaterial.color == Palette.Negative
                            ) == 2,
                            "inactive voltage shown only at heel terminals"
                        );
                        Check(
                            closed.All(r => r.transform.localPosition.y < 1.031f),
                            "inactive geometry stays below active rails at shared toe"
                        );
                        inactive.throttle = source.throttle;
                        point.selectedRoute = 1 - route;
                        dc.Solve(session.layout, new[] { source, inactive }, Array.Empty<LocomotiveModel>());
                        view.Present(2, false);
                        Check(
                            root.transform.Find(
                                "Abstract track/Conduction indicator " + (1 - route)
                            ).gameObject.activeSelf,
                            "switch immediately moves animation to other route"
                        );
                        Check(
                            !root.transform.Find("Abstract track/Conduction indicator " + route).gameObject.activeSelf,
                            "previous route animation stops"
                        );
                        var active = root.GetComponentsInChildren<Renderer>()
                            .Where(r => r.name == "Route " + point.selectedRoute + " rail conduction")
                            .ToArray();
                        Check(
                            active.Count(r =>
                                r.sharedMaterial.color == Palette.Positive || r.sharedMaterial.color == Palette.Negative
                            ) > 2,
                            "selected route shows conduction along body"
                        );
                        source.direction = inactive.direction = TravelDirection.Off;
                        dc.Solve(session.layout, new[] { source, inactive }, Array.Empty<LocomotiveModel>());
                        view.Present(2, false);
                        Check(
                            !root.transform.Find("Abstract track/Conduction indicator 0").gameObject.activeSelf
                                && !root.transform.Find("Abstract track/Conduction indicator 1").gameObject.activeSelf,
                            "Off stops all conduction indicators"
                        );
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                foreach (var template in LayoutTemplates.All.Where(t => t.id.Contains("siding")))
                {
                    var session = LayoutTemplates.Build(template.id, 1800, 1200);
                    var point = session.layout.tracks.First(t => t.spec.IsPoint);
                    session.controllers[0].direction = TravelDirection.Right;
                    session.controllers[0].throttle = 0.6;
                    for (int route = 0; route < 2; route++)
                    {
                        point.selectedRoute = route;
                        new AnalogueDcSystem().Solve(session.layout, session.controllers, session.locomotives);
                        var root = new GameObject("Loop conduction verification");
                        SceneManager.MoveGameObjectToScene(root, scene);
                        var view = root.AddComponent<TrackView>();
                        view.Build(point);
                        view.Present(2, false);
                        Check(
                            !root
                                .transform.Find("Abstract track/Conduction indicator " + (1 - route))
                                .gameObject.activeSelf,
                            "loop back-feed cannot animate inactive route"
                        );
                        Check(
                            root.transform.Find("Abstract track/Conduction indicator " + route).gameObject.activeSelf,
                            "loop selected route animates"
                        );
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                }
                VerifyHeelFedSidings(scene);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
            string report =
                "PASS: "
                + assertions
                + " conduction display assertions: both hands/sizes, both switch positions, "
                + "isolated heel back-feeds, loop back-feeds, animated routes, terminal voltage and Off.";
            Debug.Log(report);
            return report;
        }

        static void VerifyHeelFedSidings(Scene scene)
        {
            // Reproduce a saved-layout case: the only supply enters the straight heel,
            // the common toe is open, and a locomotive waits on the selected branch.
            foreach (var spec in RailwayCatalogue.Tracks.Where(t => t.IsPoint))
            {
                var session = TurnoutVerification.Junction(
                    spec.id,
                    out var point,
                    out var incoming,
                    out var through,
                    out var branch
                );
                session.layout.Disconnect(incoming);
                session.layout.tracks.Remove(incoming);
                point.selectedRoute = 1;
                var source = new ControllerModel
                {
                    feeder = through,
                    direction = TravelDirection.Right,
                    throttle = 0.6,
                };
                session.controllers.Add(source);
                var loco = new LocomotiveModel { placed = true, cursor = new TrackCursor(branch, 100, 1) };
                session.locomotives.Add(loco);
                var dc = new AnalogueDcSystem();
                dc.Solve(session.layout, session.controllers, session.locomotives);
                Check(
                    Math.Abs(through.drive) > 0.59 && Math.Abs(point.Drive(0)) > 0.59,
                    "heel-fed straight remains live"
                );
                Check(
                    point.Drive(1) == 0 && branch.drive == 0 && loco.MotorDrive == 0,
                    "closed heel cannot power selected branch or its locomotive"
                );
                var root = new GameObject("Heel supply verification");
                SceneManager.MoveGameObjectToScene(root, scene);
                var view = root.AddComponent<TrackView>();
                view.Build(point);
                view.Present(2, false);
                Check(
                    !root.transform.Find("Abstract track/Conduction indicator 0").gameObject.activeSelf
                        && !root.transform.Find("Abstract track/Conduction indicator 1").gameObject.activeSelf,
                    "no animation crosses an isolated heel"
                );
                source.feeder = point;
                dc.Solve(session.layout, session.controllers, session.locomotives);
                view.Present(2, false);
                Check(
                    Math.Abs(point.Drive(1)) > 0.59
                        && Math.Abs(branch.drive) > 0.59
                        && Math.Abs(loco.MotorDrive) > 0.59,
                    "common feeder powers selected branch and locomotive"
                );
                Check(through.drive == 0, "common feeder isolates unselected straight heel");
                Check(
                    root.transform.Find("Abstract track/Conduction indicator 1").gameObject.activeSelf,
                    "branch animation follows common supply"
                );
                point.selectedRoute = 0;
                dc.Solve(session.layout, session.controllers, session.locomotives);
                view.Present(2, false);
                Check(
                    Math.Abs(through.drive) > 0.59 && branch.drive == 0 && loco.MotorDrive == 0,
                    "switching common supply back powers only through leg"
                );
                Check(
                    root.transform.Find("Abstract track/Conduction indicator 0").gameObject.activeSelf
                        && !root.transform.Find("Abstract track/Conduction indicator 1").gameObject.activeSelf,
                    "animation follows through setting"
                );
                string json = LayoutPersistence.Serialize(session);
                var restored = LayoutPersistence.Deserialize(json);
                dc.Solve(restored.layout, restored.controllers, restored.locomotives);
                Check(
                    restored.controllers[0].feeder.spec.IsPoint && restored.locomotives[0].MotorDrive == 0,
                    "saved common feeder retains route isolation"
                );
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
