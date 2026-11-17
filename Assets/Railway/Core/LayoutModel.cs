using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace ModelRailway
{
    /// <summary>Stores board dimensions, track pieces, endpoint links, and fitting settings.</summary>
    public sealed class LayoutModel
    {
        /// <summary>Gets the room definition that bounds this layout.</summary>
        /// <value>Room dimensions and floor position used to validate the board.</value>
        public RoomDefinition Room { get; internal set; } = RoomDefinition.Garage;

        /// <summary>Gets the room's quarter-turn orientation around the board centre.</summary>
        /// <value>Room rotation about the world Y axis, in radians.</value>
        public double RoomYawRadians { get; internal set; }

        /// <summary>Board width along world X and depth along world Z, in millimetres.</summary>
        public double widthMm = 1800,
            depthMm = 1200;

        /// <summary>Minimum rail-to-rail clearance and track-to-board-edge clearance, in millimetres.</summary>
        public double trackClearanceThresholdMm = 40,
            edgeClearanceThresholdMm = 25;

        /// <summary>Track-anchored construction measurements saved with this layout.</summary>
        public readonly List<MeasurementAnnotation> measurements = new List<MeasurementAnnotation>();

        /// <summary>Default and scoped physical track-fitting profiles.</summary>
        public TrackFittingSettings fitting = new TrackFittingSettings();

        /// <summary>Result of the most recent track-fitting operation, when one has run.</summary>
        public TrackFittingResult lastFitting;

        /// <summary>Owning session used to validate scenery mounted to track.</summary>
        internal LayoutSession session;

        /// <summary>Authored baseboard thickness and support-leg height, in millimetres.</summary>
        public const double BoardThicknessMm = 12,
            LegHeightMm = 1000;

        /// <summary>Track pieces that form the layout's physical rail topology.</summary>
        public readonly List<TrackModel> tracks = new List<TrackModel>();

        /// <summary>Checks whether a physical endpoint is free and can accept another track piece.</summary>
        /// <param name="track">Track piece whose endpoint is checked.</param>
        /// <param name="port">Physical endpoint index on the track piece.</param>
        /// <returns>True when the index names an endpoint with no connection; otherwise false.</returns>
        public bool CanConnectEnd(TrackModel track, int port) =>
            port >= 0 && port < track.links.Length && !track.links[port].HasValue;

        /// <summary>Checks whether the rotated track footprint lies within the board bounds.</summary>
        /// <param name="t">Track piece to check, including every physical route.</param>
        /// <param name="marginMm">Required inset from each board edge, in millimetres.</param>
        /// <returns>True when sampled route points and any track-mounted scenery fit inside the board.</returns>
        public bool Fits(TrackModel t, double marginMm = 16)
        {
            if (!double.IsFinite(t.elevationMm))
                return false;
            if (
                session != null
                && session.scenics.Any(s => s.RailMount?.track == t && !ScenicSnapService.FitsBoard(s, this))
            )
                return false;
            for (int route = 0; route < t.spec.RouteCount; route++)
            {
                double length = t.RouteLength(route);
                int n = Math.Max(1, (int)Math.Ceiling(length / 5));
                for (int i = 0; i <= n; i++)
                {
                    MmPoint p = t.Point(length * i / n, route);
                    if (Math.Abs(p.x) + marginMm > widthMm / 2 || Math.Abs(p.z) + marginMm > depthMm / 2)
                        return false;
                }
            }
            return true;
        }

        /// <summary>Removes all reciprocal endpoint links from the supplied track.</summary>
        /// <param name="t">Track piece whose endpoint links and fitting adjustments are cleared.</param>
        public void Disconnect(TrackModel t)
        {
            var oldStarts = tracks.ToDictionary(rail => rail, rail => rail.JointExtensionLength(0));
            for (int i = 0; i < t.links.Length; i++)
            {
                if (t.links[i].HasValue)
                {
                    TrackEnd e = t.links[i].Value;
                    e.track.links[e.end] = null;
                    e.track.jointAdjustmentsMm[e.end] = 0;
                }
                t.links[i] = null;
                t.jointAdjustmentsMm[i] = 0;
            }
            TrackFitting.ShiftContents(this, oldStarts);
        }

        /// <summary>Checks gauge, scale, and endpoint compatibility for two track pieces.</summary>
        /// <param name="a">First track piece.</param>
        /// <param name="b">Second track piece.</param>
        /// <returns>True when both pieces use the same known scale and track gauge.</returns>
        public static bool Compatible(TrackModel a, TrackModel b)
        {
            var sa = RailwayCatalogue.Scale(a.spec.scaleId);
            var sb = RailwayCatalogue.Scale(b.spec.scaleId);
            return sa != null && sb != null && sa.id == sb.id && Math.Abs(sa.gaugeMm - sb.gaugeMm) < 1e-9;
        }

        // Preview/commit use the same double-precision pose, never a Unity Transform.
        /// <summary>Moves the track to the nearest compatible free endpoint within the capture distance.</summary>
        /// <param name="moving">Track piece whose elevation, yaw, and origin may be adjusted.</param>
        /// <param name="captureMm">Maximum endpoint separation to consider, in millimetres.</param>
        /// <returns>True when a compatible free endpoint pair is found within the capture distance.</returns>
        public bool SnapPose(TrackModel moving, double captureMm = 25) => SnapPose(moving, out _, captureMm);

        /// <summary>Moves the track to the nearest compatible free endpoint within the capture distance.</summary>
        /// <param name="moving">Track piece whose elevation, yaw, and origin may be adjusted.</param>
        /// <param name="distanceMm">Receives the nearest endpoint separation, or
        /// <paramref name="captureMm"/> when no pair is found.</param>
        /// <param name="captureMm">Maximum endpoint separation to consider, in millimetres.</param>
        /// <returns>True when a compatible free endpoint pair is found within the capture distance.</returns>
        internal bool SnapPose(TrackModel moving, out double distanceMm, double captureMm = 25)
        {
            TrackEnd? source = null,
                target = null;
            double best = captureMm;
            foreach (var t in tracks)
            {
                if (t == moving || !Compatible(t, moving))
                    continue;
                for (int a = 0; a < moving.links.Length; a++)
                for (int b = 0; b < t.links.Length; b++)
                {
                    if (!CanConnectEnd(moving, a) || !CanConnectEnd(t, b))
                        continue;
                    var from = moving.End(a);
                    var to = t.End(b);
                    if (Math.Abs(from.Outward3D.y + to.Outward3D.y) > 1e-8)
                        continue;
                    double d = (from.Position3D - to.Position3D).Length;
                    if (d < best)
                    {
                        best = d;
                        source = moving.End(a);
                        target = t.End(b);
                    }
                }
            }
            distanceMm = best;
            if (!source.HasValue)
                return false;
            TrackEnd src = source.Value,
                dst = target.Value;
            moving.elevationMm = dst.Position3D.yMm - moving.LocalEndPoint3(src.end).yMm;
            MmPoint localOut = moving.spec.EndOutward(src.end);
            MmPoint desired = dst.Outward * -1;
            moving.yawRadians = Math.Atan2(desired.x, desired.z) - Math.Atan2(localOut.x, localOut.z);
            moving.origin = dst.Position - moving.LocalEndPoint(src.end).Rotate(moving.yawRadians);
            return true;
        }

        // Independently inspect BOTH ends after final pose, including loop closure.
        /// <summary>Connects every compatible endpoint pair whose authored positions and tangents match.</summary>
        /// <param name="moving">Track Model value supplied as moving.</param>
        /// <returns>Number of newly connected endpoint pairs, including fitted connections.</returns>
        public int ConnectTouching(TrackModel moving)
        {
            int count = 0;
            lastFitting = null;
            for (int a = 0; a < moving.links.Length; a++)
            {
                if (!CanConnectEnd(moving, a))
                    continue;
                foreach (var t in tracks)
                {
                    if (moving == t || !Compatible(moving, t))
                        continue;
                    for (int b = 0; b < t.links.Length; b++)
                    {
                        if (!CanConnectEnd(moving, a) || !CanConnectEnd(t, b))
                            continue;
                        if (!TrackFitting.CanMatchHeight(moving.End(a), t.End(b)))
                            continue;
                        double residual = (moving.End(a).Position - t.End(b).Position).Length;
                        if (residual > 25)
                            continue;
                        if (TrackVector3.Dot(moving.End(a).Outward3D, t.End(b).Outward3D) > -0.99999999)
                            continue;
                        if ((moving.End(a).Position3D - t.End(b).Position3D).Length <= TrackFitting.GeometryToleranceMm)
                        {
                            moving.links[a] = t.End(b);
                            t.links[b] = moving.End(a);
                            if (TrackFitting.Validate(this, out string reason))
                                count++;
                            else
                            {
                                moving.links[a] = null;
                                t.links[b] = null;
                                lastFitting = TrackFitting.TryConnect(this, moving.End(a), t.End(b));
                                if (lastFitting.success)
                                    count++;
                            }
                        }
                        else
                        {
                            var result = TrackFitting.TryConnect(this, moving.End(a), t.End(b));
                            if (lastFitting == null || result.success || !lastFitting.success)
                                lastFitting = result;
                            if (result.success)
                                count++;
                        }
                    }
                    if (moving.links[a].HasValue)
                        break;
                }
            }
            return count;
        }

        /// <summary>Finds the nearest occupiable analytic route position within the search radius.</summary>
        /// <param name="point">Point position in board X/Z millimetres.</param>
        /// <param name="cursor">Receives the nearest traversable route position when one is found.</param>
        /// <param name="maxMm">Maximum horizontal search distance, in millimetres.</param>
        /// <returns>True when a traversable route lies within the search distance; otherwise false.</returns>
        public bool Nearest(MmPoint point, out TrackCursor cursor, double maxMm = 35) =>
            Nearest(new TrackPoint3(point.x, 0, point.z), out cursor, maxMm);

        /// <summary>Finds the nearest occupiable analytic route position within the search radius.</summary>
        /// <param name="point">Point position in world X/Y/Z millimetres.</param>
        /// <param name="cursor">Receives the nearest traversable route position when one is found.</param>
        /// <param name="maxMm">Maximum 3D search distance, in millimetres.</param>
        /// <returns>True when a traversable route lies within the search distance; otherwise false.</returns>
        public bool Nearest(TrackPoint3 point, out TrackCursor cursor, double maxMm = 35) =>
            NearestRoute(point.Ground, point, out cursor, maxMm);

        /// <summary>Finds the closest point on an eligible analytic route within the search distance.</summary>
        /// <param name="ground">World X/Z query position, used when <paramref name="point"/> is null.</param>
        /// <param name="point">Optional world X/Y/Z query position for a 3D nearest-route search.</param>
        /// <param name="cursor">Receives the nearest eligible route cursor when one is found.</param>
        /// <param name="maxMm">Maximum query-to-route distance, in millimetres.</param>
        /// <param name="physicalRoutes">When true, search every physical route, including inactive turnout branches.</param>
        /// <param name="accepts">Optional predicate that limits the search to matching track pieces.</param>
        /// <returns>True when an eligible route lies within <paramref name="maxMm"/>; otherwise false.</returns>
        internal bool NearestRoute(
            MmPoint ground,
            TrackPoint3? point,
            out TrackCursor cursor,
            double maxMm,
            bool physicalRoutes = false,
            Func<TrackModel, bool> accepts = null
        )
        {
            cursor = default;
            double best = maxMm;
            double Distance(TrackPoint3 p) => point.HasValue ? (point.Value - p).Length : (ground - p.Ground).Length;
            foreach (var t in tracks)
            {
                if (accepts != null && !accepts(t))
                    continue;
                for (int route = 0; route < t.spec.RouteCount; route++)
                {
                    if (!physicalRoutes && !t.RouteOpen(route))
                        continue;
                    double length = t.RouteLength(route);
                    // Bracket the closest point, then minimize analytically smooth geometry in doubles.
                    int n = Math.Max(8, (int)(length / 8));
                    int index = 0;
                    double localBest = double.MaxValue;
                    for (int i = 0; i <= n; i++)
                    {
                        double d = Distance(t.WorldPoint3(length * i / n, route));
                        if (d < localBest)
                        {
                            localBest = d;
                            index = i;
                        }
                    }
                    double lo = Math.Max(0, (index - 1) * length / n),
                        hi = Math.Min(length, (index + 1) * length / n);
                    for (int i = 0; i < 40; i++)
                    {
                        double a = lo + (hi - lo) / 3,
                            b = hi - (hi - lo) / 3;
                        if (Distance(t.WorldPoint3(a, route)) < Distance(t.WorldPoint3(b, route)))
                            hi = b;
                        else
                            lo = a;
                    }
                    double s = (lo + hi) / 2,
                        dist = Distance(t.WorldPoint3(s, route));
                    if (localBest <= dist && (index == 0 || index == n))
                    {
                        s = index == 0 ? 0 : length;
                        dist = localBest;
                    }
                    if (dist < best)
                    {
                        best = dist;
                        cursor = new TrackCursor(t, s, 1, route);
                    }
                }
            }
            return cursor.track != null;
        }

        /// <summary>Returns every track piece connected to the supplied track through physical endpoint links.</summary>
        /// <param name="root">Track piece from which to begin following physical endpoint links.</param>
        /// <returns>Every track piece reachable through any linked physical endpoint, including turnout branches.</returns>
        public HashSet<TrackModel> Component(TrackModel root)
        {
            var seen = new HashSet<TrackModel>();
            if (root == null)
                return seen;
            var queue = new Queue<TrackModel>();
            queue.Enqueue(root);
            seen.Add(root);
            while (queue.Count > 0)
            {
                var t = queue.Dequeue();
                foreach (var link in t.links)
                    if (link.HasValue && seen.Add(link.Value.track))
                        queue.Enqueue(link.Value.track);
            }
            return seen;
        }
    }
}
