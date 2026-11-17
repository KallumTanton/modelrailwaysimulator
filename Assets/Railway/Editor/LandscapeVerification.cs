using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace ModelRailway.Editor
{
    public static class LandscapeVerification
    {
        static int checks,
            startFrame,
            startTick;
        static MmPoint trainStart;
        static RailwaySimulator Sim => UnityEngine.Object.FindAnyObjectByType<RailwaySimulator>();
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        static void Check(bool condition, string description)
        {
            checks++;
            if (!condition)
                throw new InvalidOperationException("Landscape: " + description);
        }

        public static string RunAll()
        {
            checks = 0;
            var flat = new LandscapeCanvas("brush-canvas", default, 400);
            var empty = Array.Empty<TrackModel>();
            MmPoint center = new MmPoint(0.125, 0.125);
            var raise = new LandscapeStroke(
                flat,
                new LandscapeClearance(empty, flat),
                LandscapeTool.Raise,
                center,
                1,
                0.5,
                1
            );
            Check(
                LandscapeStroke.Weight(0.5, 0.5) == 1
                    && LandscapeStroke.Weight(1, 0.5) == 0
                    && LandscapeStroke.Weight(0.75, 0.5) == 0.5,
                "brush plateau and falloff"
            );
            Check(
                raise.Dab(center, 1) && raise.Result.Height(center.x, center.z) > 20,
                "1 mm brush works off the sample grid"
            );
            Check(
                flat.Height(center.x, center.z) == 0 && raise.Result.Height(1, 1) == 0,
                "preview is isolated and local"
            );
            var altered = raise.Result;
            var smooth = new LandscapeStroke(
                altered,
                new LandscapeClearance(empty, altered),
                LandscapeTool.Smooth,
                center,
                1,
                1,
                1
            );
            smooth.Dab(center, 0.25);
            Check(
                smooth.Result.Height(center.x, center.z) < altered.Height(center.x, center.z),
                "smooth reduces the crest"
            );
            var flatten = new LandscapeStroke(
                altered,
                new LandscapeClearance(empty, altered),
                LandscapeTool.Flatten,
                center,
                10,
                1,
                1
            );
            flatten.Dab(new MmPoint(5, 0), 4);
            Check(
                Math.Abs(flatten.Result.Height(6, 0) - altered.Height(center.x, center.z)) < 1e-8,
                "flatten holds the pressed centre height"
            );
            var lower = new LandscapeStroke(
                altered,
                new LandscapeClearance(empty, altered),
                LandscapeTool.Lower,
                center,
                1,
                1,
                1
            );
            lower.Dab(center, 4);
            Check(lower.Result.Height(center.x, center.z) == 0, "baseboard stops lowering");
            var rough = new LandscapeStroke(
                raise.Result,
                new LandscapeClearance(empty, raise.Result),
                LandscapeTool.Roughen,
                center,
                25,
                0.8,
                1
            );
            rough.Dab(center, 0.2);
            Check(rough.Result.Height(0, 4) != rough.Result.Height(0, 8), "roughening adds spatial relief");

            var slopes = LandscapeForming.Slopes(altered, new LandscapeClearance(empty, altered), center, 10, 2);
            Check(
                slopes.Height(center.x, center.z) >= altered.Height(center.x, center.z) && slopes.Height(24, 0) > 0,
                "slope spreads beyond the brush"
            );

            var session = new LayoutSession();
            var elevated = new TrackModel(RailwayCatalogue.Track("s168"), new MmPoint(0, -84)) { elevationMm = 70 };
            session.layout.tracks.Add(elevated);
            var blocked = new TrackModel(RailwayCatalogue.Track("s168"), new MmPoint(-84, 0), Math.PI / 2);
            Check(
                !LandscapeForming.TryMeetTrack(
                    flat,
                    new[] { elevated },
                    new[] { elevated, blocked },
                    2,
                    out _,
                    out var reason
                ) && reason.Contains("lower track"),
                "bridge opening protected"
            );
            Check(
                !LandscapeForming.TryMeetTrack(
                    flat,
                    new[] { elevated, blocked },
                    new[] { elevated, blocked },
                    2,
                    out _,
                    out reason
                ) && reason.Contains("lower track"),
                "selecting the lower track still protects the bridge opening"
            );
            var separate = new TrackModel(RailwayCatalogue.Track("s168"), new MmPoint(140, -84)) { elevationMm = 35 };
            var pair = new[] { elevated, separate };
            Check(
                LandscapeForming.TryMeetTrack(flat, pair, pair, 2, out var combined, out reason)
                    && combined.Height(0, 0) == 70
                    && combined.Height(140, 0) == 35,
                "combined fill meets disconnected pieces"
            );
            Check(
                LandscapeForming.TryMeetTrack(
                    flat,
                    new[] { elevated },
                    session.layout.tracks,
                    2,
                    out var embankment,
                    out reason
                ),
                reason
            );
            Check(
                embankment.Height(0, 0) == 70 && embankment.Height(90, 0) > 0 && embankment.Height(170, 0) == 0,
                "shelf and side slopes use model millimetres"
            );
            session.landscapes.Add(embankment);
            Check(
                !PlacementValidation.Evaluate(session, blocked, disconnected: true).Allowed,
                "track placement shares clearance"
            );
            string saved = LayoutPersistence.Serialize(session);
            Check(
                saved.Contains("\"version\":19")
                    && LayoutPersistence.Serialize(LayoutPersistence.Deserialize(saved)) == saved,
                "terrain and track round trip exactly"
            );
            var restored = LayoutPersistence.Deserialize(saved).landscapes[0];
            Check(
                restored.Height(72.125, -1.25) == embankment.Height(72.125, -1.25),
                "interpolated height round trips"
            );
            Check(
                LayoutPersistence.Deserialize(LayoutPersistence.Serialize(new LayoutSession())).landscapes.Count == 0,
                "older empty layout loads"
            );

            var curve = new TrackModel(RailwayCatalogue.Track("r2-22"), new MmPoint(-20, -70)) { elevationMm = 32 };
            Check(curve.TrySetGrade(4, 0.02, 0.02), "graded curve fixture");
            Check(
                LandscapeForming.TryMeetTrack(flat, new[] { curve }, new[] { curve }, 1, out var graded, out reason),
                reason
            );
            var a = curve.WorldPoint3(18);
            var b = curve.WorldPoint3(115);
            Check(
                Math.Abs(graded.Height(a.xMm, a.zMm) - a.yMm) < 1
                    && Math.Abs(graded.Height(b.xMm, b.zMm) - b.yMm) < 1
                    && graded.Height(a.xMm, a.zMm) < graded.Height(b.xMm, b.zMm),
                "embankment follows the graded curve"
            );
            var newCenter = new MmPoint(307.125, -47.375);
            var moved = (LandscapeCanvas)
                typeof(LandscapeCanvas).GetMethod("MoveTo", Private).Invoke(altered, new object[] { newCenter });
            var raisedPoint = center + newCenter - altered.Center;
            Check(
                moved.Id == altered.Id
                    && moved.SideMm == altered.SideMm
                    && moved.Center.Equals(newCenter)
                    && moved.Height(raisedPoint.x, raisedPoint.z) == altered.Height(center.x, center.z),
                "canvas move preserves identity and fine detail"
            );
            var movedSession = new LayoutSession();
            movedSession.landscapes.Add(moved);
            string movedSave = LayoutPersistence.Serialize(movedSession);
            Check(
                movedSave.Contains("\"version\":20")
                    && LayoutPersistence.Serialize(LayoutPersistence.Deserialize(movedSave)) == movedSave,
                "moved canvas round trips without resampling"
            );
            var movedStroke = new LandscapeStroke(
                moved,
                new LandscapeClearance(empty, moved),
                LandscapeTool.Lower,
                raisedPoint,
                1,
                1,
                1
            );
            Check(
                movedStroke.Dab(raisedPoint, 0.1)
                    && movedStroke.Result.Height(raisedPoint.x, raisedPoint.z)
                        < moved.Height(raisedPoint.x, raisedPoint.z),
                "fine brush follows the moved lattice"
            );
            var crossing = new TrackModel(
                RailwayCatalogue.Track("s168"),
                new MmPoint(raisedPoint.x, raisedPoint.z - 84)
            );
            Check(
                !PlacementValidation.Evaluate(movedSession, crossing, disconnected: true).Allowed,
                "clearance follows moved terrain"
            );
            return $"PASS: {checks} landscape assertions.";
        }

        public static string PrepareLive()
        {
            checks = 0;
            var sim = Sim;
            Check(Application.isPlaying && sim, "workshop is running");
            Check(sim.CreateTemplate("shunting-oval"), "powered coupled loop fixture");
            sim.ResizeBoard(2600, 1600);
            Check(sim.Layout.widthMm == 2600, "board enlarged for the demonstration");
            var track = new TrackModel(RailwayCatalogue.Track("s168"), new MmPoint(930, -84)) { elevationMm = 35 };
            Check(PlacementValidation.Commit(sim.Session, track, disconnected: true).Allowed, "elevated rail placed");
            sim.BeginLandscape();
            var canvas = new LandscapeCanvas("live-canvas", new MmPoint(930, 0), 420);
            typeof(RailwaySimulator)
                .GetMethod("CommitLandscape", Private)
                .Invoke(sim, new object[] { canvas, "Add landscape" });
            Check(sim.SelectedLandscape?.Id == canvas.Id, "selecting a canvas opens its editing state");
            Check(GameObject.Find("Landscape Raise") != null, "landscaping panel visible");
            sim.SelectLandscapeTool(LandscapeTool.MeetTrack);
            int undo = sim.History.UndoCount;
            sim.PreviewMeetTrack(track);
            Check(sim.SelectedLandscape.Height(930, 0) == 0 && sim.History.UndoCount == undo, "live preview isolated");
            sim.CancelLandscapeDraft();
            Check(sim.History.UndoCount == undo, "cancel creates no history");
            sim.PreviewMeetTrack(track);
            sim.ApplyLandscapeDraft();
            Check(
                sim.SelectedLandscape.Height(930, 0) == 35 && sim.History.UndoCount == undo + 1,
                "one committed embankment edit"
            );
            sim.Undo();
            Check(sim.SelectedLandscape?.Height(930, 0) == 0, "live undo");
            sim.Redo();
            Check(sim.SelectedLandscape?.Height(930, 0) == 35, "live redo");
            sim.FocusLandscape();
            return $"PASS: {checks} live landscape assertions. Embankment framed.";
        }

        public static string CheckMoveLive()
        {
            var sim = Sim;
            var hud = sim.GetComponent<RailwayHud>();
            var tool = GameObject.Find("Move Canvas").GetComponent<UnityEngine.UI.Button>();
            string before = LayoutPersistence.Serialize(sim.Session);
            int history = sim.History.UndoCount;
            tool.onClick.Invoke();
            Check(
                hud.ModalOpen
                    && !sim.MovingLandscape
                    && GameObject.Find("Landscape move question").GetComponent<TMPro.TMP_Text>().text
                        == "Move this landscape canvas?",
                "move starts with an explicit confirmation"
            );
            GameObject.Find("Cancel landscape move").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Check(
                !hud.ModalOpen && !sim.MovingLandscape && LayoutPersistence.Serialize(sim.Session) == before,
                "dialog cancellation preserves the canvas"
            );
            var update = typeof(RailwaySimulator).GetMethod("UpdateLandscapeMove", Private);
            var escape = typeof(RailwaySimulator).GetMethod("HandleLandscapeEscape", Private);
            var destination = new MmPoint(1040.125, 288.375);
            Confirm();
            update.Invoke(sim, new object[] { new MmPoint(2000, 2000), true });
            Check(
                sim.MovingLandscape && sim.Message.Contains("beyond the board"),
                "invalid drop keeps the canvas in move mode"
            );
            update.Invoke(sim, new object[] { destination, false });
            Check(
                LayoutPersistence.Serialize(sim.Session) == before && sim.History.UndoCount == history,
                "moving preview is isolated from the layout"
            );
            escape.Invoke(sim, null);
            Check(
                !sim.MovingLandscape
                    && LayoutPersistence.Serialize(sim.Session) == before
                    && sim.History.UndoCount == history,
                "Escape restores the canvas with no history"
            );
            Confirm();
            update.Invoke(sim, new object[] { destination, true });
            Check(
                !sim.MovingLandscape
                    && sim.SelectedLandscape.Center.Equals(destination)
                    && sim.SelectedLandscape.Height(destination.x, destination.z) == 35
                    && sim.History.UndoCount == history + 1,
                "valid drop moves the sculpt and records one edit"
            );
            string after = LayoutPersistence.Serialize(sim.Session);
            sim.Undo();
            Check(
                LayoutPersistence.Serialize(sim.Session) == before,
                "undo restores original canvas position and sculpt"
            );
            sim.Redo();
            Check(LayoutPersistence.Serialize(sim.Session) == after, "redo restores the exact moved canvas");
            sim.Undo();
            sim.FocusLandscape();
            return $"PASS: {checks} live landscape assertions including canvas movement.";

            void Confirm()
            {
                tool.onClick.Invoke();
                GameObject.Find("Confirm Move Canvas").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Check(sim.MovingLandscape && !hud.ModalOpen, "confirmation activates the placement preview");
            }
        }

        public static string CheckBuriedSupportsAndRun()
        {
            var sim = Sim;
            var supports = TrackElevation
                .Supports(sim.Layout)
                .Where(s => s.trackId == sim.Layout.tracks.Last().id)
                .ToArray();
            var views = (System.Collections.IList)
                typeof(RailwaySimulator).GetField("supportViews", Private).GetValue(sim);
            Check(supports.Length > 0 && views.Count > 0, "elevation supports derived");
            var supportRoot = GameObject.Find("Elevation supports");
            Check(
                supportRoot && !supportRoot.GetComponentsInChildren<Transform>().Any(t => t.name == "Support pier"),
                "buried piers hidden"
            );
            sim.Undo();
            typeof(RailwaySimulator)
                .GetMethod(
                    "PresentElevationSupports",
                    Private,
                    null,
                    new[] { typeof(LayoutModel), typeof(string) },
                    null
                )
                .Invoke(sim, new object[] { sim.Layout, null });
            Check(
                supportRoot.GetComponentsInChildren<Transform>().Any(t => t.name == "Support pier"),
                "undo reveals piers"
            );
            sim.Redo();
            sim.SetDirection(TravelDirection.Right);
            sim.SetThrottle(0.35);
            sim.EndControlEdit();
            startFrame = Time.frameCount;
            startTick = sim.TickCount;
            trainStart = sim.Session.locomotives[0].cursor.Position;
            return $"{checks} live assertions passed. Powered run started at frame {startFrame}.";
        }

        public static string CheckTrain()
        {
            var sim = Sim;
            Check(Time.frameCount > startFrame && sim.TickCount > startTick, "workshop frames advance");
            Check(
                (sim.Session.locomotives[0].cursor.Position - trainStart).Length > 1
                    && sim.Session.Stock.All(s => s.CanOccupy(s.cursor))
                    && sim.Session.couplings.Count == 2,
                "coupled train runs with landscape present"
            );
            sim.SetDirection(TravelDirection.Off);
            return $"PASS: {checks} live assertions, frame {startFrame} to {Time.frameCount}.";
        }
    }
}
