using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ModelRailway
{
    public sealed partial class RailwaySimulator
    {
        public ConstructionCoordinator Construction { get; } = new ConstructionCoordinator();
        public bool PlaceDisconnected { get; private set; }
        public PlacementAssessment PlacementAssessment => Construction.Active ? Construction.Assessment : dragAssessment;
        TrackView constructionPreview;
        PlacementAssessment dragAssessment;
        string dragState, dragPose;
        public string ConstructionStatus => Construction.FlexMode
            ? Construction.Endpoint.HasValue ? "Aim the flex exit. Q / R turns it. Click or Enter to lay." : "Choose a free level endpoint."
            : !Construction.Active ? (PlaceDisconnected ? "Free placement: all endpoints stay open." : "Click a free endpoint, or Extend [E].") :
            !Construction.Endpoint.HasValue ? "Choose a free endpoint. Esc exits." : Construction.Selected == null ? "Endpoint selected. Choose a catalogue part." :
            "Entry " + Construction.EntryPort + " / " + (Construction.BranchContinuation ? "branch" : "through") + " continuation. Click or Enter to lay.";
        public void ToggleConstruction()
        {
            CancelLift();
            if (Construction.Active) { EndConstruction(); return; }
            var selectedTrack = SelectedTrack; CancelPlacement(); Construction.Start();
            if (selectedTrack != null)
                for (int e = 0; e < selectedTrack.links.Length; e++) if (Layout.CanConnectEnd(selectedTrack,e)) { Construction.Begin(Layout, new EndpointReference(selectedTrack.id, e)); break; }
            RefreshConstruction(); Message = ConstructionStatus;
        }
        public bool BeginConstruction(string trackId, int port)
        {
            var endpoint = new EndpointReference(trackId, port); var end = endpoint.Resolve(Layout);
            if (!end.HasValue || !Layout.CanConnectEnd(end.Value.track,port)) { Message = "Choose a free endpoint."; return false; }
            CancelPlacement(); Construction.Begin(Layout, endpoint); RefreshConstruction(); return true;
        }
        public void EndConstruction()
        { Construction.Exit(); RemovePreview(constructionPreview); constructionPreview = null; RenderFlexPreview(null); }
        public void FlipConstruction()
        { if (Construction.Active) { Construction.CycleEntry(); RefreshConstruction(); } }
        public void SetConstructionGrade(TrackGradeMode mode)
        {
            Construction.SetGradeMode(mode);
            RefreshConstruction();
        }
        public void ToggleConstructionBranch()
        {
            if (!Construction.ToggleContinuation(Layout)) Message = "Choose a free turnout continuation; operational points use U.";
            RefreshConstruction();
        }
        public void ToggleDisconnectedPlacement()
        {
            if (Construction.Active)
            { var spec = Construction.Selected; EndConstruction(); PlaceDisconnected = true; if (spec != null) BeginTrack(spec); }
            else PlaceDisconnected = !PlaceDisconnected;
            dragState = null; Message = PlaceDisconnected ? "Disconnected placement: snapping and connections disabled. G restores connections." : "Snapping and physical fitting enabled.";
        }
        public void PlaceConstruction()
        {
            EndControlEdit(); var result = Construction.Place(Session, History);
            if (result == null) { Message = ConstructionStatus; return; }
            Message = result.message;
            if (result.Allowed) { SyncViews(); hud.RefreshCatalogue(); }
            RefreshConstruction();
        }
        void RefreshConstruction()
        {
            var assessment = Construction.Preview(Session);
            if (Construction.FlexMode)
            {
                RemovePreview(constructionPreview); constructionPreview = null;
                RenderFlexPreview(assessment);
                return;
            }
            RenderFlexPreview(null);
            if (assessment == null) { RemovePreview(constructionPreview); constructionPreview = null; return; }
            if (!constructionPreview || constructionPreview.Model.spec != assessment.preview.spec)
            { RemovePreview(constructionPreview); constructionPreview = View<TrackView>("Construction preview"); constructionPreview.Build(assessment.preview); }
            else constructionPreview.Rebind(assessment.preview);
        }
        bool PickFreeEndpoint()
        {
            var ray = viewCamera.ScreenPointToRay(UnityEngine.InputSystem.Mouse.current.position.ReadValue());
            TrackEnd? nearest = null; double distance = 14, depth = double.PositiveInfinity;
            foreach (var track in Layout.tracks) for (int e = 0; e < track.links.Length; e++)
            {
                if (!Layout.CanConnectEnd(track,e)) continue;
                var end = track.End(e);
                var marker = end.Position3D.Render(1.034);
                var plane = new Plane(Vector3.up, marker);
                if (!plane.Raycast(ray, out float hit)) continue;
                var point = ray.GetPoint(hit);
                var delta = new MmPoint(point.x * 1000.0, point.z * 1000.0) - end.Position;
                double d = delta.Length;
                if (d < distance || nearest.HasValue && Math.Abs(d - distance) < 0.1 && hit < depth)
                { distance = d; depth = hit; nearest = end; }
            }
            if (!nearest.HasValue) return false;
            var chosen = nearest.Value;
            if (!Construction.Active) BeginConstruction(chosen.track.id, chosen.end);
            else { Construction.Begin(Layout, new EndpointReference(chosen.track.id, chosen.end)); RefreshConstruction(); }
            return true;
        }
        PlacementAssessment AssessDrag()
        {
            string state = LayoutPersistence.Serialize(Session);
            var pose = FormattableString.Invariant($"{heldTrack.id}:{heldTrack.origin}:{heldTrack.elevationMm:R}:{heldTrack.yawRadians:R}:{PlaceDisconnected}");
            if (dragAssessment == null || state != dragState || pose != dragPose)
            { dragAssessment = PlacementValidation.Evaluate(Session, heldTrack, disconnected: PlaceDisconnected); dragState = state; dragPose = pose; }
            return dragAssessment;
        }
        void PresentConstruction()
        {
            if (LiftActive) { PresentLift(); return; }
            if (Construction.Active) RefreshConstruction();
            var assessment = PlacementAssessment;
            bool show = Construction.Active || heldTrack != null || hud.TrackTabOpen;
            foreach (var view in trackViews.Values)
            {
                int active = Construction.Active && Construction.Endpoint.HasValue && Construction.Endpoint.Value.trackId == view.Model.id ? Construction.Endpoint.Value.port : -1;
                var intended = assessment?.connections.Where(c => c.target.trackId == view.Model.id).Select(c => c.target.port).ToArray() ?? Array.Empty<int>();
                view.ShowConstructionEndpoints(show, active, intended, assessment != null && !assessment.Allowed);
            }
            if (constructionPreview) constructionPreview.Present(ViewMode, true, assessment != null && assessment.Allowed, true);
            PresentElevationSupports(assessment);
        }
    }
}
