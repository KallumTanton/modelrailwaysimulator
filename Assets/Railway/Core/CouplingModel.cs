using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    /// <summary>Stores one reciprocal coupling and its tension-lock load state.</summary>
    public sealed class CouplerLink
    {
        /// <summary>The two rolling-stock models joined by this coupling.</summary>
        public RollingStockModel a,
            b;

        /// <summary>The physical coupling end used on each joined stock model.</summary>
        public int endA,
            endB;

        /// <summary>Whether the link currently carries a pulling load.</summary>
        public bool tension;

        /// <summary>Creates a Coupler Link from the supplied values.</summary>
        /// <param name="a">One of the two rolling-stock models joined by this link.</param>
        /// <param name="endA">Physical coupling end on the corresponding stock model: 0 or 1.</param>
        /// <param name="b">One of the two rolling-stock models joined by this link.</param>
        /// <param name="endB">Physical coupling end on the corresponding stock model: 0 or 1.</param>
        public CouplerLink(RollingStockModel a, int endA, RollingStockModel b, int endB)
        {
            this.a = a;
            this.endA = endA;
            this.b = b;
            this.endB = endB;
        }
    }

    /// <summary>Stores a track cursor, route length, and raised state for an uncoupling ramp.</summary>
    public sealed class UncouplingRampModel
    {
        /// <summary>Stable identifier for this ramp.</summary>
        public string id = Guid.NewGuid().ToString("N");

        /// <summary>Track position at the centre of the ramp.</summary>
        public TrackCursor cursor;

        /// <summary>Ramp length along the track, in millimetres.</summary>
        public double lengthMm = 40;

        /// <summary>Whether the ramp is raised to lift passing hooks.</summary>
        public bool raised = true;

        /// <summary>Checks whether the ramp fits wholly on a straight, non-turnout track route.</summary>
        /// <param name="at">Track cursor whose route position is checked against this ramp.</param>
        /// <returns>True when the cursor lies on a straight non-turnout route with room for the full ramp.</returns>
        public bool Fits(TrackCursor at) =>
            at.track != null
            && !at.track.spec.IsCurve
            && !at.track.spec.IsPoint
            && at.distanceMm >= lengthMm / 2
            && at.distanceMm + lengthMm / 2 <= at.LengthMm;

        /// <summary>Checks whether a raised ramp lies within half its length of the supplied track cursor.</summary>
        /// <param name="at">Track cursor whose route position is checked against this ramp.</param>
        /// <returns>True when the raised ramp covers the supplied cursor position.</returns>
        public bool Covers(TrackCursor at) => raised && RailPath.Distance(cursor, at, lengthMm / 2, out _);
    }

    /// <summary>Constrains complete coupled consists and evaluates coupler and buffer contact.</summary>
    public sealed class CouplingSystem
    {
        /// <summary>Maximum coupler separation accepted for automatic coupling, in millimetres.</summary>
        public const double CaptureMm = 3;

        /// <summary>Returns -1 for the first stock end and +1 for the second stock end.</summary>
        /// <param name="end">Stock end index: 0 for the first end or 1 for the second.</param>
        /// <returns>-1 for end 0 and +1 for end 1.</returns>
        public static int Sign(int end) => end == 0 ? -1 : 1;

        /// <summary>Finds every stock model connected to the seed through the supplied coupler links.</summary>
        /// <param name="seed">Stock model from which to traverse the coupling links.</param>
        /// <param name="links">Coupler links that define the connected stock component.</param>
        /// <returns>All stock models connected to the seed through the supplied coupler links.</returns>
        public static List<RollingStockModel> Component(RollingStockModel seed, IEnumerable<CouplerLink> links)
        {
            var seen = new HashSet<RollingStockModel> { seed };
            var queue = new Queue<RollingStockModel>();
            queue.Enqueue(seed);
            while (queue.Count > 0)
            {
                var item = queue.Dequeue();
                foreach (var link in links)
                {
                    var next =
                        link.a == item ? link.b
                        : link.b == item ? link.a
                        : null;
                    if (next != null && seen.Add(next))
                        queue.Enqueue(next);
                }
            }
            return seen.ToList();
        }

        /// <summary>Checks whether the specified stock end has no existing coupling.</summary>
        /// <param name="session">Layout session whose stock and coupling state is read or changed.</param>
        /// <param name="stock">Stock model whose specified end is checked.</param>
        /// <param name="end">Physical endpoint index.</param>
        /// <returns>True when the specified coupling end has no existing link.</returns>
        public static bool Free(LayoutSession session, RollingStockModel stock, int end) =>
            !session.couplings.Any(c => c.a == stock && c.endA == end || c.b == stock && c.endB == end);

        /// <summary>Checks whether two placed stock couplers face one another within the capture distance.</summary>
        /// <param name="a">First rolling-stock model in the proposed coupling.</param>
        /// <param name="ea">Physical coupling end on the first stock model: 0 or 1.</param>
        /// <param name="b">Second rolling-stock model in the proposed coupling.</param>
        /// <param name="eb">Physical coupling end on the second stock model: 0 or 1.</param>
        /// <returns>True when the placed couplers are aligned and within the capture distance.</returns>
        public static bool Touching(RollingStockModel a, int ea, RollingStockModel b, int eb)
        {
            if (a == b || !a.placed || !b.placed || a.dragging || b.dragging || a.scaleId != b.scaleId)
                return false;
            if (!a.Coupler(ea, out var ca) || !b.Coupler(eb, out var cb))
                return false;
            if (!RailPath.Distance(ca, cb, CaptureMm, out _))
                return false;
            return TrackVector3.Dot(ca.Tangent3D * Sign(ea), cb.Tangent3D * Sign(eb)) < -0.98;
        }

        /// <summary>Checks whether either end of the coupling is positioned over a raised uncoupling ramp.</summary>
        /// <param name="session">Layout session whose stock and coupling state is read or changed.</param>
        /// <param name="link">Coupling whose two track positions are checked against raised ramps.</param>
        /// <returns>True when either coupled end lies over a raised ramp.</returns>
        public static bool OnRamp(LayoutSession session, CouplerLink link) =>
            link.a.Coupler(link.endA, out var a) && session.ramps.Any(r => r.Covers(a))
            || link.b.Coupler(link.endB, out var b) && session.ramps.Any(r => r.Covers(b));

        /// <summary>Creates a coupling when both ends are free, aligned, in range, and clear of raised ramps.</summary>
        /// <param name="session">Layout session whose stock and coupling state is read or changed.</param>
        /// <param name="a">First rolling-stock model in the proposed coupling.</param>
        /// <param name="ea">Physical coupling end on the first stock model: 0 or 1.</param>
        /// <param name="b">Second rolling-stock model in the proposed coupling.</param>
        /// <param name="eb">Physical coupling end on the second stock model: 0 or 1.</param>
        /// <returns>True when a valid coupling is added; false when an end is occupied, misaligned, out of range, or over a ramp.</returns>
        public static bool TryCouple(LayoutSession session, RollingStockModel a, int ea, RollingStockModel b, int eb)
        {
            if (
                !Free(session, a, ea)
                || !Free(session, b, eb)
                || !Touching(a, ea, b, eb)
                || Component(a, session.couplings).Contains(b)
            )
                return false;
            var link = new CouplerLink(a, ea, b, eb);
            if (OnRamp(session, link))
                return false;
            if (!a.cursor.Offset(Sign(ea) * (a.CouplingSpanMm + b.CouplingSpanMm) / 2, out var expected))
                return false;
            expected.forward *= ea == eb ? -1 : 1;
            if (!b.CanOccupy(expected))
                return false;
            session.couplings.Add(link);
            return true;
        }

        /// <summary>Checks whether a moving stock cursor falls within coupling clearance of another placed vehicle.</summary>
        /// <param name="session">Layout session whose stock and coupling state is read or changed.</param>
        /// <param name="moving">Stock model being moved along the track.</param>
        /// <param name="at">Track cursor proposed for the moving stock model.</param>
        /// <returns>True when the proposed cursor is within coupling clearance of another placed stock model.</returns>
        public static bool Overlaps(LayoutSession session, RollingStockModel moving, TrackCursor at)
        {
            foreach (var other in session.Stock)
            {
                if (other == moving || !other.placed || other.dragging)
                    continue;
                double clearance = (moving.CouplingSpanMm + other.CouplingSpanMm) / 2;
                if (RailPath.Distance(at, other.cursor, clearance - CaptureMm, out _))
                    return true;
            }
            return false;
        }

        /// <summary>Removes the stock model and every coupling that references it from the session.</summary>
        /// <param name="session">Layout session whose stock and coupling state is read or changed.</param>
        /// <param name="stock">Stock model to remove with its attached couplings.</param>
        public static void RemoveStock(LayoutSession session, RollingStockModel stock)
        {
            session.couplings.RemoveAll(c => c.a == stock || c.b == stock);
            if (stock is LocomotiveModel loco)
                session.locomotives.Remove(loco);
            if (stock is WagonModel wagon)
                session.wagons.Remove(wagon);
        }

        /// <summary>Advances every complete coupled consist in bounded time steps.</summary>
        /// <param name="session">Layout session whose stock and coupling state is read or changed.</param>
        /// <param name="dt">Elapsed simulation time for this step, in seconds.</param>
        public void Tick(LayoutSession session, double dt)
        {
            if (dt <= 0)
                return;
            int steps = Math.Max(1, (int)Math.Ceiling(dt / 0.01));
            double step = dt / steps;
            for (int n = 0; n < steps; n++)
                Step(session, step);
        }

        /// <summary>Releases eligible ramp couplings, resolves buffer contacts, and advances each consist once.</summary>
        /// <param name="session">Layout session whose stock and coupling state is read or changed.</param>
        /// <param name="dt">Elapsed simulation time for this step, in seconds.</param>
        void Step(LayoutSession session, double dt)
        {
            var stock = session.Stock.Where(s => s.placed && !s.dragging).ToArray();
            var contacts = new List<CouplerLink>();
            // Hooks cannot lift under tension. Stopping removes drawbar load; pushing also slackens them.
            var releases = session
                .couplings.Where(c =>
                    OnRamp(session, c)
                    && (
                        !c.tension
                        || Math.Abs(c.a.speedMmPerSecond) < 0.5
                        || Component(c.a, session.couplings).Where(s => s.Powered).All(s => Math.Abs(Command(s)) < 1e-9)
                    )
                )
                .ToArray();
            foreach (var link in releases)
                session.couplings.Remove(link);
            for (int i = 0; i < stock.Length; i++)
            for (int j = i + 1; j < stock.Length; j++)
            for (int ea = 0; ea < 2; ea++)
            for (int eb = 0; eb < 2; eb++)
            {
                var a = stock[i];
                var b = stock[j];
                if (!Free(session, a, ea) || !Free(session, b, eb) || !Touching(a, ea, b, eb))
                    continue;
                var link = new CouplerLink(a, ea, b, eb);
                if (OnRamp(session, link))
                {
                    // Buffers still transmit compression while the hooks are raised; pulling away separates them.
                    double closing = Intent(session, a) * Sign(ea) + Intent(session, b) * Sign(eb);
                    if (closing > 1e-9 && !Component(a, session.couplings.Concat(contacts)).Contains(b))
                        contacts.Add(link);
                }
                else
                    TryCouple(session, a, ea, b, eb);
            }
            var allLinks = session.couplings.Concat(contacts).ToArray();
            var done = new HashSet<RollingStockModel>();
            foreach (var item in stock)
            {
                if (done.Contains(item))
                    continue;
                var group = Component(item, allLinks);
                foreach (var member in group)
                    done.Add(member);
                var leader = group.FirstOrDefault(s => s.Powered) ?? item;
                var offsets = new Dictionary<RollingStockModel, (double offset, int facing)> { { leader, (0, 1) } };
                var queue = new Queue<RollingStockModel>();
                queue.Enqueue(leader);
                while (queue.Count > 0)
                {
                    var parent = queue.Dequeue();
                    var info = offsets[parent];
                    foreach (var link in allLinks)
                    {
                        bool a = link.a == parent;
                        var child =
                            a ? link.b
                            : link.b == parent ? link.a
                            : null;
                        if (child == null || offsets.ContainsKey(child))
                            continue;
                        int e = a ? link.endA : link.endB,
                            ce = a ? link.endB : link.endA;
                        double offset =
                            info.offset + info.facing * Sign(e) * (parent.CouplingSpanMm + child.CouplingSpanMm) / 2;
                        offsets[child] = (offset, info.facing * (e == ce ? -1 : 1));
                        queue.Enqueue(child);
                    }
                }
                double target = Command(leader);
                if (
                    group
                        .Where(s => s.Powered)
                        .Any(s => Math.Abs(Command(s)) < 1e-9 || Command(s) * offsets[s].facing * target < 0)
                )
                    target = 0;
                double speed =
                    Math.Abs(target) < 1e-9
                        ? 0
                        : leader.speedMmPerSecond
                            + Math.Clamp(
                                target - leader.speedMmPerSecond,
                                -leader.accelerationMmPerSecond2 * dt,
                                leader.accelerationMmPerSecond2 * dt
                            );
                double delta = speed * dt;
                bool Plan(double fraction, out Dictionary<RollingStockModel, TrackCursor> result)
                {
                    result = new Dictionary<RollingStockModel, TrackCursor>();
                    if (!leader.cursor.Offset(delta * fraction, out var root))
                        return false;
                    foreach (var pair in offsets)
                    {
                        if (!root.Offset(pair.Value.offset, out var cursor))
                            return false;
                        cursor.forward *= pair.Value.facing;
                        if (!pair.Key.CanOccupy(cursor))
                            return false;
                        result[pair.Key] = cursor;
                    }
                    return true;
                }
                if (!Plan(1, out var positions))
                {
                    double lo = 0,
                        hi = 1;
                    for (int i = 0; i < 36; i++)
                    {
                        double mid = (lo + hi) / 2;
                        if (Plan(mid, out _))
                            lo = mid;
                        else
                            hi = mid;
                    }
                    if (!Plan(lo, out positions))
                        positions.Clear();
                    speed = 0;
                }
                foreach (var pair in positions)
                {
                    pair.Key.cursor = pair.Value;
                    pair.Key.speedMmPerSecond = speed * offsets[pair.Key].facing;
                    pair.Key.CanOccupy(pair.Value, pair.Key.axles);
                }
                foreach (var link in session.couplings.Where(c => offsets.ContainsKey(c.a)))
                {
                    double midpoint =
                        offsets[link.a].offset + offsets[link.a].facing * Sign(link.endA) * link.a.CouplingSpanMm / 2;
                    link.tension = Math.Abs(speed) > 0.5 && speed * midpoint < 0;
                }
            }
        }

        /// <summary>Returns the powered stock&apos;s signed target speed, or zero when it is unpowered or unplaced.</summary>
        /// <param name="stock">Stock model whose signed motor command is evaluated.</param>
        /// <returns>Signed target speed in millimetres per second, or zero when this stock cannot drive.</returns>
        static double Command(RollingStockModel stock) =>
            stock.Powered && stock.placed ? stock.MotorDrive * stock.maxSpeedMmPerSecond : 0;

        /// <summary>Returns the signed drive command reaching this stock through its coupled consist.</summary>
        /// <param name="session">Layout session whose stock and coupling state is read or changed.</param>
        /// <param name="stock">Stock model whose signed motor command is evaluated.</param>
        /// <returns>Signed motor command inherited through the coupled consist.</returns>
        static double Intent(LayoutSession session, RollingStockModel stock)
        {
            var facing = new Dictionary<RollingStockModel, int> { { stock, 1 } };
            var queue = new Queue<RollingStockModel>();
            queue.Enqueue(stock);
            while (queue.Count > 0)
            {
                var parent = queue.Dequeue();
                if (parent.Powered)
                    return Command(parent) * facing[parent];
                foreach (var link in session.couplings)
                {
                    var next =
                        link.a == parent ? link.b
                        : link.b == parent ? link.a
                        : null;
                    if (next == null || facing.ContainsKey(next))
                        continue;
                    facing[next] = facing[parent] * (link.endA == link.endB ? -1 : 1);
                    queue.Enqueue(next);
                }
            }
            return 0;
        }
    }
}
