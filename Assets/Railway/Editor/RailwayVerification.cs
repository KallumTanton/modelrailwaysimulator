using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ModelRailway.Editor
{
    public static class RailwayVerification
    {
        static int assertions;

        static void Check(bool ok, string message)
        {
            assertions++;
            if (!ok)
                throw new Exception("Railway verification failed: " + message);
        }

        static void Near(double a, double b, double epsilon, string message) =>
            Check(
                Math.Abs(a - b) <= epsilon,
                message
                    + " ["
                    + a.ToString("R", CultureInfo.InvariantCulture)
                    + " vs "
                    + b.ToString("R", CultureInfo.InvariantCulture)
                    + "]"
            );

        static void Bits(double a, double b, string message) =>
            Check(BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b), message);

        static LayoutModel Circle(string specId = "r2-45")
        {
            var layout = new LayoutModel();
            var spec = RailwayCatalogue.Track(specId);
            int count = (int)(360 / spec.angleDegrees);
            for (int i = 0; i < count; i++)
            {
                var t = new TrackModel(
                    spec,
                    new MmPoint(-spec.radiusMm, 0) + spec.Point(spec.LengthMm * i),
                    i * spec.angleDegrees * Math.PI / 180
                );
                layout.tracks.Add(t);
                layout.ConnectTouching(t);
            }
            return layout;
        }

        static void VerifyGrades()
        {
            const double grade = 0.03;
            var straight = RailwayCatalogue.Track("s168");
            var arc = RailwayCatalogue.Track("r2-45");
            var session = new LayoutSession();
            var ease = new TrackModel(straight, new MmPoint(0, -200));
            Check(ease.TrySetGrade(straight.LengthMm * grade / 2, 0, grade), "straight can ease into a grade");
            session.layout.tracks.Add(ease);
            var join = ease.End(1);
            var curve = new TrackModel(arc, join.Position) { elevationMm = join.Position3D.yMm };
            Check(curve.TrySetGrade(arc.LengthMm * grade, grade, grade), "curve can carry a constant grade");
            double length = arc.LengthMm * Math.Sqrt(1 + grade * grade);
            Near(curve.RouteLength(0), length, 1e-10, "distance follows the 3D path");
            Near(
                (curve.LocalPoint(length / 2) - arc.Point(arc.LengthMm / 2)).Length,
                0,
                1e-9,
                "arc length maps back to the catalogue footprint"
            );
            var placement = PlacementValidation.Commit(session, curve, new EndpointReference(ease.id, 1));
            Check(
                placement.Allowed && placement.kind == PlacementKind.Exact,
                "a shared slope and height make an exact joint"
            );
            Near(
                (ease.End(1).Outward3D + curve.End(0).Outward3D).Length,
                0,
                1e-12,
                "easement and curve share a rail tangent"
            );
            var cursor = new TrackCursor(ease, ease.RouteLength(0) - 2, 1);
            Check(cursor.Offset(7, out var advanced) && advanced.track == curve, "cursor crosses the graded joint");
            Near(advanced.distanceMm, 5, 1e-10, "travel distance is retained across the joint");
            Check(
                advanced.Offset(-7, out var returned) && returned.track == ease,
                "graded joints are traversable in reverse"
            );
            Near(returned.distanceMm, cursor.distanceMm, 1e-10, "reverse traversal returns to the original station");
            var outEnd = curve.End(1);
            double yaw = arc.angleDegrees * Math.PI / 180;
            var kink = new TrackModel(straight, outEnd.Position, yaw) { elevationMm = outEnd.Position3D.yMm };
            Check(
                !PlacementValidation.Evaluate(session, kink, new EndpointReference(curve.id, 1)).Allowed,
                "a height match alone cannot close a sloped join"
            );
            var crossing = new TrackModel(straight, outEnd.Position, yaw) { elevationMm = kink.elevationMm + 65 };
            Check(
                PlacementValidation.Evaluate(session, crossing).kind == PlacementKind.Disconnected,
                "a free end on another level does not capture placement"
            );
            var point = new TrackModel(RailwayCatalogue.Tracks.First(t => t.IsPoint), default);
            Check(!point.TrySetGrade(1, 0, grade) && point.GradeProfile == null, "points reject grade profiles");
            Check(!curve.TrySetGrade(double.NaN, 0, grade), "non-finite grade profiles are rejected");
            string saved = LayoutPersistence.Serialize(session);
            var restored = LayoutPersistence.Deserialize(saved);
            Check(LayoutPersistence.Serialize(restored) == saved, "version 18 grade and topology round trip exactly");
            Bits(restored.layout.tracks[1].RouteLength(0), curve.RouteLength(0), "restored length is bit-exact");
        }

        static void VerifyRollingStockCatalogue()
        {
            var expected = new Dictionary<string, (int axles, int pivots)>
            {
                ["locomotive"] = (2, 0),
                ["open-wagon"] = (2, 0),
                ["goods-van"] = (2, 0),
                ["long-wagon"] = (2, 0),
                ["short-coach"] = (2, 0),
                ["bogie-coach"] = (4, 2),
                ["tender-3-axle"] = (3, 0),
                ["tender-4-axle"] = (4, 0),
                ["diesel-bo-bo"] = (4, 2),
                ["electric-bo-bo"] = (4, 2),
                ["diesel-co-co"] = (6, 2),
                ["electric-co-co"] = (6, 2),
                ["steam-0-6-0"] = (3, 0),
                ["steam-2-6-0"] = (4, 1),
                ["steam-4-6-0"] = (5, 1),
                ["steam-4-8-2"] = (7, 1),
            };
            Check(expected.Count == RollingStockCatalogue.Parts.Count, "catalogue includes all requested running gear");
            foreach (var part in RollingStockCatalogue.Parts)
            {
                var session = new LayoutSession();
                var track = new TrackModel(RailwayCatalogue.Track("r3-45"), default);
                session.layout.tracks.Add(track);
                RollingStockModel vehicle = part.Powered ? new LocomotiveModel(part.Id) : new WagonModel(part.Id);
                var (axleCount, pivotCount) = expected[part.Id];
                Check(
                    vehicle.bogies.Count(g => g.Pivoting) == pivotCount && part.AxleCount == axleCount,
                    part.Id + " axle groups"
                );
                Check(
                    part.ClearanceWidthMm > 0
                        && part.ClearanceHeightMm > 0
                        && part.WeightGrams > 0
                        && part.MinimumRadiusMm > 0
                        && part.CouplingSpanMm >= part.LengthMm,
                    part.Id + " physical data"
                );
                vehicle.cursor = new TrackCursor(track, track.RouteLength(0) / 2, -1);
                vehicle.placed = true;
                if (vehicle is LocomotiveModel powered)
                    session.locomotives.Add(powered);
                else
                    session.wagons.Add((WagonModel)vehicle);
                Check(
                    vehicle.CanOccupy(vehicle.cursor, vehicle.axles) && vehicle.axles.Count == axleCount,
                    part.Id + " wheelsets fit"
                );
                foreach (var axle in vehicle.axles)
                    Near((axle.Position - new MmPoint(505, 0)).Length, 505, 1e-9, part.Id + " follows the rail");
                vehicle.BodyPose(out _, out var bodyDirection);
                foreach (var group in vehicle.bogies.Where(g => g.Pivoting))
                {
                    Check(vehicle.TryRunningGearPose(group, out _, out var direction), part.Id + " pivot has a pose");
                    Near(direction.Length, 1, 1e-12, part.Id + " pivot direction is normalised");
                    Check((direction - bodyDirection).Length > 0.01, part.Id + " bogie turns independently of body");
                }
                string json = LayoutPersistence.Serialize(session);
                Check(
                    LayoutPersistence.Serialize(LayoutPersistence.Deserialize(json)) == json,
                    part.Id + " running gear round trip"
                );
            }
            var large = new LocomotiveModel("steam-4-8-2");
            var tight = new TrackModel(RailwayCatalogue.Track("r1-45"), default);
            Check(!large.CanOccupy(new TrackCursor(tight, 145, 1)), "large locomotive rejects tight radius");
            var point = new TrackModel(RailwayCatalogue.Track("p-small-v2-r"), default);
            Check(
                large.CanOccupy(new TrackCursor(point, 84, 1)),
                "large locomotive fits a small turnout's straight route"
            );
            point.selectedRoute = 1;
            Check(
                !large.CanOccupy(new TrackCursor(point, 84, 1, 1)),
                "large locomotive rejects the same turnout's branch radius"
            );

            var restricted = new LayoutSession();
            var approach = new TrackModel(RailwayCatalogue.Track("s335"), new MmPoint(0, -335));
            restricted.layout.tracks.Add(approach);
            restricted.layout.tracks.Add(tight);
            Check(restricted.layout.ConnectTouching(tight) == 1, "tight curve connects to its approach");
            large.placed = true;
            large.cursor = new TrackCursor(approach, 200, 1);
            restricted.locomotives.Add(large);
            restricted.controllers.Add(
                new ControllerModel
                {
                    feeder = approach,
                    direction = TravelDirection.Right,
                    throttle = .8,
                }
            );
            var supply = new AnalogueDcSystem();
            var movement = new CouplingSystem();
            supply.Solve(restricted.layout, restricted.controllers, restricted.locomotives);
            for (int i = 0; i < 500; i++)
                movement.Tick(restricted, .01);
            double leading = large.bogies.SelectMany(g => g.AxleOffsets()).Max();
            Near(
                large.cursor.distanceMm + leading,
                approach.RouteLength(0),
                1e-6,
                "leading axle stops at the tight curve"
            );
            Check(
                large.speedMmPerSecond == 0 && large.CanOccupy(large.cursor),
                "radius stop keeps the vehicle on rails"
            );

            var run = new LayoutSession { layout = Circle("r3-45") };
            var engine = new LocomotiveModel("diesel-co-co")
            {
                placed = true,
                cursor = new TrackCursor(run.layout.tracks[0], 340, 1),
            };
            var coach = new WagonModel("bogie-coach") { placed = true };
            Check(
                engine.cursor.Offset(-(engine.CouplingSpanMm + coach.CouplingSpanMm) / 2, out coach.cursor),
                "coach follows engine"
            );
            run.locomotives.Add(engine);
            run.wagons.Add(coach);
            Check(CouplingSystem.TryCouple(run, engine, 0, coach, 1), "bogie consist couples");
            var control = new ControllerModel
            {
                feeder = run.layout.tracks[0],
                direction = TravelDirection.Right,
                throttle = .8,
            };
            run.controllers.Add(control);
            var dc = new AnalogueDcSystem();
            var system = new CouplingSystem();
            dc.Solve(run.layout, run.controllers, run.locomotives);
            for (int i = 0; i < 800; i++)
                system.Tick(run, .01);
            Check(
                engine.cursor.track != run.layout.tracks[0]
                    && engine.speedMmPerSecond > 0
                    && engine.CanOccupy(engine.cursor)
                    && coach.CanOccupy(coach.cursor)
                    && run.couplings.Count == 1,
                "powered bogie consist traverses the curve joins"
            );
            control.direction = TravelDirection.Left;
            dc.Solve(run.layout, run.controllers, run.locomotives);
            for (int i = 0; i < 800; i++)
                system.Tick(run, .01);
            Check(
                engine.speedMmPerSecond < 0
                    && engine.CanOccupy(engine.cursor)
                    && coach.CanOccupy(coach.cursor)
                    && run.couplings.Count == 1,
                "powered bogie consist runs in reverse"
            );
        }

        [MenuItem("Railway/Verify core systems")]
        public static void RunMenu() => Debug.Log(RunAll());

        public static string RunAll()
        {
            assertions = 0;
            VerifyRollingStockCatalogue();
            Check(
                new[] { "s168", "s335", "r1-22", "r1-45", "r2-22", "r2-45", "r3-22", "r3-45" }.All(id =>
                    RailwayCatalogue.Track(id) != null
                ),
                "catalogue retains the original eight plain pieces"
            );
            Near(RailwayCatalogue.Track("s168").LengthMm, 168, 0, "standard straight");
            Near(RailwayCatalogue.Track("s335").LengthMm, 335, 0, "double straight uses authored 335, not 336");
            Near(RailwayCatalogue.OO.gaugeMm, 16.5, 0, "OO gauge");
            ITrackPath3D path = RailwayCatalogue.Track("r2-45");
            Check(path.RouteCount == 1, "plain curve exposes one analytic 3D route");
            var localPathPoint = path.PointAt(path.RouteLength(0) / 2, 0);
            var localPathTangent = path.TangentAt(path.RouteLength(0) / 2, 0);
            Near(localPathPoint.yMm, 0, 0, "legacy planar geometry lifts into the zero-elevation plane");
            Near(localPathTangent.Length, 1, 1e-14, "3D path tangent is a unit vector");
            Near(localPathTangent.y, 0, 0, "flat track has zero grade");
            var elevatedTrack = new TrackModel(
                RailwayCatalogue.Track("s168"),
                new MmPoint(123.4567890123, -456.7890123456),
                0.1234567890123
            )
            {
                elevationMm = 123.45678901234567,
            };
            var elevatedSession = new LayoutSession();
            elevatedSession.layout.tracks.Add(elevatedTrack);
            var worldPoint = elevatedTrack.WorldPoint3(84);
            Bits(worldPoint.yMm, elevatedTrack.elevationMm, "flat 3D path carries authored track elevation");
            Near(elevatedTrack.WorldTangent3(84).Length, 1, 1e-14, "world-space track tangent stays unit length");
            string elevatedJson = LayoutPersistence.Serialize(elevatedSession);
            Check(
                elevatedJson.Contains("\"version\":18")
                    && elevatedJson.Contains(
                        "\"yMm\":" + elevatedTrack.elevationMm.ToString("R", CultureInfo.InvariantCulture)
                    ),
                "version 18 stores track elevation as a round-trip double"
            );
            var elevatedCopy = LayoutPersistence.Deserialize(elevatedJson);
            Bits(
                elevatedCopy.layout.tracks[0].elevationMm,
                elevatedTrack.elevationMm,
                "track elevation round trips bit-exactly"
            );
            var legacyV9 = LayoutPersistence
                .Deserialize(elevatedJson.Replace("\"version\":18", "\"version\":9"))
                .layout.tracks[0];
            Check(
                legacyV9.GradeProfile == null && legacyV9.elevationMm == elevatedTrack.elevationMm,
                "version 9 remains level at its saved height"
            );
            string legacyV8 = elevatedJson
                .Replace("\"version\":18", "\"version\":8")
                .Replace(",\"yMm\":" + elevatedTrack.elevationMm.ToString("R", CultureInfo.InvariantCulture), "");
            Near(
                LayoutPersistence.Deserialize(legacyV8).layout.tracks[0].elevationMm,
                0,
                0,
                "version 8 track migrates to zero elevation"
            );
            var levels = new LayoutModel();
            var lower = new TrackModel(RailwayCatalogue.Track("s168"), new MmPoint(0, 0));
            var upper = new TrackModel(RailwayCatalogue.Track("s168"), new MmPoint(0, 168)) { elevationMm = 1 };
            levels.tracks.Add(lower);
            levels.tracks.Add(upper);
            Check(
                levels.ConnectTouching(upper) == 0 && !upper.links.Any(x => x.HasValue),
                "flat track at another elevation does not join without a vertical path"
            );
            VerifyGrades();
            foreach (string id in new[] { "r1-45", "r2-45", "r3-45", "r1-22", "r2-22", "r3-22" })
            {
                var circle = Circle(id);
                foreach (var t in circle.tracks)
                    for (int e = 0; e < 2; e++)
                    {
                        Check(t.links[e].HasValue, id + " closed endpoint");
                        var link = t.links[e].Value;
                        Near(
                            (t.End(e).Position - link.Position).Length,
                            0,
                            1e-8,
                            id + " double-precision endpoint coincidence"
                        );
                    }
                var cursor = new TrackCursor(circle.tracks[0], 0, 1);
                double circumference = 2 * Math.PI * circle.tracks[0].spec.radiusMm;
                Check(cursor.Offset(circumference * 250 + 10.123456789, out var after), "multi-lap traversal");
                Near(
                    (after.Position - circle.tracks[0].Point(10.123456789)).Length,
                    0,
                    1e-5,
                    "multi-lap accumulated precision"
                );
            }
            // Final dragged piece must snap one end, then independently close its opposite end.
            var loop = Circle();
            var last = loop.tracks[7];
            loop.Disconnect(last);
            loop.tracks.Remove(last);
            last.origin += new MmPoint(7.123456789, -2.987654321);
            last.yawRadians += 0.02;
            Check(loop.SnapPose(last), "primary snap captured");
            loop.tracks.Add(last);
            Check(loop.ConnectTouching(last) == 2, "opposite-end check closes loop");
            foreach (var l in last.links)
                Check(l.HasValue, "both final endpoints connected");
            // Reversed straight: end 1 to end 1 flips the local traversal and rail polarity.
            var open = new LayoutModel();
            var straight = RailwayCatalogue.Track("s168");
            var a = new TrackModel(straight, new MmPoint(0, -200));
            var b = new TrackModel(straight, new MmPoint(0, 136), Math.PI);
            open.tracks.Add(a);
            open.tracks.Add(b);
            Check(open.ConnectTouching(b) == 1, "reversed straight connected");
            var start = new TrackCursor(a, 120, 1);
            Check(start.Offset(80, out var reversed), "traverse reversed join");
            Check(reversed.track == b && reversed.forward == -1, "cursor orientation flips");
            Near(reversed.distanceMm, 136, 1e-10, "reversed cursor distance");
            var source = new ControllerModel
            {
                feeder = a,
                throttle = 0.7,
                direction = TravelDirection.Right,
            };
            var supplies = new List<ControllerModel> { source };
            var stock = new List<LocomotiveModel>();
            var dc = new AnalogueDcSystem();
            dc.Solve(open, supplies, stock);
            Near(a.drive, 0.7, 0, "feeder drive");
            Near(b.drive, -0.7, 0, "propagated reversed drive");
            var isolated = new TrackModel(straight, new MmPoint(300, 0));
            open.tracks.Add(isolated);
            dc.Solve(open, supplies, stock);
            Near(isolated.drive, 0, 0, "isolated circuit stays off");
            var source2 = new ControllerModel
            {
                feeder = b,
                throttle = 0.7,
                direction = TravelDirection.Right,
            };
            supplies.Add(source2);
            dc.Solve(open, supplies, stock);
            Check(
                source.fault && source2.fault && a.fault && b.fault,
                "conflicting controllers fault entire component"
            );
            Near(a.drive, 0, 0, "fault cuts power");
            source2.feederPolarity = -1;
            dc.Solve(open, supplies, stock);
            Check(!a.fault, "matching supplies allowed");
            source2.direction = TravelDirection.Off;
            dc.Solve(open, supplies, stock);
            Near(a.drive, 0.7, 0, "off supply disconnects");
            source.direction = TravelDirection.Off;
            dc.Solve(open, supplies, stock);
            Near(a.drive, 0, 0, "centre off cuts circuit");
            // Four wheels and both supported multi-bogie configurations remain on the analytic rail.
            var single = new LayoutModel();
            var rail = new TrackModel(straight, new MmPoint(0, -84));
            single.tracks.Add(rail);
            var loco = new LocomotiveModel { placed = true, cursor = new TrackCursor(rail, 84, 1) };
            stock.Add(loco);
            source = new ControllerModel
            {
                feeder = rail,
                throttle = 1,
                direction = TravelDirection.Right,
            };
            supplies = new List<ControllerModel> { source };
            dc.Solve(single, supplies, stock);
            for (int i = 0; i < 1000; i++)
                loco.Tick(0.01);
            Near(loco.cursor.distanceMm, 152, 1e-7, "leading axle stops at open end");
            Near(loco.speedMmPerSecond, 0, 0, "open-end speed zero");
            Check(loco.axles.Count == 2, "0-4-0 has two axles");
            foreach (var axle in loco.axles)
                Check(axle.distanceMm >= 0 && axle.distanceMm <= 168, "all wheelsets remain on rail");
            source.direction = TravelDirection.Left;
            dc.Solve(single, supplies, stock);
            for (int i = 0; i < 1000; i++)
                loco.Tick(0.01);
            Near(loco.cursor.distanceMm, 16, 1e-7, "reverse stops at opposite open end");
            source.direction = TravelDirection.Off;
            dc.Solve(single, supplies, stock);
            loco.Tick(0.1);
            Near(loco.speedMmPerSecond, 0, 0, "off stops loco");
            loco.bogies.Clear();
            loco.bogies.Add(new BogieDefinition(2, -16));
            loco.bogies.Add(new BogieDefinition(2, 16));
            Check(
                loco.CanOccupy(new TrackCursor(rail, 84, 1), loco.axles) && loco.axles.Count == 2,
                "two-wheel bogies supported"
            );
            loco.bogies.Clear();
            loco.bogies.Add(new BogieDefinition(4, -25, 12));
            loco.bogies.Add(new BogieDefinition(4, 25, 12));
            Check(
                loco.CanOccupy(new TrackCursor(rail, 84, 1), loco.axles) && loco.axles.Count == 4,
                "four-wheel bogies supported"
            );
            bool invalid = false;
            try
            {
                new BogieDefinition(8, 0, 16, true);
            }
            catch (ArgumentOutOfRangeException)
            {
                invalid = true;
            }
            Check(invalid, "four-axle pivoting bogies rejected");
            // Curve-following axles, joins, continuous direction and loop motion.
            loop = Circle();
            loco = new LocomotiveModel { placed = true, cursor = new TrackCursor(loop.tracks[0], 20, 1) };
            source = new ControllerModel
            {
                feeder = loop.tracks[0],
                throttle = 0.75,
                direction = TravelDirection.Right,
            };
            dc.Solve(loop, new[] { source }, new[] { loco });
            for (int i = 0; i < 4000; i++)
            {
                loco.Tick(0.01);
                if (i % 100 == 0)
                {
                    Check(loco.CanOccupy(loco.cursor, loco.axles), "curve wheelsets on connected rails");
                    foreach (var axle in loco.axles)
                    {
                        Near(
                            (axle.Position - new MmPoint(0, 0)).Length,
                            438,
                            1e-8,
                            "axle follows exact circular spline"
                        );
                        Check(loco.speedMmPerSecond >= 0, "loco body-forward direction stays consistent across joins");
                    }
                }
            }
            // Persist doubles bit-for-bit, including sub-millimetre positions and radians.
            var session = new LayoutSession { layout = loop };
            session.controllers.Add(source);
            session.locomotives.Add(loco);
            var precise = new TrackModel(
                straight,
                new MmPoint(123.45678901234567, -500.1234567890123),
                0.12345678901234567
            );
            loop.tracks.Add(precise);
            loop.widthMm = 1800.1234567890123;
            loop.depthMm = 1400.9876543210987;
            source.position = new MmPoint(100.12345678901235, -600.9876543210987);
            source.throttle = 0.12345678901234567;
            string json = LayoutPersistence.Serialize(session);
            var loaded = LayoutPersistence.Deserialize(json);
            Bits(loaded.layout.widthMm, loop.widthMm, "board width round trip");
            Bits(loaded.layout.depthMm, loop.depthMm, "board depth round trip");
            for (int i = 0; i < loop.tracks.Count; i++)
            {
                var old = loop.tracks[i];
                var copy = loaded.layout.tracks[i];
                Bits(old.origin.x, copy.origin.x, "X pose bit-exact");
                Bits(old.origin.z, copy.origin.z, "Z pose bit-exact");
                Bits(old.yawRadians, copy.yawRadians, "yaw bit-exact");
                for (int e = 0; e < 2; e++)
                    Check(
                        old.links[e]?.track.id == copy.links[e]?.track.id && old.links[e]?.end == copy.links[e]?.end,
                        "topology round trip"
                    );
            }
            Bits(loaded.controllers[0].throttle, source.throttle, "throttle round trip");
            Bits(loaded.controllers[0].position.x, source.position.x, "controller pose round trip");
            Bits(loaded.locomotives[0].cursor.distanceMm, loco.cursor.distanceMm, "loco cursor round trip");
            Check(
                LayoutPersistence
                    .ConstructionCsv(loop)
                    .Contains(precise.origin.x.ToString("R", CultureInfo.InvariantCulture)),
                "CSV preserves full numeric precision"
            );
            invalid = false;
            try
            {
                LayoutPersistence.Deserialize(json.Replace("\"units\":\"mm\"", "\"units\":\"metres\""));
            }
            catch (System.IO.InvalidDataException)
            {
                invalid = true;
            }
            Check(invalid, "wrong units rejected");
            var otherScale = new TrackDefinition("test", "test", 168, scaleId: "unsupported");
            Check(
                !LayoutModel.Compatible(a, new TrackModel(otherScale, new MmPoint(0, 0))),
                "different gauges/scales cannot snap"
            );
            var report =
                $"PASS: {assertions} assertions. 3D analytic path API, elevations and v1-v8 migration; "
                + "authored geometry, 6 closed circles, two-end snap, reversed traversal, DC conflicts, "
                + "open ends, 2/4-wheel bogies, spline following, bit-exact double JSON and full-precision CSV.";
            Debug.Log(report);
            return report;
        }
    }
}
