using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ModelRailway
{
    /// <summary>Maintains the recently used track definitions for catalogue filtering.</summary>
    public sealed class TrackCatalogueSelection
    {
        /// <summary>Stable track-definition IDs ordered from most recently used to least recent.</summary>
        readonly List<string> recent = new List<string>();

        /// <summary>Gets track-definition IDs ordered from most recently used to least recent.</summary>
        /// <value>Track-definition IDs ordered from most recently used to least recent.</value>
        public IReadOnlyList<string> Recent => recent;

        /// <summary>Moves the track definition to the front of the recent-use list, keeping at most six IDs.</summary>
        /// <param name="spec">Track definition to move to the front of the recent-use list.</param>
        public void Used(TrackDefinition spec)
        {
            recent.Remove(spec.id);
            recent.Insert(0, spec.id);
            if (recent.Count > 6)
                recent.RemoveAt(6);
        }

        /// <summary>Filters track definitions by category and all search terms, using catalogue or recent-use order.</summary>
        /// <param name="category">Generic catalogue category to include.</param>
        /// <param name="query">Whitespace-separated terms; every term must match the definition text or dimensions.</param>
        /// <param name="recentOnly">True to search only recently used definitions; false to search the full catalogue.</param>
        /// <returns>Track definitions matching the category and every query term, in recent or catalogue order.</returns>
        public IEnumerable<TrackDefinition> Search(string category, string query, bool recentOnly)
        {
            IEnumerable<TrackDefinition> source = recentOnly
                ? recent.Select(RailwayCatalogue.Track).Where(t => t != null)
                : RailwayCatalogue.Tracks;
            var terms = (query ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            return source.Where(t =>
                t.Category == category
                && terms.All(term =>
                    (
                        t.label
                        + " "
                        + t.Dimensions
                        + " "
                        + t.straightMm.ToString("R", CultureInfo.InvariantCulture)
                        + " "
                        + t.radiusMm.ToString("R", CultureInfo.InvariantCulture)
                        + " "
                        + t.angleDegrees.ToString("R", CultureInfo.InvariantCulture)
                    ).IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                )
            );
        }
    }

    // Construction intent is transient: it never owns the turnout's operational selectedRoute.
    /// <summary>Coordinates catalogue search, recent items, and track construction intent.</summary>
    public sealed class ConstructionCoordinator
    {
        /// <summary>Gets or sets active for construction Coordinator.</summary>
        /// <value>Active for construction Coordinator.</value>
        public bool Active { get; private set; }

        /// <summary>Gets or sets endpoint for construction Coordinator.</summary>
        /// <value>Endpoint for construction Coordinator.</value>
        public EndpointReference? Endpoint { get; private set; }

        /// <summary>Gets or sets selected for construction Coordinator.</summary>
        /// <value>Selected for construction Coordinator.</value>
        public TrackDefinition Selected { get; private set; }

        /// <summary>Gets or sets entry Port for construction Coordinator.</summary>
        /// <value>Entry Port for construction Coordinator.</value>
        public int EntryPort { get; private set; }

        /// <summary>Gets or sets branch Continuation for construction Coordinator.</summary>
        /// <value>Branch Continuation for construction Coordinator.</value>
        public bool BranchContinuation { get; private set; }

        /// <summary>Gets or sets assessment for construction Coordinator.</summary>
        /// <value>Assessment for construction Coordinator.</value>
        public PlacementAssessment Assessment { get; private set; }

        /// <summary>Gets or sets whether ndidate is available or active.</summary>
        /// <value>Whether ndidate is available or active.</value>
        public TrackModel Candidate { get; private set; }

        /// <summary>Gets or sets flex Mode for construction Coordinator.</summary>
        /// <value>Flex Mode for construction Coordinator.</value>
        public bool FlexMode { get; private set; }

        /// <summary>Gets flex Exit Snapped for construction Coordinator.</summary>
        /// <value>Flex Exit Snapped for construction Coordinator.</value>
        public bool FlexExitSnapped => flexExit.HasValue;

        /// <summary>Flex Aim for this construction Coordinator.</summary>
        MmPoint? flexAim;

        /// <summary>Flex Exit for this construction Coordinator.</summary>
        EndpointReference? flexExit;

        /// <summary>Flex Exit Adjustment for this construction Coordinator.</summary>
        double flexExitAdjustment;

        /// <summary>Flex Snap for this construction Coordinator.</summary>
        bool flexSnap = true;

        /// <summary>Catalogue for this construction Coordinator.</summary>
        public readonly TrackCatalogueSelection Catalogue = new TrackCatalogueSelection();

        /// <summary>Stores last Point ID and cached State for construction Coordinator.</summary>
        string lastPointId,
            cachedState;

        /// <summary>Gets or sets grade Mode for construction Coordinator.</summary>
        /// <value>Grade Mode for construction Coordinator.</value>
        public TrackGradeMode GradeMode { get; private set; }

        /// <summary>Updates start for construction Coordinator.</summary>
        public void Start()
        {
            Active = true;
            Endpoint = null;
            GradeMode = TrackGradeMode.Level;
            ResetPreview();
        }

        /// <summary>Checks whether begin is allowed by the current model state.</summary>
        /// <param name="layout">Layout model to use.</param>
        /// <param name="endpoint">Endpoint Reference value supplied as endpoint.</param>
        /// <returns>True when begin holds; otherwise false.</returns>
        public bool Begin(LayoutModel layout, EndpointReference endpoint)
        {
            var end = endpoint.Resolve(layout);
            if (!end.HasValue || !layout.CanConnectEnd(end.Value.track, end.Value.end))
                return false;
            Active = true;
            Endpoint = endpoint;
            lastPointId = null;
            BranchContinuation = false;
            GradeMode = TrackGradeMode.Level;
            ResetFlex();
            ResetPreview();
            return true;
        }

        /// <summary>Updates exit for construction Coordinator.</summary>
        public void Exit()
        {
            Active = false;
            FlexMode = false;
            Endpoint = null;
            lastPointId = null;
            ResetFlex();
            ResetPreview();
        }

        /// <summary>Updates select for construction Coordinator.</summary>
        /// <param name="spec">Track Definition value supplied as spec.</param>
        public void Select(TrackDefinition spec)
        {
            FlexMode = false;
            Selected = spec;
            EntryPort = 0;
            BranchContinuation = false;
            if (spec.IsPoint)
                GradeMode = TrackGradeMode.Level;
            ResetPreview();
        }

        /// <summary>Sets grade Mode.</summary>
        /// <param name="mode">Track Grade Mode value supplied as mode.</param>
        public void SetGradeMode(TrackGradeMode mode)
        {
            if (!Active || FlexMode || Selected?.IsPoint == true || GradeMode == mode)
                return;
            GradeMode = mode;
            ResetPreview();
        }

        /// <summary>Updates cycle Entry for construction Coordinator.</summary>
        public void CycleEntry()
        {
            if (FlexMode || Selected == null)
                return;
            EntryPort = (EntryPort + 1) % Selected.EndCount;
            ResetPreview();
        }

        /// <summary>Selects flex.</summary>
        public void SelectFlex()
        {
            if (!Active)
                return;
            FlexMode = true;
            Selected = null;
            EntryPort = 0;
            BranchContinuation = false;
            ResetFlex();
            ResetPreview();
        }

        /// <summary>Resets flex.</summary>
        void ResetFlex()
        {
            flexAim = null;
            flexExit = null;
            flexExitAdjustment = 0;
        }

        /// <summary>Updates aim Flex for construction Coordinator.</summary>
        /// <param name="point">Point position in board X/Z millimetres.</param>
        /// <param name="snap">Whether snap is enabled.</param>
        public void AimFlex(MmPoint point, bool snap = true)
        {
            if (!FlexMode || flexAim.HasValue && (point - flexAim.Value).Length < 1e-6 && flexSnap == snap)
                return;
            flexAim = point;
            flexSnap = snap;
            ResetPreview();
        }

        /// <summary>Updates turn Flex Exit for construction Coordinator.</summary>
        /// <param name="direction">Direction index, count, or option used by this operation.</param>
        public void TurnFlexExit(int direction)
        {
            if (!FlexMode || FlexExitSnapped || direction == 0)
                return;
            flexExitAdjustment = Math.Clamp(
                flexExitAdjustment + Math.Sign(direction) * Math.PI / 36,
                -Math.PI / 2,
                Math.PI / 2
            );
            ResetPreview();
        }

        /// <summary>Toggles continuation.</summary>
        /// <param name="layout">Layout model to use.</param>
        /// <returns>True when toggle Continuation holds; otherwise false.</returns>
        public bool ToggleContinuation(LayoutModel layout)
        {
            if (FlexMode)
                return false;
            var point = layout.tracks.Find(t => t.id == lastPointId);
            if (point != null && point.spec.IsPoint)
            {
                int current = Endpoint.HasValue && Endpoint.Value.trackId == point.id ? Endpoint.Value.port : -1;
                for (int offset = 1; offset < point.links.Length; offset++)
                {
                    int port = (Math.Max(0, current) + offset) % point.links.Length;
                    if (port == current || !layout.CanConnectEnd(point, port))
                        continue;
                    Endpoint = new EndpointReference(point.id, port);
                    BranchContinuation = port == 2;
                    ResetPreview();
                    return true;
                }
                return false;
            }
            if (Selected == null || !Selected.IsPoint)
                return false;
            BranchContinuation = !BranchContinuation;
            ResetPreview();
            return true;
        }

        /// <summary>Resets preview.</summary>
        void ResetPreview()
        {
            Candidate = null;
            Assessment = null;
            cachedState = null;
        }

        /// <summary>Returns preview from construction Coordinator.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <returns>The Preview Placement Assessment returned by this operation.</returns>
        public PlacementAssessment Preview(LayoutSession session)
        {
            if (!Active || !Endpoint.HasValue || (!FlexMode && Selected == null))
                return Assessment = null;
            var target = Endpoint.Value.Resolve(session.layout);
            if (!target.HasValue || !session.layout.CanConnectEnd(target.Value.track, target.Value.end))
            {
                Endpoint = null;
                ResetPreview();
                return null;
            }
            string state = LayoutPersistence.Serialize(session);
            if (Assessment != null && state == cachedState)
                return Assessment;
            if (FlexMode)
            {
                if (!flexAim.HasValue)
                    return Assessment = null;
                Assessment = FlexPlacement.Preview(
                    session,
                    Endpoint.Value,
                    flexAim.Value,
                    flexExitAdjustment,
                    flexSnap,
                    out flexExit
                );
                Candidate = Assessment.preview;
                cachedState = state;
                return Assessment;
            }
            Candidate ??= new TrackModel(Selected, default);
            var local = Selected.EndOutward(EntryPort);
            var desired = target.Value.Outward * -1;
            Candidate.yawRadians = Math.Atan2(desired.x, desired.z) - Math.Atan2(local.x, local.z);
            Candidate.origin = target.Value.Position - Selected.EndPoint(EntryPort).Rotate(Candidate.yawRadians);
            string gradeError = TrackElevation.ShapeExtension(Candidate, EntryPort, target.Value, GradeMode);
            Assessment =
                gradeError == null
                    ? PlacementValidation.Evaluate(session, Candidate, Endpoint, EntryPort)
                    : new PlacementAssessment
                    {
                        kind = PlacementKind.Rejected,
                        preview = Candidate,
                        message = gradeError,
                    };
            cachedState = state;
            return Assessment;
        }

        /// <summary>Returns place from construction Coordinator.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <param name="history">Layout History value supplied as history.</param>
        /// <returns>The Place Placement Assessment returned by this operation.</returns>
        public PlacementAssessment Place(LayoutSession session, LayoutHistory history)
        {
            var preview = Preview(session);
            if (preview == null || !preview.Allowed)
                return preview;
            string before = LayoutPersistence.Serialize(session);
            var placed = Candidate;
            var result = PlacementValidation.Commit(
                session,
                placed,
                Endpoint,
                EntryPort,
                flexExit: FlexMode ? flexExit : null
            );
            if (!result.Allowed)
            {
                Assessment = result;
                return result;
            }
            history.Record("Lay " + placed.spec.label, before, LayoutPersistence.Serialize(session));
            if (!FlexMode)
                Catalogue.Used(placed.spec);
            int continuation = placed.spec.IsPoint
                ? (
                    EntryPort == 0
                        ? BranchContinuation
                            ? 2
                            : 1
                        : 0
                )
                : 1 - EntryPort;
            lastPointId = placed.spec.IsPoint ? placed.id : null;
            Endpoint = placed.links[continuation].HasValue
                ? (EndpointReference?)null
                : new EndpointReference(placed.id, continuation);
            BranchContinuation = false;
            ResetFlex();
            ResetPreview();
            return result;
        }
    }
}
