using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ModelRailway.Editor
{
    public static class OperatingJobVerification
    {
        static int checks;

        static void Check(bool condition, string message)
        {
            checks++;
            if (!condition)
                throw new Exception("Operating job: " + message);
        }

        [MenuItem("Railway/Verify operating jobs")]
        public static void RunMenu() => Debug.Log(RunAll());

        public static string RunAll()
        {
            checks = 0;
            var job = OperatingJobCatalogue.Find("job-1-simple-shunting");
            Check(job != null, "simple shunting job loads from its generic definition file");
            var session = LayoutPersistence.Deserialize(job.layoutJson);
            Check(
                session.locomotives.Count == 1 && session.wagons.Count == 4,
                "job layout contains the locomotive and four wagons"
            );
            Check(
                session.couplings.Count == 2 && session.ramps.Count == 1,
                "source layout retains the already coupled wagon group and uncoupler"
            );
            Check(
                job.steps.Length == 8 && job.steps.Select(x => x.id).Distinct().Count() == 8,
                "ordered job steps have unique stable identities"
            );
            Check(
                session.layout.tracks.Any(x => x.id == job.pointId && x.spec.IsPoint),
                "job point reference exists in the layout snapshot"
            );
            Check(
                job.wagonIds.Length == 4 && job.wagonIds.All(id => session.wagons.Any(x => x.id == id)),
                "all four wagon roles resolve against the snapshot"
            );
            Check(
                session.ramps.Any(x => x.id == job.steps.First(s => s.condition == "ramp_raised").targetId),
                "uncoupler reference resolves against the snapshot"
            );

            var progress = new OperatingJobProgress(job, session);
            progress.Tick(session);
            Check(progress.CompletedSteps == 0, "job waits for the point to be set to the siding route");
            session.layout.tracks.First(x => x.id == job.pointId).selectedRoute = 1;
            progress.Tick(session);
            Check(progress.CompletedSteps == 1, "siding route advances the first step");
            var loco = session.locomotives[0];
            loco.speedMmPerSecond = 250;
            var anyWagon = session.wagons.First(x => x.id == "718cf35f67a7472e9a345387f43c573d");
            session.couplings.Add(new CouplerLink(loco, 0, anyWagon, 0));
            session.couplings.Add(
                new CouplerLink(session.wagons.First(x => x.id == "ba3b406b1e7242f7ad1b489d1353ee56"), 0, anyWagon, 1)
            );
            progress.Tick(session);
            Check(
                progress.CompletedSteps == 2,
                "a direct locomotive coupling and complete four-wagon consist pass without a speed gate"
            );
            Check(progress.CurrentStep.id == "clear-siding", "the job proceeds to moving the consist clear");

            var wagonsOnly = LayoutPersistence.Deserialize(job.layoutJson);
            var detachedProgress = new OperatingJobProgress(job, wagonsOnly);
            wagonsOnly.layout.tracks.First(x => x.id == job.pointId).selectedRoute = 1;
            detachedProgress.Tick(wagonsOnly);
            var detachedFirst = wagonsOnly.wagons.First(x => x.id == "ba3b406b1e7242f7ad1b489d1353ee56");
            var detachedSecond = wagonsOnly.wagons.First(x => x.id == "718cf35f67a7472e9a345387f43c573d");
            wagonsOnly.couplings.Add(new CouplerLink(detachedFirst, 0, detachedSecond, 1));
            detachedProgress.Tick(wagonsOnly);
            Check(
                detachedProgress.CompletedSteps == 1,
                "four connected wagons do not complete the step without the locomotive"
            );
            return "PASS: " + checks + " operating-job definition and progression assertions.";
        }
    }
}
