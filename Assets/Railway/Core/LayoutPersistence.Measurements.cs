using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ModelRailway
{
    public static partial class LayoutPersistence
    {
        /// <summary>Writes anchor Fields.</summary>
        /// <param name="b">String Builder value supplied as b.</param>
        /// <param name="a">Measurement Anchor value supplied as a.</param>
        /// <param name="p">Text used as the p for this operation.</param>
        /// <param name="layout">Layout model to use.</param>
        static void WriteAnchorFields(StringBuilder b, MeasurementAnchor a, string p, LayoutModel layout)
        {
            var point = a.Resolve(layout);
            var track = layout.tracks.Find(t => t.id == a.trackId);
            string kind =
                track == null ? "point"
                : a.endpoint >= 0 ? "endpoint"
                : "distance";
            double distance =
                track == null ? 0
                : a.endpoint >= 0 ? (a.endpoint == 0 ? 0 : track.RouteLength(a.route))
                : Math.Clamp(a.distanceMm, 0, track.RouteLength(a.route));
            b.Append(",\"")
                .Append(p)
                .Append("Track\":")
                .Append(Q(track?.id ?? ""))
                .Append(",\"")
                .Append(p)
                .Append("Kind\":")
                .Append(Q(kind))
                .Append(",\"")
                .Append(p)
                .Append("Endpoint\":")
                .Append(track == null ? -1 : a.endpoint)
                .Append(",\"")
                .Append(p)
                .Append("Route\":")
                .Append(track == null ? 0 : a.route)
                .Append(",\"")
                .Append(p)
                .Append("DistanceMm\":")
                .Append(N(distance))
                .Append(",\"")
                .Append(p)
                .Append("Xmm\":")
                .Append(N(point.x))
                .Append(",\"")
                .Append(p)
                .Append("Zmm\":")
                .Append(N(point.z));
        }

        /// <summary>Reads measurements.</summary>
        /// <param name="d">Document value supplied as d.</param>
        /// <param name="session">Layout session to use.</param>
        static void ReadMeasurements(Document d, LayoutSession session)
        {
            if (d.version < 6)
                return;
            var records = d.measurements ?? Array.Empty<MeasurementRecord>();
            Require(records.Length <= 10000, "Too many measurements.");
            var ids = new HashSet<string>();
            foreach (var m in records)
            {
                Require(
                    m != null
                        && !string.IsNullOrWhiteSpace(m.id)
                        && ids.Add(m.id)
                        && !string.IsNullOrWhiteSpace(m.label)
                        && m.label.Length <= 512,
                    "Invalid measurement identity or label."
                );
                session.layout.measurements.Add(
                    new MeasurementAnnotation
                    {
                        id = m.id,
                        label = m.label,
                        a = ReadAnchor(
                            d.version,
                            session.layout,
                            m.aKind,
                            m.aTrack,
                            m.aRoute,
                            m.aEndpoint,
                            m.aDistanceMm,
                            m.aXmm,
                            m.aZmm
                        ),
                        b = ReadAnchor(
                            d.version,
                            session.layout,
                            m.bKind,
                            m.bTrack,
                            m.bRoute,
                            m.bEndpoint,
                            m.bDistanceMm,
                            m.bXmm,
                            m.bZmm
                        ),
                    }
                );
            }
        }

        /// <summary>Reads anchor.</summary>
        /// <param name="version">Layout schema version.</param>
        /// <param name="layout">Layout model to use.</param>
        /// <param name="kind">Text used as the kind for this operation.</param>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <param name="route">Analytic route index.</param>
        /// <param name="endpoint">Endpoint index, count, or option used by this operation.</param>
        /// <param name="distance">Numeric distance supplied to this operation.</param>
        /// <param name="x">X coordinate, in millimetres.</param>
        /// <param name="z">Z coordinate, in millimetres.</param>
        /// <returns>The Read Anchor Measurement Anchor returned by this operation.</returns>
        static MeasurementAnchor ReadAnchor(
            int version,
            LayoutModel layout,
            string kind,
            string id,
            int route,
            int endpoint,
            double distance,
            double x,
            double z
        )
        {
            Require(
                Finite(x) && Finite(z) && Finite(distance) && distance >= 0,
                "Invalid measurement anchor coordinates or distance."
            );
            var track = layout.tracks.Find(t => t.id == id);
            if (version < 8)
            {
                if (track == null)
                    return new MeasurementAnchor { point = new MmPoint(x, z) };
                Require(
                    route >= 0 && route < track.spec.RouteCount && distance <= track.RouteLength(route),
                    "Invalid legacy measurement route or distance."
                );
                endpoint =
                    distance == 0 ? 0
                    : distance == track.RouteLength(route) ? track.spec.RouteEnd(route)
                    : -1;
                kind = endpoint >= 0 ? "endpoint" : "distance";
            }
            Require(kind == "point" || kind == "distance" || kind == "endpoint", "Invalid measurement anchor kind.");
            if (kind == "point")
            {
                Require(
                    string.IsNullOrEmpty(id) && route == 0 && distance == 0 && endpoint == -1,
                    "Point anchor must not reference track."
                );
                return new MeasurementAnchor { point = new MmPoint(x, z) };
            }
            Require(
                track != null && route >= 0 && route < track.spec.RouteCount,
                "Missing measurement track or invalid route."
            );
            Require(distance <= track.RouteLength(route), "Measurement distance exceeds route.");
            Require(
                kind == "endpoint" ? (endpoint == 0 || endpoint == track.spec.RouteEnd(route)) : endpoint == -1,
                "Invalid measurement endpoint."
            );
            if (kind == "endpoint")
                Require(
                    distance == (endpoint == 0 ? 0 : track.RouteLength(route)),
                    "Endpoint distance disagrees with endpoint identity."
                );
            return new MeasurementAnchor
            {
                trackId = id,
                route = route,
                endpoint = endpoint,
                distanceMm = distance,
                point = new MmPoint(x, z),
                snapped = true,
            };
        }
    }
}
