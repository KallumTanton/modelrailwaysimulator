using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    // A planar cubic authored in the start tangent's coordinate frame.
    public sealed class FlexTrackShape
    {
        public const string PartId = "flex", GeometryId = "flex-cubic-v1";
        public const double MinimumRadiusMm = 371, MinimumCutMm = 38, MaximumCutMm = 900;
        const int Intervals = 32;
        public double StartHandleMm { get; }
        public MmPoint ExitControl { get; }
        public MmPoint End { get; }
        public double LengthMm => lengths[Intervals];
        public double TightestRadiusMm { get; }
        readonly MmPoint a, b, c;
        readonly double[] lengths = new double[Intervals + 1];

        FlexTrackShape(double startHandle, MmPoint exitControl, MmPoint end)
        {
            StartHandleMm = startHandle; ExitControl = exitControl; End = end;
            var start = new MmPoint(0, startHandle);
            c = start * 3;
            b = (exitControl - start * 2) * 3;
            a = end - c - b;
            for (int i = 1; i <= Intervals; i++)
                lengths[i] = lengths[i - 1] + Integrate((i - 1.0) / Intervals, i / (double)Intervals);
            TightestRadiusMm = FindTightestRadius();
        }

        public static FlexTrackShape Create(double startHandle, MmPoint exitControl, MmPoint end)
        {
            if (!double.IsFinite(startHandle) || startHandle <= 0 || startHandle > MaximumCutMm ||
                !double.IsFinite(end.Length) || end.Length < 1e-6 || end.Length > MaximumCutMm * 2 ||
                !double.IsFinite(exitControl.Length) || exitControl.Length > MaximumCutMm * 2) return null;
            var start = new MmPoint(0, startHandle);
            // Positive control-edge projections make the whole curve regular
            // and monotonic along its chord, including between sample points.
            double margin = end.Length * 1e-6;
            if (MmPoint.Dot(start, end) <= margin || MmPoint.Dot(exitControl - start, end) <= margin ||
                MmPoint.Dot(end - exitControl, end) <= margin) return null;
            return new FlexTrackShape(startHandle, exitControl, end);
        }

        public string PlacementError => LengthMm < MinimumCutMm - 1e-8 || LengthMm > MaximumCutMm + 1e-8
            ? FormattableString.Invariant($"Use a cut length from {MinimumCutMm:0} to {MaximumCutMm:0} mm.")
            : TightestRadiusMm < MinimumRadiusMm - 1e-8
                ? FormattableString.Invariant($"The curve is too tight. Minimum radius is {MinimumRadiusMm:0} mm.") : null;

        MmPoint Velocity(double t) => (a * (3 * t) + b * 2) * t + c;
        double Integrate(double lo, double hi)
        {
            double half = (hi - lo) / 2, mid = lo + half;
            double p = half * 0.5384693101056831, q = half * 0.9061798459386640;
            return half * (0.5688888888888889 * Velocity(mid).Length +
                0.4786286704993665 * (Velocity(mid - p).Length + Velocity(mid + p).Length) +
                0.2369268850561891 * (Velocity(mid - q).Length + Velocity(mid + q).Length));
        }

        double Parameter(double distance)
        {
            if (distance <= 0) return 0;
            if (distance >= LengthMm) return 1;
            int i = Array.BinarySearch(lengths, distance);
            if (i >= 0) return i / (double)Intervals;
            i = ~i;
            double start = (i - 1.0) / Intervals, lo = start, hi = i / (double)Intervals;
            double target = distance - lengths[i - 1];
            double t = lo + (hi - lo) * target / (lengths[i] - lengths[i - 1]);
            for (int step = 0; step < 40; step++)
            {
                double error = Integrate(start, t) - target;
                if (Math.Abs(error) <= 1e-11) break;
                if (error > 0) hi = t; else lo = t;
                double next = t - error / Velocity(t).Length;
                t = next > lo && next < hi ? next : (lo + hi) / 2;
            }
            return t;
        }

        public MmPoint Point(double distance)
        {
            if (distance <= 0) return default;
            if (distance >= LengthMm) return End;
            double t = Parameter(distance);
            return ((a * t + b) * t + c) * t;
        }
        public MmPoint Tangent(double distance)
        {
            var vector = distance <= 0 ? new MmPoint(0, 1) :
                distance >= LengthMm ? End - ExitControl : Velocity(Parameter(distance));
            return vector * (1 / vector.Length);
        }

        static double Cross(MmPoint p, MmPoint q) => p.x * q.z - p.z * q.x;
        double FindTightestRadius()
        {
            // Extremes of signed curvature C / V^(3/2), with C = v × v'
            // and V = v · v. Solve 2 C' V - 3 C V' over the full cubic.
            var v = new[] { c, b * 2, a * 3 };
            var speed = new double[5];
            var cross = new[] { Cross(v[0], v[1]), 2 * Cross(v[0], v[2]), Cross(v[1], v[2]) };
            for (int i = 0; i < v.Length; i++)
            for (int j = 0; j < v.Length; j++) speed[i + j] += MmPoint.Dot(v[i], v[j]);
            var extrema = new double[6];
            for (int i = 0; i < cross.Length; i++)
            for (int j = 0; j < speed.Length; j++)
                if (i + j > 0) extrema[i + j - 1] += (2 * i - 3 * j) * cross[i] * speed[j];
            double max = 0;
            foreach (double t in Roots(extrema).Append(0).Append(1))
            {
                var velocity = Velocity(t);
                max = Math.Max(max, Math.Abs(Cross(velocity, a * (6 * t) + b * 2)) / Math.Pow(velocity.Length, 3));
            }
            return max == 0 ? double.PositiveInfinity : 1 / max;
        }

        static List<double> Roots(double[] coefficients)
        {
            var roots = new List<double>();
            double scale = coefficients.Max(Math.Abs);
            int degree = coefficients.Length - 1;
            while (degree > 0 && Math.Abs(coefficients[degree]) <= scale * 1e-14) degree--;
            if (degree == 0) return roots;
            var derivative = new double[degree];
            for (int i = 1; i <= degree; i++) derivative[i - 1] = coefficients[i] * i;
            double lo = 0, f = coefficients[0];
            foreach (double hi in Roots(derivative).Append(1))
            {
                double next = Value(hi);
                if (hi < 1 && Math.Abs(next) <= scale * 1e-12) roots.Add(hi);
                if (f * next < 0)
                {
                    double a = lo, b = hi;
                    for (int i = 0; i < 48; i++)
                    {
                        double mid = (a + b) / 2;
                        if (Value(mid) * f > 0) a = mid; else b = mid;
                    }
                    roots.Add((a + b) / 2);
                }
                lo = hi; f = next;
            }
            roots.Sort();
            return roots;

            double Value(double x)
            {
                double result = coefficients[degree];
                for (int i = degree - 1; i >= 0; i--) result = result * x + coefficients[i];
                return result;
            }
        }
    }
}
