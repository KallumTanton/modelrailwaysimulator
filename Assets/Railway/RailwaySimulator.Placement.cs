using System;
using System.Linq;
using UnityEngine;

namespace ModelRailway
{
    public sealed partial class RailwaySimulator
    {
        /// <summary>Held Track for this railway Simulator.</summary>
        TrackModel heldTrack;

        /// <summary>Held Controller for this railway Simulator.</summary>
        ControllerModel heldController;

        /// <summary>Held Stock for this railway Simulator.</summary>
        RollingStockModel heldStock;

        /// <summary>Held Ramp for this railway Simulator.</summary>
        UncouplingRampModel heldRamp;

        /// <summary>Held Scenic for this railway Simulator.</summary>
        ScenicModel heldScenic;

        /// <summary>Track Preview for this railway Simulator.</summary>
        TrackView trackPreview;

        /// <summary>Controller Preview for this railway Simulator.</summary>
        ControllerView controllerPreview;

        /// <summary>Stock Preview for this railway Simulator.</summary>
        RollingStockView stockPreview;

        /// <summary>Ramp Preview for this railway Simulator.</summary>
        UncouplingRampView rampPreview;

        /// <summary>Scenic Preview for this railway Simulator.</summary>
        ScenicView scenicPreview;

        /// <summary>Scenic Proposal for this railway Simulator.</summary>
        ScenicProposal scenicProposal;

        /// <summary>Crossing Rail Previews for this railway Simulator.</summary>
        TrackView[] crossingRailPreviews;

        /// <summary>Crossing Preview Disconnected for this railway Simulator.</summary>
        bool crossingPreviewDisconnected;

        /// <summary>Repeat Catalogue for this railway Simulator.</summary>
        Action repeatCatalogue;

        /// <summary>Stores existing Held and valid and connecting and reverse Stock for railway Simulator.</summary>
        bool existingHeld,
            valid,
            connecting,
            reverseStock;

        /// <summary>Begins track.</summary>
        /// <param name="definition">Track Definition value supplied as definition.</param>
        public void BeginTrack(TrackDefinition definition)
        {
            if (Construction.Active)
            {
                Construction.Select(definition);
                RefreshConstruction();
                return;
            }
            PreparePlacement("Place track");
            heldTrack = new TrackModel(definition, default);
            trackPreview = View<TrackView>(definition.label);
            trackPreview.Build(heldTrack);
            repeatCatalogue = () => BeginTrack(definition);
            Message = "Drag onto board. Q / R rotates. Both ends can snap on release.";
        }

        /// <summary>Begins controller.</summary>
        public void BeginController()
        {
            PreparePlacement("Place controller");
            heldController = new ControllerModel();
            controllerPreview = View<ControllerView>("Placing controller");
            controllerPreview.Build(heldController);
            repeatCatalogue = BeginController;
            Message = "Drag the controller onto the baseboard.";
        }

        /// <summary>Begins locomotive.</summary>
        public void BeginLocomotive() => BeginStock("locomotive");

        /// <summary>Begins wagon.</summary>
        /// <param name="kind">Text used as the kind for this operation.</param>
        public void BeginWagon(string kind) => BeginStock(kind);

        /// <summary>Begins stock.</summary>
        /// <param name="kind">Text used as the kind for this operation.</param>
        public void BeginStock(string kind)
        {
            var definition = RollingStockCatalogue.Find(kind);
            if (definition == null)
                return;
            PreparePlacement("Place rolling stock");
            heldStock = definition.Powered ? (RollingStockModel)new LocomotiveModel(kind) : new WagonModel(kind);
            repeatCatalogue = () => BeginStock(kind);
            stockPreview = heldStock.Powered
                ? (RollingStockView)View<LocomotiveView>(heldStock.Label)
                : View<WagonView>(heldStock.Label);
            stockPreview.Build(heldStock);
            Message = "Drag onto rails. F reverses. Bring tension-lock ends together to couple.";
        }

        /// <summary>Begins ramp.</summary>
        public void BeginRamp()
        {
            PreparePlacement("Place uncoupling ramp");
            heldRamp = new UncouplingRampModel();
            rampPreview = View<UncouplingRampView>("Placing ramp");
            rampPreview.Build(heldRamp);
            repeatCatalogue = BeginRamp;
            Message = "Drag a 40 mm uncoupling ramp onto straight track. Select it and press U to raise/lower.";
        }

        /// <summary>Begins scenic.</summary>
        /// <param name="definitionId">Text used as the definition ID for this operation.</param>
        public void BeginScenic(string definitionId)
        {
            var definition = ScenicCatalogue.Find(definitionId);
            if (definition == null)
                return;
            PreparePlacement("Place " + definition.label);
            heldScenic = new ScenicModel(definitionId);
            scenicPreview = View<ScenicView>(definition.label);
            scenicPreview.Build(heldScenic);
            heldScenic.CrossingOwnsTracks = heldScenic.IsCrossing;
            repeatCatalogue = () => BeginScenic(definitionId);
            Message =
                heldScenic.IsBufferStop ? "Drag onto a straight or curve."
                : heldScenic.IsSignal ? "Aim beside the track to snap. F reverses the signal."
                : heldScenic.IsCrossing
                    ? "Place on the board or snap to open track ends. Q / R rotates. Select and press U to operate."
                : "Drag onto the board. Compatible scenic sockets snap together. "
                    + "Hold Shift to align beside the nearest track. Q / R rotates.";
        }

        /// <summary>Updates prepare Placement for railway Simulator.</summary>
        /// <param name="label">Text used as the label for this operation.</param>
        void PreparePlacement(string label)
        {
            CancelPlacement();
            BeginEdit(label);
            selected.Clear();
            primarySelection = null;
            deleteArmed = false;
            initialYaw = 0;
            rotationRadians = 0;
            grabOffset = default;
            reverseStock = false;
            existingHeld = false;
            valid = false;
        }

        /// <summary>Updates placement.</summary>
        /// <param name="point">Point position in board X/Z millimetres.</param>
        /// <param name="alignScenicToTrack">Whether align Scenic To Track is enabled.</param>
        /// <param name="railPoint">Track Point3? value supplied as rail Point.</param>
        public void UpdatePlacement(MmPoint point, bool alignScenicToTrack = false, TrackPoint3? railPoint = null)
        {
            if (movement != null)
            {
                movement.Apply(point - grabOffset, rotationRadians);
                movement.Snap(Layout);
                valid = movement.Fits(Layout);
                foreach (var t in movement.tracks)
                    trackViews[t.id].RefreshPose();
            }
            else if (heldTrack != null)
            {
                heldTrack.origin = point;
                heldTrack.yawRadians = rotationRadians;
                heldTrack.elevationMm = 0;
                if (!PlaceDisconnected)
                    Layout.SnapPose(heldTrack);
                var assessment = AssessDrag();
                valid = assessment.Allowed;
                trackPreview.Rebind(assessment.preview);
                Message = assessment.message;
            }
            else if (heldController != null)
            {
                heldController.position = point - grabOffset;
                valid =
                    Math.Abs(heldController.position.x) + 70 <= Layout.widthMm / 2
                    && Math.Abs(heldController.position.z) + 50 <= Layout.depthMm / 2;
                controllerPreview.Present(true);
            }
            else if (heldStock != null)
            {
                valid = NearestRail(point, railPoint, out var at);
                at.forward = reverseStock ? -1 : 1;
                if (valid)
                {
                    valid =
                        heldStock.CanOccupy(at, out bool tightCurve)
                        && !CouplingSystem.Overlaps(Session, heldStock, at);
                    Message =
                        tightCurve
                            ? FormattableString.Invariant(
                                $"{heldStock.Label} needs a radius of at least {heldStock.Definition.MinimumRadiusMm:0} mm."
                            )
                        : valid ? "Place " + heldStock.Label + "."
                        : "Choose clear rails with room for every axle.";
                }
                if (valid)
                {
                    heldStock.cursor = at;
                    heldStock.placed = true;
                    heldStock.dragging = false;
                    stockPreview.Present(0, Session, true);
                    heldStock.dragging = true;
                }
                else
                    stockPreview.Preview(point, false);
            }
            else if (heldRamp != null)
            {
                valid = NearestRail(point, railPoint, out var at) && heldRamp.Fits(at);
                if (valid)
                    valid = !Session.ramps.Any(r =>
                        r != heldRamp && RailPath.Distance(r.cursor, at, (r.lengthMm + heldRamp.lengthMm) / 2, out _)
                    );
                if (valid)
                {
                    heldRamp.cursor = at;
                    rampPreview.Present(true);
                }
                else
                    rampPreview.Preview(point, false);
            }
            else if (heldScenic != null)
            {
                var scenicRequest = heldScenic.Copy();
                scenicRequest.xMm = point.x - grabOffset.x;
                scenicRequest.zMm = point.z - grabOffset.z;
                scenicRequest.yawRadians = initialYaw + rotationRadians;
                if (scenicRequest.CrossingOwnsTracks)
                {
                    if (
                        scenicProposal == null
                        || crossingPreviewDisconnected != PlaceDisconnected
                        || heldScenic.xMm != scenicRequest.xMm
                        || heldScenic.zMm != scenicRequest.zMm
                        || heldScenic.yawRadians != scenicRequest.yawRadians
                    )
                    {
                        heldScenic.xMm = scenicRequest.xMm;
                        heldScenic.zMm = scenicRequest.zMm;
                        heldScenic.yawRadians = scenicRequest.yawRadians;
                        crossingPreviewDisconnected = PlaceDisconnected;
                        scenicProposal = LevelCrossing.PlanTrackPiece(scenicRequest, Session, PlaceDisconnected);
                        ShowCrossingRailPreview(scenicProposal.crossingTracks);
                    }
                }
                else if (scenicRequest.IsBufferStop || scenicRequest.IsSignal || scenicRequest.IsCrossing)
                {
                    scenicRequest.xMm = point.x;
                    scenicRequest.zMm = point.z;
                    scenicRequest.ReverseFacing = scenicRequest.IsSignal && reverseStock;
                    scenicProposal = ScenicSnapService.ProposeRailAccessory(scenicRequest, Session, railPoint);
                }
                else
                    scenicProposal = alignScenicToTrack
                        ? ScenicSnapService.ProposeTrackEdge(scenicRequest, Session, scenicRequest.Position)
                        : ScenicSnapService.Propose(scenicRequest, Session);
                valid = scenicProposal.Allowed;
                scenicPreview.Rebind(scenicProposal.candidate);
                scenicPreview.ShowProposal(scenicProposal);
                Message = scenicProposal.Description;
            }
        }

        /// <summary>Updates show Crossing Rail Preview for railway Simulator.</summary>
        /// <param name="rails">Track Model[] value supplied as rails.</param>
        void ShowCrossingRailPreview(TrackModel[] rails)
        {
            if (crossingRailPreviews == null)
            {
                crossingRailPreviews = new TrackView[rails.Length];
                for (int i = 0; i < rails.Length; i++)
                {
                    crossingRailPreviews[i] = View<TrackView>("Crossing rail preview");
                    crossingRailPreviews[i].Build(rails[i]);
                }
            }
            for (int i = 0; i < rails.Length; i++)
                crossingRailPreviews[i].Rebind(rails[i]);
        }

        /// <summary>Finds the nearest rail.</summary>
        /// <param name="boardPoint">Board Point position in board X/Z millimetres.</param>
        /// <param name="railPoint">Track Point3? value supplied as rail Point.</param>
        /// <param name="cursor">Output Track Cursor stored in cursor.</param>
        /// <returns>True when nearest Rail holds; otherwise false.</returns>
        bool NearestRail(MmPoint boardPoint, TrackPoint3? railPoint, out TrackCursor cursor) =>
            railPoint.HasValue ? Layout.Nearest(railPoint.Value, out cursor) : Layout.Nearest(boardPoint, out cursor);

        /// <summary>Updates commit Placement for railway Simulator.</summary>
        public void CommitPlacement()
        {
            if (heldScenic != null)
            {
                if (scenicProposal == null)
                {
                    Message = "Move onto the board first.";
                    return;
                }
                string reason = heldScenic.CrossingOwnsTracks
                    ? scenicProposal.reason
                    : ScenicSnapService.Validate(scenicProposal, Session);
                if (reason != null)
                {
                    Message = reason;
                    return;
                }
                valid = true;
            }
            if (heldTrack != null)
                valid = AssessDrag().Allowed;
            if (!valid)
            {
                Message =
                    heldTrack != null
                        ? dragAssessment.message
                        : "Invalid placement: keep track on the board, stock on clear rails, and ramps on straight track.";
                return;
            }
            if (movement != null)
            {
                int count = movement.tracks.Count;
                movement.Connect(Layout);
                movement = null;
                Message = Layout.lastFitting?.message ?? ("Moved " + count + " connected pieces together.");
            }
            else if (heldTrack != null)
            {
                var assessment = PlacementValidation.Commit(Session, heldTrack, disconnected: PlaceDisconnected);
                if (!assessment.Allowed)
                {
                    dragAssessment = assessment;
                    Message = assessment.message;
                    return;
                }
                selected.Add(heldTrack.id);
                primarySelection = heldTrack.id;
                Message = assessment.message;
                Construction.Catalogue.Used(heldTrack.spec);
                hud.RefreshCatalogue();
            }
            else if (heldController != null)
            {
                if (!existingHeld)
                    Session.controllers.Add(heldController);
                activeController = Session.controllers.IndexOf(heldController);
                selected.Add(heldController.id);
                Message = "Controller placed. Connect a feeder from Power.";
            }
            else if (heldStock != null)
            {
                heldStock.placed = true;
                heldStock.dragging = false;
                if (!existingHeld)
                {
                    if (heldStock is LocomotiveModel loco)
                        Session.locomotives.Add(loco);
                    else
                        Session.wagons.Add((WagonModel)heldStock);
                }
                foreach (var other in Session.Stock.ToArray())
                    for (int a = 0; a < 2; a++)
                    for (int b = 0; b < 2; b++)
                        CouplingSystem.TryCouple(Session, heldStock, a, other, b);
                selected.Add(heldStock.id);
                Message = "Rolling stock placed. Tension locks couple when compatible ends meet.";
            }
            else if (heldRamp != null)
            {
                if (!existingHeld)
                    Session.ramps.Add(heldRamp);
                selected.Add(heldRamp.id);
                Message = "Ramp placed. Stop slack couplers over a raised ramp to uncouple; U toggles.";
            }
            else if (heldScenic != null)
            {
                bool placed = heldScenic.CrossingOwnsTracks
                    ? LevelCrossing.CommitTrackPiece(heldScenic, Session, PlaceDisconnected, out scenicProposal)
                    : ScenicSnapService.Commit(scenicProposal, Session);
                if (!placed)
                {
                    Message = scenicProposal.reason;
                    return;
                }
                selected.Add(heldScenic.id);
                primarySelection = heldScenic.id;
                Message = heldScenic.Definition.label + " placed.";
            }
            var repeat = repeatCatalogue;
            double repeatRotation = rotationRadians;
            bool repeatFacing = reverseStock;
            string resultMessage = Message;
            ClearHeld();
            FinishEdit();
            if (repeat != null)
            {
                repeat();
                rotationRadians = repeatRotation;
                reverseStock = repeatFacing;
                Message = resultMessage + " Click to place another or Esc to finish.";
            }
        }

        /// <summary>Checks whether cel Placement.</summary>
        public void CancelPlacement()
        {
            CancelLandscapeDraft();
            CancelLift();
            EndConstruction();
            string restore = editBefore;
            bool wasPlacing = HasPlacement && existingHeld;
            ClearHeld();
            pendingDrag = null;
            connecting = false;
            editBefore = null;
            editLabel = null;
            if (wasPlacing && restore != null)
                Restore(restore);
        }

        /// <summary>Clears held.</summary>
        void ClearHeld()
        {
            if (!existingHeld)
            {
                RemovePreview(trackPreview);
                RemovePreview(controllerPreview);
                RemovePreview(stockPreview);
                RemovePreview(rampPreview);
            }
            RemovePreview(scenicPreview);
            scenicProposal = null;
            if (crossingRailPreviews != null)
            {
                foreach (var rail in crossingRailPreviews)
                    RemovePreview(rail);
                crossingRailPreviews = null;
            }
            heldTrack = null;
            heldController = null;
            heldStock = null;
            heldRamp = null;
            heldScenic = null;
            trackPreview = null;
            controllerPreview = null;
            stockPreview = null;
            rampPreview = null;
            scenicPreview = null;
            dragAssessment = null;
            dragState = dragPose = null;
            movement = null;
            existingHeld = false;
            valid = false;
            grabOffset = default;
            rotationRadians = 0;
            repeatCatalogue = null;
        }

        /// <summary>Removes preview.</summary>
        /// <param name="preview">Component value supplied as preview.</param>
        static void RemovePreview(Component preview)
        {
            if (!preview)
                return;
            preview.gameObject.SetActive(false);
            Destroy(preview.gameObject);
        }
    }
}
