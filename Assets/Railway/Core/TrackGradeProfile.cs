using System;

namespace ModelRailway
{
    // Cubic height over horizontal route distance. Slopes are rise/run, in the
    // authored direction. Matching them at a join gives a continuous rail tangent.
    /// <summary>Represents Track Grade Profile data and behavior.</summary>
    public sealed class TrackGradeProfile
    {
        /// <summary>Number of integration intervals used to cache developed route distance.</summary>
        const int Intervals = 16;

        /// <summary>Cumulative developed distances at each interval boundary, in millimetres.</summary>
        readonly double[] lengths = new double[Intervals + 1];

        /// <summary>Plan length and polynomial coefficients for the cubic height profile.</summary>
        readonly double planLength,
            quadratic,
            cubic;

        /// <summary>Height change from the authored start to the end, in millimetres.</summary>
        /// <value>The total vertical rise, positive or negative.</value>
        public double RiseMm { get; }

        /// <summary>Signed rise-over-run ratio at the authored start.</summary>
        /// <value>A ratio of 0.03 represents a 3% rise.</value>
        public double StartGrade { get; }

        /// <summary>Signed rise-over-run ratio at the authored end.</summary>
        /// <value>A ratio of 0.03 represents a 3% rise.</value>
        public double EndGrade { get; }

        /// <summary>Gets the developed 3D path length, in millimetres.</summary>
        /// <value>The horizontal route length integrated over its grade profile.</value>
        public double LengthMm => lengths[Intervals];

        /// <summary>Builds the cubic height curve and its developed-distance lookup table.</summary>
        /// <param name="planLength">Horizontal route length, in millimetres.</param>
        /// <param name="riseMm">Total height change over the route, in millimetres.</param>
        /// <param name="startGrade">Signed rise-over-run ratio at the authored start.</param>
        /// <param name="endGrade">Signed rise-over-run ratio at the authored end.</param>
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

        /// <summary>Evaluates the profile height at a horizontal route station.</summary>
        /// <param name="stationMm">Distance along the horizontal route, in millimetres.</param>
        /// <returns>Height above the authored start, in millimetres.</returns>
        public double HeightAt(double stationMm)
        {
            if (stationMm <= 0)
                return 0;
            if (stationMm >= planLength)
                return RiseMm;
            double t = stationMm / planLength;
            return stationMm * (StartGrade + t * (quadratic + t * cubic));
        }

        /// <summary>Evaluates the signed rise-over-run ratio at a horizontal route station.</summary>
        /// <param name="stationMm">Distance along the horizontal route, in millimetres.</param>
        /// <returns>The local grade as a ratio, where 0.03 is a 3% rise.</returns>
        public double GradeAt(double stationMm)
        {
            if (stationMm <= 0)
                return StartGrade;
            if (stationMm >= planLength)
                return EndGrade;
            double t = stationMm / planLength;
            return StartGrade + t * (2 * quadratic + t * 3 * cubic);
        }

        /// <summary>Converts a signed grade ratio to a developed-length multiplier.</summary>
        /// <param name="grade">Signed rise-over-run ratio.</param>
        /// <returns>The square-root factor applied to a horizontal distance.</returns>
        internal static double LengthFactor(double grade) => Math.Sqrt(1 + grade * grade);

        // Five point Gauss quadrature over short subintervals integrates the
        // analytic speed without measuring a tessellated or rendered curve.
        /// <summary>Integrates developed route distance between two horizontal stations.</summary>
        /// <param name="lo">Start station, in millimetres.</param>
        /// <param name="hi">End station, in millimetres.</param>
        /// <returns>Developed distance between the stations, in millimetres.</returns>
        double Integrate(double lo, double hi)
        {
            double half = (hi - lo) / 2,
                mid = lo + half;
            double a = half * 0.5384693101056831,
                b = half * 0.9061798459386640;
            double Speed(double station) => LengthFactor(GradeAt(station));
            return half
                * (
                    0.5688888888888889 * Speed(mid)
                    + 0.4786286704993665 * (Speed(mid - a) + Speed(mid + a))
                    + 0.2369268850561891 * (Speed(mid - b) + Speed(mid + b))
                );
        }

        /// <summary>Maps developed route distance back to horizontal route station.</summary>
        /// <param name="distanceMm">Distance along the 3D route, in millimetres.</param>
        /// <returns>The corresponding horizontal station, clamped to the route bounds.</returns>
        public double StationAtDistance(double distanceMm)
        {
            if (distanceMm <= 0)
                return 0;
            if (distanceMm >= LengthMm)
                return planLength;
            int index = Array.BinarySearch(lengths, distanceMm);
            if (index >= 0)
                return index * planLength / Intervals;
            int upper = ~index;
            double start = (upper - 1) * planLength / Intervals;
            double lo = start,
                hi = upper * planLength / Intervals;
            double target = distanceMm - lengths[upper - 1];
            double station = lo + (hi - lo) * (target / (lengths[upper] - lengths[upper - 1]));
            for (int i = 0; i < 40; i++)
            {
                double error = Integrate(start, station) - target;
                if (Math.Abs(error) <= 1e-11)
                    break;
                if (error > 0)
                    hi = station;
                else
                    lo = station;
                double next = station - error / LengthFactor(GradeAt(station));
                station = next > lo && next < hi ? next : (lo + hi) / 2;
            }
            return station;
        }

        /// <summary>Maps a horizontal route station to developed 3D distance.</summary>
        /// <param name="stationMm">Distance along the horizontal route, in millimetres.</param>
        /// <returns>Developed route distance from the authored start, in millimetres.</returns>
        internal double DistanceAtStation(double stationMm)
        {
            if (stationMm <= 0)
                return 0;
            if (stationMm >= planLength)
                return LengthMm;
            int index = Math.Min(Intervals - 1, (int)(stationMm / planLength * Intervals));
            return lengths[index] + Integrate(index * planLength / Intervals, stationMm);
        }
    }
}
