using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ModelRailway.Editor
{
    public static class RailwayFeatureVerification
    {
        static int assertions;

        static void Check(bool value, string message)
        {
            assertions++;
            if (!value)
                throw new Exception("Feature verification: " + message);
        }

        static void Near(double a, double b, double epsilon, string message) =>
            Check(Math.Abs(a - b) <= epsilon, message + " (" + a.ToString("R") + " / " + b.ToString("R") + ")");

        static void Bits(double a, double b, string message) =>
            Check(BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b), message);

        static LayoutSession Straight()
        {
            var session = new LayoutSession();
            for (int i = 0; i < 3; i++)
            {
                var t = new TrackModel(RailwayCatalogue.Track("s335"), new MmPoint(0, -502.5 + i * 335));
                session.layout.tracks.Add(t);
                session.layout.ConnectTouching(t);
            }
            return session;
        }

        static TrackCursor At(LayoutSession session, double mm, int forward = 1)
        {
            var start = new TrackCursor(session.layout.tracks[0], 0, 1);
            Check(start.Offset(mm, out var at), "test cursor reachable");
            at.forward = forward;
            return at;
        }

        static void Drive(LayoutSession session, double drive)
        {
            foreach (var track in session.layout.tracks)
                track.drive = drive;
        }

        [MenuItem("Railway/Verify editing and coupling")]
        public static void RunMenu() => Debug.Log(RunAll());

        public static string RunAll()
        {
            assertions = 0;
            // Connected rigid movement and exact rollback, including independently selected circuits.
            var s = Straight();
            var detached = new TrackModel(RailwayCatalogue.Track("s168"), new MmPoint(400.123456789, 0));
            s.layout.tracks.Add(detached);
            var first = s.layout.tracks[0];
            var points = s.layout.tracks.ToDictionary(t => t, t => (t.origin, t.yawRadians));
            var move = new TrackMovement(s.layout, new[] { first }, first);
            Check(move.tracks.Count == 3, "drag expands complete component");
            move.Apply(new MmPoint(20.123456789, -450), 0.0312345678901234);
            Check(move.Fits(s.layout), "moved circuit remains on board");
            foreach (var t in move.tracks)
                for (int e = 0; e < 2; e++)
                    if (t.links[e].HasValue)
                        Near(
                            (t.End(e).Position - t.links[e].Value.Position).Length,
                            0,
                            1e-9,
                            "rigid move retains coincident joins"
                        );
            Bits(detached.origin.x, points[detached].origin.x, "unselected disconnected track unchanged");
            move.Restore();
            foreach (var t in s.layout.tracks)
            {
                Bits(t.origin.x, points[t].origin.x, "move rollback X bit-exact");
                Bits(t.origin.z, points[t].origin.z, "move rollback Z bit-exact");
                Bits(t.yawRadians, points[t].yawRadians, "move rollback yaw bit-exact");
            }
            var multi = new TrackMovement(s.layout, new[] { first, detached }, first);
            Check(multi.tracks.Count == 4, "multi-selection unions components");
            multi.Apply(new MmPoint(3000, 0), 0);
            Check(!multi.Fits(s.layout), "out-of-board circuit move rejected");
            multi.Restore();
            var selected = new HashSet<TrackModel> { first, s.layout.tracks[1] };
            Check(TrackMovement.Detach(s.layout, selected) == 1, "detach only boundary join");
            Check(
                first.links[1].HasValue && s.layout.tracks[1].links[0].HasValue,
                "selected pieces keep internal connection"
            );
            Check(
                !s.layout.tracks[1].links[1].HasValue && !s.layout.tracks[2].links[0].HasValue,
                "detachment reciprocal"
            );
            // Bounded history, redo and branch invalidation.
            var history = new LayoutHistory { Capacity = 3 };
            for (int i = 0; i < 4; i++)
                history.Record("edit " + i, "S" + i, "S" + (i + 1));
            Check(history.UndoCount == 3, "history trims oldest edit");
            Check(
                history.Undo() == "S3" && history.Undo() == "S2" && history.Undo() == "S1" && history.Undo() == null,
                "undo bound and order"
            );
            Check(history.Redo() == "S2", "redo order");
            history.Record("branch", "S2", "new");
            Check(history.RedoCount == 0, "new edit drops redo branch");
            history.Record("no-op", "new", "new");
            Check(history.UndoCount == 2, "no-op does not consume history");
            history.Capacity = 1;
            history.Trim();
            Check(history.UndoCount == 1, "history limit configurable");
            // Two four-wheel wagon variants and reversed coupler orientation.
            s = Straight();
            var loco = new LocomotiveModel { placed = true, cursor = At(s, 100) };
            var open = new WagonModel("open-wagon") { placed = true, cursor = At(s, 195) };
            var van = new WagonModel("goods-van") { placed = true, cursor = At(s, 290, -1) };
            s.locomotives.Add(loco);
            s.wagons.Add(open);
            s.wagons.Add(van);
            Check(
                open.bogies[0].wheels == 4
                    && van.bogies[0].wheels == 4
                    && open.bogies[0].axleSpacingMm != van.bogies[0].axleSpacingMm,
                "distinct four-wheeled wagons"
            );
            Check(CouplingSystem.TryCouple(s, loco, 1, open, 0), "engine couples to wagon");
            Check(CouplingSystem.TryCouple(s, open, 1, van, 1), "reversed van couples front to front");
            Check(!CouplingSystem.TryCouple(s, loco, 1, van, 1), "occupied hooks cannot couple twice");
            var solver = new CouplingSystem();
            Drive(s, 0.6);
            for (int i = 0; i < 300; i++)
            {
                solver.Tick(s, 0.01);
                if (i % 25 == 0)
                    foreach (var stock in s.Stock)
                        Check(stock.CanOccupy(stock.cursor, stock.axles), "pushed consist keeps every axle on rails");
            }
            Check(
                loco.speedMmPerSecond > 0 && open.speedMmPerSecond > 0 && van.speedMmPerSecond < 0,
                "reversed vehicle receives correct signed body speed"
            );
            Check(RailPath.Distance(loco.cursor, open.cursor, 96, out var spacing), "wagon remains nearby");
            Near(spacing, 95, 1e-8, "consistent coupling separation");
            Check(!s.couplings[0].tension, "pushing compresses buffers");
            Drive(s, -0.6);
            for (int i = 0; i < 100; i++)
                solver.Tick(s, 0.01);
            Check(s.couplings.All(c => c.tension), "pulling keeps hooks under tension");
            for (int i = 0; i < 1500; i++)
                solver.Tick(s, 0.01);
            Near(loco.speedMmPerSecond, 0, 0, "entire consist stops at open end");
            foreach (var stock in s.Stock)
                Check(stock.CanOccupy(stock.cursor), "no axle leaves open-ended rail");
            // Raised ramps retain loaded hooks, release on stop, permit pushing, then re-engage off ramp.
            s = Straight();
            loco = new LocomotiveModel { placed = true, cursor = At(s, 200) };
            open = new WagonModel { placed = true, cursor = At(s, 295) };
            s.locomotives.Add(loco);
            s.wagons.Add(open);
            Check(CouplingSystem.TryCouple(s, loco, 1, open, 0), "ramp test coupled");
            var ramp = new UncouplingRampModel { cursor = At(s, 200), raised = true };
            s.ramps.Add(ramp);
            Check(ramp.Fits(ramp.cursor), "ramp fits straight");
            Drive(s, -0.3);
            bool reached = false;
            for (int i = 0; i < 1000; i++)
            {
                solver.Tick(s, 0.01);
                loco.Coupler(1, out var end);
                if (RailPath.Distance(ramp.cursor, end, 3, out _))
                {
                    reached = true;
                    break;
                }
            }
            Check(
                reached && s.couplings.Count == 1 && s.couplings[0].tension,
                "pulling train crosses raised ramp without false release"
            );
            Drive(s, 0);
            solver.Tick(s, 0.01);
            Check(s.couplings.Count == 0, "stop and slacken over ramp releases hooks");
            var wagonPosition = open.cursor.Position;
            Drive(s, -0.3);
            for (int i = 0; i < 60; i++)
                solver.Tick(s, 0.01);
            Near((open.cursor.Position - wagonPosition).Length, 0, 1e-9, "uncoupled wagon stays behind");
            Drive(s, 0.3);
            bool pushed = false;
            for (int i = 0; i < 500; i++)
            {
                solver.Tick(s, 0.01);
                if ((open.cursor.Position - wagonPosition).Length > 1)
                    pushed = true;
                bool collision = RailPath.Distance(loco.cursor, open.cursor, 94.999999, out double distance);
                Check(
                    !collision,
                    "buffers prevent interpenetration; distance="
                        + distance
                        + "; step="
                        + i
                        + "; speed="
                        + loco.speedMmPerSecond
                        + "; loco="
                        + loco.cursor.distanceMm
                        + "; wagon="
                        + open.cursor.distanceMm
                        + "; hooks="
                        + s.couplings.Count
                );
                if (s.couplings.Count == 1)
                    break;
            }
            Check(pushed && s.couplings.Count == 1, "buffer push carries stock beyond ramp and re-couples");
            var curve = new TrackModel(RailwayCatalogue.Track("r2-45"), default);
            Check(!ramp.Fits(new TrackCursor(curve, 100, 1)), "ramps reject curves");
            Check(!ramp.Fits(At(s, 10)), "ramps reject straight-end overhang");
            // New schema, real history snapshots and legacy files preserve doubles and mechanical state.
            ramp.lengthMm = 40.123456789012345;
            ramp.raised = false;
            s.controllers.Add(
                new ControllerModel
                {
                    position = new MmPoint(100.123456789, -500.987654321),
                    feeder = s.layout.tracks[0],
                }
            );
            string json = LayoutPersistence.Serialize(s);
            var copy = LayoutPersistence.Deserialize(json);
            Check(
                copy.wagons.Count == 1 && copy.couplings.Count == 1 && copy.ramps.Count == 1,
                "wagons, couplings and ramps round trip"
            );
            Bits(copy.ramps[0].cursor.distanceMm, ramp.cursor.distanceMm, "ramp distance bit-exact");
            Bits(copy.ramps[0].lengthMm, ramp.lengthMm, "ramp length bit-exact");
            Bits(copy.wagons[0].cursor.distanceMm, open.cursor.distanceMm, "wagon distance bit-exact");
            Bits(copy.wagons[0].speedMmPerSecond, open.speedMmPerSecond, "wagon speed bit-exact");
            Check(
                copy.couplings[0].a.id == s.couplings[0].a.id
                    && copy.couplings[0].endA == s.couplings[0].endA
                    && copy.couplings[0].tension == s.couplings[0].tension,
                "hook identity and load restored"
            );
            var snapshotHistory = new LayoutHistory();
            string before = json;
            copy.ramps[0].raised = true;
            string after = LayoutPersistence.Serialize(copy);
            snapshotHistory.Record("ramp", before, after);
            Check(
                LayoutPersistence.Serialize(LayoutPersistence.Deserialize(snapshotHistory.Undo())) == before,
                "undo snapshot exactly restores layout"
            );
            Check(
                LayoutPersistence.Serialize(LayoutPersistence.Deserialize(snapshotHistory.Redo())) == after,
                "redo snapshot exactly restores layout"
            );
            var legacy = LayoutPersistence
                .Serialize(Straight())
                .Replace("\"version\":18", "\"version\":1")
                .Replace(",\"wagons\":[],\"ramps\":[],\"scenics\":[],\"couplings\":[]", "");
            Check(LayoutPersistence.Deserialize(legacy).layout.tracks.Count == 3, "version-one layouts still load");
            string result =
                "PASS: "
                + assertions
                + " editing/coupling assertions: rigid double movement, detachment, bounded undo/redo, "
                + "wagons, reversed coupling, consist constraints, working ramps, compression and persistence.";
            Debug.Log(result);
            return result;
        }
    }
}
