using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ModelRailway
{
    public sealed partial class RailwaySimulator
    {
        /// <summary>Landscape Earth for this railway Simulator.</summary>
        static readonly Color LandscapeEarth = new Color32(135, 118, 83, 255);

        /// <summary>Landscape Preview for this railway Simulator.</summary>
        static readonly Color LandscapePreview = new Color32(171, 140, 77, 255);

        /// <summary>Landscape Tick for this railway Simulator.</summary>
        const double LandscapeTick = 1.0 / 60;

        /// <summary>Landscape Views for this railway Simulator.</summary>
        readonly Dictionary<string, LandscapeCanvasView> landscapeViews = new();

        /// <summary>Landscape Tracks for this railway Simulator.</summary>
        readonly HashSet<string> landscapeTracks = new();

        /// <summary>Canvas under edit and the brush overlay renderer.</summary>
        LandscapeCanvasView landscapePreview,
            landscapeBrushView;

        /// <summary>Draft Landscape for this railway Simulator.</summary>
        LandscapeCanvas draftLandscape;

        /// <summary>Landscape Stroke for this railway Simulator.</summary>
        LandscapeStroke landscapeStroke;

        /// <summary>Outer and inner brush indicator rings.</summary>
        LineRenderer outerBrush,
            innerBrush;

        /// <summary>Stores landscape ID and landscape Edit for railway Simulator.</summary>
        string landscapeId,
            landscapeEdit;

        /// <summary>Stores placing Landscape and picking Profile for railway Simulator.</summary>
        bool placingLandscape,
            pickingProfile;

        /// <summary>Landscape Move Failure for this railway Simulator.</summary>
        string landscapeMoveFailure;

        /// <summary>Gets or sets whether the selected canvas is in move mode.</summary>
        /// <value>True when the selected canvas is in move mode; otherwise false.</value>
        public bool MovingLandscape { get; private set; }

        /// <summary>Landscape profile endpoints and the previous brush position.</summary>
        MmPoint? profileStart,
            profileEnd,
            previousBrush;

        /// <summary>Brush Time for this railway Simulator.</summary>
        double brushTime;

        /// <summary>Landscape Revision for this railway Simulator.</summary>
        int landscapeRevision;

        /// <summary>Gets the selected canvas model, or null when no canvas is selected.</summary>
        /// <value>The selected canvas model, or null when no canvas is selected.</value>
        public LandscapeCanvas SelectedLandscape => Session.landscapes.Find(c => c.Id == landscapeId);

        /// <summary>Gets whether a canvas is being placed or edited.</summary>
        /// <value>True when a canvas is being placed or edited; otherwise false.</value>
        public bool Landscaping => placingLandscape || SelectedLandscape != null;

        /// <summary>Gets whether an uncommitted terrain preview exists.</summary>
        /// <value>True when an uncommitted terrain preview exists; otherwise false.</value>
        internal bool LandscapeDraft => draftLandscape != null;

        /// <summary>Gets or sets the currently selected terrain-forming operation.</summary>
        /// <value>The currently selected terrain-forming operation.</value>
        public LandscapeTool LandscapingTool { get; private set; }

        /// <summary>Gets or sets brush diameter, in millimetres.</summary>
        /// <value>Brush diameter, in millimetres.</value>
        public double LandscapeDiameter { get; set; } = 25;

        /// <summary>Gets or sets percentage of the brush radius at full strength.</summary>
        /// <value>Percentage of the brush radius at full strength.</value>
        public double LandscapeHardness { get; set; } = 0.5;

        /// <summary>Gets or sets brush effect strength, from zero to one.</summary>
        /// <value>Brush effect strength, from zero to one.</value>
        public double LandscapeStrength { get; set; } = 0.5;

        /// <summary>Gets or sets side slope width multiplier.</summary>
        /// <value>Side slope width multiplier.</value>
        public double LandscapeSlope { get; set; } = 2;

        /// <summary>Gets or sets new square canvas side length, in millimetres.</summary>
        /// <value>New square canvas side length, in millimetres.</value>
        public double LandscapePlacementSize { get; set; } = 300;

        /// <summary>Enters canvas-placement mode, opens the Landscape panel, and clears other placement state.</summary>
        public void BeginLandscape()
        {
            CancelPlacement();
            CancelLift();
            ExitPlanningMode();
            StopTrainFollow();
            SetView(0);
            landscapeId = null;
            placingLandscape = true;
            selected.Clear();
            primarySelection = null;
            hud.ShowLandscape();
            Message = "Click the board to place a Landscape Canvas.";
        }

        /// <summary>Selects a canvas for editing and opens its Landscape controls.</summary>
        /// <param name="model">Landscape Canvas value supplied as model.</param>
        void SelectLandscape(LandscapeCanvas model)
        {
            CancelPlacement();
            StopTrainFollow();
            SetView(0);
            landscapeId = model.Id;
            selected.Clear();
            primarySelection = null;
            hud.ShowLandscape();
            Message = "Hold or drag the brush on the Landscape Canvas.";
        }

        /// <summary>Discards any pending terrain preview and selects the requested forming tool.</summary>
        /// <param name="tool">Landscape Tool value supplied as tool.</param>
        public void SelectLandscapeTool(LandscapeTool tool)
        {
            CancelLandscapeDraft();
            LandscapingTool = tool;
            Message = tool switch
            {
                LandscapeTool.MeetTrack => "Click a piece. Ctrl-click adds or removes pieces from the embankment.",
                LandscapeTool.Slopes => "Click the crest to preview a wider base.",
                _ => "Hold or drag the brush on the Landscape Canvas.",
            };
        }

        /// <summary>Opens move confirmation before allowing the selected canvas to follow the board pointer.</summary>
        internal void BeginLandscapeMove()
        {
            var canvas = SelectedLandscape;
            if (canvas == null)
                return;
            CancelLandscapeDraft();
            StopTrainFollow();
            ShowBrush(null, default);
            MovingLandscape = true;
            ShowLandscapeDraft(canvas, "Move landscape");
            Message = "Click the board to place the canvas. Esc cancels.";
        }

        /// <summary>Updates the translated canvas preview and commits it when placement is confirmed.</summary>
        /// <param name="at">At position in board X/Z millimetres.</param>
        /// <param name="place">Whether place is enabled.</param>
        void UpdateLandscapeMove(MmPoint at, bool place)
        {
            var canvas = SelectedLandscape;
            if (canvas == null)
                return;
            var proposal = draftLandscape;
            if (!proposal.Center.Equals(at) || place)
            {
                proposal = canvas.MoveTo(at);
                landscapeMoveFailure = LandscapeFootprintFailure(proposal);
                if (landscapeMoveFailure == null && !new LandscapeClearance(Layout.tracks, proposal).Clear(proposal))
                    landscapeMoveFailure = "Terrain would intersect the trackbed. Move the canvas to a clear spot.";
                ShowLandscapeDraft(
                    proposal,
                    "Move landscape",
                    landscapeMoveFailure == null ? LandscapePreview : Palette.Fault
                );
            }
            if (!place || landscapeMoveFailure != null)
            {
                Message = landscapeMoveFailure ?? "Click the board to place the canvas. Esc cancels.";
                return;
            }

            profileStart = profileEnd = null;
            CommitLandscape(proposal, "Move landscape");
        }

        /// <summary>Frames the selected canvas in the workshop camera.</summary>
        public void FocusLandscape()
        {
            var canvas = SelectedLandscape;
            if (canvas == null)
                return;
            StopTrainFollow();
            cameraTarget = new TrackPoint3(canvas.Center.x, 0, canvas.Center.z).Render(RailVisual.BoardTop);
            cameraDistance = (float)Math.Max(0.05, canvas.SideMm * 0.002);
            UpdateCamera();
        }

        /// <summary>Updates the selected canvas size preview without changing the committed layout.</summary>
        /// <param name="side">Numeric side supplied to this operation.</param>
        public void PreviewLandscapeSize(double side)
        {
            var canvas = SelectedLandscape;
            if (canvas == null)
                return;
            if (!double.IsFinite(side) || side < LandscapeCanvas.MinimumSideMm || side > LandscapeCanvas.MaximumSideMm)
            {
                Message = $"Canvas side must be {LandscapeCanvas.MinimumSideMm}–{LandscapeCanvas.MaximumSideMm} mm.";
                return;
            }
            CancelLandscapeDraft();
            var resized = canvas.Resize(side);
            if (!LandscapeFits(resized))
                return;
            ShowLandscapeDraft(resized, "Resize landscape");
            Message =
                side < canvas.SideMm
                    ? "Preview cropped terrain. Apply to resize, or press Esc."
                    : "Apply to resize the canvas.";
        }

        /// <summary>Deletes the selected canvas as one undoable layout edit.</summary>
        public void DeleteLandscape()
        {
            var canvas = SelectedLandscape;
            if (canvas == null)
                return;
            CancelLandscapeDraft();
            BeginEdit("Delete landscape");
            Session.landscapes.Remove(canvas);
            landscapeId = null;
            FinishEdit();
            hud.CloseToolPanel();
            Message = "Landscape removed. Ctrl+Z restores it.";
        }

        /// <summary>Samples terrain under the pointer for the flatten tool.</summary>
        public void PickLandscapeProfile()
        {
            CancelLandscapeDraft();
            pickingProfile = true;
            profileStart = profileEnd = null;
            Message = "Click two positions on the canvas for a construction profile.";
        }

        /// <summary>Writes exact terrain sample coordinates and heights to the profile CSV.</summary>
        public void ExportLandscape()
        {
            var canvas = SelectedLandscape;
            if (canvas == null)
                return;
            try
            {
                string folder = Path.GetDirectoryName(CsvPath);
                LandscapeReports.Export(canvas, folder, profileStart, profileEnd);
                Message = "Exported landscape contours and profiles to " + folder;
            }
            catch (Exception e)
            {
                Message = "Landscape export failed: " + e.Message;
            }
        }

        /// <summary>Commits a valid terrain preview as one undoable layout edit.</summary>
        public void ApplyLandscapeDraft()
        {
            var proposal = draftLandscape;
            if (proposal == null || landscapeStroke != null || MovingLandscape)
                return;
            CommitLandscape(proposal, landscapeEdit);
        }

        /// <summary>Returns why a canvas overlaps the board edge, another canvas, or physical track.</summary>
        /// <param name="canvas">Landscape Canvas value supplied as canvas.</param>
        /// <returns>First canvas validation failure, or null when the footprint is valid.</returns>
        string LandscapeFootprintFailure(LandscapeCanvas canvas)
        {
            if (!canvas.Fits(Layout))
                return "Canvas would extend beyond the board.";
            if (Session.landscapes.Any(c => c.Id != canvas.Id && c.Overlaps(canvas)))
                return "Landscape canvases cannot overlap.";
            return null;
        }

        /// <summary>Checks board bounds, canvas overlap, and physical track clearance.</summary>
        /// <param name="canvas">Landscape Canvas value supplied as canvas.</param>
        /// <returns>True when landscape Fits holds; otherwise false.</returns>
        bool LandscapeFits(LandscapeCanvas canvas)
        {
            var failure = LandscapeFootprintFailure(canvas);
            if (failure == null)
                return true;
            Message = failure;
            return false;
        }

        /// <summary>Commits a canvas proposal and records the change in layout history.</summary>
        /// <param name="proposal">Landscape Canvas value supplied as proposal.</param>
        /// <param name="label">Text used as the label for this operation.</param>
        void CommitLandscape(LandscapeCanvas proposal, string label)
        {
            int index = Session.landscapes.FindIndex(c => c.Id == proposal.Id);
            int count = Session.landscapes.Where(c => c.Id != proposal.Id).Sum(c => c.SampleCount);
            if (!LandscapeFits(proposal))
            {
                CancelLandscapeDraft();
                return;
            }
            if (proposal.SampleCount + count > LandscapeCanvas.MaximumSamples)
            {
                CancelLandscapeDraft();
                Message = "Terrain detail limit reached. Try a wider brush or a smaller canvas.";
                return;
            }
            if (!new LandscapeClearance(Layout.tracks, proposal).Clear(proposal))
            {
                CancelLandscapeDraft();
                Message = "Terrain would intersect the trackbed. Keep the track strip clear.";
                return;
            }
            if (landscapeBrushView)
            {
                landscapeBrushView.FinishBrush(proposal, false);
                landscapeBrushView = null;
            }
            CancelLandscapeDraft();
            BeginEdit(label);
            if (index >= 0)
                Session.landscapes[index] = proposal;
            else
                Session.landscapes.Add(proposal);
            landscapeId = proposal.Id;
            placingLandscape = false;
            FinishEdit();
            hud.ShowLandscape();
            Message = label + " complete.";
        }

        /// <summary>Shows an isolated terrain proposal and its preview label.</summary>
        /// <param name="proposal">Landscape Canvas value supplied as proposal.</param>
        /// <param name="label">Text used as the label for this operation.</param>
        /// <param name="color">Color? value supplied as color.</param>
        void ShowLandscapeDraft(LandscapeCanvas proposal, string label, Color? color = null)
        {
            draftLandscape = proposal;
            landscapeEdit = label;
            if (landscapeStroke != null && landscapeViews.TryGetValue(proposal.Id, out landscapeBrushView))
            {
                landscapeBrushView.BeginBrush(proposal);
                landscapeRevision++;
                return;
            }
            if (!landscapePreview)
                landscapePreview = View<LandscapeCanvasView>("Landscape preview");
            landscapePreview.gameObject.SetActive(true);
            landscapePreview.Show(proposal, color ?? LandscapePreview);
            if (landscapeViews.TryGetValue(proposal.Id, out var original))
                original.gameObject.SetActive(false);
            landscapeRevision++;
        }

        /// <summary>Discards the uncommitted terrain proposal and restores the committed view.</summary>
        public void CancelLandscapeDraft()
        {
            if (landscapeBrushView)
            {
                if (SelectedLandscape is LandscapeCanvas canvas)
                    landscapeBrushView.FinishBrush(canvas, true);
                landscapeBrushView = null;
                landscapeRevision++;
            }
            HideLandscapeDraft();
            MovingLandscape = false;
            landscapeMoveFailure = null;
            landscapeStroke = null;
            landscapeTracks.Clear();
            previousBrush = null;
            pickingProfile = false;
        }

        /// <summary>Removes the preview while keeping the current tool selection available.</summary>
        void HideLandscapeDraft()
        {
            if (landscapePreview && landscapePreview.gameObject.activeSelf)
            {
                landscapePreview.gameObject.SetActive(false);
                landscapeRevision++;
            }
            if (landscapeId != null && landscapeViews.TryGetValue(landscapeId, out var original))
                original.gameObject.SetActive(ViewMode == 0);
            draftLandscape = null;
        }

        /// <summary>Leaves terrain editing and clears its selection, draft, and brush overlays.</summary>
        public void ExitLandscaping()
        {
            CancelLandscapeDraft();
            profileStart = profileEnd = null;
            landscapeId = null;
            placingLandscape = false;
            ShowBrush(null, default);
        }

        /// <summary>Cancels the current landscape gesture, move, or editing selection.</summary>
        void HandleLandscapeEscape()
        {
            if (draftLandscape != null || pickingProfile || landscapeTracks.Count > 0)
            {
                CancelLandscapeDraft();
                Message = "Landscape preview cancelled.";
            }
            else
                hud.CloseToolPanel();
        }

        /// <summary>Creates, updates, or removes canvas views to match the layout models.</summary>
        void SyncLandscapes()
        {
            Sync(
                landscapeViews,
                Session.landscapes,
                c => c.Id,
                (v, c) => v.Show(c, LandscapeEarth),
                c =>
                {
                    var view = View<LandscapeCanvasView>("Landscape Canvas");
                    view.Show(c, LandscapeEarth);
                    return view;
                }
            );
            landscapeRevision++;
            if (landscapeId != null && SelectedLandscape == null)
                ExitLandscaping();
        }

        /// <summary>Refreshes terrain meshes, support visibility, and the active brush preview.</summary>
        void PresentLandscapes()
        {
            foreach (var view in landscapeViews.Values)
            {
                bool show = ViewMode == 0 && (view == landscapeBrushView || view.Model.Id != draftLandscape?.Id);
                if (view.gameObject.activeSelf != show)
                    view.gameObject.SetActive(show);
            }
        }

        /// <summary>Selects the canvas intersected by the workshop pointer ray.</summary>
        /// <param name="ray">Ray value supplied as ray.</param>
        /// <returns>True when pick Landscape holds; otherwise false.</returns>
        bool PickLandscape(Ray ray)
        {
            if (ViewMode != 0)
                return false;
            LandscapeCanvas nearest = null;
            double distance = double.MaxValue;
            foreach (var canvas in Session.landscapes)
                if (IntersectLandscape(canvas, ray, out _, out double hit) && hit < distance)
                {
                    nearest = canvas;
                    distance = hit;
                }
            if (nearest == null)
                return false;
            SelectLandscape(nearest);
            return true;
        }

        /// <summary>Finds where a ray crosses the bilinearly interpolated canvas surface.</summary>
        /// <param name="canvas">Landscape Canvas value supplied as canvas.</param>
        /// <param name="ray">Ray value supplied as ray.</param>
        /// <param name="point">Output millimetre Point stored in point.</param>
        /// <param name="distance">Output signed distance along the analytic route, in millimetres.</param>
        /// <returns>True when intersect Landscape holds; otherwise false.</returns>
        static bool IntersectLandscape(LandscapeCanvas canvas, Ray ray, out MmPoint point, out double distance)
        {
            point = default;
            distance = 0;
            double x = ray.origin.x * 1000.0,
                y = (ray.origin.y - RailVisual.BoardTop) * 1000;
            double z = ray.origin.z * 1000.0;
            double dx = ray.direction.x,
                dy = ray.direction.y,
                dz = ray.direction.z;
            double enter = 0,
                exit = 50000;
            if (
                !Clip(x, dx, canvas.Left, canvas.Right)
                || !Clip(z, dz, canvas.Near, canvas.Far)
                || !Clip(y, dy, 0, LandscapeCanvas.MaximumHeightMm)
            )
                return false;
            double horizontal = Math.Sqrt(dx * dx + dz * dz);
            double step = horizontal < 1e-9 ? exit - enter : LandscapeCanvas.FineStep / horizontal;
            double previous = enter;
            double t = enter;
            while (true)
            {
                if (Gap(t) <= 1e-8)
                {
                    double a = previous,
                        b = t;
                    for (int i = 0; i < 16; i++)
                    {
                        double middle = (a + b) / 2;
                        if (Gap(middle) > 0)
                            a = middle;
                        else
                            b = middle;
                    }
                    point = new MmPoint(
                        Math.Clamp(x + b * dx, canvas.Left, canvas.Right),
                        Math.Clamp(z + b * dz, canvas.Near, canvas.Far)
                    );
                    distance = b;
                    return true;
                }
                if (t >= exit)
                    return false;
                previous = t;
                t = Math.Min(exit, t + step);
            }

            double Gap(double t) => y + t * dy - canvas.Surface(x + t * dx, z + t * dz);
            bool Clip(double origin, double direction, double min, double max)
            {
                if (Math.Abs(direction) < 1e-12)
                    return origin >= min && origin <= max;
                double a = (min - origin) / direction,
                    b = (max - origin) / direction;
                enter = Math.Max(enter, Math.Min(a, b));
                exit = Math.Min(exit, Math.Max(a, b));
                return enter <= exit;
            }
        }

        /// <summary>Processes brush input, tool previews, and held strokes for the current frame.</summary>
        /// <param name="mouse">Mouse value supplied as mouse.</param>
        /// <param name="keyboard">Keyboard value supplied as keyboard.</param>
        /// <param name="overUi">Whether over UI is enabled.</param>
        /// <param name="dt">Elapsed time for the update, in seconds.</param>
        void UpdateLandscapePointer(Mouse mouse, Keyboard keyboard, bool overUi, double dt)
        {
            bool pressed = mouse.leftButton.wasPressedThisFrame;
            if (MovingLandscape)
            {
                if (!overUi && PointerBoard(out var position))
                    UpdateLandscapeMove(position, pressed);
                return;
            }
            if (placingLandscape)
            {
                if (pressed && !overUi && PointerBoard(out var at))
                {
                    if (Session.landscapes.Count >= LandscapeCanvas.MaximumCanvases)
                    {
                        Message = "The layout has reached the canvas limit.";
                        return;
                    }
                    var canvas = new LandscapeCanvas(Guid.NewGuid().ToString("N"), at, LandscapePlacementSize);
                    CommitLandscape(canvas, "Add landscape");
                }
                return;
            }
            var selectedCanvas = SelectedLandscape;
            if (selectedCanvas == null)
                return;
            var ray = viewCamera.ScreenPointToRay(mouse.position.ReadValue());
            var point = default(MmPoint);
            bool hit = !overUi && IntersectLandscape(draftLandscape ?? selectedCanvas, ray, out point, out _);
            if (pickingProfile && pressed && hit)
            {
                if (!profileStart.HasValue)
                    profileStart = point;
                else
                {
                    profileEnd = point;
                    pickingProfile = false;
                    Message = "Profile line selected. Export profiles to save it.";
                }
                return;
            }
            if (pickingProfile || !hit || draftLandscape != null && landscapeStroke == null)
                ShowBrush(null, default);
            else
                ShowBrush(draftLandscape ?? selectedCanvas, point);
            if (pickingProfile)
                return;

            if (pressed && !overUi && LandscapingTool == LandscapeTool.MeetTrack)
            {
                var views = Physics.RaycastAll(ray, 50).OrderBy(h => h.distance);
                var track = views
                    .Select(h => h.collider.GetComponentInParent<TrackView>())
                    .FirstOrDefault(v => v && trackViews.ContainsKey(v.Model.id))
                    ?.Model;
                if (track != null)
                    PreviewMeetTrack(track, additive: keyboard.shiftKey.isPressed, toggle: keyboard.ctrlKey.isPressed);
                else
                    Message = "Click elevated track to preview a trackbed.";
                return;
            }
            if (pressed && hit && LandscapingTool == LandscapeTool.Slopes)
            {
                if (selectedCanvas.Height(point.x, point.z) <= 0)
                {
                    Message = "Click raised terrain to taper its base.";
                    return;
                }
                CancelLandscapeDraft();
                var clearance = new LandscapeClearance(Layout.tracks, selectedCanvas);
                ShowLandscapeDraft(
                    LandscapeForming.Slopes(selectedCanvas, clearance, point, LandscapeDiameter, LandscapeSlope),
                    "Form landscape slopes"
                );
                Message = "Preview side slopes. Apply to keep them.";
                return;
            }
            if (pressed && hit && LandscapingTool < LandscapeTool.MeetTrack)
            {
                CancelLandscapeDraft();
                var clearance = new LandscapeClearance(Layout.tracks, selectedCanvas);
                landscapeStroke = new LandscapeStroke(
                    selectedCanvas,
                    clearance,
                    LandscapingTool,
                    point,
                    LandscapeDiameter,
                    LandscapeHardness,
                    LandscapeStrength
                );
                ShowLandscapeDraft(
                    landscapeStroke.Result,
                    "Landscape " + LandscapingTool.ToString().ToLowerInvariant()
                );
                brushTime = LandscapeTick;
                previousBrush = point;
            }
            if (landscapeStroke == null)
                return;
            if (mouse.leftButton.wasReleasedThisFrame)
            {
                CommitLandscape(landscapeStroke.Result, landscapeEdit);
                return;
            }
            if (!hit || !mouse.leftButton.isPressed)
            {
                previousBrush = null;
                brushTime = 0;
                return;
            }

            brushTime = Math.Min(0.1, brushTime + dt);
            if (brushTime < LandscapeTick)
                return;
            int ticks = (int)(brushTime / LandscapeTick);
            brushTime -= ticks * LandscapeTick;
            MmPoint start = previousBrush ?? point;
            double travelled = (point - start).Length;
            int samples = Math.Clamp(Math.Max(ticks, (int)Math.Ceiling(travelled / (LandscapeDiameter / 4))), 1, 160);
            double seconds = ticks * LandscapeTick / samples;
            var changed = new List<MmPoint>();
            for (int i = 1; i <= samples; i++)
            {
                var p = start + (point - start) * ((double)i / samples);
                if (landscapeStroke.Dab(p, seconds))
                    changed.Add(p);
                if (landscapeStroke.Result.SampleCount > LandscapeCanvas.MaximumSamples)
                {
                    CancelLandscapeDraft();
                    Message = "Terrain detail limit reached. Try a wider brush or a smaller canvas.";
                    return;
                }
            }
            previousBrush = point;
            if (changed.Count != 0)
            {
                landscapeBrushView.UpdateBrush(changed, LandscapeDiameter / 2);
                landscapeRevision++;
            }
        }

        /// <summary>Builds one terrain preview beneath the selected routes; Ctrl-click toggles tracks in the set.</summary>
        /// <param name="track">Track model to use.</param>
        /// <param name="additive">Whether additive is enabled.</param>
        /// <param name="toggle">Whether toggle is enabled.</param>
        public void PreviewMeetTrack(TrackModel track, bool additive = false, bool toggle = false)
        {
            var canvas = SelectedLandscape;
            if (canvas == null || !Layout.tracks.Contains(track))
                return;
            if (!toggle)
            {
                if (!additive)
                    landscapeTracks.Clear();
                else if (
                    landscapeTracks.Count > 0
                    && !landscapeTracks.Contains(track.id)
                    && !track.links.Any(link => link.HasValue && landscapeTracks.Contains(link.Value.track.id))
                )
                {
                    Message = "Shift-click a connected piece, or Ctrl-click to toggle any piece.";
                    return;
                }
            }
            if (!toggle || !landscapeTracks.Remove(track.id))
                landscapeTracks.Add(track.id);

            var run = Layout.tracks.Where(t => landscapeTracks.Contains(t.id)).ToArray();
            if (run.Length == 0)
            {
                HideLandscapeDraft();
                Message = "Click an elevated piece to start an embankment.";
                return;
            }
            if (
                !LandscapeForming.TryMeetTrack(
                    canvas,
                    run,
                    Layout.tracks,
                    LandscapeSlope,
                    out var result,
                    out var message
                )
            )
            {
                HideLandscapeDraft();
                Message = message;
                return;
            }
            ShowLandscapeDraft(result, "Meet track");
            Message = run.Length == 1 ? message : $"{run.Length} pieces selected. {message}";
        }

        /// <summary>Positions and sizes the circular brush indicator over the selected canvas.</summary>
        /// <param name="canvas">Landscape Canvas value supplied as canvas.</param>
        /// <param name="point">Point position in board X/Z millimetres.</param>
        void ShowBrush(LandscapeCanvas canvas, MmPoint point)
        {
            if (canvas == null)
            {
                if (outerBrush)
                    outerBrush.enabled = false;
                if (innerBrush)
                    innerBrush.enabled = false;
                return;
            }
            if (!outerBrush)
                outerBrush = CreateBrushRing("Brush extent", Palette.Accent, 0.25);
            if (!innerBrush)
                innerBrush = CreateBrushRing("Full strength", Palette.Paper, 0.16);
            Draw(outerBrush, LandscapeDiameter / 2);
            Draw(innerBrush, LandscapeDiameter / 2 * LandscapeHardness);

            void Draw(LineRenderer ring, double radius)
            {
                ring.enabled = radius > 0 && LandscapingTool != LandscapeTool.MeetTrack;
                if (!ring.enabled)
                    return;
                for (int i = 0; i < ring.positionCount; i++)
                {
                    double angle = i * 2 * Math.PI / ring.positionCount;
                    double x = point.x + Math.Cos(angle) * radius,
                        z = point.z + Math.Sin(angle) * radius;
                    ring.SetPosition(i, new TrackPoint3(x, canvas.Height(x, z) + 0.3, z).Render(RailVisual.BoardTop));
                }
            }
        }

        /// <summary>Creates brush Ring.</summary>
        /// <param name="label">Text used as the label for this operation.</param>
        /// <param name="color">Color value supplied as color.</param>
        /// <param name="thicknessMm">thickness in millimetres.</param>
        /// <returns>The Create Brush Ring Line Renderer returned by this operation.</returns>
        LineRenderer CreateBrushRing(string label, Color color, double thicknessMm)
        {
            var ring = View<LineRenderer>(label);
            ring.sharedMaterial = RailVisual.Material(color);
            ring.startColor = ring.endColor = color;
            ring.useWorldSpace = false;
            ring.widthMultiplier = (float)(thicknessMm / 1000);
            ring.positionCount = 64;
            ring.loop = true;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ring;
        }
    }
}
