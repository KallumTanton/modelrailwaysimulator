using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    public sealed class LandscapeClearance
    {
        const double CellMm = 16;
        const double MarginMm = 3;
        internal const double ShoulderMm = 4;
        readonly Dictionary<(int, int), List<TrackStrip>> cells = new();

        internal readonly struct TrackStrip
        {
            internal readonly TrackPoint3 Start, End;
            internal readonly double HalfWidth;
            internal TrackStrip(TrackPoint3 start, TrackPoint3 end, double halfWidth)
            {
                Start = start;
                End = end;
                HalfWidth = halfWidth;
            }

            internal double Distance(double x, double z, out double underside)
            {
                double dx = End.xMm - Start.xMm, dz = End.zMm - Start.zMm;
                double t = Math.Clamp(((x - Start.xMm) * dx + (z - Start.zMm) * dz) / (dx * dx + dz * dz), 0, 1);
                double ox = x - (Start.xMm + t * dx), oz = z - (Start.zMm + t * dz);
                underside = Math.Max(0, Start.yMm + t * (End.yMm - Start.yMm));
                return Math.Sqrt(ox * ox + oz * oz);
            }
        }

        internal static IEnumerable<TrackStrip> Strips(TrackModel track)
        {
            for (int route = 0; route < track.spec.RouteCount; route++)
            {
                double length = track.RouteLength(route);
                int count = Math.Max(1, (int)Math.Ceiling(length / 2));
                var start = track.WorldPoint3(0, route);
                for (int i = 1; i <= count; i++)
                {
                    var end = track.WorldPoint3(length * i / count, route);
                    yield return new TrackStrip(start, end, TrackElevation.SleeperWidthMm / 2 + ShoulderMm);
                    start = end;
                }
            }
            if (!track.spec.IsPoint) yield break;

            // The long timbers between the two routes also need clearance.
            double through = track.RouteLength(0), branch = track.RouteLength(1);
            var heel = track.WorldPoint3(branch, 1);
            for (double s = 2; s <= through; s += 2)
            {
                var start = track.WorldPoint3(s, 0);
                double lo = 0, hi = branch;
                var axis = track.WorldTangent3(s, 0);
                if ((heel.xMm - start.xMm) * axis.x + (heel.zMm - start.zMm) * axis.z < 0) break;
                for (int i = 0; i < 16; i++)
                {
                    double mid = (lo + hi) / 2;
                    var p = track.WorldPoint3(mid, 1);
                    if ((p.xMm - start.xMm) * axis.x + (p.zMm - start.zMm) * axis.z < 0) lo = mid;
                    else hi = mid;
                }
                var end = track.WorldPoint3((lo + hi) / 2, 1);
                if ((end - start).Length > 2)
                    yield return new TrackStrip(start, end, ShoulderMm);
            }
        }

        static int Index(double value) => (int)Math.Floor(value / CellMm);

        public LandscapeClearance(IEnumerable<TrackModel> tracks, LandscapeCanvas canvas)
        {
            foreach (var track in tracks)
            foreach (var strip in Strips(track))
            {
                double reach = strip.HalfWidth + MarginMm;
                double left = Math.Min(strip.Start.xMm, strip.End.xMm) - reach;
                double right = Math.Max(strip.Start.xMm, strip.End.xMm) + reach;
                double near = Math.Min(strip.Start.zMm, strip.End.zMm) - reach;
                double far = Math.Max(strip.Start.zMm, strip.End.zMm) + reach;
                if (left > canvas.Right + MarginMm || right < canvas.Left - MarginMm ||
                    near > canvas.Far + MarginMm || far < canvas.Near - MarginMm) continue;
                for (int z = Index(near); z <= Index(far); z++)
                for (int x = Index(left); x <= Index(right); x++)
                {
                    if (!cells.TryGetValue((x, z), out var list)) cells.Add((x, z), list = new List<TrackStrip>());
                    list.Add(strip);
                }
            }
        }

        public double Ceiling(double x, double z)
        {
            double height = LandscapeCanvas.MaximumHeightMm;
            if (!cells.TryGetValue((Index(x), Index(z)), out var strips)) return height;
            foreach (var strip in strips)
                if (strip.Distance(x, z, out double underside) <= strip.HalfWidth + MarginMm)
                {
                    height = Math.Min(height, underside);
                    if (height == 0) break;
                }
            return height;
        }

        internal bool Clear(LandscapeCanvas canvas)
        {
            if (cells.Count == 0) return true;
            foreach (var node in canvas.Coarse)
            {
                var point = canvas.ToBoard(new MmPoint(node.Key.x * LandscapeCanvas.CoarseStep, node.Key.z * LandscapeCanvas.CoarseStep));
                if (node.Value > Ceiling(point.x, point.z) + 1e-8) return false;
            }
            foreach (var node in canvas.Fine.Keys)
            {
                double x = node.x * LandscapeCanvas.FineStep, z = node.z * LandscapeCanvas.FineStep;
                var point = canvas.ToBoard(new MmPoint(x, z));
                if (canvas.GridHeight(x, z) > Ceiling(point.x, point.z) + 1e-8) return false;
            }
            return true;
        }

        internal static bool Clear(LayoutSession session, IEnumerable<TrackModel> tracks)
        {
            foreach (var canvas in session.landscapes)
                if (canvas.SampleCount > 0 && !new LandscapeClearance(tracks, canvas).Clear(canvas)) return false;
            return true;
        }
    }

    public static class LandscapeForming
    {
        public static bool TryMeetTrack(LandscapeCanvas canvas, IReadOnlyCollection<TrackModel> run,
            IEnumerable<TrackModel> layoutTracks, double runPerRise, out LandscapeCanvas result, out string message)
        {
            result = null;
            if (run.Count == 0 || !run.Any(TrackElevation.IsElevated))
            {
                message = "Choose elevated track.";
                return false;
            }

            // Lower rails retain clearance even when they are part of the selection.
            var all = new LandscapeClearance(layoutTracks, canvas);
            var strips = run.SelectMany(LandscapeClearance.Strips).Where(s =>
                Math.Max(s.Start.yMm, s.End.yMm) > 0 && Intersects(canvas, s, s.HalfWidth)).ToArray();
            if (strips.Length == 0)
            {
                message = "The elevated trackbed is outside this canvas.";
                return false;
            }

            foreach (var strip in strips)
            {
                var a = strip.Start;
                var b = strip.End;
                double dx = b.xMm - a.xMm, dz = b.zMm - a.zMm;
                double length = Math.Sqrt(dx * dx + dz * dz);
                if (length <= 0) continue;
                for (int i = -1; i <= 1; i++)
                {
                    double x = a.xMm + dz / length * strip.HalfWidth * i;
                    double z = a.zMm - dx / length * strip.HalfWidth * i;
                    if (canvas.Contains(x, z) && all.Ceiling(x, z) < a.yMm - TrackElevation.MinimumCrossingHeightMm / 2)
                    {
                        message = "A lower track crosses this fill. Keep this span open for a bridge.";
                        return false;
                    }
                }
            }

            double slope = Math.Clamp(runPerRise, 0, 4);
            var fill = new Dictionary<(int, int), double>();
            foreach (var strip in strips)
            {
                double reach = strip.HalfWidth + slope * Math.Max(strip.Start.yMm, strip.End.yMm);
                Accumulate(fill, canvas, Math.Min(strip.Start.xMm, strip.End.xMm) - reach,
                    Math.Min(strip.Start.zMm, strip.End.zMm) - reach, Math.Max(strip.Start.xMm, strip.End.xMm) + reach,
                    Math.Max(strip.Start.zMm, strip.End.zMm) + reach, (x, z) =>
                    {
                        double distance = strip.Distance(x, z, out double h) - strip.HalfWidth;
                        return distance <= 0 ? h : slope > 0 ? h - distance / slope : 0;
                    });
            }

            result = Apply(canvas, all, fill);
            message = "Preview trackbed and shoulders. Apply to form the embankment.";
            return true;
        }

        public static LandscapeCanvas Slopes(LandscapeCanvas canvas, LandscapeClearance clearance,
            MmPoint center, double diameterMm, double runPerRise)
        {
            double crest = canvas.Height(center.x, center.z);
            if (crest <= 0) return canvas;
            double slope = Math.Clamp(runPerRise, 0, 4);
            if (slope == 0) return canvas;
            double radius = diameterMm / 2;
            var fill = new Dictionary<(int, int), double>();
            AddShoulder(center, crest);
            for (int i = 0; i < 12; i++)
            {
                double angle = i * Math.PI / 6;
                var direction = new MmPoint(Math.Cos(angle), Math.Sin(angle));
                MmPoint edge = center;
                double edgeHeight = crest;
                for (double distance = LandscapeCanvas.FineStep; distance <= radius; distance += LandscapeCanvas.FineStep)
                {
                    var at = center + direction * distance;
                    double height = canvas.Height(at.x, at.z);
                    if (height < crest * 0.9) break;
                    edge = at;
                    edgeHeight = height;
                }
                if ((edge - center).Length > 0) AddShoulder(edge, edgeHeight);
            }

            void AddShoulder(MmPoint peak, double height)
            {
                double reach = height * slope;
                Accumulate(fill, canvas, peak.x - reach, peak.z - reach, peak.x + reach, peak.z + reach,
                    (x, z) => height - (new MmPoint(x, z) - peak).Length / slope);
            }
            return Apply(canvas, clearance, fill);
        }

        static bool Intersects(LandscapeCanvas canvas, LandscapeClearance.TrackStrip strip, double reach) =>
            Math.Min(strip.Start.xMm, strip.End.xMm) - reach <= canvas.Right &&
            Math.Max(strip.Start.xMm, strip.End.xMm) + reach >= canvas.Left &&
            Math.Min(strip.Start.zMm, strip.End.zMm) - reach <= canvas.Far &&
            Math.Max(strip.Start.zMm, strip.End.zMm) + reach >= canvas.Near;

        static void Accumulate(Dictionary<(int, int), double> fill, LandscapeCanvas canvas,
            double left, double near, double right, double far, Func<double, double, double> height)
        {
            const double step = LandscapeCanvas.CoarseStep;
            var start = canvas.ToGrid(new MmPoint(left, near));
            var end = canvas.ToGrid(new MmPoint(right, far));
            int x0 = (int)Math.Max(Math.Ceiling(start.x / step), Math.Floor(canvas.GridLeft / step));
            int z0 = (int)Math.Max(Math.Ceiling(start.z / step), Math.Floor(canvas.GridNear / step));
            int x1 = (int)Math.Min(Math.Floor(end.x / step), Math.Ceiling(canvas.GridRight / step));
            int z1 = (int)Math.Min(Math.Floor(end.z / step), Math.Ceiling(canvas.GridFar / step));
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                var point = canvas.ToBoard(new MmPoint(x * step, z * step));
                double h = height(point.x, point.z);
                if (h > fill.GetValueOrDefault((x, z))) fill[(x, z)] = h;
            }
        }

        static LandscapeCanvas Apply(LandscapeCanvas canvas, LandscapeClearance clearance,
            Dictionary<(int, int), double> fill)
        {
            var result = canvas.Copy();
            foreach (var node in fill)
            {
                var point = canvas.ToBoard(new MmPoint(node.Key.Item1 * LandscapeCanvas.CoarseStep, node.Key.Item2 * LandscapeCanvas.CoarseStep));
                double previous = canvas.Coarse.GetValueOrDefault(node.Key);
                double next = Math.Max(previous, Math.Min(node.Value, clearance.Ceiling(point.x, point.z)));
                result.SetSample(node.Key.Item1, node.Key.Item2, next, false);
            }
            foreach (var node in canvas.Fine)
            {
                double x = node.Key.x * LandscapeCanvas.FineStep, z = node.Key.z * LandscapeCanvas.FineStep;
                double coarse = result.CoarseGridHeight(x, z);
                if (coarse == canvas.CoarseGridHeight(x, z)) continue;
                var point = canvas.ToBoard(new MmPoint(x, z));
                double height = Math.Min(clearance.Ceiling(point.x, point.z), Math.Max(canvas.GridHeight(x, z), coarse));
                result.SetSample(node.Key.x, node.Key.z, height - coarse, true);
            }
            return result;
        }
    }
}
