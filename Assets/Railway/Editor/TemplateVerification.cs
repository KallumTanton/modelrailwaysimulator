using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ModelRailway.Editor
{
    public static class TemplateVerification
    {
        static int assertions;

        static void Check(bool value, string message)
        {
            assertions++;
            if (!value)
                throw new Exception("Template verification: " + message);
        }

        static void Near(double a, double b, double epsilon, string message) =>
            Check(Math.Abs(a - b) <= epsilon, message);

        [MenuItem("Railway/Verify layout templates")]
        public static void RunMenu() => Debug.Log(RunAll());

        public static string RunAll()
        {
            assertions = 0;
            Check(LayoutTemplates.All.Count == 6, "six templates offered");
            Check(LayoutTemplates.All.Select(t => t.id).Distinct().Count() == 6, "stable unique template identities");
            foreach (var template in LayoutTemplates.All)
            {
                var session = LayoutTemplates.Build(template.id, template.minimumWidthMm, template.minimumDepthMm);
                Check(
                    session.layout.tracks.All(t => session.layout.Fits(t)),
                    template.label + " fits its advertised minimum board"
                );
                Check(session.Stock.All(s => s.CanOccupy(s.cursor)), "all wheelsets fit at placement");
                Check(
                    session.controllers.All(c => c.direction == TravelDirection.Off && c.throttle == 0),
                    "controllers start safe and Off"
                );
                Check(
                    session.ramps.All(r => r.Fits(r.cursor) && !r.raised),
                    "ramps fit their siding rails and start lowered"
                );
                Check(session.couplings.Count == session.Stock.Count() - 1, "train coupling count");
                foreach (var t in session.layout.tracks)
                    for (int e = 0; e < t.links.Length; e++)
                    {
                        if (!t.links[e].HasValue)
                            continue;
                        var other = t.links[e].Value;
                        var back = other.track.links[other.end];
                        Check(back.HasValue && back.Value.track == t && back.Value.end == e, "reciprocal joins");
                        Near((t.End(e).Position - other.Position).Length, 0, 1e-9, "double endpoint coincidence");
                        Check(MmPoint.Dot(t.End(e).Outward, other.Outward) < -0.99999999, "opposed endpoint tangents");
                    }
                foreach (var p in session.layout.tracks.Where(t => t.spec.IsPoint))
                {
                    Check(p.links.All(l => l.HasValue), "all three turnout ports joined");
                    Check(!TurnoutOperations.Occupied(p, session.Stock), "point clear at initial train position");
                }
                string json = LayoutPersistence.Serialize(session);
                Check(
                    LayoutPersistence.Serialize(LayoutPersistence.Deserialize(json)) == json,
                    "exact template round trip"
                );
                var history = new LayoutHistory();
                var empty = new LayoutSession();
                empty.layout.widthMm = 300;
                empty.layout.depthMm = 300;
                string before = LayoutPersistence.Serialize(empty);
                history.Record("Template", before, json);
                Check(history.Undo() == before && history.Redo() == json, "one undo restores prior layout and board");
                bool badBoard = false;
                try
                {
                    LayoutTemplates.Build(template.id, template.minimumWidthMm - 1, template.minimumDepthMm);
                }
                catch (ArgumentException)
                {
                    badBoard = true;
                }
                Check(badBoard, "undersized board rejected before construction");
                bool junction = template.id == "turnout-junction";
                if (!junction)
                {
                    double circumference =
                        2 * Math.PI * 438
                        + (
                            template.id == "shunting-oval" ? 1340
                            : template.id == "express-sidings-oval" ? 1160
                            : 0
                        );
                    var start = session.locomotives[0].cursor;
                    Check(
                        start.Offset(circumference, out var end)
                            && end.track == start.track
                            && end.route == start.route
                            && end.forward == start.forward,
                        "main circuit closes after exact circumference"
                    );
                    Near(end.distanceMm, start.distanceMm, 1e-8, "forward loop distance closes");
                    Check(
                        start.Offset(-circumference, out end) && end.track == start.track && end.route == start.route,
                        "main circuit closes in reverse"
                    );
                    Near(end.distanceMm, start.distanceMm, 1e-8, "reverse loop distance closes");
                    var power = new AnalogueDcSystem();
                    var solver = new CouplingSystem();
                    var controller = session.controllers[0];
                    controller.direction = TravelDirection.Right;
                    controller.throttle = 0.4;
                    for (int i = 0; i < 3000; i++)
                    {
                        power.Solve(session.layout, session.controllers, session.locomotives);
                        solver.Tick(session, 0.02);
                        if (i % 250 == 0)
                            Check(
                                session.Stock.All(s => s.CanOccupy(s.cursor)),
                                "running consist wheelsets remain on loop"
                            );
                    }
                    Check(
                        !controller.fault && Math.Abs(session.locomotives[0].speedMmPerSecond) > 50,
                        "loop train continues beyond a full circuit"
                    );
                    Check(session.couplings.Count == session.Stock.Count() - 1, "full-lap train remains coupled");
                    session = LayoutTemplates.Build(template.id, template.minimumWidthMm, template.minimumDepthMm);
                }
                if (
                    template.id.EndsWith("siding-loop", StringComparison.Ordinal)
                    || template.id == "express-sidings-oval"
                )
                {
                    foreach (var point in session.layout.tracks.Where(t => t.spec.IsPoint))
                    {
                        Check(
                            TurnoutOperations.Toggle(point, session.Stock),
                            "initially clear point switches to siding"
                        );
                        int route = point.selectedRoute;
                        Check(
                            new TrackCursor(point, 0, 1, route).Offset(point.spec.RouteLength(route) + 200, out var at),
                            "toe reaches siding"
                        );
                        Check(
                            !at.track.spec.IsPoint
                                && !at.track.spec.IsCurve
                                && at.track.links.Count(l => l.HasValue) == 1,
                            "selected destination is an open siding"
                        );
                        Near(at.distanceMm, 200, 1e-9, "siding traversal has exact route distance");
                        var controller = session.controllers[0];
                        controller.direction = TravelDirection.Right;
                        controller.throttle = 0.4;
                        new AnalogueDcSystem().Solve(session.layout, session.controllers, session.locomotives);
                        Check(!controller.fault && Math.Abs(at.track.drive) > 0.39, "siding powered by selected point");
                    }
                }
            }
            bool badId = false;
            try
            {
                LayoutTemplates.Build("missing", 1800, 1200);
            }
            catch (ArgumentException)
            {
                badId = true;
            }
            Check(badId, "unknown template rejected");
            string report =
                "PASS: "
                + assertions
                + " template assertions: minimum board fit, loop closure in both directions, "
                + "three-port siding joins, live consists, initial occupancy, routing, DC, ramps, "
                + "exact persistence and undo.";
            Debug.Log(report);
            return report;
        }
    }
}
