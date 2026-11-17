using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ModelRailway.Editor
{
    public static class PlanningDeliverablesVerification
    {
        static int checks;

        static void Check(bool ok, string message)
        {
            checks++;
            if (!ok)
                throw new Exception("Planning deliverables: " + message);
        }

        static void Reject(string json, string message)
        {
            bool rejected = false;
            try
            {
                LayoutPersistence.Deserialize(json);
            }
            catch (InvalidDataException)
            {
                rejected = true;
            }
            Check(rejected, message);
        }

        static void Columns(string csv, int expected)
        {
            bool quoted = false;
            int fields = 1;
            for (int i = 0; i < csv.Length; i++)
            {
                char c = csv[i];
                if (c == '"')
                {
                    if (quoted && i + 1 < csv.Length && csv[i + 1] == '"')
                    {
                        i++;
                        continue;
                    }
                    quoted = !quoted;
                }
                else if (!quoted && c == ',')
                    fields++;
                else if (!quoted && c == '\n')
                {
                    Check(fields == expected, "CSV field count " + fields + " / " + expected);
                    fields = 1;
                }
            }
            Check(!quoted, "CSV quotes close");
        }

        [MenuItem("Railway/Verify planning deliverables")]
        public static void RunMenu() => Debug.Log(RunAll());

        public static string RunAll()
        {
            checks = 0;
            var s = TrackFittingVerification.Example();
            foreach (var t in s.layout.tracks)
                for (int end = 0; end < t.links.Length; end++)
                {
                    int route = end == 2 ? 1 : 0;
                    s.layout.measurements.Add(
                        new MeasurementAnnotation
                        {
                            label = "End " + end,
                            a = new MeasurementAnchor
                            {
                                trackId = t.id,
                                endpoint = end,
                                route = route,
                                distanceMm = end == 0 ? 0 : t.RouteLength(route),
                            },
                            b = new MeasurementAnchor { point = new MmPoint(0, 0) },
                        }
                    );
                }
            Check(s.layout.ConnectTouching(s.layout.tracks.Last()) == 1, "Fitting example closes");
            foreach (var m in s.layout.measurements)
            {
                var t = s.layout.tracks.Find(x => x.id == m.a.trackId);
                Check(
                    (m.a.Resolve(s.layout) - t.End(m.a.endpoint).Position).Length == 0,
                    "Endpoint follows fitting exactly"
                );
            }
            string fitted = LayoutPersistence.Serialize(s);
            Check(
                LayoutPersistence.Serialize(LayoutPersistence.Deserialize(fitted)) == fitted,
                "Fitted anchor exact reload"
            );
            var move = new TrackMovement(s.layout, new[] { s.layout.tracks[0] }, s.layout.tracks[0]);
            move.Apply(new MmPoint(-400, -480), 0.03);
            foreach (var m in s.layout.measurements)
            {
                var t = s.layout.tracks.Find(x => x.id == m.a.trackId);
                Check(
                    (m.a.Resolve(s.layout) - t.End(m.a.endpoint).Position).Length == 0,
                    "Anchor follows movement and rotation"
                );
            }
            string moved = LayoutPersistence.Serialize(s);
            var history = new LayoutHistory();
            history.Record("Move", fitted, moved);
            Check(history.Undo() == fitted && history.Redo() == moved, "Anchor history is exact");
            var deleted = s.layout.tracks[0];
            var anchor = s.layout.measurements[0].a;
            var resolved = anchor.Resolve(s.layout);
            anchor.Detach(s.layout);
            Check(
                anchor.Resolve(s.layout).x == resolved.x && anchor.Resolve(s.layout).z == resolved.z,
                "Detach preserves latest fitted position"
            );
            var basic = new LayoutSession();
            var track = new TrackModel(RailwayCatalogue.Track("s168"), default) { id = "anchor-track" };
            basic.layout.tracks.Add(track);
            basic.layout.measurements.Add(
                new MeasurementAnnotation
                {
                    id = "dimension",
                    label = "Quoted, \"name\"\nline\t\u0001",
                    a = new MeasurementAnchor { trackId = track.id, distanceMm = 123.45678901234567 },
                    b = new MeasurementAnchor { point = new MmPoint(17.123456789012345, 23.987654321098765) },
                }
            );
            string json = LayoutPersistence.Serialize(basic);
            Check(
                LayoutPersistence.Serialize(LayoutPersistence.Deserialize(json)) == json,
                "Escaped labels and full-precision anchors round trip"
            );
            Reject(json.Replace("\"aRoute\":0", "\"aRoute\":9"), "Invalid route rejected");
            Reject(json.Replace("\"aDistanceMm\":123.45678901234567", "\"aDistanceMm\":169"), "Beyond route rejected");
            Reject(json.Replace("\"aTrack\":\"anchor-track\"", "\"aTrack\":\"missing\""), "Missing reference rejected");
            Reject(json.Replace("\"aKind\":\"distance\"", "\"aKind\":\"unknown\""), "Unknown anchor kind rejected");
            Reject(json.Replace("\"aEndpoint\":-1", "\"aEndpoint\":2"), "Inconsistent endpoint rejected");
            Reject(
                json.Replace("\"aDistanceMm\":123.45678901234567", "\"aDistanceMm\":-1"),
                "Negative distance rejected"
            );
            basic.layout.measurements.Add(basic.layout.measurements[0]);
            Reject(LayoutPersistence.Serialize(basic), "Duplicate measurement ID rejected");
            basic.layout.measurements.RemoveAt(1);
            basic.layout.measurements[0].label = new string('x', 513);
            Reject(LayoutPersistence.Serialize(basic), "Oversized label rejected");
            basic.layout.measurements[0].label = "Precision, \"quoted\"\nrow";
            foreach (int version in new[] { 6, 7 })
            {
                string legacy = json.Replace("\"version\":18", "\"version\":" + version)
                    .Replace("\"aTrack\":\"anchor-track\"", "\"aTrack\":\"missing\"");
                var loaded = LayoutPersistence.Deserialize(legacy);
                Check(
                    loaded.layout.measurements[0].a.trackId == null && loaded.layout.measurements[0].a.point.x == 0,
                    "Legacy missing track detaches to stored fallback"
                );
            }
            var scene = new ScenicModel("platform-straight");
            basic.scenics.Add(scene);
            track.origin = new MmPoint(60, -100);
            var advice = PlatformAdvisories.Inspect(basic, 40).Single();
            Check(
                Math.Abs(advice.distanceMm - 20) < 1e-9
                    && advice.message.Contains("not vehicle-clearance certification"),
                "Platform advisory reports centreline gap and limitations"
            );
            scene.yawRadians = Math.PI / 2;
            Check(PlatformAdvisories.Inspect(basic, 40).Single().distanceMm == 0, "Advisory uses rotated footprint");
            Columns(PlanningDeliverables.MeasurementsCsv(basic.layout), 17);
            Columns(PlanningDeliverables.ScenicsCsv(basic), 15);
            Columns(PlanningDeliverables.AdvisoriesCsv(basic), 6);
            Columns(ConstructionReport.Csv(basic.layout), 9);
            Check(
                PlanningDeliverables.MeasurementsCsv(basic.layout).Contains("123.45678901234567"),
                "Export retains round-trip distance"
            );
            Check(
                ConstructionReport.Csv(basic.layout).Contains("mean_fitted_through_length_mm")
                    && ConstructionReport.Csv(basic.layout).Contains("summary_total"),
                "Means and totals are labelled"
            );
            return "PASS: "
                + checks
                + " planning deliverable assertions: fitting/movement anchors, migration/import rejection, "
                + "exact export, CSV columns and platform advisories.";
        }
    }
}
