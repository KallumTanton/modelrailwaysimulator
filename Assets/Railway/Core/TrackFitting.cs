using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    /// <summary>Defines the allowed adjustment at each joint and across a connected circuit.</summary>
    [Serializable]
    public sealed class TrackFittingProfile
    {
        /// <summary>Stable fitting-profile identifier.</summary>
        public string id = "prototype-joint-v1";

        /// <summary>Default maximum adjustment at one eligible joint, in millimetres.</summary>
        public const double DefaultJointLimitMm = 1;

        /// <summary>Default maximum combined adjustment for one connected circuit, in millimetres.</summary>
        public const double DefaultCircuitLimitMm = 10;

        /// <summary>Maximum longitudinal adjustment allowed at one eligible joint, in millimetres.</summary>
        public double longitudinalAdjustmentPerJointMm = DefaultJointLimitMm;

        /// <summary>Maximum combined adjustment allowed across one connected circuit, in millimetres.</summary>
        public double maximumCircuitAdjustmentMm = DefaultCircuitLimitMm;

        /// <summary>Whether physical joins using this profile may be adjusted.</summary>
        public bool eligible = true;

        /// <summary>Creates a shallow copy of this fitting profile.</summary>
        /// <returns>A shallow copy with the same identifier, eligibility, and joint and circuit limits.</returns>
        public TrackFittingProfile Copy() => (TrackFittingProfile)MemberwiseClone();

        /// <summary>Gets whether the profile has a nonblank ID and finite nonnegative limits.</summary>
        /// <value>True when the profile has a nonblank ID and finite nonnegative limits; otherwise false.</value>
        public bool Valid =>
            !string.IsNullOrWhiteSpace(id)
            && double.IsFinite(longitudinalAdjustmentPerJointMm)
            && longitudinalAdjustmentPerJointMm >= 0
            && double.IsFinite(maximumCircuitAdjustmentMm)
            && maximumCircuitAdjustmentMm >= 0;
    }

    // Assignment precedence is instance, component definition, catalogue, track system, default.
    // Physical millimetres: scale ratios and rail gauges never participate in fitting arithmetic.
    /// <summary>Selects fitting profiles by component, catalogue, track system, and default.</summary>
    public sealed class TrackFittingSettings
    {
        /// <summary>Profile used when no more specific fitting override matches.</summary>
        public TrackFittingProfile defaultProfile = new TrackFittingProfile();

        /// <summary>Overrides keyed by stable track-system ID.</summary>
        public readonly Dictionary<string, TrackFittingProfile> trackSystems =
            new Dictionary<string, TrackFittingProfile>();

        /// <summary>Overrides keyed by catalogue ID.</summary>
        public readonly Dictionary<string, TrackFittingProfile> catalogues =
            new Dictionary<string, TrackFittingProfile>();

        /// <summary>Overrides keyed by track-definition ID.</summary>
        public readonly Dictionary<string, TrackFittingProfile> components =
            new Dictionary<string, TrackFittingProfile>();

        /// <summary>Selects the highest-priority fitting profile assigned to a track.</summary>
        /// <param name="track">Track piece whose most specific fitting profile is selected.</param>
        /// <returns>The instance, component, catalogue, system, or default profile in precedence order.</returns>
        public TrackFittingProfile Resolve(TrackModel track)
        {
            if (track.fittingOverride != null)
                return track.fittingOverride;
            if (components.TryGetValue(track.spec.id, out var profile))
                return profile;
            if (catalogues.TryGetValue(track.spec.catalogueId, out profile))
                return profile;
            if (trackSystems.TryGetValue(track.spec.trackSystemId, out profile))
                return profile;
            return defaultProfile;
        }
    }

    /// <summary>Reports fit success, geometry changes, total adjustment, and any result message.</summary>
    public sealed class TrackFittingResult
    {
        /// <summary>Fit flags: success accepts the join; adjusted reports whether nonzero fitting was applied.</summary>
        public bool success,
            adjusted;

        /// <summary>Total longitudinal adjustment applied across the connected circuit, in millimetres.</summary>
        public double totalAdjustmentMm;

        /// <summary>User-facing result or validation message.</summary>
        public string message;
    }

    /// <summary>Calculates shared joint adjustments for connected physical track.</summary>
    public static class TrackFitting
    {
        /// <summary>Maximum endpoint separation accepted as geometrically closed, in millimetres.</summary>
        public const double GeometryToleranceMm = 1e-8;

        /// <summary>Solve Tolerance for this track Fitting.</summary>
        const double SolveTolerance = 1e-10;

        /// <summary>One physical endpoint join or a rigid translation constraint.</summary>
        sealed class Joint
        {
            /// <summary>Physical endpoints joined by this constraint.</summary>
            public TrackEnd a,
                b;

            /// <summary>Index of this joint's adjustment in the solver vector.</summary>
            public int index;

            /// <summary>Maximum permitted adjustment and current adjustment, in millimetres.</summary>
            public double limit,
                gap;

            /// <summary>Minimum gap required to meet existing endpoint heights and grades, when one is required.</summary>
            public double? fixedGap;

            /// <summary>Fixed translation between rigidly linked track bodies, such as crossing rails.</summary>
            public MmPoint? rigidOffset;

            /// <summary>Gets the unit horizontal direction in which a positive joint adjustment moves endpoint A.</summary>
            /// <value>Endpoint A's outward direction, or zero for a rigid translation constraint.</value>
            public MmPoint Direction => rigidOffset.HasValue ? default : a.Outward;

            /// <summary>Gets the current endpoint displacement or fixed rigid offset.</summary>
            /// <value>World X/Z displacement in millimetres.</value>
            public MmPoint Delta =>
                rigidOffset
                ?? (
                    a.track.spec.EndPoint(a.end).Rotate(a.track.yawRadians)
                    - b.track.spec.EndPoint(b.end).Rotate(b.track.yawRadians)
                );

            /// <summary>Returns the track on the opposite side of this joint.</summary>
            /// <param name="t">Track piece at either endpoint of the joint.</param>
            /// <returns>The other endpoint's track piece.</returns>
            public TrackModel Other(TrackModel t) => t == a.track ? b.track : a.track;

            /// <summary>Returns sign from joint.</summary>
            /// <param name="t">Track piece at either endpoint of the joint.</param>
            /// <returns>+1 for endpoint A or -1 for endpoint B.</returns>
            public int Sign(TrackModel t) => t == a.track ? 1 : -1;
        }

        /// <summary>One linear equality or upper-bound constraint used by the fitting solver.</summary>
        sealed class Constraint
        {
            /// <summary>Coefficients applied to the joint-adjustment vector.</summary>
            public double[] a;

            /// <summary>Constraint bound, squared coefficient norm, and Dykstra projection correction.</summary>
            public double b,
                norm,
                correction;

            /// <summary>True for an inequality of the form coefficient sum ≤ bound; false for equality.</summary>
            public bool upper;

            /// <summary>Creates a linear equality or upper-bound constraint.</summary>
            /// <param name="a">Coefficients for the joint-adjustment variables.</param>
            /// <param name="b">Required equality value or maximum permitted value.</param>
            /// <param name="upper">True for an upper-bound inequality; false for an equality.</param>
            public Constraint(double[] a, double b, bool upper = false)
            {
                this.a = a;
                this.b = b;
                this.upper = upper;
                norm = a.Sum(v => v * v);
            }

            /// <summary>Measures the absolute equality residual or positive inequality violation.</summary>
            /// <param name="x">Current joint-adjustment vector.</param>
            /// <returns>Constraint error; zero means the constraint is satisfied.</returns>
            public double Error(double[] x)
            {
                double d = -b;
                for (int i = 0; i < a.Length; i++)
                    d += a[i] * x[i];
                return upper ? Math.Max(0, d) : Math.Abs(d);
            }

            /// <summary>Projects a joint-adjustment vector onto this constraint.</summary>
            /// <param name="x">Joint-adjustment vector, updated in place.</param>
            public void Project(double[] x)
            {
                if (norm < 1e-24)
                    return;
                double d = -b;
                for (int i = 0; i < x.Length; i++)
                {
                    x[i] += correction * a[i];
                    d += a[i] * x[i];
                }
                double step = upper ? Math.Max(0, d / norm) : d / norm;
                for (int i = 0; i < x.Length; i++)
                    x[i] -= step * a[i];
                correction = step;
            }
        }

        /// <summary>Finds a bounded adjustment vector that satisfies every linear closure and circuit-budget constraint.</summary>
        /// <param name="constraints">Endpoint-closure equalities and circuit-budget inequalities.</param>
        /// <param name="values">Initial adjustment vector, replaced by the solved values.</param>
        /// <param name="minimums">Minimum adjustment allowed for each joint variable.</param>
        /// <param name="limits">Maximum adjustment allowed for each joint variable.</param>
        /// <returns>True when all constraints converge within solver tolerance; otherwise false.</returns>
        static bool Solve(List<Constraint> constraints, double[] values, double[] minimums, double[] limits)
        {
            foreach (var constraint in constraints)
                constraint.correction = 0;
            var boxCorrection = new double[values.Length];
            for (int iteration = 0; iteration < 20000; iteration++)
            {
                foreach (var constraint in constraints)
                    constraint.Project(values);
                for (int i = 0; i < values.Length; i++)
                {
                    double v = values[i] + boxCorrection[i];
                    values[i] = Math.Clamp(v, minimums[i], limits[i]);
                    boxCorrection[i] = v - values[i];
                }
                if (constraints.All(c => c.Error(values) <= SolveTolerance))
                    return true;
            }
            return false;
        }

        // Keep nonzero gaps from being reported as zero, and round upward so the displayed setting can fit.
        /// <summary>Formats the required adjustment or clearance as a full-precision millimetre message.</summary>
        /// <param name="amount">Required nonnegative adjustment, in millimetres.</param>
        /// <returns>Conservative millimetre text rounded upward to 0.001 mm.</returns>
        internal static string RequiredMm(double amount) =>
            (Math.Ceiling(Math.Max(0, amount - SolveTolerance) * 1000) / 1000).ToString(
                "0.###",
                System.Globalization.CultureInfo.InvariantCulture
            );

        /// <summary>Creates an unsuccessful result with a user-facing connection failure message.</summary>
        /// <param name="reason">Reason the track endpoints could not be connected.</param>
        /// <returns>A result with success false and the supplied reason prefixed with a connection status.</returns>
        static TrackFittingResult Failure(string reason) =>
            new TrackFittingResult { message = "Track not connected: " + reason };

        /// <summary>Builds the endpoint key from the stable track ID and physical endpoint index.</summary>
        /// <param name="end">End point of the segment or route.</param>
        /// <returns>Endpoint key composed from the stable track ID and physical endpoint index.</returns>
        static string Key(TrackEnd end) => end.track.id + ":" + end.end;

        /// <summary>Checks whether two endpoint outward tangents are opposite in 3D.</summary>
        /// <param name="a">First physical endpoint.</param>
        /// <param name="b">Second physical endpoint.</param>
        /// <returns>True when the endpoint directions align for a join within geometric tolerance.</returns>
        static bool AngularMatch(TrackEnd a, TrackEnd b) => (a.Outward3D + b.Outward3D).Length <= 1e-8;

        /// <summary>Checks whether the two endpoint elevations and grades can join continuously.</summary>
        /// <param name="a">First physical endpoint.</param>
        /// <param name="b">Second physical endpoint.</param>
        /// <returns>True when the heights already meet or an aligned graded joint can close vertically.</returns>
        internal static bool CanMatchHeight(TrackEnd a, TrackEnd b)
        {
            if (Math.Abs(a.Position3D.yMm - b.Position3D.yMm) <= GeometryToleranceMm)
                return true;
            return AngularMatch(a, b) && TryHeightGap(a, b, out double? gap) && gap.HasValue;
        }

        /// <summary>Calculates the nonnegative longitudinal gap required for two endpoints to meet at their existing grades.</summary>
        /// <param name="a">First physical endpoint and grade direction.</param>
        /// <param name="b">Second physical endpoint whose height must be reached.</param>
        /// <param name="gap">Receives the required millimetre gap, or null when no graded extension is needed.</param>
        /// <returns>True when the height difference can be resolved along the existing grade.</returns>
        static bool TryHeightGap(TrackEnd a, TrackEnd b, out double? gap)
        {
            gap = null;
            double NominalHeight(TrackEnd end) =>
                end.track.elevationMm + (end.end == 0 ? 0 : end.track.GradeProfile?.RiseMm ?? 0);
            double difference = NominalHeight(b) - NominalHeight(a);
            var tangent = a.Outward3D;
            double slope = tangent.y / Math.Sqrt(tangent.x * tangent.x + tangent.z * tangent.z);
            if (slope == 0)
                return Math.Abs(difference) <= GeometryToleranceMm;
            double required = difference / slope;
            if (!double.IsFinite(required) || required < -GeometryToleranceMm)
                return false;
            gap = Math.Max(0, required);
            return true;
        }

        // Transactional: construct and verify a proposal before changing a pose, link or adjustment.
        /// <summary>Attempts to connect two physical endpoints while respecting fitting limits and clearance.</summary>
        /// <param name="layout">Layout whose topology and fitting profiles are updated on success.</param>
        /// <param name="a">First free physical endpoint.</param>
        /// <param name="b">Second free physical endpoint.</param>
        /// <returns>Success state, total adjustment, and a result message; failure leaves layout geometry and links unchanged.</returns>
        public static TrackFittingResult TryConnect(LayoutModel layout, TrackEnd a, TrackEnd b)
        {
            if (a.track == b.track || !layout.CanConnectEnd(a.track, a.end) || !layout.CanConnectEnd(b.track, b.end))
                return Failure("endpoint is already connected.");
            if (!AngularMatch(a, b))
                return Failure("endpoint directions differ; longitudinal fitting cannot rotate track.");
            if (!TryHeightGap(a, b, out _))
                return Failure("the endpoint heights cannot meet along the existing slope.");
            if (
                layout.session != null
                && LevelCrossing.OwnsRail(layout.session, a.track)
                && !LevelCrossing.OwnsRail(layout.session, b.track)
            )
                (a, b) = (b, a);
            var component = layout.Component(a.track);
            component.UnionWith(layout.Component(b.track));
            var nodesSet = new HashSet<TrackModel>(component);
            var crossings =
                layout.session?.scenics.Where(s => s.CrossingOwnsTracks && s.CrossingCompanion != null).ToArray()
                ?? Array.Empty<ScenicModel>();
            int previousCount;
            do
            {
                previousCount = nodesSet.Count;
                foreach (var crossing in crossings)
                {
                    var first = crossing.RailMount.Value.track;
                    var second = crossing.CrossingCompanion;
                    if (nodesSet.Contains(first) && !nodesSet.Contains(second))
                        nodesSet.UnionWith(layout.Component(second));
                    if (nodesSet.Contains(second) && !nodesSet.Contains(first))
                        nodesSet.UnionWith(layout.Component(first));
                }
            } while (nodesSet.Count != previousCount);
            var nodes = nodesSet.OrderBy(t => t.id, StringComparer.Ordinal).ToList();
            var joints = new List<Joint>();
            foreach (var t in nodes)
                for (int e = 0; e < t.links.Length; e++)
                {
                    var link = t.links[e];
                    if (link.HasValue && string.CompareOrdinal(Key(t.End(e)), Key(link.Value)) < 0)
                        joints.Add(
                            new Joint
                            {
                                a = t.End(e),
                                b = link.Value,
                                gap = t.jointAdjustmentsMm[e],
                            }
                        );
                }
            joints.Add(new Joint { a = a, b = b });
            joints = joints
                .OrderBy(j => Key(j.a), StringComparer.Ordinal)
                .ThenBy(j => Key(j.b), StringComparer.Ordinal)
                .ToList();
            // Rigid links constrain translation only. They never become rail links or consume fitting allowance.
            int physicalJointCount = joints.Count;
            foreach (var crossing in crossings)
            {
                var first = crossing.RailMount.Value.track;
                var second = crossing.CrossingCompanion;
                if (nodesSet.Contains(first))
                    joints.Add(
                        new Joint
                        {
                            a = first.End(0),
                            b = second.End(0),
                            rigidOffset = second.origin - first.origin,
                        }
                    );
            }
            var profiles = new Dictionary<TrackModel, TrackFittingProfile>();
            foreach (var t in nodes)
            {
                var p = layout.fitting.Resolve(t);
                if (p == null || !p.Valid)
                    return Failure("invalid fitting profile.");
                profiles.Add(t, p);
            }
            for (int i = 0; i < joints.Count; i++)
            {
                var j = joints[i];
                j.index = i;
                if (j.rigidOffset.HasValue)
                    continue;
                if (!AngularMatch(j.a, j.b))
                    return Failure("a joint has an angular mismatch.");
                // Keep already connected sloping joints at their saved gap. This avoids
                // recalculating a length from the subtraction of nearly equal elevations.
                if (j.a.track.links[j.a.end].HasValue)
                {
                    if (j.a.Outward3D.y != 0 || j.b.Outward3D.y != 0)
                        j.fixedGap = j.gap;
                }
                else if (!TryHeightGap(j.a, j.b, out j.fixedGap))
                    return Failure("a joint cannot meet at its existing height and slope.");
                var pa = profiles[j.a.track];
                var pb = profiles[j.b.track];
                j.limit =
                    pa.eligible && pb.eligible
                        ? Math.Min(pa.longitudinalAdjustmentPerJointMm, pb.longitudinalAdjustmentPerJointMm)
                        : 0;
            }
            var tree = nodes.ToDictionary(t => t, t => new List<Joint>());
            var parent = nodes.ToDictionary(t => t, t => t);
            TrackModel Root(TrackModel t)
            {
                while (parent[t] != t)
                    t = parent[t];
                return t;
            }
            var constraints = new List<Constraint>();
            foreach (var j in joints)
            {
                var ra = Root(j.a.track);
                var rb = Root(j.b.track);
                if (ra != rb)
                {
                    parent[ra] = rb;
                    tree[j.a.track].Add(j);
                    tree[j.b.track].Add(j);
                    continue;
                }
                // Fundamental cycles constrain every loop, including shared edges and all point ports.
                var previous = new Dictionary<TrackModel, (TrackModel node, Joint joint)>();
                var queue = new Queue<TrackModel>();
                queue.Enqueue(j.b.track);
                previous[j.b.track] = default;
                while (queue.Count > 0 && !previous.ContainsKey(j.a.track))
                {
                    var t = queue.Dequeue();
                    foreach (var edge in tree[t])
                    {
                        var next = edge.Other(t);
                        if (previous.ContainsKey(next))
                            continue;
                        previous[next] = (t, edge);
                        queue.Enqueue(next);
                    }
                }
                if ((long)(constraints.Count + 2) * joints.Count > 4000000)
                    return Failure("Circuit is too complex for the fitting solver.");
                var cx = new double[joints.Count];
                var cz = new double[joints.Count];
                MmPoint sum = j.Delta;
                cx[j.index] = j.Direction.x;
                cz[j.index] = j.Direction.z;
                var at = j.a.track;
                while (at != j.b.track)
                {
                    var p = previous[at];
                    int sign = p.joint.Sign(p.node);
                    sum += p.joint.Delta * sign;
                    cx[p.joint.index] += p.joint.Direction.x * sign;
                    cz[p.joint.index] += p.joint.Direction.z * sign;
                    at = p.node;
                }
                constraints.Add(new Constraint(cx, -sum.x));
                constraints.Add(new Constraint(cz, -sum.z));
            }
            if ((long)constraints.Count * joints.Count > 4000000)
                return Failure("circuit is too complex for the fitting solver.");
            var geometry = new List<Constraint>(constraints);
            var budgets = new List<Constraint>();
            void AddBudget(HashSet<TrackModel> circuit)
            {
                var coefficients = new double[joints.Count];
                for (int i = 0; i < physicalJointCount; i++)
                    if (circuit.Contains(joints[i].a.track))
                        coefficients[i] = 1;
                var bound = new Constraint(
                    coefficients,
                    circuit.Min(t => profiles[t].maximumCircuitAdjustmentMm),
                    true
                );
                budgets.Add(bound);
                constraints.Add(bound);
            }
            AddBudget(component);
            var budgeted = new HashSet<TrackModel>(component);
            foreach (var node in nodes)
            {
                if (budgeted.Contains(node))
                    continue;
                var circuit = layout.Component(node);
                AddBudget(circuit);
                budgeted.UnionWith(circuit);
            }
            var values = joints.Select(j => j.gap).ToArray();
            var minimums = joints.Select(j => j.fixedGap ?? 0).ToArray();
            var limits = joints.Select(j => Math.Min(j.limit, j.fixedGap ?? double.PositiveInfinity)).ToArray();
            bool Bounded(double[] upper) => !upper.Where((limit, i) => limit < minimums[i]).Any();
            // Dykstra projections: a deterministic feasible solution of linear closure and circuit bounds.
            if (!Bounded(limits) || !Solve(constraints, values, minimums, limits))
            {
                var eligibleLimits = joints
                    .Select(j =>
                        !j.rigidOffset.HasValue && profiles[j.a.track].eligible && profiles[j.b.track].eligible
                            ? j.fixedGap ?? double.PositiveInfinity
                            : 0
                    )
                    .ToArray();
                var needed = joints.Select(j => j.gap).ToArray();
                if (!Bounded(eligibleLimits) || !Solve(geometry, needed, minimums, eligibleLimits))
                    return Failure(
                        joints.Count > physicalJointCount
                            ? "no longitudinal fit keeps the level crossing rigid."
                            : "no longitudinal fit closes these endpoints."
                    );
                // Prefer a fit that respects any allowance that was already sufficient.
                var constrained = joints.Select(j => j.gap).ToArray();
                if (Bounded(limits) && Solve(geometry, constrained, minimums, limits))
                    needed = constrained;
                else
                {
                    constrained = joints.Select(j => j.gap).ToArray();
                    if (Solve(constraints, constrained, minimums, eligibleLimits))
                        needed = constrained;
                }
                double totalNeeded = budgets.Max(budget => budget.a.Select((weight, i) => weight * needed[i]).Sum());
                return Failure(
                    "a workable fit needs "
                        + RequiredMm(needed.Max())
                        + " mm at one joint and "
                        + RequiredMm(totalNeeded)
                        + " mm total in one circuit."
                );
            }
            var anchor = joints.Count > physicalJointCount ? joints[physicalJointCount].a.track : b.track;
            var poses = new Dictionary<TrackModel, MmPoint> { [anchor] = anchor.origin };
            var work = new Queue<TrackModel>();
            work.Enqueue(anchor);
            while (work.Count > 0)
            {
                var t = work.Dequeue();
                foreach (var j in tree[t])
                {
                    var next = j.Other(t);
                    if (poses.ContainsKey(next))
                        continue;
                    poses[next] = poses[t] + (j.Delta + j.Direction * values[j.index]) * j.Sign(t);
                    work.Enqueue(next);
                }
            }
            foreach (var j in joints)
                if (
                    (poses[j.b.track] - poses[j.a.track] - j.Delta - j.Direction * values[j.index]).Length
                    > GeometryToleranceMm
                )
                    return Failure("no precise closure was found.");
            foreach (var t in nodes)
            {
                var probe = new TrackModel(t.spec, poses[t], t.yawRadians)
                {
                    elevationMm = t.elevationMm,
                    GradeProfile = t.GradeProfile,
                };
                foreach (var j in joints.Take(physicalJointCount))
                {
                    if (j.a.track == t)
                        probe.jointAdjustmentsMm[j.a.end] = values[j.index];
                    if (j.b.track == t)
                        probe.jointAdjustmentsMm[j.b.end] = values[j.index];
                }
                if (!layout.Fits(probe))
                    return Failure("fitting would move track outside the board.");
                if (layout.session?.landscapes.Count > 0 && !LandscapeClearance.Clear(layout.session, new[] { probe }))
                    return Failure("fitting would move track into the landscape.");
            }
            var oldStock = layout.session?.Stock.ToDictionary(stock => stock, stock => stock.cursor);
            var oldRamps = layout.session?.ramps.ToDictionary(ramp => ramp, ramp => ramp.cursor);
            var oldMounts = layout
                .session?.scenics.Where(s => s.RailMount.HasValue)
                .ToDictionary(s => s, s => s.RailMount);
            var oldAnchors = MeasurementAnchors(layout).ToDictionary(anchor => anchor, anchor => anchor.distanceMm);
            var oldPoses = nodes.ToDictionary(t => t, t => t.origin);
            var oldGaps = nodes.ToDictionary(t => t, t => (double[])t.jointAdjustmentsMm.Clone());
            var oldStarts = nodes.ToDictionary(t => t, t => t.JointExtensionLength(0));
            var moved = nodes.Where(t => (poses[t] - t.origin).Length > GeometryToleranceMm).ToArray();
            var previouslyClear = moved.Where(t => !TrackElevation.CrossingClearance(layout, t).HasValue).ToArray();
            foreach (var t in nodes)
                t.origin = poses[t];
            foreach (var j in joints.Take(physicalJointCount))
            {
                j.a.track.jointAdjustmentsMm[j.a.end] = values[j.index];
                j.b.track.jointAdjustmentsMm[j.b.end] = values[j.index];
            }
            a.track.links[a.end] = b;
            b.track.links[b.end] = a;
            ShiftContents(layout, oldStarts);
            var session = layout.session;
            bool crossingsFit = session == null || LevelCrossing.MountsFit(session);
            bool jointsClose = joints
                .Take(physicalJointCount)
                .All(j => (j.a.Position3D - j.b.Position3D).Length <= GeometryToleranceMm);
            bool newClearanceConflict = previouslyClear.Any(t => TrackElevation.CrossingClearance(layout, t).HasValue);
            if (
                !jointsClose
                || newClearanceConflict
                || session != null
                    && (
                        !crossingsFit
                        || session.Stock.Any(s =>
                            s.placed
                            && (
                                s.cursor.track == null
                                || !double.IsFinite(s.cursor.distanceMm)
                                || s.cursor.distanceMm < 0
                                || s.cursor.distanceMm > s.cursor.LengthMm
                                || !s.CanOccupy(s.cursor)
                            )
                        )
                        || session.ramps.Any(r => !r.Fits(r.cursor))
                        || session.couplings.Any(c => !CouplingSystem.Touching(c.a, c.endA, c.b, c.endB))
                        || session.scenics.Any(s => s.RailMount.HasValue && !ScenicSnapService.FitsBoard(s, layout))
                    )
            )
            {
                foreach (var t in nodes)
                {
                    t.origin = oldPoses[t];
                    Array.Copy(oldGaps[t], t.jointAdjustmentsMm, t.links.Length);
                }
                a.track.links[a.end] = null;
                b.track.links[b.end] = null;
                foreach (var entry in oldAnchors)
                    entry.Key.distanceMm = entry.Value;
                if (session != null)
                {
                    foreach (var entry in oldStock)
                        entry.Key.cursor = entry.Value;
                    foreach (var entry in oldRamps)
                        entry.Key.cursor = entry.Value;
                    foreach (var entry in oldMounts)
                        entry.Key.RailMount = entry.Value;
                }
                if (!jointsClose)
                    return Failure("the fitted joints do not meet in three dimensions.");
                if (newClearanceConflict)
                    return Failure("the fitted track would reduce clearance below the required height.");
                return Failure(
                    !crossingsFit
                        ? "the fitted track would obstruct or displace a level crossing."
                        : "fitting would invalidate rolling stock, a coupling, a ramp or a track accessory."
                );
            }
            double total = values.Sum();
            return new TrackFittingResult
            {
                success = true,
                adjusted = total > GeometryToleranceMm,
                totalAdjustmentMm = total,
                message =
                    total > GeometryToleranceMm
                        ? "Track fitted: "
                            + total.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
                            + " mm distributed across the circuit."
                        : "Track connected exactly.",
            };
        }

        /// <summary>Shifts track-anchored objects when endpoint joiner extensions change.</summary>
        /// <param name="layout">Layout containing measurements and the owning session.</param>
        /// <param name="oldStarts">Each affected track's start-extension length before the fitting change, keyed by track.</param>
        internal static void ShiftContents(LayoutModel layout, Dictionary<TrackModel, double> oldStarts)
        {
            if (layout.measurements.Count > 0)
            {
                var changed = oldStarts
                    .Where(entry => entry.Value != entry.Key.JointExtensionLength(0))
                    .ToDictionary(entry => entry.Key.id);
                foreach (var anchor in MeasurementAnchors(layout))
                    if (changed.TryGetValue(anchor.trackId, out var entry))
                        anchor.distanceMm = Math.Clamp(
                            anchor.distanceMm + entry.Key.JointExtensionLength(0) - entry.Value,
                            0,
                            entry.Key.RouteLength(anchor.route)
                        );
            }
            if (layout.session == null)
                return;
            TrackCursor Shift(TrackCursor cursor)
            {
                if (cursor.track != null && oldStarts.TryGetValue(cursor.track, out double old))
                    cursor.distanceMm += cursor.track.JointExtensionLength(0) - old;
                return cursor;
            }
            foreach (var stock in layout.session.Stock)
                if (stock.placed)
                    stock.cursor = Shift(stock.cursor);
            foreach (var ramp in layout.session.ramps)
                ramp.cursor = Shift(ramp.cursor);
            foreach (var scenic in layout.session.scenics)
                if (scenic.RailMount is TrackCursor at)
                {
                    at = Shift(at);
                    at.distanceMm = Math.Clamp(at.distanceMm, 0, at.LengthMm);
                    scenic.RailMount = at;
                }
        }

        /// <summary>Enumerates distinct measurement anchors positioned along a track route.</summary>
        /// <param name="layout">Layout whose construction measurements are inspected.</param>
        /// <returns>Anchors with a track ID and no physical endpoint index.</returns>
        static IEnumerable<MeasurementAnchor> MeasurementAnchors(LayoutModel layout) =>
            layout
                .measurements.SelectMany(m => new[] { m.a, m.b })
                .Where(a => a.endpoint < 0 && !string.IsNullOrEmpty(a.trackId))
                .Distinct();

        /// <summary>Checks all connected endpoint positions, tangents, and adjustment budgets.</summary>
        /// <param name="layout">Layout whose profiles, links, endpoint poses, and circuit budgets are checked.</param>
        /// <param name="error">Receives the first validation failure, or null when all connected circuits are valid.</param>
        /// <returns>True when every fitting profile, reciprocal joint, closure, and circuit limit is valid.</returns>
        public static bool Validate(LayoutModel layout, out string error)
        {
            error = null;
            var seen = new HashSet<TrackModel>();
            foreach (var root in layout.tracks)
            {
                if (seen.Contains(root))
                    continue;
                var circuit = layout.Component(root);
                seen.UnionWith(circuit);
                double total = 0,
                    budget = double.PositiveInfinity;
                foreach (var t in circuit)
                {
                    var p = layout.fitting.Resolve(t);
                    if (p == null || !p.Valid)
                    {
                        error = "Invalid fitting profile.";
                        return false;
                    }
                    budget = Math.Min(budget, p.maximumCircuitAdjustmentMm);
                    for (int e = 0; e < t.links.Length; e++)
                    {
                        double gap = t.jointAdjustmentsMm[e];
                        var link = t.links[e];
                        if (
                            !double.IsFinite(gap)
                            || gap < 0
                            || gap > (p.eligible ? p.longitudinalAdjustmentPerJointMm : 0)
                            || (!link.HasValue && gap != 0)
                        )
                        {
                            error = "Invalid longitudinal joint adjustment.";
                            return false;
                        }
                        if (!link.HasValue)
                            continue;
                        var other = link.Value;
                        var back = other.track.links[other.end];
                        if (!back.HasValue || back.Value.track != t || back.Value.end != e)
                        {
                            error = "Non-reciprocal fitting topology.";
                            return false;
                        }
                        if (
                            gap != other.track.jointAdjustmentsMm[other.end]
                            || !AngularMatch(t.End(e), other)
                            || (t.End(e).Position3D - other.Position3D).Length > GeometryToleranceMm
                        )
                        {
                            error = "Fitted joint is not reciprocal or geometrically closed.";
                            return false;
                        }
                        total += gap / 2;
                    }
                }
                if (total > budget + SolveTolerance)
                {
                    error = "Accumulated circuit fitting exceeds its profile limit.";
                    return false;
                }
            }
            return true;
        }
    }
}
