using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    /// <summary>Indexes physical sleeper strips and checks terrain against their clearance envelopes.</summary>
    public sealed class LandscapeClearance
    {
        /// <summary>Width of a spatial-index cell, in millimetres.</summary>
        const double CellMm = 16;

        /// <summary>Clearance allowance around each sleeper strip, in millimetres.</summary>
        const double MarginMm = 3;

        /// <summary>Extra width beyond the sleeper envelope, in millimetres.</summary>
        internal const double ShoulderMm = 4;

        /// <summary>Track strips indexed by the 16 mm horizontal cell containing them.</summary>
        readonly Dictionary<(int, int), List<TrackStrip>> cells = new();

        /// <summary>Represents one sampled sleeper strip beneath an analytic track route.</summary>
        internal readonly struct TrackStrip
        {
            /// <summary>World endpoints of the sampled rail-support strip.</summary>
            internal readonly TrackPoint3 Start,
                End;

            /// <summary>Half the lateral sleeper-clearance width of this sampled strip, in millimetres.</summary>
            internal readonly double HalfWidth;

            /// <summary>Creates one sampled rail-support strip for the clearance index.</summary>
            /// <param name="start">Strip start in world X/Y/Z millimetres.</param>
            /// <param name="end">Strip end in world X/Y/Z millimetres.</param>
            /// <param name="halfWidth">Half the strip width used for lateral clearance, in millimetres.</param>
            internal TrackStrip(TrackPoint3 start, TrackPoint3 end, double halfWidth)
            {
                Start = start;
                End = end;
                HalfWidth = halfWidth;
            }

            /// <summary>Measures horizontal distance to this sleeper strip and interpolates the rail underside.</summary>
            /// <param name="x">Board-space X position to measure, in millimetres.</param>
            /// <param name="z">Board-space Z position to measure, in millimetres.</param>
            /// <param name="underside">Receives the interpolated support height at the nearest strip position.</param>
            /// <returns>Horizontal distance to the finite strip segment, in millimetres.</returns>
            internal double Distance(double x, double z, out double underside)
            {
                double dx = End.xMm - Start.xMm,
                    dz = End.zMm - Start.zMm;
                double t = Math.Clamp(((x - Start.xMm) * dx + (z - Start.zMm) * dz) / (dx * dx + dz * dz), 0, 1);
                double ox = x - (Start.xMm + t * dx),
                    oz = z - (Start.zMm + t * dz);
                underside = Math.Max(0, Start.yMm + t * (End.yMm - Start.yMm));
                return Math.Sqrt(ox * ox + oz * oz);
            }
        }

        /// <summary>Samples every physical route and yields the sleeper strips used by terrain clearance checks.</summary>
        /// <param name="track">Track model to use.</param>
        /// <returns>Two-millimetre samples along each route and, for turnouts, the connecting timber strips.</returns>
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
            if (!track.spec.IsPoint)
                yield break;

            // The long timbers between the two routes also need clearance.
            double through = track.RouteLength(0),
                branch = track.RouteLength(1);
            var heel = track.WorldPoint3(branch, 1);
            for (double s = 2; s <= through; s += 2)
            {
                var start = track.WorldPoint3(s, 0);
                double lo = 0,
                    hi = branch;
                var axis = track.WorldTangent3(s, 0);
                if ((heel.xMm - start.xMm) * axis.x + (heel.zMm - start.zMm) * axis.z < 0)
                    break;
                for (int i = 0; i < 16; i++)
                {
                    double mid = (lo + hi) / 2;
                    var p = track.WorldPoint3(mid, 1);
                    if ((p.xMm - start.xMm) * axis.x + (p.zMm - start.zMm) * axis.z < 0)
                        lo = mid;
                    else
                        hi = mid;
                }
                var end = track.WorldPoint3((lo + hi) / 2, 1);
                if ((end - start).Length > 2)
                    yield return new TrackStrip(start, end, ShoulderMm);
            }
        }

        /// <summary>Maps a millimetre coordinate to its terrain-clearance grid cell.</summary>
        /// <param name="value">Board-space coordinate, in millimetres.</param>
        /// <returns>Containing spatial-index cell along one horizontal axis.</returns>
        static int Index(double value) => (int)Math.Floor(value / CellMm);

        /// <summary>Builds a spatial index of track support strips that can limit this canvas.</summary>
        /// <param name="tracks">Track pieces whose physical routes and supports are indexed.</param>
        /// <param name="canvas">Canvas that bounds which portions of those strips are indexed.</param>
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
                if (
                    left > canvas.Right + MarginMm
                    || right < canvas.Left - MarginMm
                    || near > canvas.Far + MarginMm
                    || far < canvas.Near - MarginMm
                )
                    continue;
                for (int z = Index(near); z <= Index(far); z++)
                for (int x = Index(left); x <= Index(right); x++)
                {
                    if (!cells.TryGetValue((x, z), out var list))
                        cells.Add((x, z), list = new List<TrackStrip>());
                    list.Add(strip);
                }
            }
        }

        /// <summary>Returns the highest permitted terrain surface at an X/Z board position.</summary>
        /// <param name="x">X coordinate, in millimetres.</param>
        /// <param name="z">Z coordinate, in millimetres.</param>
        /// <returns>Highest permitted terrain height at this board position, in millimetres.</returns>
        public double Ceiling(double x, double z)
        {
            double height = LandscapeCanvas.MaximumHeightMm;
            if (!cells.TryGetValue((Index(x), Index(z)), out var strips))
                return height;
            foreach (var strip in strips)
                if (strip.Distance(x, z, out double underside) <= strip.HalfWidth + MarginMm)
                {
                    height = Math.Min(height, underside);
                    if (height == 0)
                        break;
                }
            return height;
        }

        /// <summary>Checks every stored terrain sample against the indexed physical track envelopes.</summary>
        /// <param name="canvas">Landscape Canvas value supplied as canvas.</param>
        /// <returns>True when every stored coarse height and fine-adjusted height stays below its local track ceiling.</returns>
        internal bool Clear(LandscapeCanvas canvas)
        {
            if (cells.Count == 0)
                return true;
            foreach (var node in canvas.Coarse)
            {
                var point = canvas.ToBoard(
                    new MmPoint(node.Key.x * LandscapeCanvas.CoarseStep, node.Key.z * LandscapeCanvas.CoarseStep)
                );
                if (node.Value > Ceiling(point.x, point.z) + 1e-8)
                    return false;
            }
            foreach (var node in canvas.Fine.Keys)
            {
                double x = node.x * LandscapeCanvas.FineStep,
                    z = node.z * LandscapeCanvas.FineStep;
                var point = canvas.ToBoard(new MmPoint(x, z));
                if (canvas.GridHeight(x, z) > Ceiling(point.x, point.z) + 1e-8)
                    return false;
            }
            return true;
        }

        /// <summary>Checks every stored terrain sample against the indexed physical track envelopes.</summary>
        /// <param name="session">Session whose terrain canvases are checked.</param>
        /// <param name="tracks">Track pieces that define the support and clearance envelopes.</param>
        /// <returns>True when every canvas's stored terrain respects the clearance envelopes.</returns>
        internal static bool Clear(LayoutSession session, IEnumerable<TrackModel> tracks)
        {
            foreach (var canvas in session.landscapes)
                if (canvas.SampleCount > 0 && !new LandscapeClearance(tracks, canvas).Clear(canvas))
                    return false;
            return true;
        }
    }

    /// <summary>Builds isolated terrain edits and checks them against physical track.</summary>
    public static class LandscapeForming
    {
        /// <summary>Raises terrain beneath every selected physical track route while preserving required rail clearance.</summary>
        /// <param name="canvas">Terrain canvas on which the trackbed preview is formed.</param>
        /// <param name="run">Selected physical track pieces to support.</param>
        /// <param name="layoutTracks">All layout track pieces, including unselected lower routes that constrain the fill.</param>
        /// <param name="runPerRise">Horizontal slope run per unit of vertical rise; values are clamped to zero through four.</param>
        /// <param name="result">Receives a copied canvas containing the proposed trackbed when the operation succeeds.</param>
        /// <param name="message">Receives a validation failure reason or the successful preview instruction.</param>
        /// <returns>True when selected elevated track intersects the canvas and a clear fill can be formed.</returns>
        public static bool TryMeetTrack(
            LandscapeCanvas canvas,
            IReadOnlyCollection<TrackModel> run,
            IEnumerable<TrackModel> layoutTracks,
            double runPerRise,
            out LandscapeCanvas result,
            out string message
        )
        {
            result = null;
            if (run.Count == 0 || !run.Any(TrackElevation.IsElevated))
            {
                message = "Choose elevated track.";
                return false;
            }

            // Lower rails retain clearance even when they are part of the selection.
            var all = new LandscapeClearance(layoutTracks, canvas);
            var strips = run.SelectMany(LandscapeClearance.Strips)
                .Where(s => Math.Max(s.Start.yMm, s.End.yMm) > 0 && Intersects(canvas, s, s.HalfWidth))
                .ToArray();
            if (strips.Length == 0)
            {
                message = "The elevated trackbed is outside this canvas.";
                return false;
            }

            foreach (var strip in strips)
            {
                var a = strip.Start;
                var b = strip.End;
                double dx = b.xMm - a.xMm,
                    dz = b.zMm - a.zMm;
                double length = Math.Sqrt(dx * dx + dz * dz);
                if (length <= 0)
                    continue;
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
                Accumulate(
                    fill,
                    canvas,
                    Math.Min(strip.Start.xMm, strip.End.xMm) - reach,
                    Math.Min(strip.Start.zMm, strip.End.zMm) - reach,
                    Math.Max(strip.Start.xMm, strip.End.xMm) + reach,
                    Math.Max(strip.Start.zMm, strip.End.zMm) + reach,
                    (x, z) =>
                    {
                        double distance = strip.Distance(x, z, out double h) - strip.HalfWidth;
                        return distance <= 0 ? h
                            : slope > 0 ? h - distance / slope
                            : 0;
                    }
                );
            }

            result = Apply(canvas, all, fill);
            message = "Preview trackbed and shoulders. Apply to form the embankment.";
            return true;
        }

        /// <summary>Extends raised track support into tapered side slopes inside the canvas bounds.</summary>
        /// <param name="canvas">Terrain canvas containing the existing raised peak.</param>
        /// <param name="clearance">Track clearance model used to prevent slopes entering protected envelopes.</param>
        /// <param name="center">Board-space X/Z position of the raised peak, in millimetres.</param>
        /// <param name="diameterMm">Brush diameter that limits how far the slope search extends, in millimetres.</param>
        /// <param name="runPerRise">Horizontal slope run per unit of vertical rise; values are clamped to zero through four.</param>
        /// <returns>A copied canvas with tapered shoulders added, or the input canvas when no slope can be formed.</returns>
        public static LandscapeCanvas Slopes(
            LandscapeCanvas canvas,
            LandscapeClearance clearance,
            MmPoint center,
            double diameterMm,
            double runPerRise
        )
        {
            double crest = canvas.Height(center.x, center.z);
            if (crest <= 0)
                return canvas;
            double slope = Math.Clamp(runPerRise, 0, 4);
            if (slope == 0)
                return canvas;
            double radius = diameterMm / 2;
            var fill = new Dictionary<(int, int), double>();
            AddShoulder(center, crest);
            for (int i = 0; i < 12; i++)
            {
                double angle = i * Math.PI / 6;
                var direction = new MmPoint(Math.Cos(angle), Math.Sin(angle));
                MmPoint edge = center;
                double edgeHeight = crest;
                for (
                    double distance = LandscapeCanvas.FineStep;
                    distance <= radius;
                    distance += LandscapeCanvas.FineStep
                )
                {
                    var at = center + direction * distance;
                    double height = canvas.Height(at.x, at.z);
                    if (height < crest * 0.9)
                        break;
                    edge = at;
                    edgeHeight = height;
                }
                if ((edge - center).Length > 0)
                    AddShoulder(edge, edgeHeight);
            }

            void AddShoulder(MmPoint peak, double height)
            {
                double reach = height * slope;
                Accumulate(
                    fill,
                    canvas,
                    peak.x - reach,
                    peak.z - reach,
                    peak.x + reach,
                    peak.z + reach,
                    (x, z) => height - (new MmPoint(x, z) - peak).Length / slope
                );
            }
            return Apply(canvas, clearance, fill);
        }

        /// <summary>Checks whether a padded strip bounding box intersects the canvas footprint.</summary>
        /// <param name="canvas">Canvas footprint to compare with the strip.</param>
        /// <param name="strip">Sampled physical track-support strip.</param>
        /// <param name="reach">Additional horizontal padding around the strip, in millimetres.</param>
        /// <returns>True when the padded strip box touches or crosses the canvas bounds.</returns>
        static bool Intersects(LandscapeCanvas canvas, LandscapeClearance.TrackStrip strip, double reach) =>
            Math.Min(strip.Start.xMm, strip.End.xMm) - reach <= canvas.Right
            && Math.Max(strip.Start.xMm, strip.End.xMm) + reach >= canvas.Left
            && Math.Min(strip.Start.zMm, strip.End.zMm) - reach <= canvas.Far
            && Math.Max(strip.Start.zMm, strip.End.zMm) + reach >= canvas.Near;

        /// <summary>Samples a target-height function over a bounded coarse-grid rectangle.</summary>
        /// <param name="fill">Coarse-grid heights accumulated by sample coordinate.</param>
        /// <param name="canvas">Canvas whose original sample grid defines the output keys.</param>
        /// <param name="left">Left X bound of the sample region in board millimetres.</param>
        /// <param name="near">Near Z bound of the sample region in board millimetres.</param>
        /// <param name="right">Right X bound of the sample region in board millimetres.</param>
        /// <param name="far">Far Z bound of the sample region in board millimetres.</param>
        /// <param name="height">Target terrain height at each board-space X/Z position, in millimetres.</param>
        static void Accumulate(
            Dictionary<(int, int), double> fill,
            LandscapeCanvas canvas,
            double left,
            double near,
            double right,
            double far,
            Func<double, double, double> height
        )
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
                if (h > fill.GetValueOrDefault((x, z)))
                    fill[(x, z)] = h;
            }
        }

        /// <summary>Applies coarse-grid fill heights to a copy while preserving fine detail and track clearance.</summary>
        /// <param name="canvas">Original terrain canvas to copy and raise.</param>
        /// <param name="clearance">Track clearance model used to cap each resulting sample.</param>
        /// <param name="fill">Proposed coarse-grid heights keyed by original grid index.</param>
        /// <returns>A new canvas containing the clearance-limited fill.</returns>
        static LandscapeCanvas Apply(
            LandscapeCanvas canvas,
            LandscapeClearance clearance,
            Dictionary<(int, int), double> fill
        )
        {
            var result = canvas.Copy();
            foreach (var node in fill)
            {
                var point = canvas.ToBoard(
                    new MmPoint(
                        node.Key.Item1 * LandscapeCanvas.CoarseStep,
                        node.Key.Item2 * LandscapeCanvas.CoarseStep
                    )
                );
                double previous = canvas.Coarse.GetValueOrDefault(node.Key);
                double next = Math.Max(previous, Math.Min(node.Value, clearance.Ceiling(point.x, point.z)));
                result.SetSample(node.Key.Item1, node.Key.Item2, next, false);
            }
            foreach (var node in canvas.Fine)
            {
                double x = node.Key.x * LandscapeCanvas.FineStep,
                    z = node.Key.z * LandscapeCanvas.FineStep;
                double coarse = result.CoarseGridHeight(x, z);
                if (coarse == canvas.CoarseGridHeight(x, z))
                    continue;
                var point = canvas.ToBoard(new MmPoint(x, z));
                double height = Math.Min(
                    clearance.Ceiling(point.x, point.z),
                    Math.Max(canvas.GridHeight(x, z), coarse)
                );
                result.SetSample(node.Key.x, node.Key.z, height - coarse, true);
            }
            return result;
        }
    }
}
