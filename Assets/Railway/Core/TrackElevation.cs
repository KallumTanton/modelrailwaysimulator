using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    public enum TrackGradeMode { Level, Increase, ShallowIncrease, ShallowDecrease, Decrease }

    public static class TrackElevation
    {
        public const double NormalGrade = 0.03, ShallowGrade = 0.02;
        public const int NormalSleeperInterval = 24, ShallowSleeperInterval = 30;
        public const double MaximumSupportHeightMm = 80, MinimumCrossingHeightMm = 60;
        const double EasingLengthMm = 84;
        internal const double MaximumGradeChangePerMm = NormalGrade / EasingLengthMm;
        const double TrackEnvelopeWidthMm = 36, SampleStepMm = 6, MinimumPierHeightMm = 1;
        internal const double SleeperWidthMm = 31;

        public static double RequestedGrade(TrackGradeMode mode) => mode switch
        {
            TrackGradeMode.Increase => NormalGrade,
            TrackGradeMode.ShallowIncrease => ShallowGrade,
            TrackGradeMode.ShallowDecrease => -ShallowGrade,
            TrackGradeMode.Decrease => -NormalGrade,
            _ => 0
        };

        // Endpoint tangents face out of the existing piece. The outward slope
        // is therefore the incoming slope in the direction of construction.
        internal static string ShapeExtension(TrackModel track, int entryPort, TrackEnd target, TrackGradeMode mode)
        {
            double height = target.Position3D.yMm;
            var direction = target.Outward3D;
            double incoming = direction.y / Math.Sqrt(direction.x * direction.x + direction.z * direction.z);
            track.elevationMm = height;
            if (!track.CanGrade)
                return Math.Abs(incoming) > 1e-10 || Math.Abs(height) > 1e-8
                    ? "This piece needs level track at board height." : null;

            double length = track.spec.LengthMm;
            double maximumChange = length * MaximumGradeChangePerMm;
            double exit = incoming + Math.Clamp(RequestedGrade(mode) - incoming, -maximumChange, maximumChange);
            double rise = length * (incoming + exit) / 2;
            bool reversed = entryPort != 0;
            track.elevationMm = reversed ? height + rise : height;
            track.SupportSleeperInterval = mode switch
            {
                TrackGradeMode.ShallowIncrease or TrackGradeMode.ShallowDecrease => ShallowSleeperInterval,
                TrackGradeMode.Level => target.track.SupportSleeperInterval,
                _ => NormalSleeperInterval
            };
            if (!track.TrySetGrade(reversed ? -rise : rise, reversed ? -exit : incoming, reversed ? -incoming : exit))
                return "The grade could not be calculated.";

            double low = Math.Min(height, height + rise), high = Math.Max(height, height + rise);
            if (incoming * exit < 0)
            {
                double turn = height - length * incoming * incoming / (2 * (exit - incoming));
                low = Math.Min(low, turn);
                high = Math.Max(high, turn);
            }
            if (low < -1e-8) return "Track would dip below the board. Level out earlier or choose a shorter piece.";
            if (high > MaximumSupportHeightMm + 1e-8)
                return "Track would exceed the 80 mm support limit. Level out earlier or use a shallower grade.";
            return null;
        }

        internal static bool IsElevated(TrackModel track)
            => track.GradeProfile != null || Math.Abs(track.elevationMm) > 1e-8;

        internal static double? CrossingClearance(LayoutModel layout, TrackModel proposed)
        {
            bool elevated = IsElevated(proposed);
            bool flex = proposed.spec.Flex != null;
            if (!flex && !elevated && !layout.tracks.Any(t => IsElevated(t) || t.spec.Flex != null)) return null;
            var route = SampleTrack(proposed);
            double minimum = MinimumCrossingHeightMm;
            foreach (var other in layout.tracks)
            {
                bool checkLevel = flex || other.spec.Flex != null;
                if (other == proposed || !checkLevel && !elevated && !IsElevated(other)) continue;
                var joins = proposed.links.Where(link => link?.track == other).Select(link => link.Value.Position3D).ToArray();
                if (!checkLevel && joins.Length != 0) continue;
                var adjacentHeels = checkLevel ? SiblingHeelJoins(proposed, other) : null;
                double reach = Reach(proposed) + Reach(other) + TrackEnvelopeWidthMm;
                if ((proposed.origin - other.origin).Length > reach) continue;
                foreach (var b in SampleTrack(other))
                foreach (var a in route)
                {
                    double vertical = Math.Abs(a.yMm - b.yMm);
                    if (vertical >= minimum || !WithinPlanDistance(a, b, TrackEnvelopeWidthMm)) continue;
                    if (joins.Any(join => WithinPlanDistance(a, join, TrackEnvelopeWidthMm) &&
                        WithinPlanDistance(b, join, TrackEnvelopeWidthMm))) continue;
                    // The two continuations inherit the turnout's own spacing at
                    // its heels. Allow that local transition while sleepers clear.
                    if (adjacentHeels != null && !WithinPlanDistance(a, b, SleeperWidthMm) &&
                        adjacentHeels.Any(heel => WithinPlanDistance(a, heel.proposed, TrackEnvelopeWidthMm) &&
                            WithinPlanDistance(b, heel.other, TrackEnvelopeWidthMm))) continue;
                    minimum = vertical;
                }
            }
            return minimum < MinimumCrossingHeightMm ? minimum : (double?)null;
        }

        static List<(TrackPoint3 proposed, TrackPoint3 other)> SiblingHeelJoins(TrackModel proposed, TrackModel other)
        {
            var heels = new List<(TrackPoint3, TrackPoint3)>();
            foreach (var link in proposed.links)
            {
                if (!link.HasValue || !link.Value.track.spec.IsPoint || link.Value.end == 0) continue;
                var heel = link.Value;
                var sibling = heel.track.links[3 - heel.end];
                if (sibling?.track == other)
                    heels.Add((heel.Position3D, sibling.Value.Position3D));
            }
            return heels;
        }

        internal static TrackPoint3[] SampleTrack(TrackModel track)
        {
            var samples = new List<TrackPoint3>();
            for (int route = 0; route < track.spec.RouteCount; route++)
            {
                double length = track.RouteLength(route);
                int segments = Math.Max(1, (int)Math.Ceiling(length / SampleStepMm));
                for (int i = 0; i <= segments; i++)
                    samples.Add(track.WorldPoint3(length * i / segments, route));
            }
            return samples.ToArray();
        }

        static double Reach(TrackModel track) => track.spec.IsPoint
            ? Math.Max(track.RouteLength(0), track.RouteLength(1))
            : track.RouteLength(0);

        internal static bool WithinPlanDistance(TrackPoint3 a, TrackPoint3 b, double distance)
        {
            double x = a.xMm - b.xMm, z = a.zMm - b.zMm;
            return x * x + z * z < distance * distance;
        }

        public readonly struct Support
        {
            public readonly string trackId;
            public readonly TrackPoint3 top;
            public readonly double yaw;
            internal Support(string trackId, TrackPoint3 top, double yaw) { this.trackId = trackId; this.top = top; this.yaw = yaw; }
        }

        public static List<Support> Supports(LayoutModel layout)
        {
            var result = new List<Support>();
            var raised = layout.tracks.Where(t => (t.CanGrade || t.spec.Flex != null) && IsElevated(t)).ToHashSet();
            if (raised.Count == 0) return result;
            var samples = layout.tracks.ToDictionary(track => track, SampleTrack);
            var reaches = layout.tracks.ToDictionary(track => track, Reach);
            var visited = new HashSet<TrackModel>();
            foreach (var track in layout.tracks)
            {
                if (!raised.Contains(track)) continue;
                for (int port = 0; port < 2; port++)
                {
                    var next = track.links[port];
                    if (!next.HasValue || !raised.Contains(next.Value.track)) Walk(track, port);
                }
            }
            // Closed runs have no free entry. Start at the first saved piece.
            foreach (var track in layout.tracks)
                if (raised.Contains(track)) Walk(track, 0);
            return result;

            void Walk(TrackModel track, int entry)
            {
                int station = 0, lastPlaced = -1, lastSafe = -1, interval = ShallowSleeperInterval;
                Support safe = default;
                while (raised.Contains(track) && visited.Add(track))
                {
                    interval = Math.Min(interval, track.SupportSleeperInterval);
                    int count = track.spec.SleeperIntervals;
                    var obstacles = layout.tracks.Where(other => other != track && !track.links.Any(link => link?.track == other) &&
                        (track.origin - other.origin).Length <= reaches[track] + reaches[other] + 30)
                        .Select(other => samples[other]).ToArray();
                    for (int i = station == 0 ? 0 : 1; i <= count; i++, station++)
                    {
                        double along = track.spec.LengthMm * (entry == 0 ? i : count - i) / count;
                        var point = track.LocalBodyPoint3(along).RotateYaw(track.yawRadians);
                        var top = new TrackPoint3(track.origin.x + point.xMm, track.elevationMm + point.yMm, track.origin.z + point.zMm);
                        if (top.yMm >= MinimumPierHeightMm && top.yMm <= MaximumSupportHeightMm + 1e-8 && SafePier(obstacles, top))
                        {
                            var tangent = track.LocalBodyTangent3(along).RotateYaw(track.yawRadians);
                            safe = new Support(track.id, top, Math.Atan2(tangent.x, tangent.z));
                            lastSafe = station;
                        }
                        if (lastSafe > lastPlaced && (lastPlaced < 0 || station - lastPlaced >= interval))
                            AddSupport(track.SupportSleeperInterval);
                    }
                    var link = track.links[1 - entry];
                    if (!link.HasValue) break;
                    track = link.Value.track;
                    entry = link.Value.end;
                }
                if (lastSafe > lastPlaced) AddSupport(interval);

                void AddSupport(int nextInterval)
                {
                    if (!result.Any(pier => (pier.top - safe.top).Length < 1e-8)) result.Add(safe);
                    lastPlaced = lastSafe;
                    interval = nextInterval;
                }
            }

            static bool SafePier(TrackPoint3[][] obstacles, TrackPoint3 top)
            {
                foreach (var route in obstacles)
                foreach (var point in route)
                    if (point.yMm + 2 < top.yMm && WithinPlanDistance(point, top, 30)) return false;
                return true;
            }
        }
    }
}
