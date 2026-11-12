using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    [Serializable]
    public sealed class TrackFittingProfile
    {
        public string id = "prototype-joint-v1";
        public double longitudinalAdjustmentPerJointMm = 0.25;
        public double maximumCircuitAdjustmentMm = 2;
        public bool eligible = true;
        public TrackFittingProfile Copy() => (TrackFittingProfile)MemberwiseClone();
        public bool Valid => !string.IsNullOrWhiteSpace(id) && double.IsFinite(longitudinalAdjustmentPerJointMm) &&
            longitudinalAdjustmentPerJointMm >= 0 && double.IsFinite(maximumCircuitAdjustmentMm) && maximumCircuitAdjustmentMm >= 0;
    }

    // Assignment precedence is instance, component definition, catalogue, track system, default.
    // Physical millimetres: scale ratios and rail gauges never participate in fitting arithmetic.
    public sealed class TrackFittingSettings
    {
        public TrackFittingProfile defaultProfile = new TrackFittingProfile();
        public readonly Dictionary<string, TrackFittingProfile> trackSystems = new Dictionary<string, TrackFittingProfile>();
        public readonly Dictionary<string, TrackFittingProfile> catalogues = new Dictionary<string, TrackFittingProfile>();
        public readonly Dictionary<string, TrackFittingProfile> components = new Dictionary<string, TrackFittingProfile>();
        public TrackFittingProfile Resolve(TrackModel track)
        {
            if (track.fittingOverride != null) return track.fittingOverride;
            if (components.TryGetValue(track.spec.id, out var profile)) return profile;
            if (catalogues.TryGetValue(track.spec.catalogueId, out profile)) return profile;
            if (trackSystems.TryGetValue(track.spec.trackSystemId, out profile)) return profile;
            return defaultProfile;
        }
    }

    public sealed class TrackFittingResult
    {
        public bool success, adjusted;
        public double totalAdjustmentMm;
        public string message;
    }

    public static class TrackFitting
    {
        public const double GeometryToleranceMm = 1e-8;
        const double SolveTolerance = 1e-10;
        sealed class Joint
        {
            public TrackEnd a, b;
            public int index;
            public double limit, gap;
            public MmPoint Direction => a.Outward;
            public MmPoint Delta => a.track.spec.EndPoint(a.end).Rotate(a.track.yawRadians) - b.track.spec.EndPoint(b.end).Rotate(b.track.yawRadians);
            public TrackModel Other(TrackModel t) => t == a.track ? b.track : a.track;
            public int Sign(TrackModel t) => t == a.track ? 1 : -1;
        }
        sealed class Constraint
        {
            public double[] a;
            public double b, norm, correction;
            public bool upper;
            public Constraint(double[] a, double b, bool upper = false)
            { this.a = a; this.b = b; this.upper = upper; norm = a.Sum(v => v * v); }
            public double Error(double[] x)
            { double d = -b; for (int i = 0; i < a.Length; i++) d += a[i] * x[i]; return upper ? Math.Max(0, d) : Math.Abs(d); }
            public void Project(double[] x)
            {
                if (norm < 1e-24) return;
                double d = -b;
                for (int i = 0; i < x.Length; i++) { x[i] += correction * a[i]; d += a[i] * x[i]; }
                double step = upper ? Math.Max(0, d / norm) : d / norm;
                for (int i = 0; i < x.Length; i++) x[i] -= step * a[i];
                correction = step;
            }
        }
        static TrackFittingResult Failure(string reason) => new TrackFittingResult { message = "Track not connected: " + reason };
        static string Key(TrackEnd end) => end.track.id + ":" + end.end;
        static bool AngularMatch(TrackEnd a, TrackEnd b) => (a.Outward3D + b.Outward3D).Length <= 1e-8;

        // Transactional: construct and verify a proposal before changing a pose, link or adjustment.
        public static TrackFittingResult TryConnect(LayoutModel layout, TrackEnd a, TrackEnd b)
        {
            if (a.track == b.track || !layout.CanConnectEnd(a.track,a.end) || !layout.CanConnectEnd(b.track,b.end))
                return Failure("endpoint is already connected.");
            if (Math.Abs(a.Position3D.yMm-b.Position3D.yMm)>GeometryToleranceMm)
                return Failure("endpoint elevations differ; longitudinal fitting cannot change height.");
            if (!AngularMatch(a, b)) return Failure("endpoint directions differ; longitudinal fitting cannot rotate track.");
            var component = layout.Component(a.track); component.UnionWith(layout.Component(b.track));
            if (component.Any(t => t.GradeProfile != null))
                return Failure("graded circuits require exact placement. The current fitting solver only moves level track.");
            var nodes = component.OrderBy(t => t.id, StringComparer.Ordinal).ToList();
            var joints = new List<Joint>();
            foreach (var t in nodes) for (int e = 0; e < t.links.Length; e++)
            {
                var link = t.links[e];
                if (link.HasValue && string.CompareOrdinal(Key(t.End(e)), Key(link.Value)) < 0)
                    joints.Add(new Joint { a = t.End(e), b = link.Value, gap = t.jointAdjustmentsMm[e] });
            }
            joints.Add(new Joint { a = a, b = b });
            joints = joints.OrderBy(j => Key(j.a), StringComparer.Ordinal).ThenBy(j => Key(j.b), StringComparer.Ordinal).ToList();
            double budget = double.PositiveInfinity;
            foreach (var t in nodes)
            {
                var p = layout.fitting.Resolve(t);
                if (p == null || !p.Valid) return Failure("invalid fitting profile.");
                budget = Math.Min(budget, p.maximumCircuitAdjustmentMm);
            }
            for (int i = 0; i < joints.Count; i++)
            {
                var j = joints[i]; j.index = i;
                if (!AngularMatch(j.a, j.b)) return Failure("a joint has an angular mismatch.");
                var pa = layout.fitting.Resolve(j.a.track); var pb = layout.fitting.Resolve(j.b.track);
                j.limit = pa.eligible && pb.eligible ? Math.Min(pa.longitudinalAdjustmentPerJointMm, pb.longitudinalAdjustmentPerJointMm) : 0;
            }
            var tree = nodes.ToDictionary(t => t, t => new List<Joint>());
            var parent = nodes.ToDictionary(t => t, t => t);
            TrackModel Root(TrackModel t) { while (parent[t] != t) t = parent[t]; return t; }
            var constraints = new List<Constraint>();
            foreach (var j in joints)
            {
                var ra = Root(j.a.track); var rb = Root(j.b.track);
                if (ra != rb) { parent[ra] = rb; tree[j.a.track].Add(j); tree[j.b.track].Add(j); continue; }
                // Fundamental cycles constrain every loop, including shared edges and all point ports.
                var previous = new Dictionary<TrackModel, (TrackModel node, Joint joint)>();
                var queue = new Queue<TrackModel>(); queue.Enqueue(j.b.track); previous[j.b.track] = default;
                while (queue.Count > 0 && !previous.ContainsKey(j.a.track))
                {
                    var t = queue.Dequeue();
                    foreach (var edge in tree[t]) { var next = edge.Other(t); if (previous.ContainsKey(next)) continue; previous[next] = (t, edge); queue.Enqueue(next); }
                }
                if ((long)(constraints.Count + 2) * joints.Count > 4000000) return Failure("Circuit is too complex for the fitting solver.");
                var cx = new double[joints.Count]; var cz = new double[joints.Count]; MmPoint sum = j.Delta;
                cx[j.index] = j.Direction.x; cz[j.index] = j.Direction.z;
                var at = j.a.track;
                while (at != j.b.track)
                {
                    var p = previous[at]; int sign = p.joint.Sign(p.node);
                    sum += p.joint.Delta * sign;
                    cx[p.joint.index] += p.joint.Direction.x * sign; cz[p.joint.index] += p.joint.Direction.z * sign; at = p.node;
                }
                constraints.Add(new Constraint(cx, -sum.x)); constraints.Add(new Constraint(cz, -sum.z));
            }
            if ((long)constraints.Count * joints.Count > 4000000) return Failure("circuit is too complex for the fitting solver.");
            constraints.Add(new Constraint(Enumerable.Repeat(1.0, joints.Count).ToArray(), budget, true));
            var values = joints.Select(j => j.gap).ToArray(); var boxCorrection = new double[values.Length];
            bool solved = false;
            // Dykstra projections: a deterministic feasible solution of linear closure and circuit bounds.
            for (int iteration = 0; iteration < 20000; iteration++)
            {
                foreach (var c in constraints) c.Project(values);
                for (int i = 0; i < values.Length; i++)
                { double v = values[i] + boxCorrection[i]; values[i] = Math.Clamp(v, 0, joints[i].limit); boxCorrection[i] = v - values[i]; }
                if (constraints.All(c => c.Error(values) <= SolveTolerance)) { solved = true; break; }
            }
            if (!solved) return Failure("closure exceeds the joint/circuit limits, or cannot be achieved using longitudinal joint adjustment.");
            var poses = new Dictionary<TrackModel, MmPoint> { [b.track] = b.track.origin };
            var work = new Queue<TrackModel>(); work.Enqueue(b.track);
            while (work.Count > 0)
            {
                var t = work.Dequeue();
                foreach (var j in tree[t])
                {
                    var next = j.Other(t); if (poses.ContainsKey(next)) continue;
                    poses[next] = poses[t] + (j.Delta + j.Direction * values[j.index]) * j.Sign(t); work.Enqueue(next);
                }
            }
            foreach (var j in joints)
                if ((poses[j.b.track] - poses[j.a.track] - j.Delta - j.Direction * values[j.index]).Length > GeometryToleranceMm)
                    return Failure("no precise closure was found.");
            foreach (var t in nodes)
            {
                var probe = new TrackModel(t.spec, poses[t], t.yawRadians) { elevationMm=t.elevationMm };
                foreach (var j in joints) { if (j.a.track == t) probe.jointAdjustmentsMm[j.a.end] = values[j.index]; if (j.b.track == t) probe.jointAdjustmentsMm[j.b.end] = values[j.index]; }
                if (!layout.Fits(probe)) return Failure("fitting would move track outside the board.");
            }
            var oldStock = layout.session?.Stock.ToDictionary(stock => stock, stock => stock.cursor);
            var oldRamps = layout.session?.ramps.ToDictionary(ramp => ramp, ramp => ramp.cursor);
            var oldMounts = layout.session?.scenics.Where(s => s.RailMount.HasValue).ToDictionary(s => s,s => s.RailMount);
            var oldPoses = nodes.ToDictionary(t => t, t => t.origin);
            var oldGaps = nodes.ToDictionary(t => t, t => (double[])t.jointAdjustmentsMm.Clone());
            var oldStarts = nodes.ToDictionary(t => t, t => t.jointAdjustmentsMm[0] / 2);
            foreach (var t in nodes) t.origin = poses[t];
            foreach (var j in joints) { j.a.track.jointAdjustmentsMm[j.a.end] = values[j.index]; j.b.track.jointAdjustmentsMm[j.b.end] = values[j.index]; }
            a.track.links[a.end] = b; b.track.links[b.end] = a;
            ShiftContents(layout, oldStarts);
            var session = layout.session;
            if (session != null && (session.Stock.Any(s => s.placed && (s.cursor.track == null || !double.IsFinite(s.cursor.distanceMm) || s.cursor.distanceMm < 0 || s.cursor.distanceMm > s.cursor.LengthMm || !s.CanOccupy(s.cursor))) || session.ramps.Any(r => !r.Fits(r.cursor)) || session.couplings.Any(c => !CouplingSystem.Touching(c.a, c.endA, c.b, c.endB)) ||
                session.scenics.Any(s => s.RailMount.HasValue && !ScenicSnapService.FitsBoard(s,layout))))
            {

                foreach (var t in nodes) { t.origin = oldPoses[t]; Array.Copy(oldGaps[t], t.jointAdjustmentsMm, t.links.Length); }
                a.track.links[a.end] = null; b.track.links[b.end] = null;
                foreach (var entry in oldStock) entry.Key.cursor = entry.Value;
                foreach (var entry in oldRamps) entry.Key.cursor = entry.Value;
                foreach (var entry in oldMounts) entry.Key.RailMount = entry.Value;
                return Failure("fitting would invalidate rolling stock, a coupling, a ramp or a track accessory.");
            }
            double total = values.Sum();
            return new TrackFittingResult { success = true, adjusted = total > GeometryToleranceMm, totalAdjustmentMm = total,
                message = total > GeometryToleranceMm ? "Track fitted: " + total.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " mm distributed across the circuit." : "Track connected exactly." };
        }

        internal static void ShiftContents(LayoutModel layout, Dictionary<TrackModel, double> oldStarts)
        {
            if (layout.session == null) return;
            TrackCursor Shift(TrackCursor cursor)
            {
                if (cursor.track != null && oldStarts.TryGetValue(cursor.track, out double old)) cursor.distanceMm += cursor.track.JointExtensionLength(0) - old;
                return cursor;
            }
            foreach (var stock in layout.session.Stock) if (stock.placed) stock.cursor = Shift(stock.cursor);
            foreach (var ramp in layout.session.ramps) ramp.cursor = Shift(ramp.cursor);
            foreach (var scenic in layout.session.scenics)
                if (scenic.RailMount is TrackCursor at)
                {
                    at = Shift(at);
                    at.distanceMm = Math.Clamp(at.distanceMm,0,at.LengthMm);
                    scenic.RailMount = at;
                }
        }

        public static bool Validate(LayoutModel layout, out string error)
        {
            error = null; var seen = new HashSet<TrackModel>();
            foreach (var root in layout.tracks)
            {
                if (seen.Contains(root)) continue;
                var circuit = layout.Component(root); seen.UnionWith(circuit); double total = 0, budget = double.PositiveInfinity;
                foreach (var t in circuit)
                {
                    var p = layout.fitting.Resolve(t);
                    if (p == null || !p.Valid) { error = "Invalid fitting profile."; return false; }
                    budget = Math.Min(budget, p.maximumCircuitAdjustmentMm);
                    for (int e = 0; e < t.links.Length; e++)
                    {
                        double gap = t.jointAdjustmentsMm[e]; var link = t.links[e];
                        if (!double.IsFinite(gap) || gap < 0 || gap > (p.eligible ? p.longitudinalAdjustmentPerJointMm : 0) || (!link.HasValue && gap != 0))
                        { error = "Invalid longitudinal joint adjustment."; return false; }
                        if (!link.HasValue) continue;
                        var other = link.Value;
                        var back = other.track.links[other.end];
                        if (!back.HasValue || back.Value.track != t || back.Value.end != e) { error = "Non-reciprocal fitting topology."; return false; }
                        if (gap != other.track.jointAdjustmentsMm[other.end] || !AngularMatch(t.End(e), other) || (t.End(e).Position3D - other.Position3D).Length > GeometryToleranceMm)
                        { error = "Fitted joint is not reciprocal or geometrically closed."; return false; }
                        total += gap / 2;
                    }
                }
                if (total > budget + SolveTolerance) { error = "Accumulated circuit fitting exceeds its profile limit."; return false; }
            }
            return true;
        }
    }
}
