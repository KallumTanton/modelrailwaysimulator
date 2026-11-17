using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace ModelRailway.Editor
{
    // Run only in a disposable Play session. These checks invoke the workshop's editing commands.
    public static class ScenicPlanningLiveVerification
    {
        static int checks,
            tick,
            frame;
        static string expected;
        static MmPoint stockPosition;
        static RailwaySimulator Sim => UnityEngine.Object.FindAnyObjectByType<RailwaySimulator>();
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        static void Check(bool ok, string message)
        {
            checks++;
            if (!ok)
                throw new Exception("Live scenic/planning: " + message);
        }

        static void Field(string name, object value) =>
            typeof(RailwaySimulator).GetField(name, Private).SetValue(Sim, value);

        static void Call(string name) => typeof(RailwaySimulator).GetMethod(name, Private).Invoke(Sim, null);

        static void Place(string id, double x, double z, double yaw = 0)
        {
            int count = Sim.Session.scenics.Count;
            Sim.BeginScenic(id);
            Field("rotationRadians", yaw);
            Sim.UpdatePlacement(new MmPoint(x, z));
            Sim.CommitPlacement();
            Check(
                Sim.HasPlacement && Sim.Session.scenics.Count == count + 1,
                "Place and retain " + id + ": " + Sim.Message
            );
            Sim.CancelPlacement();
        }

        public static string Station()
        {
            checks = 0;
            var sim = Sim;
            Check(Application.isPlaying, "Play mode required");
            Check(sim.CreateTemplate("shunting-oval"), "Powered oval fixture");
            var snapTrack = sim.Layout.tracks[0];
            double snapAlong = snapTrack.RouteLength(0) / 2;
            var snapPoint = snapTrack.Point(snapAlong, 0);
            var snapTangent = snapTrack.LocalTangent(snapAlong, 0).Rotate(snapTrack.yawRadians);
            var snapNormal = new MmPoint(snapTangent.z, -snapTangent.x);
            string beforeSnap = LayoutPersistence.Serialize(sim.Session);
            sim.BeginScenic("platform-straight");
            sim.UpdatePlacement(snapPoint + snapNormal * 140, true);
            var snapProposal = (ScenicProposal)
                typeof(RailwaySimulator).GetField("scenicProposal", Private).GetValue(sim);
            Check(
                snapProposal.trackEdgeSnapped && sim.Message.Contains("Rail edge"),
                "Shift placement previews an analytic rail-edge snap"
            );
            Check(
                beforeSnap == LayoutPersistence.Serialize(sim.Session),
                "Shift preview does not mutate the live layout"
            );
            sim.CancelPlacement();
            Place("platform-straight", -150, 350, Math.PI / 2);
            Place("platform-straight", 149, 350, Math.PI / 2);
            Place("platform-ramp", 375, 260);
            Place("platform-ramp", -375, 260);
            Place("platform-shelter", 60, 350);
            Place("person-standing", 15, 350);
            Place("tree-round", 200, 0, 0.73);
            var tree = sim.Session.scenics.Last();
            Check(tree.yawRadians == 0.73, "Free rotation preserves double yaw");
            string before = LayoutPersistence.Serialize(sim.Session);
            int history = sim.History.UndoCount;
            sim.BeginScenic("platform-straight");
            sim.UpdatePlacement(new MmPoint(149, 350));
            Check(sim.Message.Contains("occupied"), "Occupied socket explanation");
            sim.CommitPlacement();
            Check(sim.HasPlacement && sim.Session.scenics.Count == 7, "Occupied socket commit blocked");
            sim.CancelPlacement();
            Check(
                LayoutPersistence.Serialize(sim.Session) == before && sim.History.UndoCount == history,
                "Cancel/reject creates no edit"
            );
            sim.SelectObject(tree);
            Field("pendingDrag", tree);
            Field("pointerBoardStart", tree.Position);
            Call("StartObjectDrag");
            Field("rotationRadians", 0.2);
            sim.UpdatePlacement(new MmPoint(250, 20));
            Check(LayoutPersistence.Serialize(sim.Session) == before, "Existing scenic preview is isolated");
            sim.CancelPlacement();
            Check(LayoutPersistence.Serialize(sim.Session) == before, "Existing move cancel");
            tree = sim.Session.scenics.Last();
            sim.SelectObject(tree);
            Field("pendingDrag", tree);
            Field("pointerBoardStart", tree.Position);
            Call("StartObjectDrag");
            Field("rotationRadians", 0.2);
            sim.UpdatePlacement(new MmPoint(250, 20));
            sim.CommitPlacement();
            var after = LayoutPersistence.Serialize(sim.Session);
            Check(after != before, "Existing move commits");
            sim.Undo();
            Check(LayoutPersistence.Serialize(sim.Session) == before, "Move undo");
            sim.Redo();
            Check(LayoutPersistence.Serialize(sim.Session) == after, "Move redo");
            double width = sim.Layout.widthMm;
            Place("coal-box", 850, 0);
            sim.ResizeBoard(1600, sim.Layout.depthMm);
            Check(sim.Layout.widthMm == width, "Scenery prevents invalid shrink");
            sim.ResizeBoard(2000, 1400);
            Check(sim.Layout.widthMm == 2000, "Valid resize");
            LayoutPersistence.Deserialize(LayoutPersistence.Serialize(sim.Session));
            sim.Undo();
            Check(sim.Layout.widthMm == width, "Resize undo");
            sim.Redo();
            var rail = sim.Layout.tracks[0];
            sim.Layout.measurements.Add(
                new MeasurementAnnotation
                {
                    label = "Station reference",
                    a = new MeasurementAnchor
                    {
                        trackId = rail.id,
                        route = 0,
                        endpoint = 1,
                        distanceMm = rail.RouteLength(0),
                    },
                    b = new MeasurementAnchor { point = new MmPoint(150, 350) },
                }
            );
            string snapshot = LayoutPersistence.Serialize(sim.Session);
            string tempRoot = Path.Combine(
                Application.temporaryCachePath,
                "ScenicStationSave-" + Guid.NewGuid().ToString("N")
            );
            try
            {
                var store = new NamedLayoutStore(
                    Path.Combine(tempRoot, "SavedLayouts"),
                    Path.Combine(tempRoot, "legacy.json")
                );
                Check(
                    store.TryCreate("Station verification", snapshot, out var saved, out string error),
                    "Named save writes exact layout: " + error
                );
                Check(
                    store.TryLoad(saved.id, out _, out string loaded, out error) && loaded == snapshot,
                    "Named load restores station and anchors: " + error
                );
            }
            finally
            {
                if (Directory.Exists(tempRoot))
                    Directory.Delete(tempRoot, true);
            }
            sim.ExportCsv();
            string report = sim.ExportPlanningReport();
            Check(report.Contains("exported"), "Planning export command");
            string root = Path.GetDirectoryName(sim.CsvPath);
            foreach (
                string name in new[]
                {
                    "garage-construction.csv",
                    "layout-planning.csv",
                    "layout-planning-tracks.csv",
                    "layout-planning-measurements.csv",
                    "layout-planning-scenics.csv",
                    "layout-planning-advisories.csv",
                }
            )
                Check(
                    File.Exists(Path.Combine(root, name)) && new FileInfo(Path.Combine(root, name)).Length > 0,
                    "Export " + name
                );
            Check(PlatformAdvisories.Inspect(sim.Session, 60).Count > 0, "Live station proximity advisories");
            sim.GetComponent<RailwayHud>().ShowTab("Scenics");
            sim.ResetCamera();
            sim.ToggleTopView();
            return "PASS: " + checks + " live station/editing/export assertions; temporary save restored.";
        }

        public static string PrepareTextFocus()
        {
            for (int i = 0; i < 30; i++)
                Sim.Layout.measurements.Add(
                    new MeasurementAnnotation
                    {
                        label = "Review row " + i,
                        b = new MeasurementAnchor { point = new MmPoint(i + 1, 20) },
                    }
                );
            var hud = Sim.GetComponent<RailwayHud>();
            hud.ShowTab("Planning");
            hud.RefreshPlanning();
            Canvas.ForceUpdateCanvases();
            var content = hud.GetComponentsInChildren<RectTransform>().First(x => x.name == "Review content");
            Check(content.rect.height > 1200 && content.rect.width > 250, "Long list dimensions");
            var scroll = content.GetComponentInParent<UnityEngine.UI.ScrollRect>();
            scroll.verticalNormalizedPosition = 0;
            Canvas.ForceUpdateCanvases();
            Check(scroll.verticalNormalizedPosition < 0.01, "Long list scroll reaches last row");
            scroll.verticalNormalizedPosition = 1;
            var field = hud.GetComponentsInChildren<TMPro.TMP_InputField>().First(x => x.name.StartsWith("Edit "));
            field.Select();
            field.ActivateInputField();
            expected = LayoutPersistence.Serialize(Sim.Session);
            tick = Sim.TickCount;
            return "Dynamic label focused; check on next frame.";
        }

        public static string DeletionAnchors()
        {
            var sim = Sim;
            sim.CancelPlacement();
            sim.BeginTrack(RailwayCatalogue.Track("s168"));
            sim.UpdatePlacement(new MmPoint(-400, -200));
            sim.CommitPlacement();
            Check(sim.HasPlacement, "Isolated measurement track placed and ready to repeat");
            sim.CancelPlacement();
            var track = sim.Layout.tracks.Last();
            var m = new MeasurementAnnotation
            {
                label = "Deletion test",
                a = new MeasurementAnchor
                {
                    trackId = track.id,
                    endpoint = 1,
                    distanceMm = track.RouteLength(0),
                },
            };
            sim.Layout.measurements.Add(m);
            sim.SelectObject(track);
            sim.ApplyPose(-400, -180, 15);
            var position = m.a.Resolve(sim.Layout);
            sim.DeleteSelected();
            Check(
                m.a.trackId == null && (m.a.Resolve(sim.Layout) - position).Length == 0,
                "Deletion retains latest resolved position"
            );
            sim.Undo();
            Check(
                sim.Layout.measurements.Find(x => x.id == m.id).a.trackId == track.id,
                "Deletion undo restores reference"
            );
            sim.Redo();
            var redone = sim.Layout.measurements.Find(x => x.id == m.id);
            Check(
                redone.a.trackId == null && (redone.a.Resolve(sim.Layout) - position).Length == 0,
                "Deletion redo restores fixed point"
            );
            return "PASS: live movement/deletion/undo/redo anchor checks";
        }

        public static string SendFocusedKeys()
        {
            Check(Sim.GetComponent<RailwayHud>().InputFocused, "Dynamic label focus recognized");
            InputSystem.QueueStateEvent(
                Keyboard.current,
                new KeyboardState(Key.D, Key.Delete, Key.R, Key.U, Key.T, Key.UpArrow)
            );
            return "Workshop shortcuts queued while typing.";
        }

        public static string CheckFocusedKeys()
        {
            Check(Sim.TickCount > tick, "Frames advance during typing");
            Check(
                LayoutPersistence.Serialize(Sim.Session) == expected,
                "Typing suppresses workshop edits and throttle"
            );
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            foreach (var field in Sim.GetComponent<RailwayHud>().GetComponentsInChildren<TMPro.TMP_InputField>())
                field.DeactivateInputField();
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            return "PASS: dynamic text focus, blocked shortcuts, long-list scroll and advancing frames.";
        }

        public static string StartPoweredRun()
        {
            Sim.GetComponent<RailwayHud>().ShowTab("Power");
            Sim.SetDirection(TravelDirection.Right);
            Sim.SetThrottle(.35);
            Sim.EndControlEdit();
            tick = Sim.TickCount;
            frame = Time.frameCount;
            stockPosition = Sim.Session.locomotives[0].cursor.Position;
            return "Powered run started at frame " + frame + ", tick " + tick;
        }

        public static string CheckPoweredRun()
        {
            Check(Sim.TickCount > tick && Time.frameCount > frame, "Frame and simulation counters advance");
            Check((Sim.Session.locomotives[0].cursor.Position - stockPosition).Length > 1, "Powered locomotive moves");
            Check(
                Sim.Session.Stock.All(s => s.CanOccupy(s.cursor)) && Sim.Session.couplings.Count == 2,
                "Whole coupled train stays on analytic rails"
            );
            Sim.SetDirection(TravelDirection.Off);
            return "PASS: powered coupled stock; frame "
                + frame
                + " → "
                + Time.frameCount
                + ", tick "
                + tick
                + " → "
                + Sim.TickCount;
        }
    }
}
