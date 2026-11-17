using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    // A planar cubic authored in the start tangent's coordinate frame.
    /// <summary>Defines a validated cubic flex path in its local start-tangent frame.</summary>
    public sealed class FlexTrackShape
    {
        /// <summary>Generic track-part ID and persisted cubic-flex geometry profile ID.</summary>
        public const string PartId = "flex",
            GeometryId = "flex-cubic-v1";

        /// <summary>Stable flex geometry IDs, minimum radius, and supported trim limits.</summary>
        public const double MinimumRadiusMm = 371,
            MinimumCutMm = 38,
            MaximumCutMm = 900;

        /// <summary>Number of subdivisions used to sample the cubic path.</summary>
        const int Intervals = 32;

        /// <summary>Gets first control-point distance from the start tangent, in millimetres.</summary>
        /// <value>First control-point distance from the start tangent, in millimetres.</value>
        public double StartHandleMm { get; }

        /// <summary>Gets second cubic control point in the local X/Z frame, in millimetres.</summary>
        /// <value>Second cubic control point in the local X/Z frame, in millimetres.</value>
        public MmPoint ExitControl { get; }

        /// <summary>Gets end position in the local X/Z frame, in millimetres.</summary>
        /// <value>End position in the local X/Z frame, in millimetres.</value>
        public MmPoint End { get; }

        /// <summary>Gets developed arc length of the cubic path, in millimetres.</summary>
        /// <value>Developed arc length of the cubic path, in millimetres.</value>
        public double LengthMm => lengths[Intervals];

        /// <summary>Gets minimum horizontal radius along the cubic path, in millimetres.</summary>
        /// <value>Minimum horizontal radius along the cubic path, in millimetres.</value>
        public double TightestRadiusMm { get; }

        /// <summary>Cubic polynomial coefficients for the local X/Z flex path, in millimetres.</summary>
        readonly MmPoint a,
            b,
            c;

        /// <summary>lengths used to construct a flex track shape.</summary>
        readonly double[] lengths = new double[Intervals + 1];

        /// <summary>Creates a Flex Track Shape from the supplied values.</summary>
        /// <param name="startHandle">Distance from the start to the first cubic control point, in local millimetres.</param>
        /// <param name="exitControl">Second cubic control point in the local X/Z frame, in millimetres.</param>
        /// <param name="end">Cubic path endpoint in the local X/Z frame, in millimetres.</param>
        FlexTrackShape(double startHandle, MmPoint exitControl, MmPoint end)
        {
            StartHandleMm = startHandle;
            ExitControl = exitControl;
            End = end;
            var start = new MmPoint(0, startHandle);
            c = start * 3;
            b = (exitControl - start * 2) * 3;
            a = end - c - b;
            for (int i = 1; i <= Intervals; i++)
                lengths[i] = lengths[i - 1] + Integrate((i - 1.0) / Intervals, i / (double)Intervals);
            TightestRadiusMm = FindTightestRadius();
        }

        /// <summary>Creates a cubic flex path when its dimensions are finite and its control points form a regular forward curve.</summary>
        /// <param name="startHandle">Distance from the start to the first cubic control point, in local millimetres.</param>
        /// <param name="exitControl">Second cubic control point in the local X/Z frame, in millimetres.</param>
        /// <param name="end">Cubic path endpoint in the local X/Z frame, in millimetres.</param>
        /// <returns>The validated flex path, or null when the control points or dimensions are invalid.</returns>
        public static FlexTrackShape Create(double startHandle, MmPoint exitControl, MmPoint end)
        {
            if (
                !double.IsFinite(startHandle)
                || startHandle <= 0
                || startHandle > MaximumCutMm
                || !double.IsFinite(end.Length)
                || end.Length < 1e-6
                || end.Length > MaximumCutMm * 2
                || !double.IsFinite(exitControl.Length)
                || exitControl.Length > MaximumCutMm * 2
            )
                return null;
            var start = new MmPoint(0, startHandle);
            // Positive control-edge projections make the whole curve regular
            // and monotonic along its chord, including between sample points.
            double margin = end.Length * 1e-6;
            if (
                MmPoint.Dot(start, end) <= margin
                || MmPoint.Dot(exitControl - start, end) <= margin
                || MmPoint.Dot(end - exitControl, end) <= margin
            )
                return null;
            return new FlexTrackShape(startHandle, exitControl, end);
        }

        /// <summary>Gets validation message for unsupported length or radius, or null when valid.</summary>
        /// <value>Validation message for unsupported length or radius, or null when valid.</value>
        public string PlacementError =>
            LengthMm < MinimumCutMm - 1e-8 || LengthMm > MaximumCutMm + 1e-8
                ? FormattableString.Invariant($"Use a cut length from {MinimumCutMm:0} to {MaximumCutMm:0} mm.")
            : TightestRadiusMm < MinimumRadiusMm - 1e-8
                ? FormattableString.Invariant($"The curve is too tight. Minimum radius is {MinimumRadiusMm:0} mm.")
            : null;

        /// <summary>Evaluates the cubic path derivative at a normalized parameter value.</summary>
        /// <param name="t">Normalized cubic parameter from zero at the start to one at the end.</param>
        /// <returns>The local X/Z derivative of the cubic path at the supplied parameter.</returns>
        MmPoint Velocity(double t) => (a * (3 * t) + b * 2) * t + c;

        /// <summary>Integrates developed flex-path length over a normalized parameter interval, in millimetres.</summary>
        /// <param name="lo">Start of the normalized cubic parameter interval.</param>
        /// <param name="hi">End of the normalized cubic parameter interval.</param>
        /// <returns>Developed path length over the parameter interval, in millimetres.</returns>
        double Integrate(double lo, double hi)
        {
            double half = (hi - lo) / 2,
                mid = lo + half;
            double p = half * 0.5384693101056831,
                q = half * 0.9061798459386640;
            return half
                * (
                    0.5688888888888889 * Velocity(mid).Length
                    + 0.4786286704993665 * (Velocity(mid - p).Length + Velocity(mid + p).Length)
                    + 0.2369268850561891 * (Velocity(mid - q).Length + Velocity(mid + q).Length)
                );
        }

        /// <summary>Maps developed route distance to its normalized cubic parameter.</summary>
        /// <param name="distance">Developed distance from the flex path start, in millimetres.</param>
        /// <returns>Normalized cubic parameter from zero to one.</returns>
        double Parameter(double distance)
        {
            if (distance <= 0)
                return 0;
            if (distance >= LengthMm)
                return 1;
            int i = Array.BinarySearch(lengths, distance);
            if (i >= 0)
                return i / (double)Intervals;
            i = ~i;
            double start = (i - 1.0) / Intervals,
                lo = start,
                hi = i / (double)Intervals;
            double target = distance - lengths[i - 1];
            double t = lo + (hi - lo) * target / (lengths[i] - lengths[i - 1]);
            for (int step = 0; step < 40; step++)
            {
                double error = Integrate(start, t) - target;
                if (Math.Abs(error) <= 1e-11)
                    break;
                if (error > 0)
                    hi = t;
                else
                    lo = t;
                double next = t - error / Velocity(t).Length;
                t = next > lo && next < hi ? next : (lo + hi) / 2;
            }
            return t;
        }

        /// <summary>Evaluates a local X/Z position at a developed distance along the flex path.</summary>
        /// <param name="distance">Developed distance from the flex path start, in millimetres.</param>
        /// <returns>Local X/Z position at the requested developed distance, in millimetres.</returns>
        public MmPoint Point(double distance)
        {
            if (distance <= 0)
                return default;
            if (distance >= LengthMm)
                return End;
            double t = Parameter(distance);
            return ((a * t + b) * t + c) * t;
        }

        /// <summary>Evaluates the normalized local X/Z tangent at a developed route distance.</summary>
        /// <param name="distance">Developed distance from the flex path start, in millimetres.</param>
        /// <returns>Unit tangent in the local X/Z frame.</returns>
        public MmPoint Tangent(double distance)
        {
            var vector =
                distance <= 0 ? new MmPoint(0, 1)
                : distance >= LengthMm ? End - ExitControl
                : Velocity(Parameter(distance));
            return vector * (1 / vector.Length);
        }

        /// <summary>Calculates the signed 2D cross product of two local X/Z vectors.</summary>
        /// <param name="p">First local X/Z vector operand.</param>
        /// <param name="q">Second local X/Z vector operand.</param>
        /// <returns>Signed scalar cross product of the two local vectors.</returns>
        static double Cross(MmPoint p, MmPoint q) => p.x * q.z - p.z * q.x;

        /// <summary>Finds the minimum horizontal radius along the complete cubic flex path.</summary>
        /// <returns>Minimum horizontal curve radius along the cubic path, in millimetres.</returns>
        double FindTightestRadius()
        {
            // Extremes of signed curvature C / V^(3/2), with C = v × v'
            // and V = v · v. Solve 2 C' V - 3 C V' over the full cubic.
            var v = new[] { c, b * 2, a * 3 };
            var speed = new double[5];
            var cross = new[] { Cross(v[0], v[1]), 2 * Cross(v[0], v[2]), Cross(v[1], v[2]) };
            for (int i = 0; i < v.Length; i++)
            for (int j = 0; j < v.Length; j++)
                speed[i + j] += MmPoint.Dot(v[i], v[j]);
            var extrema = new double[6];
            for (int i = 0; i < cross.Length; i++)
            for (int j = 0; j < speed.Length; j++)
                if (i + j > 0)
                    extrema[i + j - 1] += (2 * i - 3 * j) * cross[i] * speed[j];
            double max = 0;
            foreach (double t in Roots(extrema).Append(0).Append(1))
            {
                var velocity = Velocity(t);
                max = Math.Max(max, Math.Abs(Cross(velocity, a * (6 * t) + b * 2)) / Math.Pow(velocity.Length, 3));
            }
            return max == 0 ? double.PositiveInfinity : 1 / max;
        }

        /// <summary>Finds roots of the supplied polynomial within the normalized cubic parameter interval.</summary>
        /// <param name="coefficients">Polynomial coefficients ordered from the constant term upward.</param>
        /// <returns>Real roots in the normalized cubic parameter interval.</returns>
        static List<double> Roots(double[] coefficients)
        {
            var roots = new List<double>();
            double scale = coefficients.Max(Math.Abs);
            int degree = coefficients.Length - 1;
            while (degree > 0 && Math.Abs(coefficients[degree]) <= scale * 1e-14)
                degree--;
            if (degree == 0)
                return roots;
            var derivative = new double[degree];
            for (int i = 1; i <= degree; i++)
                derivative[i - 1] = coefficients[i] * i;
            double lo = 0,
                f = coefficients[0];
            foreach (double hi in Roots(derivative).Append(1))
            {
                double next = Value(hi);
                if (hi < 1 && Math.Abs(next) <= scale * 1e-12)
                    roots.Add(hi);
                if (f * next < 0)
                {
                    double a = lo,
                        b = hi;
                    for (int i = 0; i < 48; i++)
                    {
                        double mid = (a + b) / 2;
                        if (Value(mid) * f > 0)
                            a = mid;
                        else
                            b = mid;
                    }
                    roots.Add((a + b) / 2);
                }
                lo = hi;
                f = next;
            }
            roots.Sort();
            return roots;

            double Value(double x)
            {
                double result = coefficients[degree];
                for (int i = degree - 1; i >= 0; i--)
                    result = result * x + coefficients[i];
                return result;
            }
        }
    }
}
