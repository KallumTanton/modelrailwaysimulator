using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ModelRailway
{
    public sealed partial class RailwaySimulator
    {
        /// <summary>Stores primary Selection and edit Before and edit Label and control Before for railway Simulator.</summary>
        string primarySelection,
            editBefore,
            editLabel,
            controlBefore;

        /// <summary>Stores delete Armed and dial Editing for railway Simulator.</summary>
        bool deleteArmed,
            dialEditing;

        /// <summary>Pending Drag for this railway Simulator.</summary>
        object pendingDrag;

        /// <summary>Pointer Start for this railway Simulator.</summary>
        Vector2 pointerStart;

        /// <summary>Pointer Board Start for this railway Simulator.</summary>
        MmPoint pointerBoardStart;

        /// <summary>Movement for this railway Simulator.</summary>
        TrackMovement movement;

        /// <summary>Grab Offset for this railway Simulator.</summary>
        MmPoint grabOffset;

        /// <summary>Stores rotation radians and initial Yaw for railway Simulator.</summary>
        double rotationRadians,
            initialYaw;

        /// <summary>Selects object.</summary>
        /// <param name="model">object value supplied as model.</param>
        /// <param name="additive">Whether additive is enabled.</param>
        public void SelectObject(object model, bool additive = false)
        {
            string id = Id(model);
            if (id == null)
                return;
            bool changed = false;
            if (additive)
            {
                if (!selected.Add(id))
                    selected.Remove(id);
                changed = true;
            }
            else if (!selected.Contains(id))
            {
                selected.Clear();
                selected.Add(id);
                changed = true;
            }
            primarySelection = id;
            if (changed)
                deleteArmed = false;
            hud?.ShowPose();
        }

        /// <summary>Returns the stable ID for a supported layout object, or null for other object types.</summary>
        /// <param name="model">Layout object whose stable ID is requested.</param>
        /// <returns>Stable layout-object ID, or null for unsupported object types.</returns>
        static string Id(object model) =>
            model is TrackModel t ? t.id
            : model is ControllerModel c ? c.id
            : model is RollingStockModel s ? s.id
            : model is UncouplingRampModel r ? r.id
            : model is ScenicModel p ? p.id
            : null;

        /// <summary>Resolves the pointer hit and updates selection, connection, or canvas-picking state.</summary>
        /// <param name="additive">True to add the hit object to the current selection; false to replace it.</param>
        void Pick(bool additive)
        {
            EventSystem.current?.SetSelectedGameObject(null);
            var ray = viewCamera.ScreenPointToRay(UnityEngine.InputSystem.Mouse.current.position.ReadValue());
            var hits = Physics.RaycastAll(ray, 50).OrderBy(h => h.distance).ToArray();
            object model = ResolvePick(hits);
            if (model == null && !connecting && PickLandscape(ray))
                return;
            if (connecting && model is TrackModel feeder)
            {
                if (ActiveController != null)
                    ChangeController("Connect feeder", c => c.feeder = feeder);
                connecting = false;
                Message = "Feeder connected.";
                return;
            }
            if (model == null)
            {
                if (!additive)
                {
                    selected.Clear();
                    primarySelection = null;
                    deleteArmed = false;
                    hud.ShowPose();
                }
                return;
            }
            SelectObject(model, additive);
            if (model is ControllerModel c)
                activeController = Session.controllers.IndexOf(c);
            if (!selected.Contains(Id(model)))
                return;
            pendingDrag = model;
            pointerStart = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
            PointerBoard(out pointerBoardStart);
            Message =
                selected.Count
                + " selected. Drag to move; Delete detaches connected track, then deletes. Ctrl-click adds/removes.";
        }

        /// <summary>Resolves pick.</summary>
        /// <param name="hits">Raycast Hit[] value supplied as hits.</param>
        /// <returns>The Resolve Pick object returned by this operation.</returns>
        object ResolvePick(RaycastHit[] hits)
        {
            if (connecting)
                return hits.Select(hit => hit.collider.GetComponentInParent<TrackView>())
                    .FirstOrDefault(view => view != null)
                    ?.Model;
            var ramp = hits.Select(hit => hit.collider.GetComponentInParent<UncouplingRampView>())
                .FirstOrDefault(view => view != null);
            if (ramp != null)
                return ramp.Model;
            var accessory = hits.Select(hit => hit.collider.GetComponentInParent<ScenicView>())
                .FirstOrDefault(view => view != null && (view.Model.IsBufferStop || view.Model.IsCrossing));
            if (accessory != null)
                return accessory.Model;
            foreach (var hit in hits)
            {
                var track = hit.collider.GetComponentInParent<TrackView>();
                var controller = hit.collider.GetComponentInParent<ControllerView>();
                var stock = hit.collider.GetComponentInParent<RollingStockView>();
                var scenic = hit.collider.GetComponentInParent<ScenicView>();
                object model =
                    (object)track?.Model ?? (object)controller?.Model ?? (object)stock?.Model ?? (object)scenic?.Model;
                if (model != null)
                    return model;
            }
            return null;
        }

        /// <summary>Starts object Drag.</summary>
        void StartObjectDrag()
        {
            var model = pendingDrag;
            pendingDrag = null;
            if (model == null)
                return;
            if (model is ScenicModel crossing && crossing.CrossingOwnsTracks)
                model = crossing.RailMount.Value.track;
            BeginEdit("Move " + (model is TrackModel ? "track circuit" : "object"));
            existingHeld = true;
            if (model is TrackModel track)
            {
                movement = new TrackMovement(Layout, SelectedTracks.Append(track), track);
                grabOffset = pointerBoardStart - track.origin;
                initialYaw = track.yawRadians;
                rotationRadians = 0;
                Message =
                    "Moving " + movement.tracks.Count + " connected track pieces. Q / R rotates the whole circuit.";
            }
            else if (model is ControllerModel c)
            {
                heldController = c;
                grabOffset = pointerBoardStart - c.position;
                controllerPreview = controllerViews[c.id];
            }
            else if (model is RollingStockModel s)
            {
                heldStock = s;
                Session.couplings.RemoveAll(link => link.a == s || link.b == s);
                s.dragging = true;
                s.speedMmPerSecond = 0;
                stockPreview = stockViews[s.id];
                reverseStock = s.cursor.forward < 0;
            }
            else if (model is UncouplingRampModel ramp)
            {
                heldRamp = ramp;
                rampPreview = rampViews[ramp.id];
            }
            else if (model is ScenicModel scenic)
            {
                heldScenic = scenic.Copy();
                scenicPreview = View<ScenicView>("Moving scenic");
                scenicPreview.Build(heldScenic);
                scenicViews[scenic.id].gameObject.SetActive(false);
                grabOffset = pointerBoardStart - scenic.Position;
                initialYaw = scenic.yawRadians;
                rotationRadians = 0;
                reverseStock = scenic.ReverseFacing;
            }
        }

        /// <summary>Begins move Selection.</summary>
        /// <param name="anchor">Track Model value supplied as anchor.</param>
        public void BeginMoveSelection(TrackModel anchor)
        {
            CancelPlacement();
            if (anchor == null)
                return;
            if (!selected.Contains(anchor.id))
                SelectObject(anchor);
            BeginEdit("Move track circuit");
            movement = new TrackMovement(Layout, SelectedTracks, anchor);
            initialYaw = anchor.yawRadians;
            rotationRadians = 0;
            grabOffset = default;
            existingHeld = true;
        }

        /// <summary>Begins edit.</summary>
        /// <param name="label">Text used as the label for this operation.</param>
        /// <param name="trackSaveContext">Whether track Save Context is enabled.</param>
        void BeginEdit(string label, bool trackSaveContext = false)
        {
            EndControlEdit();
            editBefore = LayoutPersistence.Serialize(Session);
            editLabel = label;
            editTracksSaveContext = trackSaveContext;
            if (trackSaveContext)
            {
                editBeforeSaveId = activeSaveId;
                editBeforeSaveName = activeSaveName;
            }
        }

        /// <summary>Records the completed session change in history and refreshes the scene views.</summary>
        void FinishEdit()
        {
            if (editBefore != null)
            {
                string after = LayoutPersistence.Serialize(Session);
                if (editTracksSaveContext)
                    History.RecordWithSaveContext(
                        editLabel,
                        editBefore,
                        after,
                        editBeforeSaveId,
                        editBeforeSaveName,
                        activeSaveId,
                        activeSaveName
                    );
                else
                    History.Record(editLabel, editBefore, after);
            }
            editBefore = null;
            editLabel = null;
            editBeforeSaveId = editBeforeSaveName = null;
            editTracksSaveContext = false;
            deleteArmed = false;
            SyncViews();
        }

        /// <summary>Applies one controller edit and records it as a single history entry.</summary>
        /// <param name="label">History label for this controller edit.</param>
        /// <param name="change">Action that applies the edit to the active controller.</param>
        public void ChangeController(string label, Action<ControllerModel> change)
        {
            EndControlEdit();
            if (ActiveController == null)
                return;
            string before = LayoutPersistence.Serialize(Session);
            change(ActiveController);
            History.Record(label, before, LayoutPersistence.Serialize(Session));
        }

        /// <summary>Sets the active controller&apos;s travel direction as an undoable edit.</summary>
        /// <param name="direction">Direction assigned to the active analogue controller.</param>
        public void SetDirection(TravelDirection direction) =>
            ChangeController("Controller direction", c => c.direction = direction);

        /// <summary>Captures the session before a continuous controller edit begins.</summary>
        public void BeginControlEdit()
        {
            if (controlBefore == null && ActiveController != null)
                controlBefore = LayoutPersistence.Serialize(Session);
        }

        /// <summary>Starts one grouped throttle-dial edit and captures its starting session.</summary>
        public void BeginDialEdit()
        {
            dialEditing = true;
            BeginControlEdit();
        }

        /// <summary>Sets the active controller throttle, clamped to the zero-to-one range.</summary>
        /// <param name="value">Requested throttle fraction, clamped to the range zero to one.</param>
        public void SetThrottle(double value)
        {
            BeginControlEdit();
            if (ActiveController != null)
                ActiveController.throttle = Math.Clamp(value, 0, 1);
        }

        /// <summary>Finishes the throttle-dial edit and records its final state once.</summary>
        public void EndDialEdit()
        {
            dialEditing = false;
            EndControlEdit();
        }

        /// <summary>Records a changed controller state once and clears its edit snapshot.</summary>
        public void EndControlEdit()
        {
            if (controlBefore != null)
            {
                History.Record("Controller throttle", controlBefore, LayoutPersistence.Serialize(Session));
                controlBefore = null;
            }
        }

        /// <summary>Clamps the undo limit to 1–1000 entries and trims excess history.</summary>
        /// <param name="count">Maximum undo entries to retain, clamped to 1–1000.</param>
        public void SetHistoryCapacity(int count)
        {
            historyCapacity = Math.Clamp(count, 1, 1000);
            History.Capacity = historyCapacity;
            History.Trim();
            Message = "Undo history limit: " + historyCapacity + " edits.";
        }

        /// <summary>Restores the previous session snapshot and its named-save context when available.</summary>
        public void Undo()
        {
            CancelPlacement();
            EndControlEdit();
            string label = History.UndoLabel;
            string snapshot = History.Undo();
            if (snapshot == null)
            {
                Message = "Nothing to undo.";
                return;
            }
            Restore(snapshot);
            RestoreSaveContext(History.LastTransition, true);
            deleteArmed = false;
            Message = "Undo: " + label;
        }

        /// <summary>Restores the next session snapshot and its named-save context when available.</summary>
        public void Redo()
        {
            CancelPlacement();
            EndControlEdit();
            string label = History.RedoLabel;
            string snapshot = History.Redo();
            if (snapshot == null)
            {
                Message = "Nothing to redo.";
                return;
            }
            Restore(snapshot);
            RestoreSaveContext(History.LastTransition, false);
            deleteArmed = false;
            Message = "Redo: " + label;
        }

        /// <summary>Restores the active named-save identity from the selected history transition.</summary>
        /// <param name="entry">History transition containing the before and after save identities.</param>
        /// <param name="before">True to restore the transition&apos;s before identity; false to restore its after identity.</param>
        void RestoreSaveContext(LayoutHistory.Entry entry, bool before)
        {
            if (entry == null || !entry.hasSaveContext)
                return;
            activeSaveId = before ? entry.beforeSaveId : entry.afterSaveId;
            activeSaveName = before ? entry.beforeSaveName : entry.afterSaveName;
            hud.RefreshActiveSaveName();
        }

        /// <summary>Deserializes a session snapshot and refreshes the board and scene views as needed.</summary>
        /// <param name="snapshot">Serialized layout session to restore.</param>
        void Restore(string snapshot)
        {
            var room = Layout.Room;
            double w = Layout.widthMm,
                d = Layout.depthMm;
            Session = LayoutPersistence.Deserialize(snapshot);
            if (room != Layout.Room || w != Layout.widthMm || d != Layout.depthMm)
                RebuildBoard();
            else
                RefreshRoom();
            if (room != Layout.Room)
                ResetCamera();
            SyncViews();
            hud.ShowBoardDimensions();
        }

        /// <summary>Deletes selected.</summary>
        public void DeleteSelected()
        {
            if (Landscaping)
            {
                DeleteLandscape();
                return;
            }
            CancelLift();
            EndConstruction();
            pendingDrag = null;
            if (HasPlacement)
            {
                bool wasExisting = existingHeld;
                CancelPlacement();
                if (!wasExisting)
                {
                    Message = "Held catalogue object deleted.";
                    return;
                }
            }
            if (selected.Count == 0)
            {
                Message = "Select an object or hold a catalogue item to delete it.";
                return;
            }
            EndControlEdit();
            string before = LayoutPersistence.Serialize(Session);
            var tracks = new HashSet<TrackModel>(SelectedTracks);
            LevelCrossing.IncludeOwnedRails(Session, tracks, selected);
            if (!deleteArmed && tracks.Any(t => t.links.Any(l => l.HasValue)))
            {
                int joins = TrackMovement.Detach(Layout, tracks);
                if (Session.Stock.Any(s => s.placed && !s.CanOccupy(s.cursor)))
                {
                    Restore(before);
                    Message = "A wheelset straddles this join. Move rolling stock clear before detaching.";
                    return;
                }
                Session.couplings.RemoveAll(c => !CouplingSystem.Touching(c.a, c.endA, c.b, c.endB));
                History.Record("Disconnect selected track", before, LayoutPersistence.Serialize(Session));
                deleteArmed = true;
                Message =
                    "Detached "
                    + joins
                    + " boundary join(s). Selected pieces remain together. Press Delete again to remove.";
                return;
            }
            foreach (var m in Layout.measurements)
            foreach (var a in new[] { m.a, m.b })
                if (tracks.Any(t => t.id == a.trackId))
                    a.Detach(Layout);
            foreach (var t in tracks)
                Layout.Disconnect(t);
            Layout.tracks.RemoveAll(t => tracks.Contains(t));
            foreach (var controller in Session.controllers)
                if (controller.feeder != null && tracks.Contains(controller.feeder))
                    controller.feeder = null;
            Session.controllers.RemoveAll(c => selected.Contains(c.id));
            Session.scenics.RemoveAll(s =>
                selected.Contains(s.id)
                || s.RailMount is TrackCursor mount && tracks.Contains(mount.track)
                || s.CrossingCompanion != null && tracks.Contains(s.CrossingCompanion)
            );
            Session.ramps.RemoveAll(r => selected.Contains(r.id) || tracks.Contains(r.cursor.track));
            foreach (var s in Session.Stock.ToArray())
                if (selected.Contains(s.id) || tracks.Contains(s.cursor.track) || !s.CanOccupy(s.cursor))
                    CouplingSystem.RemoveStock(Session, s);
            History.Record("Delete selected objects", before, LayoutPersistence.Serialize(Session));
            selected.Clear();
            primarySelection = null;
            deleteArmed = false;
            SyncViews();
            Message = "Selected objects deleted. Ctrl+Z undoes.";
        }

        /// <summary>Applies pose.</summary>
        /// <param name="xMm">X coordinate in millimetres.</param>
        /// <param name="zMm">Z coordinate in millimetres.</param>
        /// <param name="yawDegrees">Yaw angle, in degrees.</param>
        public void ApplyPose(double xMm, double zMm, double yawDegrees)
        {
            CancelLift();
            EndConstruction();
            var anchor = SelectedTrack;
            if (anchor == null || HasPlacement)
                return;
            if (!double.IsFinite(xMm) || !double.IsFinite(zMm) || !double.IsFinite(yawDegrees))
            {
                Message = "Enter finite measurements.";
                return;
            }
            BeginEdit("Set exact circuit pose");
            var move = new TrackMovement(Layout, SelectedTracks, anchor);
            move.Apply(new MmPoint(xMm, zMm), yawDegrees * Math.PI / 180 - anchor.yawRadians);
            if (!move.Fits(Layout))
            {
                Message =
                    !LandscapeClearance.Clear(Session, move.tracks)
                        ? "Circuit would intersect the landscape. Lower the ground first."
                    : LevelCrossing.MountsFit(Session) ? "Circuit would extend beyond the board."
                    : "The move would displace a level crossing. Move both lines together or remove the crossing.";
                move.Restore();
                editBefore = null;
                return;
            }
            move.Connect(Layout);
            FinishEdit();
            Message = Layout.lastFitting?.message ?? "Applied double-precision pose to the entire connected circuit.";
        }

        /// <summary>Toggles selected Ramps.</summary>
        public void ToggleSelectedRamps() => ToggleSelectedSwitches();

        /// <summary>Toggles selected Switches.</summary>
        public void ToggleSelectedSwitches()
        {
            if (HasPlacement)
            {
                Message = "Finish placement before operating railway controls.";
                return;
            }
            var ramps = Session.ramps.Where(r => selected.Contains(r.id)).ToArray();
            var points = SelectedTracks.Where(t => t.spec.IsPoint).ToArray();
            var signals = Session.scenics.Where(s => s.IsSignal && selected.Contains(s.id)).ToArray();
            var crossings = Session.scenics.Where(s => s.IsCrossing && selected.Contains(s.id)).ToArray();
            if (ramps.Length == 0 && points.Length == 0 && signals.Length == 0 && crossings.Length == 0)
            {
                Message = "Select a point, ramp, signal or level crossing, then press U.";
                return;
            }
            if (points.Any(p => TurnoutOperations.Occupied(p, Session.Stock)))
            {
                Message = "Point is occupied. Clear the complete vehicle and couplings before switching.";
                return;
            }
            BeginEdit(
                signals.Length > 0 && ramps.Length == 0 && points.Length == 0
                    ? "Cycle signal"
                    : "Switch selected railway controls"
            );
            foreach (var point in points)
                point.selectedRoute = 1 - point.selectedRoute;
            foreach (var ramp in ramps)
                ramp.raised = !ramp.raised;
            foreach (var signal in signals)
                signal.CycleSignal();
            foreach (var crossing in crossings)
                crossing.ToggleCrossing();
            FinishEdit();
            Message =
                crossings.Length > 0
                    ? crossings.Length == 1 && signals.Length + ramps.Length + points.Length == 0
                        ? crossings[0].Definition.label
                            + ": road "
                            + (crossings[0].CrossingClosed ? "closed." : "open.")
                        : "Operated selected railway controls."
                    : signals.Length == 1 && ramps.Length == 0 && points.Length == 0
                        ? signals[0].Definition.label + ": " + signals[0].AspectLabel + "."
                        : points.Length == 1 && ramps.Length == 0 && signals.Length == 0
                            ? points[0].spec.label
                                + ": "
                                + (points[0].selectedRoute == 0 ? "through route" : "branch route")
                                + " selected."
                            : "Switched "
                                + points.Length
                                + " point(s), "
                                + ramps.Length
                                + " ramp(s), and "
                                + signals.Length
                                + " signal(s).";
        }

        /// <summary>Connects feeder.</summary>
        public void ConnectFeeder()
        {
            CancelPlacement();
            if (ActiveController == null)
            {
                Message = "Place a controller first.";
                return;
            }
            connecting = true;
            Message = "Click a track to attach the active controller's feeder.";
        }

        /// <summary>Removes controller.</summary>
        public void RemoveController()
        {
            CancelPlacement();
            if (ActiveController == null)
                return;
            BeginEdit("Remove controller");
            Session.controllers.Remove(ActiveController);
            activeController = 0;
            FinishEdit();
            Message = "Controller removed.";
        }

        /// <summary>Removes locomotives.</summary>
        public void RemoveLocomotives()
        {
            CancelPlacement();
            BeginEdit("Return rolling stock");
            Session.locomotives.Clear();
            Session.wagons.Clear();
            Session.couplings.Clear();
            FinishEdit();
            Message = "Rolling stock returned to catalogue.";
        }
    }
}
