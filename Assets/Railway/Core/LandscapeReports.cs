using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ModelRailway
{
    public static partial class LayoutPersistence
    {
        /// <summary>Formats one terrain sample value using invariant round-trip precision.</summary>
        /// <param name="value">Numeric value supplied to this operation.</param>
        /// <returns>Invariant round-trip text for a terrain sample.</returns>
        internal static string LandscapeNumber(double value) => N(value);
    }

    /// <summary>Represents Landscape Reports data and behavior.</summary>
    public static class LandscapeReports
    {
        /// <summary>Formats a terrain value using invariant round-trip precision.</summary>
        /// <param name="value">Numeric value supplied to this operation.</param>
        /// <returns>Invariant round-trip text for a terrain value.</returns>
        static string N(double value) => LayoutPersistence.LandscapeNumber(value);

        /// <summary>Writes landscape profile and contour CSV files to the selected folder.</summary>
        /// <param name="canvas">Landscape Canvas value supplied as canvas.</param>
        /// <param name="folder">Text used as the folder for this operation.</param>
        /// <param name="start">millimetre Point? value supplied as start.</param>
        /// <param name="end">End point of the segment or route.</param>
        public static void Export(LandscapeCanvas canvas, string folder, MmPoint? start, MmPoint? end)
        {
            Directory.CreateDirectory(folder);
            var profiles = new StringBuilder("profile,distance_mm,x_mm,z_mm,height_above_board_mm\n");
            Profile("along_x", new MmPoint(canvas.Left, canvas.Center.z), new MmPoint(canvas.Right, canvas.Center.z));
            Profile("along_z", new MmPoint(canvas.Center.x, canvas.Near), new MmPoint(canvas.Center.x, canvas.Far));
            if (start.HasValue && end.HasValue)
                Profile("custom", start.Value, end.Value);
            LayoutPersistence.SaveAtomic(Path.Combine(folder, "landscape-profiles.csv"), profiles.ToString());
            LayoutPersistence.SaveAtomic(Path.Combine(folder, "landscape-contours.csv"), Contours(canvas));

            void Profile(string label, MmPoint from, MmPoint to)
            {
                double length = (to - from).Length;
                int steps = Math.Max(1, (int)Math.Ceiling(length / LandscapeCanvas.FineStep));
                for (int i = 0; i <= steps; i++)
                {
                    double t = (double)i / steps;
                    var at = i == steps ? to : from + (to - from) * t;
                    profiles
                        .Append(label)
                        .Append(',')
                        .Append(N(t * length))
                        .Append(',')
                        .Append(N(at.x))
                        .Append(',')
                        .Append(N(at.z))
                        .Append(',')
                        .Append(N(canvas.Height(at.x, at.z)))
                        .Append('\n');
                }
            }
        }

        /// <summary>Exports the canvas contour samples as a full-precision CSV document.</summary>
        /// <param name="canvas">Landscape Canvas value supplied as canvas.</param>
        /// <returns>CSV document containing full-precision contour samples for the canvas.</returns>
        static string Contours(LandscapeCanvas canvas)
        {
            const double coarse = LandscapeCanvas.CoarseStep,
                fine = LandscapeCanvas.FineStep,
                intervalMm = 5;
            var csv = new StringBuilder("height_above_board_mm,from_x_mm,from_z_mm,to_x_mm,to_z_mm\n");
            var cells = new HashSet<(int x, int z)>();
            foreach (var sample in canvas.Coarse.Keys)
                Mark(sample.x, sample.z, coarse);
            foreach (var sample in canvas.Fine.Keys)
                Mark(sample.x, sample.z, fine);
            foreach (var cell in cells.OrderBy(p => p.z).ThenBy(p => p.x))
            {
                double x = cell.x * coarse,
                    z = cell.z * coarse;
                double step = canvas.GridHasDetail(x, z, x + coarse, z + coarse) ? fine : coarse;
                for (double j = z; j < z + coarse; j += step)
                for (double i = x; i < x + coarse; i += step)
                {
                    double left = Math.Max(i, canvas.GridLeft),
                        right = Math.Min(i + step, canvas.GridRight);
                    double near = Math.Max(j, canvas.GridNear),
                        far = Math.Min(j + step, canvas.GridFar);
                    if (right <= left || far <= near)
                        continue;
                    var a = Vertex(left, near);
                    var b = Vertex(right, near);
                    var c = Vertex(left, far);
                    var d = Vertex(right, far);
                    Triangle(a, c, b);
                    Triangle(b, c, d);
                }
            }
            return csv.ToString();

            void Mark(int x, int z, double step)
            {
                int x0 = (int)Math.Floor((x * step - step) / coarse),
                    x1 = (int)Math.Floor((x * step + step) / coarse);
                int z0 = (int)Math.Floor((z * step - step) / coarse),
                    z1 = (int)Math.Floor((z * step + step) / coarse);
                for (int j = z0; j <= z1; j++)
                for (int i = x0; i <= x1; i++)
                    cells.Add((i, j));
            }

            TrackPoint3 Vertex(double x, double z) => new TrackPoint3(x, canvas.GridHeight(x, z), z);

            void Triangle(TrackPoint3 a, TrackPoint3 b, TrackPoint3 c)
            {
                double min = Math.Min(a.yMm, Math.Min(b.yMm, c.yMm));
                double max = Math.Max(a.yMm, Math.Max(b.yMm, c.yMm));
                for (double h = (Math.Floor(min / intervalMm) + 1) * intervalMm; h <= max; h += intervalMm)
                {
                    MmPoint from = default,
                        to = default;
                    int hits = 0;
                    Edge(a, b);
                    Edge(b, c);
                    Edge(c, a);
                    if (hits == 2 && (from - to).Length > 1e-10)
                    {
                        from = canvas.ToBoard(from);
                        to = canvas.ToBoard(to);
                        csv.Append(N(h))
                            .Append(',')
                            .Append(N(from.x))
                            .Append(',')
                            .Append(N(from.z))
                            .Append(',')
                            .Append(N(to.x))
                            .Append(',')
                            .Append(N(to.z))
                            .Append('\n');
                    }

                    void Edge(TrackPoint3 p, TrackPoint3 q)
                    {
                        if ((p.yMm < h) == (q.yMm < h))
                            return;
                        double t = (h - p.yMm) / (q.yMm - p.yMm);
                        var point = new MmPoint(p.xMm + t * (q.xMm - p.xMm), p.zMm + t * (q.zMm - p.zMm));
                        if (hits++ == 0)
                            from = point;
                        else
                            to = point;
                    }
                }
            }
        }
    }
}
