using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    public sealed partial class RailwaySimulator
    {
        string[] liftSelection;
        readonly Dictionary<string, TrackView> liftViews = new();
        readonly Dictionary<string, UncouplingRampView> liftRampViews = new();
        public bool LiftActive => liftSelection != null;
        public int LiftDeltaMm { get; private set; }
        public bool LiftShallow { get; private set; }
        public TrackLift.Preview LiftPreview { get; private set; }
        public string LiftSelectionError => selected.Count != SelectedTracks.Count()
            ? "Select only track." : TrackLift.SelectionError(SelectedTracks);

        public void BeginLift()
        {
            if (LiftActive || Construction.Active || HasPlacement || PlanningMode) return;
            var error = LiftSelectionError;
            if (error != null) { Message = error; return; }
            CancelPlacement();
            liftSelection = SelectedTracks.Select(t => t.id).ToArray();
            LiftDeltaMm = TrackLift.StepMm;
            LiftShallow = false;
            RefreshLift();
        }

        public void StepLift(int direction)
        {
            if (!LiftActive || direction == 0) return;
            int limit = (int)TrackElevation.MaximumSupportHeightMm;
            LiftDeltaMm = Math.Clamp(LiftDeltaMm + Math.Sign(direction) * TrackLift.StepMm, -limit, limit);
            RefreshLift();
        }

        public void SetLiftShallow(bool shallow)
        {
            if (!LiftActive || shallow == LiftShallow) return;
            LiftShallow = shallow;
            RefreshLift();
        }

        void RefreshLift()
        {
            ClearLiftViews();
            LiftPreview = TrackLift.Evaluate(Session, liftSelection, LiftDeltaMm, LiftShallow);
            if (!LiftPreview.Allowed) return;
            foreach (var track in LiftPreview.Session.layout.tracks.Where(t => LiftPreview.ChangedTrackIds.Contains(t.id)))
            {
                if (trackViews.TryGetValue(track.id, out var live)) live.gameObject.SetActive(false);
                var view = View<TrackView>("Elevation preview " + track.spec.label);
                view.Build(track);
                liftViews.Add(track.id, view);
            }
            foreach (var ramp in LiftPreview.Session.ramps.Where(r => LiftPreview.ChangedTrackIds.Contains(r.cursor.track.id)))
            {
                if (rampViews.TryGetValue(ramp.id, out var live)) live.gameObject.SetActive(false);
                var view = View<UncouplingRampView>("Elevation preview uncoupling ramp");
                view.Build(ramp);
                liftRampViews.Add(ramp.id, view);
            }
        }

        void ClearLiftViews()
        {
            foreach (var pair in liftViews)
            {
                RemovePreview(pair.Value);
                if (trackViews.TryGetValue(pair.Key, out var live) && live) live.gameObject.SetActive(true);
            }
            liftViews.Clear();
            foreach (var pair in liftRampViews)
            {
                RemovePreview(pair.Value);
                if (rampViews.TryGetValue(pair.Key, out var live) && live) live.gameObject.SetActive(true);
            }
            liftRampViews.Clear();
        }

        public void CancelLift()
        {
            if (!LiftActive) return;
            ClearLiftViews();
            liftSelection = null;
            LiftPreview = null;
        }

        public void ApplyLift()
        {
            if (!LiftActive) return;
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

        void PresentLift()
        {
            foreach (var view in liftViews.Values) view.Present(ViewMode, true, true, true);
            foreach (var view in liftRampViews.Values) view.Present(false);
            PresentElevationSupports(LiftPreview?.Session?.layout ?? Layout);
        }
    }
}
