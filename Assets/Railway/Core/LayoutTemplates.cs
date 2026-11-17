using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    /// <summary>Represents Layout Template data and behavior.</summary>
    public sealed class LayoutTemplate
    {
        /// <summary>Stable template ID, display label, and user-facing description.</summary>
        public readonly string id,
            label,
            description;

        /// <summary>Stable template ID, display label, and user-facing description.</summary>
        public readonly double minimumWidthMm,
            minimumDepthMm;

        /// <summary>Creates a Layout Template from the supplied values.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <param name="label">Text used as the label for this operation.</param>
        /// <param name="description">Text used as the description for this operation.</param>
        /// <param name="width">Numeric width supplied to this operation.</param>
        /// <param name="depth">Numeric depth supplied to this operation.</param>
        public LayoutTemplate(string id, string label, string description, double width, double depth)
        {
            this.id = id;
            this.label = label;
            this.description = description;
            minimumWidthMm = width;
            minimumDepthMm = depth;
        }
    }

    /// <summary>Builds shared layout templates using authored double-precision geometry.</summary>
    public static class LayoutTemplates
    {
        /// <summary>All for this layout Templates.</summary>
        public static readonly IReadOnlyList<LayoutTemplate> All = Array.AsReadOnly(
            new[]
            {
                new LayoutTemplate(
                    "starter-circle",
                    "Starter Circle",
                    "A closed running loop with one locomotive.",
                    1000,
                    1100
                ),
                new LayoutTemplate(
                    "shunting-oval",
                    "Shunting Oval",
                    "A coupled three-vehicle train and an uncoupling ramp.",
                    1700,
                    1100
                ),
                new LayoutTemplate(
                    "turnout-junction",
                    "Turnout Junction",
                    "Three connected legs for testing a small RH turnout.",
                    1000,
                    1100
                ),
                new LayoutTemplate(
                    "single-siding-loop",
                    "Loop with One Siding",
                    "A small RH turnout replaces a curve; Through enters the siding.",
                    1100,
                    1100
                ),
                new LayoutTemplate(
                    "twin-siding-loop",
                    "Loop with Two Sidings",
                    "Two small LH turnouts in a mirrored circle, plus two ramps.",
                    1100,
                    1100
                ),
                new LayoutTemplate(
                    "express-sidings-oval",
                    "Express Oval with Sidings",
                    "Large LH and RH turnouts on a running oval; Branch enters a siding.",
                    1700,
                    1200
                ),
            }
        );

        /// <summary>Finds a shared layout template by its stable identifier.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <returns>The Find Layout Template returned by this operation.</returns>
        public static LayoutTemplate Find(string id) => All.FirstOrDefault(t => t.id == id);

        /// <summary>Returns build from layout Templates.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <param name="widthMm">width in millimetres.</param>
        /// <param name="depthMm">depth in millimetres.</param>
        /// <param name="room">Room Definition value supplied as room.</param>
        /// <param name="roomYawRadians">Angle room Yaw in radians.</param>
        /// <returns>The Build Layout Session returned by this operation.</returns>
        public static LayoutSession Build(
            string id,
            double widthMm,
            double depthMm,
            RoomDefinition room = null,
            double roomYawRadians = 0
        )
        {
            var template = Find(id) ?? throw new ArgumentException("Unknown layout template.", nameof(id));
            room ??= RoomDefinition.Garage;
            if (
                !room.FitsBoard(widthMm, depthMm, roomYawRadians)
                || widthMm < template.minimumWidthMm
                || depthMm < template.minimumDepthMm
            )
                throw new ArgumentException("Board does not fit the template.");
            var session = new LayoutSession();
            session.layout.Room = room;
            session.layout.RoomYawRadians = roomYawRadians;
            session.layout.widthMm = widthMm;
            session.layout.depthMm = depthMm;
            switch (id)
            {
                case "starter-circle":
                    Circle(session, 1, 0);
                    break;
                case "shunting-oval":
                    ShuntingOval(session);
                    break;
                case "turnout-junction":
                    Junction(session);
                    break;
                case "single-siding-loop":
                    Circle(session, 1, 1);
                    break;
                case "twin-siding-loop":
                    Circle(session, -1, 2);
                    break;
                case "express-sidings-oval":
                    ExpressOval(session);
                    break;
            }
            foreach (var track in session.layout.tracks)
                session.layout.ConnectTouching(track);
            if (
                session.layout.tracks.Any(t => !session.layout.Fits(t))
                || session.Stock.Any(s => !s.CanOccupy(s.cursor))
                || session.ramps.Any(r => !r.Fits(r.cursor))
            )
                throw new InvalidOperationException("Template geometry failed validation.");
            return session;
        }

        /// <summary>Returns add from layout Templates.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <param name="origin">Origin position in board X/Z millimetres.</param>
        /// <param name="yaw">Numeric yaw supplied to this operation.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>The Add Track Model returned by this operation.</returns>
        static TrackModel Add(LayoutSession session, string id, MmPoint origin, double yaw = 0, int route = 0)
        {
            var t = new TrackModel(RailwayCatalogue.Track(id), origin, yaw) { selectedRoute = route };
            session.layout.tracks.Add(t);
            return t;
        }

        /// <summary>Updates connect for layout Templates.</summary>
        /// <param name="session">Layout session to use.</param>
        static void Connect(LayoutSession session)
        {
            foreach (var t in session.layout.tracks)
                session.layout.ConnectTouching(t);
        }

        /// <summary>Updates controller for layout Templates.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <param name="feeder">Track Model value supplied as feeder.</param>
        /// <param name="x">X coordinate, in millimetres.</param>
        static void Controller(LayoutSession session, TrackModel feeder, double x = 0)
        {
            session.controllers.Add(
                new ControllerModel { position = new MmPoint(x, -session.layout.depthMm / 2 + 80), feeder = feeder }
            );
        }

        /// <summary>Updates train for layout Templates.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <param name="lead">Track Cursor value supplied as lead.</param>
        /// <param name="wagons">Whether wagons is enabled.</param>
        static void Train(LayoutSession session, TrackCursor lead, bool wagons = true)
        {
            var loco = new LocomotiveModel { placed = true, cursor = lead };
            session.locomotives.Add(loco);
            if (!wagons)
                return;
            if (!lead.Offset(-95, out var middle) || !lead.Offset(-190, out var rear))
                throw new InvalidOperationException("Template train needs more track.");
            var open = new WagonModel("open-wagon") { placed = true, cursor = middle };
            var van = new WagonModel("goods-van") { placed = true, cursor = rear };
            session.wagons.Add(open);
            session.wagons.Add(van);
            if (
                !CouplingSystem.TryCouple(session, loco, 0, open, 1)
                || !CouplingSystem.TryCouple(session, open, 0, van, 1)
            )
                throw new InvalidOperationException("Template couplings do not meet.");
        }

        /// <summary>Updates ramp for layout Templates.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <param name="straight">Track Model value supplied as straight.</param>
        static void Ramp(LayoutSession session, TrackModel straight)
        {
            session.ramps.Add(new UncouplingRampModel { cursor = new TrackCursor(straight, 180, 1), raised = false });
        }

        /// <summary>Updates circle for layout Templates.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <param name="hand">Hand index, count, or option used by this operation.</param>
        /// <param name="sidings">Sidings index, count, or option used by this operation.</param>
        static void Circle(LayoutSession session, int hand, int sidings)
        {
            var arc = RailwayCatalogue.Track(sidings == 0 ? "r2-45" : "r2-22");
            int count = (int)(360 / arc.angleDegrees);
            var circuit = new List<TrackModel>();
            for (int i = 0; i < count; i++)
            {
                bool point = sidings > 0 && (i == 0 || sidings == 2 && i == count / 2);
                var origin = arc.Point(arc.LengthMm * i);
                origin.x = (origin.x - arc.radiusMm) * hand;
                double yaw = hand * i * arc.angleDegrees * Math.PI / 180;
                if (hand < 0 && !point)
                {
                    origin = arc.Point(arc.LengthMm * (i + 1));
                    origin.x = arc.radiusMm - origin.x;
                    yaw = -(i + 1) * arc.angleDegrees * Math.PI / 180 + Math.PI;
                }
                circuit.Add(
                    Add(
                        session,
                        point ? (hand > 0 ? "p-small-v2-r" : "p-small-v2-l") : arc.id,
                        origin,
                        yaw,
                        point ? 1 : 0
                    )
                );
            }
            foreach (var point in circuit.Where(t => t.spec.IsPoint))
            {
                var siding = Add(session, "s335", point.End(1).Position, point.yawRadians);
                Ramp(session, siding);
            }
            Connect(session);
            var rail = circuit[sidings == 0 ? 0 : count / 4];
            int forward = hand > 0 ? 1 : -1;
            double distance = hand > 0 ? 100 : rail.spec.LengthMm - 100;
            Train(session, new TrackCursor(rail, distance, forward), sidings > 0);
            Controller(session, rail);
        }

        /// <summary>Updates junction for layout Templates.</summary>
        /// <param name="session">Layout session to use.</param>
        static void Junction(LayoutSession session)
        {
            var point = Add(session, "p-small-v2-r", new MmPoint(0, -80));
            var incoming = Add(session, "s335", point.End(0).Position - new MmPoint(0, 335));
            Add(session, "s335", point.End(1).Position);
            Add(session, "s335", point.End(2).Position, point.spec.angleDegrees * Math.PI / 180);
            Connect(session);
            Train(session, new TrackCursor(incoming, 270, 1));
            Controller(session, incoming, 300);
        }

        /// <summary>Updates shunting Oval for layout Templates.</summary>
        /// <param name="session">Layout session to use.</param>
        static void ShuntingOval(LayoutSession session)
        {
            MmPoint origin = new MmPoint(-335, 438);
            double yaw = Math.PI / 2;
            foreach (
                string id in new[]
                {
                    "s335",
                    "s335",
                    "r2-45",
                    "r2-45",
                    "r2-45",
                    "r2-45",
                    "s335",
                    "s335",
                    "r2-45",
                    "r2-45",
                    "r2-45",
                    "r2-45",
                }
            )
            {
                var t = Add(session, id, origin, yaw);
                origin = t.Point(t.spec.LengthMm);
                yaw += t.spec.angleDegrees * Math.PI / 180;
            }
            Connect(session);
            var rail = session.layout.tracks[0];
            Train(session, new TrackCursor(rail, 230, 1));
            Ramp(session, rail);
            Controller(session, rail, 650);
        }

        /// <summary>Updates express Oval for layout Templates.</summary>
        /// <param name="session">Layout session to use.</param>
        static void ExpressOval(LayoutSession session)
        {
            MmPoint origin = new MmPoint(-290, 438);
            double yaw = Math.PI / 2;
            foreach (
                string id in new[]
                {
                    "p-large-v2-r",
                    "s335",
                    "r2-45",
                    "r2-45",
                    "r2-45",
                    "r2-45",
                    "p-large-v2-l",
                    "s335",
                    "r2-45",
                    "r2-45",
                    "r2-45",
                    "r2-45",
                }
            )
            {
                var t = Add(session, id, origin, yaw);
                origin = t.Point(t.spec.LengthMm);
                if (t.spec.IsCurve)
                    yaw += t.spec.angleDegrees * Math.PI / 180;
            }
            foreach (var point in session.layout.tracks.Where(t => t.spec.IsPoint).ToArray())
            {
                var siding = Add(
                    session,
                    "s335",
                    point.End(2).Position,
                    point.yawRadians + point.spec.handedness * point.spec.angleDegrees * Math.PI / 180
                );
                Ramp(session, siding);
            }
            Connect(session);
            var rail = session.layout.tracks[1];
            Train(session, new TrackCursor(rail, 260, 1));
            Controller(session, rail, -650);
        }
    }
}
