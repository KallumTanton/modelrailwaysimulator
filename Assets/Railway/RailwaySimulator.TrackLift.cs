using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    public sealed partial class RailwaySimulator
    {
        /// <summary>Lift Selection for this railway Simulator.</summary>
        string[] liftSelection;

        /// <summary>Lift Views for this railway Simulator.</summary>
        readonly Dictionary<string, TrackView> liftViews = new();

        /// <summary>Lift Ramp Views for this railway Simulator.</summary>
        readonly Dictionary<string, UncouplingRampView> liftRampViews = new();

        /// <summary>Gets whether a track-lift preview is active.</summary>
        /// <value>True when a track-lift preview is active; otherwise false.</value>
        public bool LiftActive => liftSelection != null;

        /// <summary>Gets or sets vertical change proposed by the active lift, in millimetres.</summary>
        /// <value>Vertical change proposed by the active lift, in millimetres.</value>
        public int LiftDeltaMm { get; private set; }

        /// <summary>Gets or sets whether the active lift uses the shallow grade profile.</summary>
        /// <value>True when the active lift uses the shallow grade profile; otherwise false.</value>
        public bool LiftShallow { get; private set; }

        /// <summary>Gets or sets validated preview for the active track lift, or null.</summary>
        /// <value>Validated preview for the active track lift, or null.</value>
        public TrackLift.Preview LiftPreview { get; private set; }

        /// <summary>Gets reason the current track selection cannot be lifted, or null.</summary>
        /// <value>Reason the current track selection cannot be lifted, or null.</value>
        public string LiftSelectionError =>
            selected.Count != SelectedTracks.Count() ? "Select only track." : TrackLift.SelectionError(SelectedTracks);

        /// <summary>Begins lift.</summary>
        public void BeginLift()
        {
            if (LiftActive || Construction.Active || HasPlacement || PlanningMode)
                return;
            var error = LiftSelectionError;
            if (error != null)
            {
                Message = error;
                return;
            }
            CancelPlacement();
            liftSelection = SelectedTracks.Select(t => t.id).ToArray();
            LiftDeltaMm = TrackLift.StepMm;
            LiftShallow = false;
            RefreshLift();
        }

        /// <summary>Changes the proposed lift height by one configured step and refreshes its preview.</summary>
        /// <param name="direction">Step direction: negative for previous/lower and positive for next/higher.</param>
        public void StepLift(int direction)
        {
            if (!LiftActive || direction == 0)
                return;
            int limit = (int)TrackElevation.MaximumSupportHeightMm;
            LiftDeltaMm = Math.Clamp(LiftDeltaMm + Math.Sign(direction) * TrackLift.StepMm, -limit, limit);
            RefreshLift();
        }

        /// <summary>Sets lift Shallow.</summary>
        /// <param name="shallow">Whether shallow is enabled.</param>
        public void SetLiftShallow(bool shallow)
        {
            if (!LiftActive || shallow == LiftShallow)
                return;
            LiftShallow = shallow;
            RefreshLift();
        }

        /// <summary>Refreshes lift.</summary>
        void RefreshLift()
        {
            ClearLiftViews();
            LiftPreview = TrackLift.Evaluate(Session, liftSelection, LiftDeltaMm, LiftShallow);
            if (!LiftPreview.Allowed)
                return;
            foreach (
                var track in LiftPreview.Session.layout.tracks.Where(t => LiftPreview.ChangedTrackIds.Contains(t.id))
            )
            {
                if (trackViews.TryGetValue(track.id, out var live))
                    live.gameObject.SetActive(false);
                var view = View<TrackView>("Elevation preview " + track.spec.label);
                view.Build(track);
                liftViews.Add(track.id, view);
            }
            foreach (
                var ramp in LiftPreview.Session.ramps.Where(r =>
                    LiftPreview.ChangedTrackIds.Contains(r.cursor.track.id)
                )
            )
            {
                if (rampViews.TryGetValue(ramp.id, out var live))
                    live.gameObject.SetActive(false);
                var view = View<UncouplingRampView>("Elevation preview uncoupling ramp");
                view.Build(ramp);
                liftRampViews.Add(ramp.id, view);
            }
        }

        /// <summary>Clears lift Views.</summary>
        void ClearLiftViews()
        {
            foreach (var pair in liftViews)
            {
                RemovePreview(pair.Value);
                if (trackViews.TryGetValue(pair.Key, out var live) && live)
                    live.gameObject.SetActive(true);
            }
            liftViews.Clear();
            foreach (var pair in liftRampViews)
            {
                RemovePreview(pair.Value);
                if (rampViews.TryGetValue(pair.Key, out var live) && live)
                    live.gameObject.SetActive(true);
            }
            liftRampViews.Clear();
        }

        /// <summary>Checks whether cel Lift.</summary>
        public void CancelLift()
        {
            if (!LiftActive)
                return;
            ClearLiftViews();
            liftSelection = null;
            LiftPreview = null;
        }

        /// <summary>Applies lift.</summary>
        public void ApplyLift()
        {
            if (!LiftActive)
                return;
            var result = TrackLift.Evaluate(Session, liftSelection, LiftDeltaMm, LiftShallow);
            if (!result.Allowed)
            {
                ClearLiftViews();
                LiftPreview = result;
                return;
            }
            BeginEdit("Elevate track");
            CancelLift();
            Session = result.Session;
            FinishEdit();
            Message = result.Message;
        }

        /// <summary>Updates present Lift for railway Simulator.</summary>
        void PresentLift()
        {
            foreach (var view in liftViews.Values)
                view.Present(ViewMode, true, true, true);
            foreach (var view in liftRampViews.Values)
                view.Present(false);
            PresentElevationSupports(LiftPreview?.Session?.layout ?? Layout);
        }
    }
}
