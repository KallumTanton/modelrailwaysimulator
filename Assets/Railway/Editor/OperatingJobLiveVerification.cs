using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace ModelRailway.Editor
{
    public static class OperatingJobLiveVerification
    {
        static int checks;

        static void Check(bool ok, string message)
        {
            checks++;
            if (!ok)
                throw new Exception("Operating job live check: " + message);
        }

        [MenuItem("Railway/Verify operating job startup (Play mode)")]
        public static void RunMenu() => Debug.Log(StartJob());

        [MenuItem("Railway/Verify ramp selection (Play mode)")]
        public static void RampSelectionMenu() => Debug.Log(RampSelection());

        public static string StartJob()
        {
            checks = 0;
            Check(Application.isPlaying, "Play mode is active");
            var sim = UnityEngine.Object.FindAnyObjectByType<RailwaySimulator>();
            var hud = sim.GetComponent<RailwayHud>();
            Check(sim.StartOperatingJob("job-1-simple-shunting"), sim.Message);
            Check(
                sim.Session.locomotives.Count == 1 && sim.Session.wagons.Count == 4,
                "The job loads its locomotive and four wagons"
            );
            Check(
                sim.Session.couplings.Count == 2 && sim.Session.ramps.Count == 1,
                "The job preserves its initial wagon couplings and uncoupler"
            );
            Check(
                sim.ActiveJob != null
                    && sim.ActiveJob.CompletedSteps == 0
                    && sim.ActiveJob.CurrentStep.id == "select-siding",
                "The first objective starts in order"
            );
            Check(!hud.ModalOpen, "The objective flyout allows controls while the job is active");
            Check(
                hud.transform.Find("Workshop UI/Tool flyout/Jobs scroll")?.gameObject.activeSelf == true,
                "The Jobs tool opens after starting"
            );
            hud.RefreshJobs();
            return "PASS: " + checks + " live operating-job startup assertions.";
        }

        public static string RampSelection()
        {
            checks = 0;
            Check(Application.isPlaying, "Play mode is active");
            var sim = UnityEngine.Object.FindAnyObjectByType<RailwaySimulator>();
            Check(sim.StartOperatingJob("job-1-simple-shunting"), sim.Message);
            var ramp = sim.Session.ramps[0];
            var view = UnityEngine.Object.FindObjectsByType<UncouplingRampView>().First(x => x.Model == ramp);
            Physics.SyncTransforms();
            var center = ramp.cursor.Position.Render(RailVisual.RailTop + 0.5);
            var centerHits = Physics.RaycastAll(new Ray(center, Vector3.down), 1);
            Check(
                centerHits.Any(x => x.collider.GetComponentInParent<UncouplingRampView>() == view),
                "Ramp centre has a selectable hit area"
            );
            Check(
                centerHits.Any(x => x.collider.GetComponentInParent<TrackView>() != null),
                "Track hitbox overlaps the ramp centre for priority testing"
            );
            var resolver = typeof(RailwaySimulator).GetMethod(
                "ResolvePick",
                BindingFlags.Instance | BindingFlags.NonPublic
            );
            Check(
                ReferenceEquals(resolver.Invoke(sim, new object[] { centerHits }), ramp),
                "Ramp wins over the overlapping track collider"
            );

            var edge = view.transform.TransformPoint(new Vector3(0.04f, 0.02f, 0));
            var edgeHits = Physics.RaycastAll(new Ray(edge + Vector3.up * 0.5f, Vector3.down), 1);
            Check(
                edgeHits.Any(x => x.collider.GetComponentInParent<UncouplingRampView>() == view),
                "Area around the visible ramp is selectable"
            );
            Check(
                ReferenceEquals(resolver.Invoke(sim, new object[] { edgeHits }), ramp),
                "Ramp wins at the edge of its enlarged hit area"
            );
            return "PASS: " + checks + " ramp-selection priority assertions.";
        }
    }
}
