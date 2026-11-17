using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ModelRailway
{
    /// <summary>Represents Measurement Anchor data and behavior.</summary>
    [Serializable]
    public sealed class MeasurementAnchor
    {
        /// <summary>Track ID for this measurement Anchor.</summary>
        public string trackId;

        /// <summary>Analytic route index.</summary>
        public int route;

        /// <summary>distance in millimetres.</summary>
        public double distanceMm;

        /// <summary>Point for this measurement Anchor.</summary>
        public MmPoint point;

        /// <summary>Snapped for this measurement Anchor.</summary>
        public bool snapped;

        /// <summary>Endpoint for this measurement Anchor.</summary>
        public int endpoint = -1;

        /// <summary>Updates detach for measurement Anchor.</summary>
        /// <param name="layout">Layout model to use.</param>
        public void Detach(LayoutModel layout)
        {
            point = Resolve(layout);
            trackId = null;
            route = 0;
            distanceMm = 0;
            endpoint = -1;
            snapped = false;
        }

        /// <summary>Returns resolve from measurement Anchor.</summary>
        /// <param name="layout">Layout model to use.</param>
        /// <returns>The Resolve millimetre Point returned by this operation.</returns>
        public MmPoint Resolve(LayoutModel layout)
        {
            var track = string.IsNullOrEmpty(trackId) ? null : layout.tracks.Find(t => t.id == trackId);
            return track == null ? point
                : endpoint >= 0 ? track.End(endpoint).Position
                : track.Point(Math.Clamp(distanceMm, 0, track.RouteLength(route)), route);
        }
    }

    /// <summary>Represents Measurement Annotation data and behavior.</summary>
    [Serializable]
    public sealed class MeasurementAnnotation
    {
        /// <summary>Stable identifier for this measurement Annotation.</summary>
        public string id = Guid.NewGuid().ToString("N");

        /// <summary>Display label for this item.</summary>
        public string label = "Measurement";

        /// <summary>Stores a and b for measurement Annotation.</summary>
        public MeasurementAnchor a = new MeasurementAnchor(),
            b = new MeasurementAnchor();

        /// <summary>Calculates the distance for millimetre.</summary>
        /// <param name="layout">Layout model to use.</param>
        /// <returns>The calculated distance millimetre, in millimetres.</returns>
        public double DistanceMm(LayoutModel layout) => (a.Resolve(layout) - b.Resolve(layout)).Length;
    }

    /// <summary>Represents Clearance Finding data and behavior.</summary>
    public sealed class ClearanceFinding
    {
        /// <summary>Track IDs involved in the finding and its user-facing explanation.</summary>
        public string firstTrackId,
            secondTrackId,
            message;

        /// <summary>distance in millimetres.</summary>
        public double distanceMm;

        /// <summary>Location for this clearance Finding.</summary>
        public MmPoint location;

        /// <summary>Board Edge for this clearance Finding.</summary>
        public bool boardEdge;
    }

    /// <summary>Finds advisory track clearances and board-edge proximity in a layout.</summary>
    public static class LayoutDiagnostics
    {
        /// <summary>Returns inspect from layout Diagnostics.</summary>
        /// <param name="layout">Layout model to use.</param>
        /// <param name="trackThresholdMm">track Threshold in millimetres.</param>
        /// <param name="edgeThresholdMm">edge Threshold in millimetres.</param>
        /// <returns>The collection of Clearance Finding values produced by this operation.</returns>
        public static List<ClearanceFinding> Inspect(
            LayoutModel layout,
            double trackThresholdMm,
            double edgeThresholdMm
        )
        {
            var result = new List<ClearanceFinding>();
            var samples = layout
                .tracks.SelectMany(t =>
                    Enumerable
                        .Range(0, t.spec.RouteCount)
                        .SelectMany(route =>
                        {
                            int n = Math.Max(2, (int)Math.Ceiling(t.RouteLength(route) / 20));
                            return Enumerable
                                .Range(0, n + 1)
                                .Select(i => (track: t, route: route, p: t.Point(t.RouteLength(route) * i / n, route)));
                        })
                )
                .ToArray();
            foreach (var group in samples.GroupBy(x => x.track))
            foreach (var s in group)
            {
                double edge = Math.Min(layout.widthMm / 2 - Math.Abs(s.p.x), layout.depthMm / 2 - Math.Abs(s.p.z));
                if (edge < edgeThresholdMm)
                    result.Add(
                        new ClearanceFinding
                        {
                            firstTrackId = s.track.id,
                            distanceMm = edge,
                            location = s.p,
                            boardEdge = true,
                            message =
                                "Track centreline is close to the baseboard edge; this is geometric "
                                + "proximity, not a vehicle clearance guarantee.",
                        }
                    );
            }
            double cell = Math.Max(1, trackThresholdMm);
            var buckets = new Dictionary<(int x, int z), List<int>>();
            for (int i = 0; i < samples.Length; i++)
            {
                var p = samples[i].p;
                var key = ((int)Math.Floor(p.x / cell), (int)Math.Floor(p.z / cell));
                if (!buckets.TryGetValue(key, out var list))
                    buckets[key] = list = new List<int>();
                list.Add(i);
            }
            var emitted = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < samples.Length; i++)
            {
                var a = samples[i];
                int cx = (int)Math.Floor(a.p.x / cell),
                    cz = (int)Math.Floor(a.p.z / cell);
                for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                    if (buckets.TryGetValue((cx + dx, cz + dz), out var nearby))
                        foreach (int j in nearby)
                        {
                            if (j <= i)
                                continue;
                            var b = samples[j];
                            if (a.track == b.track || a.track.links.Any(l => l.HasValue && l.Value.track == b.track))
                                continue;
                            double d = (a.p - b.p).Length;
                            if (d >= trackThresholdMm)
                                continue;
                            string key =
                                string.CompareOrdinal(a.track.id, b.track.id) < 0
                                    ? a.track.id + "|" + b.track.id
                                    : b.track.id + "|" + a.track.id;
                            if (!emitted.Add(key))
                                continue;
                            result.Add(
                                new ClearanceFinding
                                {
                                    firstTrackId = a.track.id,
                                    secondTrackId = b.track.id,
                                    distanceMm = d,
                                    location = (a.p + b.p) * 0.5,
                                    message =
                                        "Sampled analytic track centrelines approach within the "
                                        + "advisory threshold; rolling-stock clearance is not assessed.",
                                }
                            );
                        }
            }
            if (layout.session != null)
                result.AddRange(PlatformAdvisories.Inspect(layout.session, trackThresholdMm));
            return result;
        }
    }

    /// <summary>Builds full-precision track construction measurements for export.</summary>
    public static class ConstructionReport
    {
        /// <summary>Formats a coordinate using invariant round-trip precision for CSV export.</summary>
        /// <param name="x">X coordinate, in millimetres.</param>
        /// <returns>Invariant round-trip number text for CSV export.</returns>
        static string N(double x) => x.ToString("R", CultureInfo.InvariantCulture);

        /// <summary>Escapes embedded quotes and wraps a value as a CSV field.</summary>
        /// <param name="x">Text used as the x for this operation.</param>
        /// <returns>CSV field with embedded quotes escaped and surrounding quotes added.</returns>
        static string Q(string x) => "\"" + (x ?? "").Replace("\"", "\"\"") + "\"";

        /// <summary>Exports authored and fitted track measurements as full-precision CSV.</summary>
        /// <param name="layout">Layout model to use.</param>
        /// <returns>Full-precision construction measurements CSV document.</returns>
        public static string Csv(LayoutModel layout)
        {
            var b = new StringBuilder(
                "kind,id,quantity,nominal_length_mm_per_piece_or_summary_total,"
                    + "mean_fitted_through_length_mm,mean_fitted_branch_length_mm,"
                    + "radius_or_gauge_mm,turnout_type,total_fitting_adjustment_mm\n"
            );
            foreach (var g in layout.tracks.GroupBy(t => (t.spec.id, Cut: t.spec.Flex == null ? 0 : t.spec.LengthMm)))
            {
                var t = g.First();
                b.Append("track,")
                    .Append(Q(g.Key.id))
                    .Append(',')
                    .Append(g.Count())
                    .Append(',')
                    .Append(N(t.spec.LengthMm))
                    .Append(',')
                    .Append(N(g.Average(x => x.RouteLength(0))))
                    .Append(',')
                    .Append(N(t.spec.IsPoint ? g.Average(x => x.RouteLength(1)) : 0))
                    .Append(',')
                    .Append(N(t.spec.radiusMm))
                    .Append(',')
                    .Append(Q(t.spec.IsPoint ? t.spec.label : ""))
                    .Append(',')
                    .Append(N(g.Sum(x => x.jointAdjustmentsMm.Sum()) / 2))
                    .Append('\n');
            }
            foreach (var g in layout.tracks.GroupBy(t => t.spec.scaleId))
                b.Append("scale_gauge,")
                    .Append(Q(g.Key))
                    .Append(',')
                    .Append(g.Count())
                    .Append(",,,,")
                    .Append(N(RailwayCatalogue.Scale(g.Key).gaugeMm))
                    .Append(",,\n");
            b.Append("board,width,1,")
                .Append(N(layout.widthMm))
                .Append(",,,,,\nboard,depth,1,")
                .Append(N(layout.depthMm))
                .Append(",,,,,\n");
            double nominal = layout.tracks.Sum(t => t.spec.LengthMm);
            double fittedThrough = layout.tracks.Sum(t => t.RouteLength(0));
            double fittedBranch = layout.tracks.Where(t => t.spec.IsPoint).Sum(t => t.RouteLength(1));
            int open = layout.tracks.Sum(t => t.links.Count(l => !l.HasValue));
            int circuits = 0;
            var seen = new HashSet<TrackModel>();
            foreach (var t in layout.tracks)
                if (seen.Add(t))
                {
                    var component = layout.Component(t);
                    seen.UnionWith(component);
                    circuits++;
                }
            int turnouts = layout.tracks.Count(t => t.spec.IsPoint);
            double adjustments = layout.tracks.Sum(t => t.jointAdjustmentsMm.Sum()) / 2;
            double budget =
                layout.tracks.Count == 0
                    ? 0
                    : layout.tracks.Min(t => layout.fitting.Resolve(t).maximumCircuitAdjustmentMm);
            b.Append("summary_total,authored_length,1,")
                .Append(N(nominal))
                .Append(",,,,,\nsummary_total,fitted_through_route_length,1,")
                .Append(N(fittedThrough))
                .Append(",,,,,\nsummary_total,fitted_branch_route_length,1,")
                .Append(N(fittedBranch))
                .Append(",,,,,\nsummary,turnouts,")
                .Append(turnouts)
                .Append(",,,,,,\nsummary_total,fitted_joint_adjustment,1,")
                .Append(N(adjustments))
                .Append(",,,,,\nsummary,open_endpoints,")
                .Append(open)
                .Append(",,,,,,\nsummary,track_components,")
                .Append(circuits)
                .Append(",,,,,,\n");
            b.Append("summary,minimum_circuit_fitting_budget,1,").Append(N(budget)).Append(",,,,,\n");
            foreach (var t in layout.tracks)
                for (int e = 0; e < t.links.Length; e++)
                    if (!t.links[e].HasValue)
                        b.Append("open_endpoint,").Append(Q(t.id + ":" + e)).Append(",1,,,,,,\n");
            b.Append("diagnostic,track_threshold_mm,1,")
                .Append(N(layout.trackClearanceThresholdMm))
                .Append(",,,,,\ndiagnostic,edge_threshold_mm,1,")
                .Append(N(layout.edgeClearanceThresholdMm))
                .Append(",,,,,\n");
            b.Append("diagnostic,advisory_findings,")
                .Append(
                    LayoutDiagnostics
                        .Inspect(layout, layout.trackClearanceThresholdMm, layout.edgeClearanceThresholdMm)
                        .Count
                )
                .Append(",,,,,,\n");
            return b.ToString();
        }
    }
}
