using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ModelRailway.Editor
{
    public static class ConstructionVerification
    {
        static int assertions;

        static void Check(bool value, string message)
        {
            assertions++;
            if (!value)
                throw new Exception("Construction: " + message);
        }

        static void Near(double a, double b, string message) => Check(Math.Abs(a - b) < 1e-8, message);

        static LayoutSession Session(string id = "s335")
        {
            var s = new LayoutSession();
            s.layout.widthMm = s.layout.depthMm = 4000;
            s.layout.tracks.Add(new TrackModel(RailwayCatalogue.Track(id), default));
            return s;
        }

        static PlacementAssessment Lay(ConstructionCoordinator c, LayoutSession s, LayoutHistory h, string id = null)
        {
            if (id != null)
                c.Select(RailwayCatalogue.Track(id));
            string before = LayoutPersistence.Serialize(s);
            var preview = c.Preview(s);
            Check(preview != null && preview.Allowed, "preview accepted " + id + ": " + preview?.message);
            Check(LayoutPersistence.Serialize(s) == before, "preview leaves session bit-exact");
            var proposed = preview.preview;
            var result = c.Place(s, h);
            Check(result != null && result.Allowed && result.kind == preview.kind, "preview/commit agree");
            Near((proposed.origin - result.preview.origin).Length, 0, "preview/commit position");
            Check(TrackFitting.Validate(s.layout, out _), "placement validates");
            return result;
        }

        public static LayoutSession BuildOvalWithSiding()
        {
            var s = new LayoutSession();
            s.layout.widthMm = 1800;
            s.layout.depthMm = 2500;
            var seed = new TrackModel(RailwayCatalogue.Track("s335"), new MmPoint(-438, -503));
            s.layout.tracks.Add(seed);
            var c = new ConstructionCoordinator();
            var h = new LayoutHistory { Capacity = 50 };
            c.Begin(s.layout, new EndpointReference(seed.id, 1));
            Lay(c, s, h, "s335");
            Lay(c, s, h, "s168");
            var point = Lay(c, s, h, "p-small-v2-r").preview;
            Check(c.Endpoint.Value.port == 1, "new turnout defaults to through");
            Check(c.ToggleContinuation(s.layout) && c.Endpoint.Value.port == 2, "switch continuation to branch");
            Check(point.selectedRoute == 0, "branch construction does not operate point");
            Lay(c, s, h, "s168");
            Check(c.Begin(s.layout, new EndpointReference(point.id, 1)), "manually resume through endpoint");
            for (int i = 0; i < 4; i++)
                Lay(c, s, h, i == 0 ? "r2-45" : null);
            for (int i = 0; i < 3; i++)
                Lay(c, s, h, i == 0 ? "s335" : null);
            PlacementAssessment last = null;
            for (int i = 0; i < 4; i++)
                last = Lay(c, s, h, i == 0 ? "r2-45" : null);
            Check(last.kind == PlacementKind.Fitted, "1006/1005 oval closes with physical fitting");
            Check(!c.Endpoint.HasValue, "closed running route stops automatic advance");
            Check(point.links.All(l => l.HasValue), "all three turnout ports connected");
            Check(
                s.layout.tracks.Sum(t => t.jointAdjustmentsMm.Sum()) / 2
                    <= TrackFittingProfile.DefaultCircuitLimitMm + 1e-8,
                "shared circuit budget"
            );
            Check(
                s.layout.tracks.All(t =>
                    t.jointAdjustmentsMm.All(x => x <= TrackFittingProfile.DefaultJointLimitMm + 1e-10)
                ),
                "joint budgets"
            );
            return s;
        }

        [MenuItem("Railway/Verify construction experience")]
        public static void RunMenu() => Debug.Log(RunAll());

        static void VerifyElevationConstruction()
        {
            var s = Session("s168");
            var seed = s.layout.tracks[0];
            var c = new ConstructionCoordinator();
            var history = new LayoutHistory();
            Check(c.Begin(s.layout, new EndpointReference(seed.id, 1)), "choose the grade entry");
            c.Select(RailwayCatalogue.Track("s168"));
            c.SetGradeMode(TrackGradeMode.Decrease);
            Check(
                !c.Preview(s).Allowed && !c.Place(s, history).Allowed && history.UndoCount == 0,
                "descending through the board leaves no edit"
            );
            c.SetGradeMode(TrackGradeMode.ShallowIncrease);
            c.CycleEntry();
            var climb = Lay(c, s, history).preview;
            Near(climb.End(0).Position3D.yMm, 1.68, "reversed entry builds upward");
            Near(climb.GradeProfile.StartGrade, -0.02, "reversed grade has the authored sign");
            Near((climb.End(1).Outward3D + seed.End(1).Outward3D).Length, 0, "entry is tangent to the base");
            Check(climb.SupportSleeperInterval == 30, "shallow grade sets support spacing");
            c.Select(RailwayCatalogue.Track("p-small-v2-r"));
            Check(!c.Preview(s).Allowed, "points cannot extend a raised run");
            c.Select(RailwayCatalogue.Track("s168"));
            c.SetGradeMode(TrackGradeMode.Level);
            var ease = Lay(c, s, history).preview;
            Near(ease.End(1).Outward3D.y, 0, "level mode eases the run flat");
            Near(ease.End(1).Position3D.yMm, 3.36, "level mode retains the resulting height");
            var plateau = Lay(c, s, history).preview;
            Check(
                plateau.GradeProfile == null && plateau.SupportSleeperInterval == 30,
                "level continuation inherits the support spacing"
            );
            var supports = TrackElevation.Supports(s.layout);
            Check(
                supports.Count >= 2 && supports.Any(p => p.trackId == plateau.id),
                "raised level track receives supports"
            );
            var copy = LayoutPersistence.Deserialize(LayoutPersistence.Serialize(s));
            var restored = TrackElevation.Supports(copy.layout);
            Check(
                supports.Select(p => p.top).SequenceEqual(restored.Select(p => p.top)),
                "support anchors rebuild exactly after reload"
            );
            Check(history.UndoCount == 3, "each successful piece records one edit");

            var other = new LayoutSession();
            var lower = new TrackModel(RailwayCatalogue.Track("s168"), new MmPoint(0, -84));
            other.layout.tracks.Add(lower);
            var upper = new TrackModel(lower.spec, new MmPoint(-84, 0), Math.PI / 2) { elevationMm = 50 };
            var rejected = PlacementValidation.Evaluate(other, upper, disconnected: true);
            Check(
                !rejected.Allowed && rejected.message.Contains("Crossing"),
                "low crossing is rejected even in disconnected mode"
            );
            upper.elevationMm = 65;
            Check(
                PlacementValidation.Commit(other, upper, disconnected: true).Allowed,
                "crossing with headroom remains independent"
            );
            Check(upper.links.All(l => !l.HasValue), "over-under tracks do not connect");
            Check(
                TrackElevation.Supports(other.layout).All(p => Math.Abs(p.top.xMm) >= 30),
                "supports stay out of the lower running path"
            );

            var high = Session("s168");
            high.layout.tracks[0].elevationMm = 79;
            c.Begin(high.layout, new EndpointReference(high.layout.tracks[0].id, 1));
            c.SetGradeMode(TrackGradeMode.Increase);
            Check(
                !c.Preview(high).Allowed && c.Preview(high).message.Contains("80 mm"),
                "support height limit is enforced"
            );
        }

        static void VerifyLift()
        {
            var session = new LayoutSession();
            var layout = session.layout;
            layout.depthMm = 1600;
            var spec = RailwayCatalogue.Track("s168");
            double position = -680;
            for (int i = 0; i < 8; i++)
            {
                if (i == 2)
                    position += 0.1;
                bool reversed = i % 2 == 1;
                var track = new TrackModel(
                    spec,
                    new MmPoint(0, position + (reversed ? spec.LengthMm : 0)),
                    reversed ? Math.PI : 0
                );
                layout.tracks.Add(track);
                if (i > 0)
                {
                    var previous = layout.tracks[i - 1];
                    int entry = reversed ? 1 : 0;
                    previous.links[entry] = track.End(entry);
                    track.links[entry] = previous.End(entry);
                    if (i == 2)
                        previous.jointAdjustmentsMm[entry] = track.jointAdjustmentsMm[entry] = 0.1;
                }
                position += spec.LengthMm;
            }
            Check(TrackFitting.Validate(layout, out _), "retrofit fixture has a valid fitted joint");
            var ids = new[] { layout.tracks[3].id, layout.tracks[4].id };
            var ramp = new UncouplingRampModel { cursor = new TrackCursor(layout.tracks[2], 70, 1) };
            session.ramps.Add(ramp);
            session.controllers.Add(new ControllerModel { feeder = layout.tracks[3] });
            var measurement = new MeasurementAnnotation();
            measurement.a.trackId = ramp.cursor.track.id;
            measurement.a.distanceMm = ramp.cursor.distanceMm;
            measurement.a.snapped = true;
            layout.measurements.Add(measurement);

            string before = LayoutPersistence.Serialize(session);
            var normal = TrackLift.Evaluate(session, ids, 5, false);
            var shallow = TrackLift.Evaluate(session, ids, 5, true);
            Check(normal.Allowed && shallow.Allowed, "both grade presets can lift the run");
            Check(
                normal.ChangedTrackIds.Count == 6 && shallow.ChangedTrackIds.Count == 8,
                "shallow approaches use more pieces"
            );
            Check(LayoutPersistence.Serialize(session) == before, "retrofit preview leaves the live session unchanged");
            var trial = shallow.Session;
            foreach (var track in trial.layout.tracks.Where(t => ids.Contains(t.id)))
                Check(
                    track.elevationMm == 5 && track.GradeProfile == null && track.SupportSleeperInterval == 30,
                    "selected run remains level with shallow support spacing"
                );
            Check(TrackFitting.Validate(trial.layout, out _), "graded fitted joints close in 3D");
            for (int i = 0; i < layout.tracks.Count; i++)
            {
                var old = layout.tracks[i];
                var revised = trial.layout.tracks[i];
                Check(
                    old.origin.Equals(revised.origin)
                        && old.yawRadians == revised.yawRadians
                        && old.jointAdjustmentsMm.SequenceEqual(revised.jointAdjustmentsMm),
                    "lift preserves plan pose and fitted adjustments"
                );
            }
            Near((trial.ramps[0].cursor.Position - ramp.cursor.Position).Length, 0, "ramp keeps its plan station");
            Near(
                (trial.layout.measurements[0].a.Resolve(trial.layout) - measurement.a.Resolve(layout)).Length,
                0,
                "measurement keeps its plan station"
            );
            Check(
                trial.controllers[0].feeder.id == session.controllers[0].feeder.id,
                "feeder stays on its original track"
            );
            Check(
                LayoutPersistence.Serialize(LayoutPersistence.Deserialize(LayoutPersistence.Serialize(trial)))
                    == LayoutPersistence.Serialize(trial),
                "retrofit save round trip"
            );
            var lower = TrackLift.Evaluate(trial, ids, -5, true);
            Check(
                lower.Allowed
                    && lower.Session.layout.tracks.All(t => t.GradeProfile == null && Math.Abs(t.elevationMm) < 1e-8),
                "lowering restores board level"
            );
            Check(!TrackLift.Evaluate(session, ids, -5, false).Allowed, "reject lifting below board");
            Check(
                !TrackLift.Evaluate(session, new[] { layout.tracks[2].id, layout.tracks[4].id }, 5, false).Allowed,
                "reject a disconnected selection"
            );
            Check(!TrackLift.Evaluate(session, ids, 20, true).Allowed, "reject an approach that is too short");
            session.locomotives.Add(
                new LocomotiveModel { placed = true, cursor = new TrackCursor(layout.tracks[2], 84, 1) }
            );
            Check(
                TrackLift.Evaluate(session, ids, 5, false).Message.Contains("rolling stock"),
                "reject occupied approaches"
            );
        }

        static void VerifyFlex()
        {
            var session = new LayoutSession();
            session.layout.depthMm = 2200;
            var spec = RailwayCatalogue.Track("s335");
            var start = new TrackModel(spec, new MmPoint(0, -335));
            session.layout.tracks.Add(start);
            var construction = new ConstructionCoordinator();
            var history = new LayoutHistory();
            Check(
                construction.Begin(session.layout, new EndpointReference(start.id, 1)),
                "start flex from a free port"
            );
            construction.SelectFlex();
            construction.AimFlex(new MmPoint(80, 80), false);
            string before = LayoutPersistence.Serialize(session);
            Check(
                construction.Preview(session)?.preview?.spec.Flex?.TightestRadiusMm < FlexTrackShape.MinimumRadiusMm
                    && construction.Place(session, history)?.Allowed == false
                    && history.UndoCount == 0,
                "tight flex is rejected"
            );
            var end = new MmPoint(130, 420);
            construction.AimFlex(end, false);
            var free = construction.Preview(session);
            Check(free.Allowed, "manual curved flex can end free");
            construction.TurnFlexExit(1);
            var turned = construction.Preview(session);
            Check(
                turned.Allowed && (turned.preview.End(1).Outward - free.preview.End(1).Outward).Length > 0.05,
                "manual exit can be turned"
            );
            Check(LayoutPersistence.Serialize(session) == before, "flex preview leaves live geometry unchanged");
            var obstruction = new TrackModel(RailwayCatalogue.Track("s168"), new MmPoint(-40, 210), Math.PI / 2);
            session.layout.tracks.Add(obstruction);
            Check(!construction.Preview(session).Allowed, "flex cannot cross level track");
            session.layout.tracks.Remove(obstruction);
            var target = new TrackModel(spec, end, 2 * Math.Atan2(end.x, end.z));
            session.layout.tracks.Add(target);
            construction.AimFlex(end);
            var placement = construction.Place(session, history);
            Check(
                placement.Allowed && placement.connections.Count == 2 && history.UndoCount == 1,
                "both exact joins commit together"
            );
            var flex = placement.preview;
            Check(
                flex.links[0]?.track == start && flex.links[1]?.track == target && !construction.Endpoint.HasValue,
                "closing flex connects and stops continuation"
            );
            Near((flex.End(1).Position3D - target.End(0).Position3D).Length, 0, "flex ends close exactly");
            Near((flex.End(1).Outward3D + target.End(0).Outward3D).Length, 0, "flex exit matches tangent");
            string saved = LayoutPersistence.Serialize(session);
            Check(
                LayoutPersistence.Serialize(LayoutPersistence.Deserialize(saved)) == saved,
                "flex controls and cut length round trip"
            );
            Check(
                LayoutPersistence.Deserialize(history.Undo()).layout.tracks.Count == 2 && history.Redo() == saved,
                "flex undo and redo are one transaction"
            );
            Check(
                LayoutPersistence
                    .ConstructionCsv(session.layout)
                    .Contains(flex.spec.LengthMm.ToString("R", System.Globalization.CultureInfo.InvariantCulture)),
                "construction CSV includes exact cut length"
            );

            var loco = new LocomotiveModel { placed = true, cursor = new TrackCursor(start, 250, 1) };
            var wagon = new WagonModel { placed = true };
            Check(
                loco.cursor.Offset(-(loco.CouplingSpanMm + wagon.CouplingSpanMm) / 2, out wagon.cursor),
                "wagon fits the lead"
            );
            session.locomotives.Add(loco);
            session.wagons.Add(wagon);
            Check(CouplingSystem.TryCouple(session, loco, 0, wagon, 1), "couple flex test train");
            var controller = new ControllerModel
            {
                feeder = start,
                direction = TravelDirection.Right,
                throttle = 1,
            };
            session.controllers.Add(controller);
            var dc = new AnalogueDcSystem();
            var coupling = new CouplingSystem();
            dc.Solve(session.layout, session.controllers, session.locomotives);
            for (int i = 0; i < 1800; i++)
                coupling.Tick(session, 0.01);
            Check(
                loco.cursor.track == target && wagon.cursor.track == target && session.couplings.Count == 1,
                "powered consist crosses flex"
            );
            controller.direction = TravelDirection.Left;
            dc.Solve(session.layout, session.controllers, session.locomotives);
            for (int i = 0; i < 1800; i++)
                coupling.Tick(session, 0.01);
            Check(
                loco.cursor.track == start && wagon.cursor.track == start && session.couplings.Count == 1,
                "consist returns through flex in reverse"
            );

            var raised = new LayoutSession();
            var pierLead = new TrackModel(spec, new MmPoint(0, -335)) { elevationMm = 40 };
            raised.layout.tracks.Add(pierLead);
            construction.Exit();
            construction.Begin(raised.layout, new EndpointReference(pierLead.id, 1));
            construction.SelectFlex();
            construction.AimFlex(end, false);
            var upper = construction.Place(raised, new LayoutHistory());
            Check(
                upper.Allowed
                    && upper.preview.elevationMm == 40
                    && TrackElevation.Supports(raised.layout).Any(s => s.trackId == upper.preview.id),
                "level raised flex carries supports"
            );
            var v10 = LayoutPersistence.Serialize(new LayoutSession()).Replace("\"version\":18", "\"version\":10");
            Check(LayoutPersistence.Deserialize(v10).layout.tracks.Count == 0, "version 10 remains readable");
        }

        static void VerifyFlexAtTurnoutHeel()
        {
            var session = new LayoutSession();
            session.layout.depthMm = 2200;
            var turnout = new TrackModel(RailwayCatalogue.Track("p-small-v2-l"), default, Math.PI / 2);
            var curve = RailwayCatalogue.Track("r2-45");
            double yaw = 5 * Math.PI / 4;
            var through = new TrackModel(curve, turnout.End(1).Position - curve.EndPoint(1).Rotate(yaw), yaw);
            turnout.links[1] = through.End(1);
            through.links[1] = turnout.End(1);
            var branch = turnout.End(2);
            var lead = new TrackModel(
                RailwayCatalogue.Track("s335"),
                branch.Position + new MmPoint(248.65173141983757, 347.6894570579916)
            );
            session.layout.tracks.AddRange(new[] { turnout, through, lead });
            var c = new ConstructionCoordinator();
            c.Begin(session.layout, new EndpointReference(turnout.id, 2));
            c.SelectFlex();
            c.AimFlex(lead.End(0).Position);
            Check(c.Preview(session).message.Contains("too tight"), "the original angled gap is too tight");
            lead.origin.x -= 16.3;
            c.AimFlex(lead.End(0).Position);
            var result = c.Place(session, new LayoutHistory());
            Check(
                result.Allowed && result.connections.Count == 2,
                "flex can leave a turnout heel beside the other heel's continuation"
            );
        }

        public static string RunAll()
        {
            assertions = 0;
            VerifyElevationConstruction();
            VerifyLift();
            VerifyFlex();
            VerifyFlexAtTurnoutHeel();
            // Every source and target port, including end-for-end curves and both point hands.
            foreach (string targetId in new[] { "s335", "p-small-v2-r", "p-large-v2-l" })
            foreach (string sourceId in new[] { "s168", "r4-22", "p-small-v2-l", "p-large-v2-r" })
                for (int targetPort = 0; targetPort < RailwayCatalogue.Track(targetId).EndCount; targetPort++)
                for (int sourcePort = 0; sourcePort < RailwayCatalogue.Track(sourceId).EndCount; sourcePort++)
                {
                    var s = Session(targetId);
                    var target = s.layout.tracks[0];
                    target.selectedRoute = target.spec.IsPoint ? 1 : 0;
                    var c = new ConstructionCoordinator();
                    var h = new LayoutHistory();
                    Check(c.Begin(s.layout, new EndpointReference(target.id, targetPort)), "choose target port");
                    c.Select(RailwayCatalogue.Track(sourceId));
                    for (int i = 0; i < sourcePort; i++)
                        c.CycleEntry();
                    var added = Lay(c, s, h).preview;
                    Check(
                        added.links[sourcePort].Value.track == target
                            && added.links[sourcePort].Value.end == targetPort,
                        "source/target ports preserved"
                    );
                    Check(
                        target.selectedRoute == (target.spec.IsPoint ? 1 : 0) && added.selectedRoute == 0,
                        "construction leaves operational routes unchanged"
                    );
                    Check(c.Selected.id == sourceId && c.EntryPort == sourcePort, "selection and entry retained");
                    Check(h.UndoCount == 1, "one placement one history entry");
                    string after = LayoutPersistence.Serialize(s);
                    var undo = LayoutPersistence.Deserialize(h.Undo());
                    Check(undo.layout.tracks.Count == 1, "individual undo");
                    Check(h.Redo() == after, "individual redo bit exact");
                    c.Exit();
                    Check(
                        LayoutPersistence.Serialize(s) == after && h.UndoCount == 1,
                        "cancel preserves committed track/history"
                    );
                }
            {
                var s = Session();
                var c = new ConstructionCoordinator();
                var h = new LayoutHistory();
                c.Begin(s.layout, new EndpointReference(s.layout.tracks[0].id, 1));
                c.Select(RailwayCatalogue.Track("r4-22"));
                var right = c.Preview(s).preview;
                double x = right.End(1).Position.x;
                c.CycleEntry();
                var left = c.Preview(s).preview;
                Check(x > 0 && left.End(0).Position.x < 0, "entry reversal changes curve hand");
                c.Select(RailwayCatalogue.Track("p-small-v2-r"));
                Check(c.ToggleContinuation(s.layout), "branch before placement");
                var point = Lay(c, s, h).preview;
                Check(
                    c.Endpoint.Value.port == 2 && point.selectedRoute == 0,
                    "branch preference independent of switch"
                );
                Lay(c, s, h, "s38");
                Lay(c, s, h);
                Check(c.Selected.id == "s38" && h.UndoCount == 3, "repeated selected short straight");
                string before = LayoutPersistence.Serialize(s);
                c.Preview(s);
                c.Exit();
                Check(LayoutPersistence.Serialize(s) == before && h.UndoCount == 3, "preview cancellation no edit");
            }
            for (int entry = 0; entry < 3; entry++)
            {
                var s = Session();
                var seed = s.layout.tracks[0];
                var c = new ConstructionCoordinator();
                var h = new LayoutHistory();
                Check(
                    c.Begin(s.layout, new EndpointReference(seed.id, 1)),
                    "choose endpoint for turnout continuation entry " + entry
                );
                c.Select(RailwayCatalogue.Track("p-small-v2-r"));
                for (int i = 0; i < entry; i++)
                    c.CycleEntry();
                var point = Lay(c, s, h).preview;
                int initial = c.Endpoint.Value.port;
                Check(c.ToggleContinuation(s.layout), "switch continuation after turnout entry " + entry);
                int alternate = c.Endpoint.Value.port;
                Check(
                    alternate != initial && !point.links[alternate].HasValue,
                    "choose alternate free turnout port after entry " + entry
                );
                Check(
                    c.ToggleContinuation(s.layout) && c.Endpoint.Value.port == initial,
                    "toggle back to original continuation after entry " + entry
                );
            }
            foreach (string id in new[] { "r4-22", "r4-45" })
            {
                var s = Session(id);
                var c = new ConstructionCoordinator();
                var h = new LayoutHistory { Capacity = 30 };
                c.Begin(s.layout, new EndpointReference(s.layout.tracks[0].id, 1));
                c.Select(RailwayCatalogue.Track(id));
                int n = (int)(360 / c.Selected.angleDegrees);
                for (int i = 1; i < n; i++)
                    Check(Lay(c, s, h).kind == PlacementKind.Exact, "fourth radius exact circle");
                Check(
                    !c.Endpoint.HasValue && s.layout.tracks.All(t => t.links.All(l => l.HasValue)),
                    "exact circle stops continuation"
                );
                Near(c.Selected.radiusMm, 572, "fourth radius geometry");
                string json = LayoutPersistence.Serialize(s);
                Check(LayoutPersistence.Serialize(LayoutPersistence.Deserialize(json)) == json, "new curve round trip");
                var at = new TrackCursor(s.layout.tracks[0], 50, 1);
                Check(at.Offset(2 * Math.PI * 572, out var end), "new circle traversable");
                Near((end.Position - at.Position).Length, 0, "analytic circle closure");
            }
            var oval = BuildOvalWithSiding();
            var loco = new LocomotiveModel { placed = true, cursor = new TrackCursor(oval.layout.tracks[0], 160, 1) };
            oval.locomotives.Add(loco);
            var wagon = new WagonModel("open-wagon") { placed = true };
            loco.cursor.Offset(-95, out wagon.cursor);
            oval.wagons.Add(wagon);
            Check(CouplingSystem.TryCouple(oval, loco, 0, wagon, 1), "construction oval couples stock");
            var controller = new ControllerModel
            {
                feeder = oval.layout.tracks[0],
                direction = TravelDirection.Right,
                throttle = 0.5,
            };
            oval.controllers.Add(controller);
            var dc = new AnalogueDcSystem();
            dc.Solve(oval.layout, oval.controllers, oval.locomotives);
            var siding = oval.layout.tracks[4];
            var extension = new ConstructionCoordinator();
            extension.Begin(oval.layout, new EndpointReference(siding.id, 1));
            extension.Select(RailwayCatalogue.Track("s38"));
            string untouched = LayoutPersistence.Serialize(oval);
            double drive = oval.layout.tracks[0].drive;
            var position = loco.cursor.Position;
            var links = oval.couplings.ToArray();
            Check(extension.Preview(oval).Allowed, "preview alongside powered coupled stock");
            Check(
                LayoutPersistence.Serialize(oval) == untouched
                    && oval.layout.tracks[0].drive == drive
                    && loco.cursor.Position.Equals(position)
                    && oval.couplings.SequenceEqual(links),
                "preview preserves live electrical stock and coupling state"
            );
            double travelled = 0;
            var coupling = new CouplingSystem();
            for (int i = 0; i < 6000; i++)
            {
                dc.Solve(oval.layout, oval.controllers, oval.locomotives);
                coupling.Tick(oval, 0.01);
                travelled += Math.Abs(loco.speedMmPerSecond) * 0.01;
            }
            Check(
                travelled > 5000 && oval.Stock.All(s => s.CanOccupy(s.cursor)) && oval.couplings.Count == 1,
                "powered coupled train traverses fitted loop"
            );
            string saved = LayoutPersistence.Serialize(oval);
            Check(
                LayoutPersistence.Serialize(LayoutPersistence.Deserialize(saved)) == saved,
                "complete fitted construction persistence"
            );
            Check(
                LayoutPersistence.ConstructionCsv(oval.layout).Contains("joint0_adjustment_mm"),
                "fitting export retained"
            );
            // A rejected closing seam must not leave even its exact primary joint behind.
            foreach (bool jointLimit in new[] { false, true })
            {
                var s = TrackFittingVerification.Example();
                var last = s.layout.tracks.Last();
                s.layout.Disconnect(last);
                s.layout.tracks.Remove(last);
                if (jointLimit)
                    s.layout.fitting.defaultProfile.longitudinalAdjustmentPerJointMm = 0;
                else
                    s.layout.fitting.defaultProfile.maximumCircuitAdjustmentMm = 0.5;
                var c = new ConstructionCoordinator();
                var h = new LayoutHistory();
                c.Begin(s.layout, new EndpointReference(s.layout.tracks.Last().id, 1));
                c.Select(last.spec);
                string before = LayoutPersistence.Serialize(s);
                var rejected = c.Preview(s);
                Check(
                    !rejected.Allowed
                        && rejected.kind == PlacementKind.Rejected
                        && !string.IsNullOrEmpty(rejected.message),
                    "invalid fitting rejected with reason"
                );
                Check(
                    c.Place(s, h).kind == PlacementKind.Rejected
                        && LayoutPersistence.Serialize(s) == before
                        && h.UndoCount == 0,
                    "failed continuous placement atomic"
                );
                Check(
                    !PlacementValidation.Commit(s, c.Candidate).Allowed && LayoutPersistence.Serialize(s) == before,
                    "drag validation rejects same closing seam atomically"
                );
                Check(
                    PlacementValidation.Commit(s, c.Candidate, disconnected: true).Allowed
                        && c.Candidate.links.All(l => !l.HasValue),
                    "intentional disconnected placement allowed"
                );
            }
            {
                var s = Session();
                var candidate = new TrackModel(RailwayCatalogue.Track("s168"), new MmPoint(0, 346));
                string before = LayoutPersistence.Serialize(s);
                var rejected = PlacementValidation.Evaluate(s, candidate);
                Check(
                    !rejected.Allowed && rejected.message.Contains("11 mm") && LayoutPersistence.Serialize(s) == before,
                    "gap beyond configured budget reports the measurement and leaves the layout unchanged"
                );
                candidate.origin = new MmPoint(0, 335);
                var preview = PlacementValidation.Evaluate(s, candidate);
                var commit = PlacementValidation.Commit(s, candidate);
                Check(
                    preview.kind == PlacementKind.Exact && commit.kind == preview.kind,
                    "drag exact preview matches commit"
                );
                candidate = new TrackModel(RailwayCatalogue.Track("s670"), new MmPoint(0, 1900));
                Check(!PlacementValidation.Evaluate(s, candidate).Allowed, "out of board rejected");
                var c = new ConstructionCoordinator();
                c.Begin(s.layout, new EndpointReference(s.layout.tracks[0].id, 0));
                c.Select(RailwayCatalogue.Track("s38"));
                Check(c.Preview(s).Allowed, "initial endpoint free");
                s.layout.tracks.RemoveAt(0);
                Check(c.Preview(s) == null && !c.Endpoint.HasValue, "deleted endpoint invalidates preview");
            }
            Near(RailwayCatalogue.Track("s38").LengthMm, 38, "short straight");
            Near(RailwayCatalogue.Track("s670").LengthMm, 670, "long straight");
            var catalogue = new TrackCatalogueSelection();
            Check(catalogue.Search("Curve", "572 22.5", false).Single().id == "r4-22", "dimension search");
            Check(catalogue.Search("Straight", "SHORT", false).Single().id == "s38", "label search ignores case");
            Check(!catalogue.Search("Point", "572", false).Any(), "category filter retained");
            foreach (var spec in RailwayCatalogue.Tracks)
                catalogue.Used(spec);
            Check(catalogue.Recent.Count == 6, "recent list bounded");
            catalogue.Used(RailwayCatalogue.Track("s38"));
            catalogue.Used(RailwayCatalogue.Track("s38"));
            Check(
                catalogue.Recent.Count == 6
                    && catalogue.Recent[0] == "s38"
                    && catalogue.Recent.Count(x => x == "s38") == 1,
                "recent deduplicated and ordered"
            );
            Check(catalogue.Search("Straight", "38", true).Single().id == "s38", "recent search");
            return "PASS: "
                + assertions
                + " construction assertions. Endpoint/port matrix, curve reversal, branch continuation, "
                + "exact/fitted closure, atomic previews, undo, persistence, catalogue and powered coupled running.";
        }
    }
}
