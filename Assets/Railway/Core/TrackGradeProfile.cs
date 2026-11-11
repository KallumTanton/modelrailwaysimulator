using System;

namespace ModelRailway
{
    // Cubic height over horizontal route distance. Slopes are rise/run, in the
    // authored direction. Matching them at a join gives a continuous rail tangent.
    public sealed class TrackGradeProfile
    {
        const int Intervals = 16;
        readonly double[] lengths = new double[Intervals + 1];
        readonly double planLength, quadratic, cubic;
        public double RiseMm { get; }
        public double StartGrade { get; }
        public double EndGrade { get; }
        public double LengthMm => lengths[Intervals];

        internal TrackGradeProfile(double planLength, double riseMm, double startGrade, double endGrade)
        {
            this.planLength = planLength;
            RiseMm = riseMm;
            StartGrade = startGrade;
            EndGrade = endGrade;
            double average = riseMm / planLength;
            quadratic = 3 * average - 2 * startGrade - endGrade;
            cubic = startGrade + endGrade - 2 * average;
            for (int i = 1; i <= Intervals; i++)
                lengths[i] = lengths[i - 1] + Integrate((i - 1) * planLength / Intervals, i * planLength / Intervals);
        }

        public double HeightAt(double stationMm)
        {
            if (stationMm <= 0) return 0;
            if (stationMm >= planLength) return RiseMm;
            double t = stationMm / planLength;
            return stationMm * (StartGrade + t * (quadratic + t * cubic));
        }

        public double GradeAt(double stationMm)
        {
            if (stationMm <= 0) return StartGrade;
            if (stationMm >= planLength) return EndGrade;
            double t = stationMm / planLength;
            return StartGrade + t * (2 * quadratic + t * 3 * cubic);
        }

        internal static double LengthFactor(double grade) => Math.Sqrt(1 + grade * grade);

        // Five point Gauss quadrature over short subintervals integrates the
        // analytic speed without measuring a tessellated or rendered curve.
        double Integrate(double lo, double hi)
        {
            double half = (hi - lo) / 2, mid = lo + half;
            double a = half * 0.5384693101056831, b = half * 0.9061798459386640;
            double Speed(double station) => LengthFactor(GradeAt(station));
            return half * (0.5688888888888889 * Speed(mid) +
                0.4786286704993665 * (Speed(mid - a) + Speed(mid + a)) +
                0.2369268850561891 * (Speed(mid - b) + Speed(mid + b)));
        }

        public double StationAtDistance(double distanceMm)
        {
            if (distanceMm <= 0) return 0;
            if (distanceMm >= LengthMm) return planLength;
            int index = Array.BinarySearch(lengths, distanceMm);
            if (index >= 0) return index * planLength / Intervals;
            int upper = ~index;
            double start = (upper - 1) * planLength / Intervals;
            double lo = start, hi = upper * planLength / Intervals;
            double target = distanceMm - lengths[upper - 1];
            double station = lo + (hi - lo) * (target / (lengths[upper] - lengths[upper - 1]));
            for (int i = 0; i < 40; i++)
            {
                double error = Integrate(start, station) - target;
                if (Math.Abs(error) <= 1e-11) break;
                if (error > 0) hi = station; else lo = station;
                double next = station - error / LengthFactor(GradeAt(station));
                station = next > lo && next < hi ? next : (lo + hi) / 2;
            }
            return station;
        }

        internal double DistanceAtStation(double stationMm)
        {
            if (stationMm <= 0) return 0;
            if (stationMm >= planLength) return LengthMm;
            int index = Math.Min(Intervals - 1, (int)(stationMm / planLength * Intervals));
            return lengths[index] + Integrate(index * planLength / Intervals, stationMm);
        }
    }
}
