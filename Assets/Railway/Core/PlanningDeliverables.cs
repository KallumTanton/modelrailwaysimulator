using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ModelRailway
{
    /// <summary>Represents Planning Deliverables data and behavior.</summary>
    public static class PlanningDeliverables
    {
        /// <summary>Formats a measurement using invariant round-trip precision for CSV export.</summary>
        /// <param name="value">Numeric value supplied to this operation.</param>
        /// <returns>Invariant round-trip number text for CSV export.</returns>
        static string N(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        /// <summary>Escapes embedded quotes and wraps text as a CSV field.</summary>
        /// <param name="text">Text used as the text for this operation.</param>
        /// <returns>CSV field with embedded quotes escaped and surrounding quotes added.</returns>
        static string Q(string text) => "\"" + (text ?? "").Replace("\"", "\"\"") + "\"";

        /// <summary>Names the measurement anchor kind: fixed point, track endpoint, or route position.</summary>
        /// <param name="a">Measurement Anchor value supplied as a.</param>
        /// <returns>Anchor type label: fixed point, track endpoint, or route position.</returns>
        static string AnchorKind(MeasurementAnchor a) =>
            string.IsNullOrEmpty(a.trackId) ? "fixed point"
            : a.endpoint >= 0 ? "track endpoint"
            : "track distance";

        /// <summary>Returns measurements CSV from planning Deliverables.</summary>
        /// <param name="layout">Layout model to use.</param>
        /// <returns>The complete CSV document, including its header.</returns>
        public static string MeasurementsCsv(LayoutModel layout)
        {
            var b = new StringBuilder(
                "id,label,distance_mm,a_kind,a_track_id,a_route,a_endpoint,a_route_distance_mm,"
                    + "a_x_mm,a_z_mm,b_kind,b_track_id,b_route,b_endpoint,b_route_distance_mm,"
                    + "b_x_mm,b_z_mm\n"
            );
            foreach (var m in layout.measurements)
            {
                b.Append(Q(m.id)).Append(',').Append(Q(m.label)).Append(',').Append(N(m.DistanceMm(layout)));
                foreach (var a in new[] { m.a, m.b })
                {
                    var p = a.Resolve(layout);
                    var track = layout.tracks.Find(t => t.id == a.trackId);
                    double distance =
                        track == null ? 0
                        : a.endpoint >= 0 ? (a.endpoint == 0 ? 0 : track.RouteLength(a.route))
                        : Math.Clamp(a.distanceMm, 0, track.RouteLength(a.route));
                    b.Append(',')
                        .Append(Q(AnchorKind(a)))
                        .Append(',')
                        .Append(Q(a.trackId))
                        .Append(',')
                        .Append(a.route)
                        .Append(',')
                        .Append(a.endpoint)
                        .Append(',')
                        .Append(N(distance))
                        .Append(',')
                        .Append(N(p.x))
                        .Append(',')
                        .Append(N(p.z));
                }
                b.Append('\n');
            }
            return b.ToString();
        }

        /// <summary>Returns scenics CSV from planning Deliverables.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <returns>The complete CSV document, including its header.</returns>
        public static string ScenicsCsv(LayoutSession session)
        {
            var b = new StringBuilder(
                "record,id,definition_id,geometry_id,label,category,quantity,width_mm,height_mm,"
                    + "length_mm,x_mm,z_mm,base_mm,yaw_rad,socket_count\n"
            );
            foreach (var s in session.scenics)
            {
                var g = s.Definition;
                b.Append("instance,")
                    .Append(Q(s.id))
                    .Append(',')
                    .Append(Q(s.definitionId))
                    .Append(',')
                    .Append(Q(g.geometryId))
                    .Append(',')
                    .Append(Q(g.label))
                    .Append(',')
                    .Append(Q(g.category))
                    .Append(",1,")
                    .Append(N(g.widthMm))
                    .Append(',')
                    .Append(N(g.heightMm))
                    .Append(',')
                    .Append(N(g.lengthMm))
                    .Append(',')
                    .Append(N(s.Position.x))
                    .Append(',')
                    .Append(N(s.Position.z))
                    .Append(',')
                    .Append(N(s.BaseMm))
                    .Append(',')
                    .Append(N(s.YawRadians))
                    .Append(',')
                    .Append(g.Sockets.Count())
                    .Append('\n');
            }
            foreach (
                var g in session.scenics.GroupBy(s =>
                    (
                        s.definitionId,
                        s.Definition.geometryId,
                        s.Definition.widthMm,
                        s.Definition.heightMm,
                        s.Definition.lengthMm
                    )
                )
            )
                b.Append("inventory_total,,")
                    .Append(Q(g.Key.definitionId))
                    .Append(',')
                    .Append(Q(g.Key.geometryId))
                    .Append(",,,")
                    .Append(g.Count())
                    .Append(',')
                    .Append(N(g.Key.widthMm))
                    .Append(',')
                    .Append(N(g.Key.heightMm))
                    .Append(',')
                    .Append(N(g.Key.lengthMm))
                    .Append(",,,,,\n");
            return b.ToString();
        }

        /// <summary>Returns advisories CSV from planning Deliverables.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <returns>The complete CSV document, including its header.</returns>
        public static string AdvisoriesCsv(LayoutSession session)
        {
            var b = new StringBuilder("track_id,other_object_id,sampled_distance_mm,x_mm,z_mm,limitations\n");
            foreach (
                var f in LayoutDiagnostics.Inspect(
                    session.layout,
                    session.layout.trackClearanceThresholdMm,
                    session.layout.edgeClearanceThresholdMm
                )
            )
                b.Append(Q(f.firstTrackId))
                    .Append(',')
                    .Append(Q(f.secondTrackId))
                    .Append(',')
                    .Append(N(f.distanceMm))
                    .Append(',')
                    .Append(N(f.location.x))
                    .Append(',')
                    .Append(N(f.location.z))
                    .Append(',')
                    .Append(Q(f.message))
                    .Append('\n');
            return b.ToString();
        }

        /// <summary>Updates export for planning Deliverables.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <param name="reportPath">Text used as the report Path for this operation.</param>
        public static void Export(LayoutSession session, string reportPath)
        {
            string stem = Path.Combine(Path.GetDirectoryName(reportPath), Path.GetFileNameWithoutExtension(reportPath));
            // Materialize every report before writing so invalid model data cannot create a partial set.
            var reports = new[]
            {
                (reportPath, ConstructionReport.Csv(session.layout)),
                (stem + "-tracks.csv", LayoutPersistence.ConstructionCsv(session.layout)),
                (stem + "-measurements.csv", MeasurementsCsv(session.layout)),
                (stem + "-scenics.csv", ScenicsCsv(session)),
                (stem + "-advisories.csv", AdvisoriesCsv(session)),
            };
            foreach (var report in reports)
                LayoutPersistence.SaveAtomic(report.Item1, report.Item2);
        }
    }
}
