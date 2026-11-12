using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ModelRailway
{
    public sealed class TrackCatalogueSelection
    {
        readonly List<string> recent = new List<string>();
        public IReadOnlyList<string> Recent => recent;
        public void Used(TrackDefinition spec) { recent.Remove(spec.id); recent.Insert(0, spec.id); if (recent.Count > 6) recent.RemoveAt(6); }
        public IEnumerable<TrackDefinition> Search(string category, string query, bool recentOnly)
        {
            IEnumerable<TrackDefinition> source = recentOnly ? recent.Select(RailwayCatalogue.Track).Where(t => t != null) : RailwayCatalogue.Tracks;
            var terms = (query ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            return source.Where(t => t.Category == category && terms.All(term =>
                (t.label + " " + t.Dimensions + " " + t.straightMm.ToString("R", CultureInfo.InvariantCulture) + " " + t.radiusMm.ToString("R", CultureInfo.InvariantCulture) + " " + t.angleDegrees.ToString("R", CultureInfo.InvariantCulture)).IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0));
        }
    }
    // Construction intent is transient: it never owns the turnout's operational selectedRoute.
    public sealed class ConstructionCoordinator
    {
        public bool Active { get; private set; }
        public EndpointReference? Endpoint { get; private set; }
        public TrackDefinition Selected { get; private set; }
        public int EntryPort { get; private set; }
        public bool BranchContinuation { get; private set; }
        public PlacementAssessment Assessment { get; private set; }
        public TrackModel Candidate { get; private set; }
        public bool FlexMode { get; private set; }
        public bool FlexExitSnapped => flexExit.HasValue;
        MmPoint? flexAim;
        EndpointReference? flexExit;
        double flexExitAdjustment;
        bool flexSnap = true;
        public readonly TrackCatalogueSelection Catalogue = new TrackCatalogueSelection();
        string lastPointId, cachedState;
        public TrackGradeMode GradeMode { get; private set; }
        public void Start() { Active = true; Endpoint = null; GradeMode = TrackGradeMode.Level; ResetPreview(); }
        public bool Begin(LayoutModel layout, EndpointReference endpoint)
        {
            var end = endpoint.Resolve(layout);
            if (!end.HasValue || !layout.CanConnectEnd(end.Value.track,end.Value.end)) return false;
            Active = true; Endpoint = endpoint; lastPointId = null; BranchContinuation = false;
            GradeMode = TrackGradeMode.Level; ResetFlex(); ResetPreview(); return true;
        }
        public void Exit() { Active = false; FlexMode = false; Endpoint = null; lastPointId = null; ResetFlex(); ResetPreview(); }
        public void Select(TrackDefinition spec)
        {
            FlexMode = false;
            Selected = spec; EntryPort = 0; BranchContinuation = false;
            if (spec.IsPoint) GradeMode = TrackGradeMode.Level;
            ResetPreview();
        }
        public void SetGradeMode(TrackGradeMode mode)
        {
            if (!Active || FlexMode || Selected?.IsPoint == true || GradeMode == mode) return;
            GradeMode = mode;
            ResetPreview();
        }
        public void CycleEntry() { if (FlexMode || Selected == null) return; EntryPort = (EntryPort + 1) % Selected.EndCount; ResetPreview(); }
        public void SelectFlex()
        {
            if (!Active) return;
            FlexMode = true; Selected = null; EntryPort = 0; BranchContinuation = false;
            ResetFlex(); ResetPreview();
        }
        void ResetFlex() { flexAim = null; flexExit = null; flexExitAdjustment = 0; }
        public void AimFlex(MmPoint point, bool snap = true)
        {
            if (!FlexMode || flexAim.HasValue && (point - flexAim.Value).Length < 1e-6 && flexSnap == snap) return;
            flexAim = point; flexSnap = snap; ResetPreview();
        }
        public void TurnFlexExit(int direction)
        {
            if (!FlexMode || FlexExitSnapped || direction == 0) return;
            flexExitAdjustment = Math.Clamp(flexExitAdjustment + Math.Sign(direction) * Math.PI / 36, -Math.PI / 2, Math.PI / 2);
            ResetPreview();
        }
        public bool ToggleContinuation(LayoutModel layout)
        {
            if (FlexMode) return false;
            var point = layout.tracks.Find(t => t.id == lastPointId);
            if (point != null && point.spec.IsPoint)
            {
                int current = Endpoint.HasValue && Endpoint.Value.trackId == point.id ? Endpoint.Value.port : -1;
                for (int offset = 1; offset < point.links.Length; offset++)
                {
                    int port = (Math.Max(0, current) + offset) % point.links.Length;
                    if (port == current || !layout.CanConnectEnd(point,port)) continue;
                    Endpoint = new EndpointReference(point.id, port); BranchContinuation = port == 2; ResetPreview(); return true;
                }
                return false;
            }
            if (Selected == null || !Selected.IsPoint) return false;
            BranchContinuation = !BranchContinuation; ResetPreview(); return true;
        }
        void ResetPreview() { Candidate = null; Assessment = null; cachedState = null; }
        public PlacementAssessment Preview(LayoutSession session)
        {
            if (!Active || !Endpoint.HasValue || (!FlexMode && Selected == null)) return Assessment = null;
            var target = Endpoint.Value.Resolve(session.layout);
            if (!target.HasValue || !session.layout.CanConnectEnd(target.Value.track,target.Value.end))
            { Endpoint = null; ResetPreview(); return null; }
            string state = LayoutPersistence.Serialize(session);
            if (Assessment != null && state == cachedState) return Assessment;
            if (FlexMode)
            {
                if (!flexAim.HasValue) return Assessment = null;
                Assessment = FlexPlacement.Preview(session, Endpoint.Value, flexAim.Value, flexExitAdjustment, flexSnap, out flexExit);
                Candidate = Assessment.preview;
                cachedState = state;
                return Assessment;
            }
            Candidate ??= new TrackModel(Selected, default);
            var local = Selected.EndOutward(EntryPort); var desired = target.Value.Outward * -1;
            Candidate.yawRadians = Math.Atan2(desired.x, desired.z) - Math.Atan2(local.x, local.z);
            Candidate.origin = target.Value.Position - Selected.EndPoint(EntryPort).Rotate(Candidate.yawRadians);
            string gradeError = TrackElevation.ShapeExtension(Candidate, EntryPort, target.Value, GradeMode);
            Assessment = gradeError == null
                ? PlacementValidation.Evaluate(session, Candidate, Endpoint, EntryPort)
                : new PlacementAssessment { kind = PlacementKind.Rejected, preview = Candidate, message = gradeError };
            cachedState = state;
            return Assessment;
        }
        public PlacementAssessment Place(LayoutSession session, LayoutHistory history)
        {
            var preview = Preview(session); if (preview == null || !preview.Allowed) return preview;
            string before = LayoutPersistence.Serialize(session);
            var placed = Candidate; var result = PlacementValidation.Commit(session, placed, Endpoint, EntryPort, flexExit: FlexMode ? flexExit : null);
            if (!result.Allowed) { Assessment = result; return result; }
            history.Record("Lay " + placed.spec.label, before, LayoutPersistence.Serialize(session));
            if (!FlexMode) Catalogue.Used(placed.spec);
            int continuation = placed.spec.IsPoint ? (EntryPort == 0 ? BranchContinuation ? 2 : 1 : 0) : 1 - EntryPort;
            lastPointId = placed.spec.IsPoint ? placed.id : null;
            Endpoint = placed.links[continuation].HasValue ? (EndpointReference?)null : new EndpointReference(placed.id, continuation);
            BranchContinuation = false; ResetFlex(); ResetPreview(); return result;
        }
    }
}
