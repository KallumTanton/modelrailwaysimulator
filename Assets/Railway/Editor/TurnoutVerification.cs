using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ModelRailway.Editor
{
    public static class TurnoutVerification
    {
        static int assertions;

        static void Check(bool condition, string message)
        {
            assertions++;
            if (!condition)
                throw new Exception("Turnout verification: " + message);
        }

        static void Near(double a, double b, double epsilon, string message) =>
            Check(Math.Abs(a - b) <= epsilon, message + " (" + a.ToString("R") + " / " + b.ToString("R") + ")");

        public static LayoutSession Junction(
            string specId,
            out TrackModel point,
            out TrackModel incoming,
            out TrackModel through,
            out TrackModel branch
        )
        {
            var session = new LayoutSession();
            point = new TrackModel(RailwayCatalogue.Track(specId), new MmPoint(0, -100));
            session.layout.tracks.Add(point);
            var straight = RailwayCatalogue.Track("s335");
            incoming = new TrackModel(straight, point.End(0).Position - new MmPoint(0, 335));
            through = new TrackModel(straight, point.End(1).Position);
            branch = new TrackModel(
                straight,
                point.End(2).Position,
                point.spec.handedness * point.spec.angleDegrees * Math.PI / 180
            );
            foreach (var t in new[] { incoming, through, branch })
            {
                session.layout.tracks.Add(t);
                session.layout.ConnectTouching(t);
            }
            return session;
        }

        [MenuItem("Railway/Verify turnouts")]
        public static void RunMenu() => Debug.Log(RunAll());

        public static string RunAll()
        {
            assertions = 0;
            Check(RailwayCatalogue.Tracks.Count(t => t.Category == "Straight") == 4, "straight filter");
            Check(RailwayCatalogue.Tracks.Count(t => t.Category == "Curve") == 8, "curve filter");
            Check(RailwayCatalogue.Tracks.Count(t => t.Category == "Point") == 4, "two turnout sizes in both hands");
            foreach (var spec in RailwayCatalogue.Tracks.Where(t => t.IsPoint))
            {
                bool small = spec.id.Contains("small");
                double length = small ? 168 : 245,
                    radius = small ? 438 : 852,
                    angle = small ? 22.5 : 11.25;
                Near(spec.straightMm, length, 0, "catalogue length");
                Near(spec.radiusMm, radius, 0, "authored circular radius");
                Near(spec.angleDegrees, angle, 0, "branch exit angle");
                Check(spec.RouteCount == 2 && spec.EndCount == 3, "two routes and three physical ports");
                Near(
                    (spec.RoutePoint(spec.RouteLength(1), 1) - spec.EndPoint(2)).Length,
                    0,
                    1e-9,
                    "branch heel exact to planning footprint"
                );
                Near(spec.EndPoint(2).x, spec.heelOffsetMm * spec.handedness, 1e-12, "authored branch offset");
                Near(
                    spec.EndPoint(2).z,
                    small ? 438 * Math.Sin(Math.PI / 8) : 245,
                    1e-10,
                    "independent branch heel longitudinal coordinate"
                );
                Near(
                    Math.Atan2(spec.EndOutward(2).x, spec.EndOutward(2).z) * 180 / Math.PI,
                    angle * spec.handedness,
                    1e-12,
                    "branch exit tangent"
                );
                Check(
                    spec.RouteLength(1) > length && spec.BranchRadiusMm > 0 && spec.BranchTailMm >= 0,
                    "valid circular branch with optional tail"
                );
                foreach (
                    double join in new[]
                    {
                        spec.toeLeadMm,
                        spec.toeLeadMm + spec.BranchRadiusMm * angle * Math.PI / 180,
                    }
                )
                    Near(
                        (spec.RouteTangent(join - 1e-6, 1) - spec.RouteTangent(join + 1e-6, 1)).Length,
                        0,
                        1e-7,
                        "smooth branch tangent joins"
                    );
                var s = Junction(spec.id, out var point, out var incoming, out var through, out var branch);
                Check(s.layout.tracks.All(t => s.layout.Fits(t)), "junction fits board");
                Check(
                    point.links.Count(l => l.HasValue) == 3,
                    "all three endpoints connected, including inactive heel"
                );
                for (int e = 0; e < 3; e++)
                {
                    var link = point.links[e].Value;
                    Check(
                        link.track.links[link.end].Value.track == point && link.track.links[link.end].Value.end == e,
                        "reciprocal three-ended join"
                    );
                    Near((point.End(e).Position - link.Position).Length, 0, 1e-9, "physical endpoint precision");
                    // A straight can snap to any turnout port regardless of the switch state.
                    var trial = new LayoutModel();
                    var fixedPoint = new TrackModel(spec, new MmPoint(0, -100));
                    trial.tracks.Add(fixedPoint);
                    double yaw = e == 0 ? 0 : spec.handedness * (e == 2 ? angle : 0) * Math.PI / 180;
                    var at = fixedPoint.End(e).Position;
                    var moving = new TrackModel(
                        RailwayCatalogue.Track("s335"),
                        e == 0 ? at - new MmPoint(0, 335) : at,
                        yaw
                    );
                    moving.origin += new MmPoint(2.1, -3.7);
                    moving.yawRadians += 0.004;
                    Check(trial.SnapPose(moving), "straight capture on port " + e);
                    trial.tracks.Add(moving);
                    Check(
                        trial.ConnectTouching(moving) == 1 && fixedPoint.links[e].HasValue,
                        "straight snaps on intended port " + e
                    );
                    // A held turnout can also use each of its own ports as the primary snap anchor.
                    var target = new TrackModel(RailwayCatalogue.Track("s335"), new MmPoint(300, -335));
                    trial = new LayoutModel();
                    trial.tracks.Add(target);
                    var localOut = spec.EndOutward(e);
                    double rotation = Math.Atan2(0, -1) - Math.Atan2(localOut.x, localOut.z);
                    var movingPoint = new TrackModel(
                        spec,
                        target.End(1).Position - spec.EndPoint(e).Rotate(rotation) + new MmPoint(2, -2),
                        rotation
                    );
                    Check(trial.SnapPose(movingPoint), "turnout primary port capture " + e);
                    trial.tracks.Add(movingPoint);
                    Check(
                        trial.ConnectTouching(movingPoint) == 1 && movingPoint.links[e].HasValue,
                        "turnout primary snap uses port " + e
                    );
                }
                // A final placed turnout checks all three endpoints after a primary snap.
                s.layout.Disconnect(point);
                s.layout.tracks.Remove(point);
                point.origin += new MmPoint(4.2, -2.8);
                point.yawRadians += 0.003;
                Check(s.layout.SnapPose(point), "turnout multi-end primary snap");
                s.layout.tracks.Add(point);
                Check(s.layout.ConnectTouching(point) == 3, "all three joins completed on release");
                var move = new TrackMovement(s.layout, new[] { point }, point);
                Check(move.tracks.Count == 4, "physical circuit includes both branches");
                move.Apply(point.origin + new MmPoint(12, 4), 0.01);
                for (int e = 0; e < 3; e++)
                    Near(
                        (point.End(e).Position - point.links[e].Value.Position).Length,
                        0,
                        1e-9,
                        "rigid circuit movement preserves all point ports"
                    );
                move.Restore();
                for (int route = 0; route < 2; route++)
                {
                    point.selectedRoute = route;
                    var exit = route == 0 ? through : branch;
                    var inactive = route == 0 ? branch : through;
                    var before = new TrackCursor(incoming, 325, 1);
                    double amount = 10 + spec.RouteLength(route) + 20;
                    Check(
                        before.Offset(amount, out var after) && after.track == exit && after.route == 0,
                        "toe routes through selected heel"
                    );
                    Near(after.distanceMm, 20, 1e-8, "route-specific arc length");
                    Check(
                        after.Offset(-amount, out var reverse) && reverse.track == incoming,
                        "reverse traversal through selected heel"
                    );
                    Near(reverse.distanceMm, 325, 1e-8, "reverse route distance");
                    Check(!new TrackCursor(inactive, 20, 1).Offset(-30, out _), "inactive trailing entry blocked");
                    Check(
                        RailPath.Distance(before, after, amount + 1, out var path),
                        "route distance follows selected path"
                    );
                    Near(path, amount, 1e-8, "route distance uses branch spline length");
                    var at = point.Point(spec.RouteLength(route) / 2, route);
                    Check(
                        s.layout.Nearest(at, out var nearest) && nearest.track == point && nearest.route == route,
                        "placement chooses active path"
                    );
                    var dc = new AnalogueDcSystem();
                    var source = new ControllerModel
                    {
                        feeder = incoming,
                        direction = TravelDirection.Right,
                        throttle = 0.6,
                    };
                    dc.Solve(s.layout, new[] { source }, Array.Empty<LocomotiveModel>());
                    Near(exit.drive, 0.6, 1e-12, "selected exit receives DC");
                    Near(inactive.drive, 0, 0, "unselected exit isolated");
                    Near(point.Drive(route), 0.6, 1e-12, "selected point route powered");
                    var backfeed = new ControllerModel
                    {
                        feeder = inactive,
                        direction = TravelDirection.Right,
                        throttle = 0.4,
                    };
                    source.direction = TravelDirection.Off;
                    dc.Solve(s.layout, new[] { source, backfeed }, Array.Empty<LocomotiveModel>());
                    Near(incoming.drive, 0, 0, "inactive heel feed does not leak through switch");
                    Near(exit.drive, 0, 0, "inactive heel feed does not energize selected exit");
                    source.direction = TravelDirection.Right;
                    backfeed.feeder = exit;
                    backfeed.direction = TravelDirection.Left;
                    dc.Solve(s.layout, new[] { source, backfeed }, Array.Empty<LocomotiveModel>());
                    Check(
                        source.fault && backfeed.fault && point.Fault(route),
                        "conflicting supplies fault selected route"
                    );
                    Near(exit.drive, 0, 0, "fault cuts selected route");
                    var direct = new ControllerModel
                    {
                        feeder = point,
                        direction = TravelDirection.Right,
                        throttle = 0.7,
                    };
                    dc.Solve(s.layout, new[] { direct }, Array.Empty<LocomotiveModel>());
                    Near(exit.drive, 0.7, 1e-12, "feed on point follows common toe and selection");
                    Near(point.PickupDrive(spec.FrogDistance(route), route), 0, 0, "insulated frog is dead");
                    var loco = new LocomotiveModel
                    {
                        placed = true,
                        cursor = new TrackCursor(point, spec.FrogDistance(route), 1, route),
                    };
                    Check(loco.CanOccupy(loco.cursor), "four-wheel loco fits frog crossing");
                    Near(loco.MotorDrive, 0.7, 1e-12, "separated axle pickups bridge frog");
                    loco.bogies.Clear();
                    loco.bogies.Add(new BogieDefinition(2, 0));
                    Near(loco.MotorDrive, 0, 0, "single pickup axle loses power on dead frog");
                    Check(!TurnoutOperations.Toggle(point, new[] { loco }), "occupied point cannot switch");
                    loco.cursor = new TrackCursor(incoming, 305, 1);
                    Check(
                        TurnoutOperations.Occupied(point, new[] { loco }),
                        "coupler overhang locks point before axle entry"
                    );
                    loco.cursor = new TrackCursor(inactive, 20, 1);
                    Check(TurnoutOperations.Occupied(point, new[] { loco }), "closed-heel overhang is protected");
                    loco.cursor = new TrackCursor(incoming, 200, 1);
                    Check(TurnoutOperations.Toggle(point, new[] { loco }), "clear point switches");
                    point.selectedRoute = route;
                }
                // Route identity, geometry and every endpoint survive persistence and history exactly.
                point.selectedRoute = 1;
                var engine = new LocomotiveModel
                {
                    placed = true,
                    cursor = new TrackCursor(point, 100.1234567890123, 1, 1),
                };
                s.locomotives.Add(engine);
                new TrackMovement(s.layout, new[] { point }, point).Apply(
                    point.origin + new MmPoint(0.12345678901234567, 2.9876543210987654),
                    0.012345678901234567
                );
                string json = LayoutPersistence.Serialize(s);
                var copy = LayoutPersistence.Deserialize(json);
                Check(LayoutPersistence.Serialize(copy) == json, "bit-exact turnout/session serialization");
                Check(copy.layout.tracks.Single(t => t.id == point.id).links[2].HasValue, "third endpoint persisted");
                Check(copy.locomotives[0].cursor.route == 1, "vehicle branch path persisted");
                var history = new LayoutHistory();
                s.locomotives.Clear();
                string beforeState = LayoutPersistence.Serialize(s);
                point.selectedRoute = 0;
                string afterState = LayoutPersistence.Serialize(s);
                history.Record("switch", beforeState, afterState);
                Check(
                    LayoutPersistence
                        .Deserialize(history.Undo())
                        .layout.tracks.Single(t => t.id == point.id)
                        .selectedRoute == 1,
                    "undo restores branch state"
                );
                Check(
                    LayoutPersistence
                        .Deserialize(history.Redo())
                        .layout.tracks.Single(t => t.id == point.id)
                        .selectedRoute == 0,
                    "redo restores through state"
                );
                Check(
                    LayoutPersistence.ConstructionCsv(s.layout).Contains("link2_end,frog_type"),
                    "construction export includes third port and frog"
                );
                if (small)
                    VerifySubstitution(spec);
                else
                {
                    var arc = new TrackDefinition("test-arc", "Large Radius Curve", 0, 852, 11.25);
                    var expected = arc.Point(arc.LengthMm) + arc.Tangent(arc.LengthMm) * spec.BranchTailMm;
                    expected.x *= spec.handedness;
                    Near(
                        (spec.EndPoint(2) - expected).Length,
                        0,
                        1e-10,
                        "large branch equals circular arc followed by tangent extension"
                    );
                    Near(
                        spec.BranchTailMm,
                        80.3264967535694,
                        1e-10,
                        "large branch tail derived from planning footprint"
                    );
                }
            }
            // Full three-vehicle consist through a diverging point, including frog and dead-end protection.
            var train = Junction("p-small-v2-r", out var p, out var input, out var main, out var diverging);
            p.selectedRoute = 1;
            var leader = new LocomotiveModel { placed = true, cursor = new TrackCursor(input, 280, 1) };
            var open = new WagonModel { placed = true, cursor = new TrackCursor(input, 185, 1) };
            var van = new WagonModel("goods-van") { placed = true, cursor = new TrackCursor(input, 90, 1) };
            train.locomotives.Add(leader);
            train.wagons.Add(open);
            train.wagons.Add(van);
            Check(
                CouplingSystem.TryCouple(train, leader, 0, open, 1) && CouplingSystem.TryCouple(train, open, 0, van, 1),
                "test consist coupled"
            );
            var controller = new ControllerModel
            {
                feeder = input,
                direction = TravelDirection.Right,
                throttle = 0.4,
            };
            var power = new AnalogueDcSystem();
            var solver = new CouplingSystem();
            bool crossed = false;
            for (int i = 0; i < 1000; i++)
            {
                power.Solve(train.layout, new[] { controller }, train.locomotives);
                solver.Tick(train, 0.01);
                if (leader.cursor.track == p)
                    crossed = true;
                if (i % 25 == 0)
                    foreach (var vehicle in train.Stock)
                        Check(vehicle.CanOccupy(vehicle.cursor), "consist wheelsets stay on selected branch");
            }
            Check(crossed && train.Stock.All(s => s.cursor.track == diverging), "complete train traverses branch");
            Near(leader.speedMmPerSecond, 0, 0, "whole train stops at branch dead end");
            Check(TurnoutOperations.Toggle(p, train.Stock), "point switches after complete train clears");
            var reverseFeed = new ControllerModel
            {
                feeder = diverging,
                direction = TravelDirection.Left,
                throttle = 0.4,
            };
            controller.direction = TravelDirection.Off;
            for (int i = 0; i < 1000; i++)
            {
                power.Solve(train.layout, new[] { controller, reverseFeed }, train.locomotives);
                solver.Tick(train, 0.01);
            }
            Near(leader.speedMmPerSecond, 0, 0, "train stops before incorrectly set trailing point");
            Check(
                train.Stock.All(s => s.cursor.track == diverging && s.CanOccupy(s.cursor)),
                "blocked heel does not derail or teleport stock"
            );
            // Opposed matching points form a crossover, with no stretched or rounded endpoint geometry.
            var first = new TrackModel(RailwayCatalogue.Track("p-small-v2-r"), default);
            var second = new TrackModel(first.spec, first.End(2).Position * 2, Math.PI);
            Near((first.End(2).Position - second.End(2).Position).Length, 0, 1e-9, "matching-point crossover geometry");
            string legacy =
                "{\"version\":1,\"units\":\"mm\",\"room\":\"garage\",\"widthMm\":1800,"
                + "\"depthMm\":1200,\"boardThicknessMm\":12,\"legHeightMm\":1000,\"tracks\":["
                + "{\"id\":\"legacy\",\"specId\":\"s168\",\"scaleId\":\"oo\","
                + "\"gaugeMm\":16.5,\"straightMm\":168,\"radiusMm\":0,\"angleDegrees\":0,"
                + "\"xMm\":0,\"zMm\":0,\"yawRadians\":0,\"link0\":\"\",\"end0\":-1,"
                + "\"link1\":\"\",\"end1\":-1}],\"controllers\":[],\"locomotives\":[]}";
            foreach (int version in new[] { 1, 2 })
                Check(
                    LayoutPersistence
                        .Deserialize(legacy.Replace("\"version\":1", "\"version\":" + version))
                        .layout.tracks.Count == 1,
                    "legacy schema without any turnout fields loads"
                );
            VerifyLegacyProfiles();
            string report =
                "PASS: "
                + assertions
                + " turnout assertions: four footprints, all three snap ports, active routes, "
                + "insulated-frog conduction/pickups, occupancy locks, consists, persistence, history "
                + "and modular substitutions.";
            Debug.Log(report);
            return report;
        }

        static void VerifySubstitution(TrackDefinition spec)
        {
            var straight = RailwayCatalogue.Track("s168");
            var curve = RailwayCatalogue.Track("r2-22");
            Near(spec.RouteLength(0), straight.LengthMm, 0, "small through route replaces single straight");
            Near((spec.EndPoint(1) - straight.Point(straight.LengthMm)).Length, 0, 0, "straight replacement endpoint");
            Near(spec.RouteLength(1), curve.LengthMm, 0, "small branch replaces single second-radius curve");
            for (int i = 0; i <= 16; i++)
            {
                double distance = curve.LengthMm * i / 16;
                var expected = curve.Point(distance);
                expected.x *= spec.handedness;
                var tangent = curve.Tangent(distance);
                tangent.x *= spec.handedness;
                Near((spec.RoutePoint(distance, 1) - expected).Length, 0, 1e-12, "curve replacement centreline");
                Near((spec.RouteTangent(distance, 1) - tangent).Length, 0, 1e-12, "curve replacement tangent");
            }
            var s = new LayoutSession();
            for (int i = 0; i < 16; i++)
            {
                var origin = curve.Point(curve.LengthMm * i);
                origin.x = (origin.x - 438) * spec.handedness;
                s.layout.tracks.Add(
                    new TrackModel(i == 0 || i == 4 ? spec : curve, origin, spec.handedness * i * Math.PI / 8)
                    {
                        selectedRoute = i == 0 || i == 4 ? 1 : 0,
                    }
                );
                // Plain curves are right-handed; reverse their local frame for mirrored layouts below.
            }
            if (spec.handedness < 0)
            {
                // Reverse each plain arc: its far end becomes the origin, and its tangent points back.
                for (int i = 0; i < 16; i++)
                    if (!s.layout.tracks[i].spec.IsPoint)
                    {
                        var origin = curve.Point(curve.LengthMm * (i + 1));
                        origin.x = 438 - origin.x;
                        s.layout.tracks[i].origin = origin;
                        s.layout.tracks[i].yawRadians = -(i + 1) * Math.PI / 8 + Math.PI;
                    }
            }
            foreach (var t in s.layout.tracks)
                s.layout.ConnectTouching(t);
            Check(
                s.layout.tracks.All(t => t.links.Count(l => l.HasValue) == 2),
                "two substituted turnouts close a sixteen-piece circle"
            );
            var first = s.layout.tracks[0];
            var cursor = new TrackCursor(first, 50, 1, 1);
            Check(
                cursor.Offset(2 * Math.PI * 438, out var completed) && completed.track == first && completed.route == 1,
                "complete substituted loop traverses both points"
            );
            Near(completed.distanceMm, 50, 1e-9, "substituted loop circumference");
            Check(
                cursor.Offset(-2 * Math.PI * 438, out var reversed) && reversed.track == first,
                "substituted loop traverses in reverse"
            );
            var c = new ControllerModel
            {
                feeder = first,
                direction = TravelDirection.Right,
                throttle = 0.6,
            };
            new AnalogueDcSystem().Solve(s.layout, new[] { c }, Array.Empty<LocomotiveModel>());
            Check(
                s.layout.tracks.All(t =>
                    Math.Abs(t.Drive(t.spec.IsPoint ? 1 : 0)) > 0.59 && !t.Fault(t.spec.IsPoint ? 1 : 0)
                ),
                "substituted loop conducts without polarity fault"
            );
            string json = LayoutPersistence.Serialize(s);
            Check(
                LayoutPersistence.Serialize(LayoutPersistence.Deserialize(json)) == json,
                "substituted multi-turnout loop persists exactly"
            );
        }

        static void VerifyLegacyProfiles()
        {
            foreach (
                string id in new[] { "p-small-l", "p-small-r", "p-medium-l", "p-medium-r", "p-large-l", "p-large-r" }
            )
            {
                var old = RailwayCatalogue.LegacyTrack(id);
                var s = new LayoutSession();
                var t = new TrackModel(
                    old,
                    new MmPoint(0.12345678901234567, -120.98765432109876),
                    0.012345678901234567
                );
                s.layout.tracks.Add(t);
                var tail = new TrackModel(
                    RailwayCatalogue.Track("s168"),
                    t.End(2).Position,
                    t.yawRadians + old.handedness * old.angleDegrees * Math.PI / 180
                );
                s.layout.tracks.Add(tail);
                s.layout.ConnectTouching(tail);
                string json = LayoutPersistence.Serialize(s);
                var imported = LayoutPersistence.Deserialize(json.Replace("\"version\":18", "\"version\":3"));
                Check(RailwayCatalogue.Track(id) == null, "legacy profiles excluded from new-piece catalogue");
                Check(
                    imported.layout.tracks[0].spec.geometryId == "fitted-turnout-v1"
                        && imported.layout.tracks[0].links[2].HasValue,
                    "earlier profile and third link retained"
                );
                Near(imported.layout.tracks[0].origin.x, t.origin.x, 0, "legacy authored double preserved");
                Check(
                    LayoutPersistence.Serialize(imported) == json,
                    "legacy re-save preserves dimensions and versioned geometry"
                );
                Check(
                    LayoutPersistence.Serialize(LayoutPersistence.Deserialize(json)) == json,
                    "legacy profile survives current-schema reload"
                );
            }
            var current = new LayoutSession();
            current.layout.tracks.Add(new TrackModel(RailwayCatalogue.Track("p-small-v2-r"), default));
            string valid = LayoutPersistence.Serialize(current);
            bool rejected = false;
            try
            {
                LayoutPersistence.Deserialize(valid.Replace("\"branchTailMm\":0", "\"branchTailMm\":1"));
            }
            catch (System.IO.InvalidDataException)
            {
                rejected = true;
            }
            Check(rejected, "changed authored tail rejected instead of silently reinterpreted");
        }
    }
}
