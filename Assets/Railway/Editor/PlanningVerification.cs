using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ModelRailway.Editor
{
    public static class PlanningVerification
    {
        static int checks;

        static void Check(bool ok, string message)
        {
            checks++;
            if (!ok)
                throw new Exception("Planning: " + message);
        }

        [MenuItem("Railway/Verify layout planning")]
        public static void RunMenu() => Debug.Log(RunAll());

        public static string RunAll()
        {
            checks = 0;
            var s = new LayoutSession();
            s.layout.widthMm = 1800;
            s.layout.depthMm = 1200;
            var a = new TrackModel(RailwayCatalogue.Track("s335"), new MmPoint(-300, 0));
            var b = new TrackModel(RailwayCatalogue.Track("r2-45"), new MmPoint(100, 100));
            s.layout.tracks.Add(a);
            s.layout.tracks.Add(b);
            var m = new MeasurementAnnotation
            {
                label = "Span",
                a = new MeasurementAnchor
                {
                    trackId = a.id,
                    route = 0,
                    distanceMm = 120,
                },
                b = new MeasurementAnchor { point = new MmPoint(0, 300) },
            };
            s.layout.measurements.Add(m);
            double before = m.DistanceMm(s.layout);
            a.origin = a.origin + new MmPoint(10, 0);
            Check(Math.Abs(m.DistanceMm(s.layout) - before) > 1, "track anchored measurements follow moved track");
            Check(
                Math.Abs(m.DistanceMm(s.layout) - (m.a.Resolve(s.layout) - m.b.Resolve(s.layout)).Length) < 1e-10,
                "measurement uses analytic doubles"
            );
            s.layout.trackClearanceThresholdMm = 42.5;
            s.layout.edgeClearanceThresholdMm = 20.25;
            string json = LayoutPersistence.Serialize(s);
            var loaded = LayoutPersistence.Deserialize(json);
            Check(LayoutPersistence.Serialize(loaded) == json, "version eight measurement and threshold round trip");
            Check(loaded.layout.measurements.Single().DistanceMm(loaded.layout) > 0, "annotation restores");
            Check(
                loaded.layout.trackClearanceThresholdMm == 42.5 && loaded.layout.edgeClearanceThresholdMm == 20.25,
                "diagnostic thresholds restore"
            );
            Check(
                ConstructionReport.Csv(loaded.layout).Contains("r2-45")
                    && ConstructionReport.Csv(loaded.layout).Contains("nominal_length_mm"),
                "report exports inventory in CSV"
            );
            Check(
                LayoutDiagnostics.Inspect(loaded.layout, 42.5, 20.25).All(x => x.distanceMm >= 0),
                "clearance findings are non-blocking geometric facts"
            );
            var report = ConstructionReport.Csv(loaded.layout);
            Check(
                report.Contains("open_endpoints")
                    && report.Contains("track_components")
                    && report.Contains("minimum_circuit_fitting_budget"),
                "report includes topology and fitting summary"
            );
            Check(
                report.Contains("authored_length")
                    && report.Contains("fitted_through_route_length")
                    && report.Contains("fitted_branch_route_length"),
                "report separates authored, fitted through and fitted branch lengths"
            );
            Check(
                report.Contains("scale_gauge") && report.Contains("advisory_findings"),
                "report includes gauge and diagnostics summary"
            );
            var removable = loaded.layout.measurements.Single();
            loaded.layout.measurements.Remove(removable);
            Check(loaded.layout.measurements.Count == 0, "measurement can be removed from saved model");
            string legacy = json.Replace("\"version\":18", "\"version\":5");
            var old = LayoutPersistence.Deserialize(legacy);
            Check(
                old.layout.measurements.Count == 0 && old.layout.trackClearanceThresholdMm == 40,
                "version five migrates with planning defaults"
            );
            return "PASS: "
                + checks
                + " planning assertions: analytic measurements, v9 round trip, v5 migration, diagnostics and report export.";
        }
    }
}
