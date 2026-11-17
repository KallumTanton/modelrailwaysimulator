using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ModelRailway.Editor
{
    public static class TrackFittingVerification
    {
        static int assertions;

        static void Check(bool value, string message)
        {
            assertions++;
            if (!value)
                throw new Exception("Fitting: " + message);
        }

        static void Near(double a, double b, double epsilon, string message) =>
            Check(Math.Abs(a - b) <= epsilon, message + " (" + a.ToString("R") + " / " + b.ToString("R") + ")");

        public static LayoutSession Example()
        {
            var session = new LayoutSession();
            session.layout.widthMm = 1800;
            session.layout.depthMm = 2500;
            session.layout.fitting.defaultProfile.longitudinalAdjustmentPerJointMm = 0.25;
            session.layout.fitting.defaultProfile.maximumCircuitAdjustmentMm = 2;
            string[] ids =
            {
                "s335",
                "s335",
                "s168",
                "p-small-v2-r",
                "r2-45",
                "r2-45",
                "r2-45",
                "r2-45",
                "s335",
                "s335",
                "s335",
                "r2-45",
                "r2-45",
                "r2-45",
                "r2-45",
            };
            var origin = new MmPoint(-438, -503);
            double yaw = 0;
            for (int i = 0; i < ids.Length; i++)
            {
                var t = new TrackModel(RailwayCatalogue.Track(ids[i]), origin, yaw) { id = "fit-" + i.ToString("D2") };
                session.layout.tracks.Add(t);
                if (i > 0)
                {
                    var before = session.layout.tracks[i - 1];
                    before.links[1] = t.End(0);
                    t.links[0] = before.End(1);
                }
                origin = t.Point(t.spec.LengthMm);
                if (t.spec.IsCurve)
                    yaw += t.spec.angleDegrees * Math.PI / 180;
            }
            return session;
        }

        static TrackFittingResult Close(LayoutSession s) =>
            TrackFitting.TryConnect(s.layout, s.layout.tracks.Last().End(1), s.layout.tracks[0].End(0));

        static double Total(LayoutSession s) => s.layout.tracks.Sum(t => t.jointAdjustmentsMm.Sum()) / 2;

        static void FourJoints(LayoutSession s)
        {
            // The shorter side has exactly four parallel, eligible joints.
            for (int i = 0; i < s.layout.tracks.Count; i++)
                s.layout.tracks[i].fittingOverride = new TrackFittingProfile
                {
                    eligible = i >= 7 && i <= 11,
                    longitudinalAdjustmentPerJointMm = 0.25,
                    maximumCircuitAdjustmentMm = 2,
                };
        }

        static void RejectUnchanged(LayoutSession s, string reason)
        {
            string before = LayoutPersistence.Serialize(s);
            var result = Close(s);
            Check(!result.success, reason);
            Check(LayoutPersistence.Serialize(s) == before, reason + " is atomic");
        }

        [MenuItem("Railway/Verify physical track fitting")]
        public static void RunMenu() => Debug.Log(RunAll());

        static void VerifyRigidCrossing()
        {
            var session = new LayoutSession();
            var layout = session.layout;
            layout.widthMm = 2200;
            double yaw = Math.PI / 2;
            var crossing = new ScenicModel("crossing-double-gates", new MmPoint(588, -33.5), yaw);
            Check(LevelCrossing.CommitTrackPiece(crossing, session, true, out var placement), placement.reason);
            var inner = placement.candidate.RailMount.Value.track;
            var outer = placement.candidate.CrossingCompanion;
            var straight = RailwayCatalogue.Track("s168");
            var right = RailwayCatalogue.Track("p-small-v2-r");
            var target = new TrackModel(right, new MmPoint(336, -67), -yaw);
            var approach = new TrackModel(straight, new MmPoint(336, -67), yaw);
            var first = new TrackModel(straight, new MmPoint(168, 0), yaw);
            var second = new TrackModel(straight, new MmPoint(336, 0), yaw);
            var left = new TrackModel(straight, new MmPoint(-168, 0), yaw);
            layout.tracks.AddRange(new[] { target, approach, first, second, left });
            foreach (var track in new[] { approach, first, second })
                layout.ConnectTouching(track);
            var turnout = new TrackModel(right, new MmPoint(0, 0), yaw);
            var anchor = new EndpointReference(left.id, 1);
            Near(
                layout.fitting.defaultProfile.longitudinalAdjustmentPerJointMm,
                1,
                0,
                "new layouts default to 1 mm per joint"
            );
            Near(
                layout.fitting.defaultProfile.maximumCircuitAdjustmentMm,
                10,
                0,
                "new layouts default to 10 mm per circuit"
            );
            layout.fitting.defaultProfile.longitudinalAdjustmentPerJointMm = 0.25;
            string before = LayoutPersistence.Serialize(session);
            var rejected = PlacementValidation.Commit(session, turnout, anchor);
            Check(
                !rejected.Allowed && LayoutPersistence.Serialize(session) == before,
                "insufficient crossover allowance rejects atomically with the rigid crossing"
            );
            Check(
                rejected.message.Contains("mm at one joint") && rejected.message.Contains("mm total"),
                "the crossover rejection reports a workable allowance in millimetres"
            );
            layout.fitting.defaultProfile.longitudinalAdjustmentPerJointMm = 1;
            var innerOrigin = inner.origin;
            var outerOrigin = outer.origin;
            Check(
                PlacementValidation.Commit(session, turnout, anchor).Allowed && turnout.links.All(e => e.HasValue),
                "second turnout closes all three ports alongside a rigid double crossing"
            );
            Near((inner.origin - innerOrigin).Length, 0, 1e-8, "fitting anchors the crossing");
            Near((outer.origin - outerOrigin).Length, 0, 1e-8, "the companion rail retains its position");
            Check(
                inner.links.All(e => e?.track != outer) && TrackFitting.Validate(layout, out _),
                "rigid constraint is absent from physical topology and fitting metadata validates"
            );
            string saved = LayoutPersistence.Serialize(session);
            Check(
                LayoutPersistence.Serialize(LayoutPersistence.Deserialize(saved)) == saved,
                "rigid crossing crossover saves and loads exactly"
            );
        }

        static void VerifyGradedJoint()
        {
            var session = new LayoutSession();
            var layout = session.layout;
            // This scenario exercises a 0.75 mm graded seam, independently of defaults.
            layout.fitting.defaultProfile.longitudinalAdjustmentPerJointMm = 1;
            layout.fitting.defaultProfile.maximumCircuitAdjustmentMm = 10;
            var spec = RailwayCatalogue.Track("s168");
            const double grade = .03,
                gap = .75;
            var lower = new TrackModel(spec, new MmPoint(0, -168)) { elevationMm = 10 };
            var upper = new TrackModel(spec, new MmPoint(0, gap)) { elevationMm = 10 + 168 * grade + gap * grade };
            Check(
                lower.TrySetGrade(168 * grade, grade, grade) && upper.TrySetGrade(168 * grade, grade, grade),
                "3% gradient fixture"
            );
            layout.tracks.Add(lower);
            var bad = new TrackModel(spec, upper.origin) { elevationMm = upper.elevationMm };
            Check(
                !PlacementValidation.Evaluate(session, bad, new EndpointReference(lower.id, 1)).Allowed,
                "different slopes reject a graded connection"
            );
            layout.tracks.Add(upper);
            var cursor = new TrackCursor(upper, 80, 1);
            var stock = new LocomotiveModel { placed = true, cursor = cursor };
            session.locomotives.Add(stock);
            session.ramps.Add(new UncouplingRampModel { cursor = cursor });
            var anchor = new MeasurementAnchor { trackId = upper.id, distanceMm = 80 };
            layout.measurements.Add(new MeasurementAnnotation { a = anchor });
            string before = LayoutPersistence.Serialize(session);
            var low = LayoutPersistence.Deserialize(before);
            low.layout.fitting.defaultProfile.longitudinalAdjustmentPerJointMm = .5;
            string limited = LayoutPersistence.Serialize(low);
            var rejected = TrackFitting.TryConnect(
                low.layout,
                low.layout.tracks[1].End(0),
                low.layout.tracks[0].End(1)
            );
            Check(
                !rejected.success
                    && rejected.message.Contains("0.75 mm")
                    && LayoutPersistence.Serialize(low) == limited,
                "sloping joint reports its required allowance and fails atomically"
            );
            var result = TrackFitting.TryConnect(layout, upper.End(0), lower.End(1));
            Check(result.success && TrackFitting.Validate(layout, out _), "matching 3% joints fit and validate in 3D");
            Near(upper.jointAdjustmentsMm[0], gap, 1e-10, "sloping seam allowance in plan millimetres");
            Near(
                (upper.End(0).Position3D - lower.End(1).Position3D).Length,
                0,
                1e-10,
                "sloping seam meets in all axes"
            );
            Near(
                stock.cursor.distanceMm - 80,
                gap / 2 * Math.Sqrt(1 + grade * grade),
                1e-10,
                "stock preserves its position along the authored body"
            );
            Near(
                session.ramps[0].cursor.distanceMm,
                stock.cursor.distanceMm,
                1e-10,
                "ramp follows developed joiner length"
            );
            Near(anchor.distanceMm, stock.cursor.distanceMm, 1e-10, "measurement follows developed joiner length");
            var at = new TrackCursor(lower, lower.RouteLength(0) - .1, 1);
            Check(at.Offset(.2, out var next) && next.track == upper, "wheel cursor traverses the fitted sloping seam");
            Near((next.Position3D - at.Position3D).Length, .2, 1e-8, "developed distance across sloping join");
            string saved = LayoutPersistence.Serialize(session);
            Check(
                LayoutPersistence.Serialize(LayoutPersistence.Deserialize(saved)) == saved,
                "sloping fit round trips exactly"
            );

            var placement = new LayoutSession();
            placement.layout.fitting.defaultProfile.longitudinalAdjustmentPerJointMm = 1;
            placement.layout.fitting.defaultProfile.maximumCircuitAdjustmentMm = 10;
            placement.layout.tracks.Add(LayoutPersistence.Deserialize(before).layout.tracks[0]);
            var candidate = LayoutPersistence.Deserialize(before).layout.tracks[1];
            var assessment = PlacementValidation.Commit(placement, candidate);
            Check(
                assessment.kind == PlacementKind.Fitted && candidate.links[0].HasValue,
                "ordinary placement detects a small graded seam"
            );
        }

        public static string RunAll()
        {
            assertions = 0;
            VerifyRigidCrossing();
            VerifyGradedJoint();
            var s = Example();
            Near(
                (s.layout.tracks.Last().End(1).Position - s.layout.tracks[0].End(0).Position).Length,
                1,
                1e-8,
                "1006 versus 1005 mm mismatch"
            );
            var dimensions = s
                .layout.tracks.Select(t => (t.spec.straightMm, t.spec.radiusMm, t.spec.angleDegrees, t.yawRadians))
                .ToArray();
            Check(s.layout.ConnectTouching(s.layout.tracks.Last()) == 1, "normal placement closes the 1 mm loop");
            Check(s.layout.lastFitting.success && s.layout.lastFitting.adjusted, "placement reports fitting");
            Check(Total(s) <= 2 + 1e-9 && Total(s) >= 1 - 1e-8, "circuit uses at most 2 physical millimetres");
            Check(TrackFitting.Validate(s.layout, out _), "fitted circuit validates");
            for (int i = 0; i < s.layout.tracks.Count; i++)
            {
                var t = s.layout.tracks[i];
                Check(
                    (t.spec.straightMm, t.spec.radiusMm, t.spec.angleDegrees, t.yawRadians) == dimensions[i],
                    "authored geometry and rotations unchanged"
                );
                for (int e = 0; e < t.links.Length; e++)
                {
                    Check(t.jointAdjustmentsMm[e] >= 0 && t.jointAdjustmentsMm[e] <= 0.25, "per-joint bound");
                    if (!t.links[e].HasValue)
                        continue;
                    var next = t.links[e].Value;
                    Near((t.End(e).Position - next.Position).Length, 0, 1e-8, "effective endpoints coincide");
                    Check(
                        t.jointAdjustmentsMm[e] == next.track.jointAdjustmentsMm[next.end],
                        "reciprocal fitting metadata"
                    );
                    int route = e == 2 ? 1 : 0;
                    double at = e == 0 ? 0 : t.RouteLength(route);
                    var cursor = new TrackCursor(t, at, e == 0 ? -1 : 1, route);
                    Check(cursor.Offset(0.00001, out var after), "cross fitted joint");
                    Near((after.Position - cursor.Position).Length, 0.00001, 1e-8, "no wheel teleport across joiner");
                }
            }
            double lap = s.layout.tracks.Sum(t => t.RouteLength(0));
            var start = new TrackCursor(s.layout.tracks[0], 100, 1);
            Check(start.Offset(lap * 10, out var finish), "ten fitted laps");
            Near((start.Position - finish.Position).Length, 0, 1e-7, "lap length includes every adjustment once");
            Check(start.Offset(-lap, out finish), "reverse lap");
            Near((start.Position - finish.Position).Length, 0, 1e-7, "reverse lap closure");
            var dc = new AnalogueDcSystem();
            s.controllers.Add(
                new ControllerModel
                {
                    id = "fit-controller",
                    position = new MmPoint(0, -1100),
                    feeder = s.layout.tracks[0],
                    direction = TravelDirection.Right,
                    throttle = 0.4,
                }
            );
            dc.Solve(s.layout, s.controllers, s.locomotives);
            Check(s.layout.tracks.All(t => t.drive == 0.4 && !t.fault), "fitted circuit conducts DC");
            var loco = new LocomotiveModel
            {
                id = "fit-loco",
                placed = true,
                cursor = start,
            };
            s.locomotives.Add(loco);
            var wagon = new WagonModel("open-wagon") { id = "fit-wagon", placed = true };
            start.Offset(-95, out wagon.cursor);
            s.wagons.Add(wagon);
            Check(CouplingSystem.TryCouple(s, loco, 0, wagon, 1), "coupled fitted train");
            var coupling = new CouplingSystem();
            for (int i = 0; i < 7000; i++)
            {
                dc.Solve(s.layout, s.controllers, s.locomotives);
                coupling.Tick(s, 0.01);
            }
            Check(s.Stock.All(stock => stock.CanOccupy(stock.cursor)), "whole consist stays on fitted analytic rails");
            string json = LayoutPersistence.Serialize(s);
            Check(
                json == LayoutPersistence.Serialize(LayoutPersistence.Deserialize(json)),
                "bit-exact version-five round trip"
            );
            Check(
                LayoutPersistence.ConstructionCsv(s.layout).Contains("joint0_adjustment_mm"),
                "CSV exports physical adjustments"
            );
            var history = new LayoutHistory();
            string initial = LayoutPersistence.Serialize(Example());
            history.Record("Fit", initial, json);
            Check(
                LayoutPersistence.Serialize(LayoutPersistence.Deserialize(history.Undo())) == initial,
                "undo exact geometry"
            );
            Check(
                LayoutPersistence.Serialize(LayoutPersistence.Deserialize(history.Redo())) == json,
                "redo exact fitted geometry"
            );
            var moved = LayoutPersistence.Deserialize(json);
            var move = new TrackMovement(moved.layout, new[] { moved.layout.tracks[0] }, moved.layout.tracks[0]);
            move.Apply(moved.layout.tracks[0].origin + new MmPoint(2, 3), 0.02);
            Check(TrackFitting.Validate(moved.layout, out _), "rigid circuit movement retains fitting");
            move.Restore();
            Check(LayoutPersistence.Serialize(moved) == json, "movement cancellation restores exactly");
            var bounds = Example();
            bounds.layout.depthMm = 1900; // Fits before adjustment; explicit extreme translation must fail without mutation.
            foreach (var t in bounds.layout.tracks)
                t.origin += new MmPoint(0, 500);
            RejectUnchanged(bounds, "out-of-board fitting rejected");
            var low = Example();
            low.layout.fitting.defaultProfile.maximumCircuitAdjustmentMm = 0.99;
            RejectUnchanged(low, "circuit budget enforced");
            Check(Close(low).message.Contains("mm total"), "exhausted circuit budget reports the fit requirement");
            low = Example();
            FourJoints(low);
            foreach (var t in low.layout.tracks)
                t.fittingOverride.longitudinalAdjustmentPerJointMm = 0.249;
            RejectUnchanged(low, "four joints below 0.25 cannot absorb 1 mm");
            var exact = Example();
            FourJoints(exact);
            Check(Close(exact).success, "four 0.25 mm joints close 1 mm");
            Near(Total(exact), 1, 1e-8, "full gap counted once");
            Check(
                exact.layout.tracks.SelectMany(t => t.jointAdjustmentsMm).Count(g => g > 1e-8) == 8,
                "exactly four reciprocal adjusted joints"
            );
            var disabled = Example();
            disabled.layout.fitting.defaultProfile.eligible = false;
            RejectUnchanged(disabled, "ineligible joints remain rigid");
            Check(
                Close(disabled).message.Contains("no longitudinal fit"),
                "an impossible fit does not claim a numeric allowance"
            );
            var angular = Example();
            angular.layout.tracks.Last().yawRadians += 0.001;
            RejectUnchanged(angular, "angular error rejected");
            var invalid = Example();
            invalid.layout.fitting.defaultProfile.longitudinalAdjustmentPerJointMm = double.NaN;
            Check(!Close(invalid).success, "NaN profile rejected");
            var assignment = Example();
            var rail = assignment.layout.tracks[0];
            assignment.layout.fitting.trackSystems[rail.spec.trackSystemId] = new TrackFittingProfile
            {
                id = "system",
                longitudinalAdjustmentPerJointMm = 0.1,
            };
            Check(assignment.layout.fitting.Resolve(rail).id == "system", "system profile");
            assignment.layout.fitting.catalogues[rail.spec.catalogueId] = new TrackFittingProfile { id = "catalogue" };
            Check(assignment.layout.fitting.Resolve(rail).id == "catalogue", "catalogue overrides system");
            assignment.layout.fitting.components[rail.spec.id] = new TrackFittingProfile { id = "component" };
            Check(assignment.layout.fitting.Resolve(rail).id == "component", "component overrides catalogue");
            rail.fittingOverride = new TrackFittingProfile { id = "instance", longitudinalAdjustmentPerJointMm = 0.02 };
            Check(assignment.layout.fitting.Resolve(rail).id == "instance", "instance overrides component");
            string assignments = LayoutPersistence.Serialize(assignment);
            Check(
                assignments == LayoutPersistence.Serialize(LayoutPersistence.Deserialize(assignments)),
                "all profile assignments round trip"
            );
            foreach (
                string corrupted in new[]
                {
                    json.Replace("\"jointAdjustmentsMm\":[", "\"jointAdjustmentsMm\":[99,"),
                    json.Replace("\"maximumCircuitAdjustmentMm\":2", "\"maximumCircuitAdjustmentMm\":0.5"),
                    json.Replace(
                        "\"longitudinalAdjustmentPerJointMm\":0.25",
                        "\"longitudinalAdjustmentPerJointMm\":-1"
                    ),
                }
            )
            {
                bool rejected = false;
                try
                {
                    LayoutPersistence.Deserialize(corrupted);
                }
                catch (InvalidDataException)
                {
                    rejected = true;
                }
                Check(rejected, "malformed or over-budget fit rejected on load");
            }
            foreach (int version in new[] { 1, 2, 3, 4 })
            {
                var legacy = LayoutTemplates.Build("starter-circle", 1800, 1200);
                string old = LayoutPersistence.Serialize(legacy).Replace("\"version\":18", "\"version\":" + version);
                var loaded = LayoutPersistence.Deserialize(old);
                Check(
                    loaded.layout.tracks.All(t => t.jointAdjustmentsMm.All(g => g == 0)),
                    "legacy layout loads without fitting v" + version
                );
            }
            var detached = Example();
            FourJoints(detached);
            Check(Close(detached).success, "detach fixture fits");
            var selected = new HashSet<TrackModel> { detached.layout.tracks[8], detached.layout.tracks[9] };
            double internalGap = detached.layout.tracks[8].jointAdjustmentsMm[1];
            Check(TrackMovement.Detach(detached.layout, selected) == 2, "detach boundary count");
            Check(detached.layout.tracks[8].jointAdjustmentsMm[1] == internalGap, "detach preserves internal fitting");
            Check(TrackFitting.Validate(detached.layout, out _), "detached fittings validate");
            Check(
                LayoutPersistence.Serialize(detached)
                    == LayoutPersistence.Serialize(
                        LayoutPersistence.Deserialize(LayoutPersistence.Serialize(detached))
                    ),
                "detached layout round trip"
            );
            Advanced();
            ScaleIndependence();
            return "PASS: " + assertions + " physical track-fitting assertions.";
        }

        static void Advanced()
        {
            var reversed = Example();
            var flip = reversed.layout.tracks[9];
            flip.origin = flip.End(1).Position;
            flip.yawRadians += Math.PI;
            var left = flip.links[0];
            flip.links[0] = flip.links[1];
            flip.links[1] = left;
            for (int e = 0; e < 2; e++)
            {
                var peer = flip.links[e].Value;
                peer.track.links[peer.end] = flip.End(e);
            }
            Check(Close(reversed).success, "end-to-end reversed piece fits");
            var cursor = new TrackCursor(reversed.layout.tracks[0], 100, 1);
            double lap = reversed.layout.tracks.Sum(t => t.RouteLength(0));
            Check(cursor.Offset(lap, out var after), "reversed fitted lap traverses");
            Near((cursor.Position - after.Position).Length, 0, 1e-7, "reversed fitted geometry closes");
            var combined = Example();
            FourJoints(combined);
            Check(Close(combined).success, "first circuit fit");
            var second = Example();
            FourJoints(second);
            Check(Close(second).success, "second circuit fit");
            combined.layout.widthMm = 4500;
            combined.layout.depthMm = 5500;
            var firstPoint = combined.layout.tracks[3];
            var secondPoint = second.layout.tracks[3];
            var pivot = secondPoint.End(2).Position;
            var destination = firstPoint.End(2).Position;
            foreach (var t in second.layout.tracks)
            {
                t.id = "second-" + t.id;
                t.origin = destination + (t.origin - pivot).Rotate(Math.PI);
                t.yawRadians += Math.PI;
                combined.layout.tracks.Add(t);
            }
            foreach (var t in combined.layout.tracks)
                t.fittingOverride.maximumCircuitAdjustmentMm = 1.5;
            Check(TrackFitting.Validate(combined.layout, out _), "disconnected circuits have separate budgets");
            string before = LayoutPersistence.Serialize(combined);
            Check(
                !TrackFitting.TryConnect(combined.layout, firstPoint.End(2), secondPoint.End(2)).success,
                "joining two fitted loops cannot bypass circuit budget"
            );
            Check(before == LayoutPersistence.Serialize(combined), "over-budget component merge is atomic");
            foreach (var t in combined.layout.tracks)
                t.fittingOverride.maximumCircuitAdjustmentMm = 2;
            Check(
                combined.layout.ConnectTouching(firstPoint) == 1,
                "normal placement merges two loops within configured 2 mm combined budget"
            );
            Near(Total(combined), 2, 1e-8, "combined loop adjustment counted exactly once");
            Check(TrackFitting.Validate(combined.layout, out _), "all cycles retained after merge");
            string twoLoops = LayoutPersistence.Serialize(combined);
            Check(
                twoLoops == LayoutPersistence.Serialize(LayoutPersistence.Deserialize(twoLoops)),
                "multiple fitted loops persist"
            );
            var repeat = Example();
            FourJoints(repeat);
            Check(Close(repeat).success, "repeat fixture fits");
            for (int pass = 0; pass < 12; pass++)
            {
                var rail = repeat.layout.tracks[9];
                var peer = rail.links[0].Value;
                rail.links[0] = null;
                peer.track.links[peer.end] = null;
                rail.jointAdjustmentsMm[0] = peer.track.jointAdjustmentsMm[peer.end] = 0;
                Check(TrackFitting.TryConnect(repeat.layout, rail.End(0), peer).success, "reconnect fitted seam");
                Near(Total(repeat), 1, 1e-8, "reconnect does not ratchet adjustment");
                Check(TrackFitting.Validate(repeat.layout, out _), "reconnected circuit remains closed");
            }
            // An exact fit must not be contaminated by neighbouring configurable profiles.
            var exact = LayoutTemplates.Build("starter-circle", 1800, 1200);
            string exactBefore = LayoutPersistence.Serialize(exact);
            foreach (var t in exact.layout.tracks)
                exact.layout.ConnectTouching(t);
            Check(LayoutPersistence.Serialize(exact) == exactBefore, "exact circles remain bit-identical");
            var occupied = Example();
            FourJoints(occupied);
            var stock = new LocomotiveModel
            {
                id = "occupancy",
                placed = true,
                cursor = new TrackCursor(occupied.layout.tracks[8], 100.12345678912345, 1),
            };
            occupied.locomotives.Add(stock);
            double bodyDistance = stock.cursor.distanceMm;
            Check(Close(occupied).success, "fit populated circuit");
            Near(
                stock.cursor.distanceMm - stock.cursor.track.jointAdjustmentsMm[0] / 2,
                bodyDistance,
                1e-12,
                "vehicle stays at authored body distance"
            );
            Check(stock.CanOccupy(stock.cursor), "existing axles validated after fitting");
            var blocked = Example();
            var invalidStock = new LocomotiveModel
            {
                id = "invalid-footprint",
                placed = true,
                cursor = new TrackCursor(blocked.layout.tracks[0], -100.12345678912345, 1),
            };
            blocked.locomotives.Add(invalidStock);
            RejectUnchanged(blocked, "invalid stock prevents partial fit or cursor drift");
            var point = occupied.layout.tracks[3];
            string pointGeometry = point.origin.ToString() + point.yawRadians.ToString("R");
            var offsets = (double[])point.jointAdjustmentsMm.Clone();
            Check(TurnoutOperations.Toggle(point, occupied.Stock), "clear fitted point switches");
            Check(
                pointGeometry == point.origin.ToString() + point.yawRadians.ToString("R")
                    && offsets.SequenceEqual(point.jointAdjustmentsMm),
                "switching cannot alter joint fitting"
            );
        }

        static void ScaleIndependence()
        {
            var reference = Example();
            Check(Close(reference).success, "scale reference fits");
            var alternate = new ScaleDefinition("fitting-test-scale", "Test", 22.7, 9.123);
            RailwayCatalogue.Scales.Add(alternate);
            var definitions = new List<TrackDefinition>();
            try
            {
                var other = Example();
                foreach (var t in other.layout.tracks)
                {
                    var a = t.spec;
                    var b = new TrackDefinition(
                        a.id + "-test",
                        a.label,
                        a.straightMm,
                        a.radiusMm,
                        a.angleDegrees,
                        alternate.id
                    )
                    {
                        handedness = a.handedness,
                        toeLeadMm = a.toeLeadMm,
                        heelOffsetMm = a.heelOffsetMm,
                        branchTailMm = a.branchTailMm,
                        geometryId = a.geometryId,
                        trackSystemId = "test-system",
                        catalogueId = "test-catalogue",
                    };
                    var existing = definitions.FirstOrDefault(d => d.id == b.id);
                    if (existing != null)
                        b = existing;
                    else
                    {
                        definitions.Add(b);
                        RailwayCatalogue.Tracks.Add(b);
                    }
                    t.spec = b;
                }
                Check(Close(other).success, "different gauge and scale fit");
                for (int i = 0; i < other.layout.tracks.Count; i++)
                {
                    var a = reference.layout.tracks[i];
                    var b = other.layout.tracks[i];
                    Check(
                        a.origin.x == b.origin.x
                            && a.origin.z == b.origin.z
                            && a.jointAdjustmentsMm.SequenceEqual(b.jointAdjustmentsMm),
                        "scale-independent physical result"
                    );
                }
                string json = LayoutPersistence.Serialize(other);
                Check(
                    json == LayoutPersistence.Serialize(LayoutPersistence.Deserialize(json)),
                    "alternate scale persistence"
                );
            }
            finally
            {
                foreach (var d in definitions)
                    RailwayCatalogue.Tracks.Remove(d);
                RailwayCatalogue.Scales.Remove(alternate);
            }
        }
    }
}
