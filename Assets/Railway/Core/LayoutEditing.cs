using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    // Complete committed edit transactions, independent of the ongoing simulation.
    /// <summary>Records completed edits as bounded snapshot-based undo and redo entries.</summary>
    public sealed class LayoutHistory
    {
        /// <summary>Represents Entry data and behavior.</summary>
        public sealed class Entry
        {
            /// <summary>Stores label and before and after for entry.</summary>
            public string label,
                before,
                after;

            /// <summary>Has Save Context for this entry.</summary>
            public bool hasSaveContext;

            /// <summary>Stores before Save ID and before Save Name and after Save ID and after Save Name for entry.</summary>
            public string beforeSaveId,
                beforeSaveName,
                afterSaveId,
                afterSaveName;
        }

        /// <summary>Entries for this layout History.</summary>
        readonly List<Entry> entries = new List<Entry>();

        /// <summary>Position in the layout coordinate frame, in millimetres.</summary>
        int position;

        /// <summary>Gets or sets capacity for layout History.</summary>
        /// <value>Capacity for layout History.</value>
        public int Capacity { get; set; } = 10;

        /// <summary>Gets undo Count for layout History.</summary>
        /// <value>Undo Count for layout History.</value>
        public int UndoCount => position;

        /// <summary>Gets redo Count for layout History.</summary>
        /// <value>Redo Count for layout History.</value>
        public int RedoCount => entries.Count - position;

        /// <summary>Gets or sets last Transition for layout History.</summary>
        /// <value>Last Transition for layout History.</value>
        public Entry LastTransition { get; private set; }

        /// <summary>Gets undo Label for layout History.</summary>
        /// <value>Undo Label for layout History.</value>
        public string UndoLabel => position > 0 ? entries[position - 1].label : "";

        /// <summary>Gets redo Label for layout History.</summary>
        /// <value>Redo Label for layout History.</value>
        public string RedoLabel => position < entries.Count ? entries[position].label : "";

        /// <summary>Adds one completed state change to bounded undo history and clears any redo branch.</summary>
        /// <param name="label">Text used as the label for this operation.</param>
        /// <param name="before">Text used as the before for this operation.</param>
        /// <param name="after">Text used as the after for this operation.</param>
        public void Record(string label, string before, string after) =>
            Record(label, before, after, false, null, null, null, null);

        /// <summary>Records a state change together with the active named-save identity.</summary>
        /// <param name="label">Text used as the label for this operation.</param>
        /// <param name="before">Text used as the before for this operation.</param>
        /// <param name="after">Text used as the after for this operation.</param>
        /// <param name="beforeId">Text used as the before ID for this operation.</param>
        /// <param name="beforeName">Text used as the before Name for this operation.</param>
        /// <param name="afterId">Text used as the after ID for this operation.</param>
        /// <param name="afterName">Text used as the after Name for this operation.</param>
        public void RecordWithSaveContext(
            string label,
            string before,
            string after,
            string beforeId,
            string beforeName,
            string afterId,
            string afterName
        ) => Record(label, before, after, true, beforeId, beforeName, afterId, afterName);

        /// <summary>Adds one completed state change to bounded undo history and clears any redo branch.</summary>
        /// <param name="label">Text used as the label for this operation.</param>
        /// <param name="before">Text used as the before for this operation.</param>
        /// <param name="after">Text used as the after for this operation.</param>
        /// <param name="hasSaveContext">Whether has Save Context is enabled.</param>
        /// <param name="beforeId">Text used as the before ID for this operation.</param>
        /// <param name="beforeName">Text used as the before Name for this operation.</param>
        /// <param name="afterId">Text used as the after ID for this operation.</param>
        /// <param name="afterName">Text used as the after Name for this operation.</param>
        void Record(
            string label,
            string before,
            string after,
            bool hasSaveContext,
            string beforeId,
            string beforeName,
            string afterId,
            string afterName
        )
        {
            bool saveContextChanged =
                hasSaveContext
                && (
                    !string.Equals(beforeId, afterId, StringComparison.Ordinal)
                    || !string.Equals(beforeName, afterName, StringComparison.Ordinal)
                );
            if (before == after && !saveContextChanged)
                return;
            if (position < entries.Count)
                entries.RemoveRange(position, entries.Count - position);
            entries.Add(
                new Entry
                {
                    label = label,
                    before = before,
                    after = after,
                    hasSaveContext = hasSaveContext,
                    beforeSaveId = beforeId,
                    beforeSaveName = beforeName,
                    afterSaveId = afterId,
                    afterSaveName = afterName,
                }
            );
            position++;
            Trim();
        }

        /// <summary>Drops the oldest undo entries until the configured capacity is satisfied.</summary>
        public void Trim()
        {
            Capacity = Math.Max(1, Capacity);
            while (entries.Count > Capacity)
            {
                entries.RemoveAt(0);
                position = Math.Max(0, position - 1);
            }
        }

        /// <summary>Restores the previous saved layout snapshot when an undo entry is available.</summary>
        /// <returns>Previous layout snapshot, or null when no undo entry is available.</returns>
        public string Undo()
        {
            if (position <= 0)
            {
                LastTransition = null;
                return null;
            }
            LastTransition = entries[--position];
            return LastTransition.before;
        }

        /// <summary>Restores the next saved layout snapshot when a redo entry is available.</summary>
        /// <returns>Next layout snapshot, or null when no redo entry is available.</returns>
        public string Redo()
        {
            if (position >= entries.Count)
            {
                LastTransition = null;
                return null;
            }
            LastTransition = entries[position++];
            return LastTransition.after;
        }
    }

    // A rigid operation on complete connected components. No rendered transforms are read.
    /// <summary>Moves connected physical track components while preserving internal links.</summary>
    public sealed class TrackMovement
    {
        /// <summary>Tracks for this track Movement.</summary>
        public readonly HashSet<TrackModel> tracks = new HashSet<TrackModel>();

        /// <summary>Original for this track Movement.</summary>
        readonly Dictionary<TrackModel, (MmPoint origin, double elevation, double yaw)> original =
            new Dictionary<TrackModel, (MmPoint, double, double)>();

        /// <summary>Anchor for this track Movement.</summary>
        public readonly TrackModel anchor;

        /// <summary>Creates a Track Movement from the supplied values.</summary>
        /// <param name="layout">Layout model to use.</param>
        /// <param name="selection">Collection of Track Model values processed by this operation.</param>
        /// <param name="anchor">Track Model value supplied as anchor.</param>
        public TrackMovement(LayoutModel layout, IEnumerable<TrackModel> selection, TrackModel anchor)
        {
            this.anchor = anchor;
            foreach (var t in selection)
                tracks.UnionWith(layout.Component(t));
            if (layout.session?.scenics.Any(s => s.CrossingOwnsTracks) == true)
            {
                int previous;
                do
                {
                    previous = tracks.Count;
                    var before = new HashSet<TrackModel>(tracks);
                    LevelCrossing.IncludeOwnedRails(layout.session, tracks);
                    foreach (var rail in tracks.Where(t => !before.Contains(t)).ToArray())
                        tracks.UnionWith(layout.Component(rail));
                } while (tracks.Count > previous);
            }
            foreach (var t in tracks)
                original[t] = (t.origin, t.elevationMm, t.yawRadians);
        }

        /// <summary>Restores the original poses and reciprocal links captured when movement began.</summary>
        public void Restore()
        {
            foreach (var p in original)
            {
                p.Key.origin = p.Value.origin;
                p.Key.elevationMm = p.Value.elevation;
                p.Key.yawRadians = p.Value.yaw;
            }
        }

        /// <summary>Applies one rigid translation and rotation to the selected connected components.</summary>
        /// <param name="anchorPosition">Anchor Position position in board X/Z millimetres.</param>
        /// <param name="deltaRadians">Angle delta in radians.</param>
        public void Apply(MmPoint anchorPosition, double deltaRadians)
        {
            var pivot = original[anchor].origin;
            foreach (var p in original)
            {
                p.Key.origin = anchorPosition + (p.Value.origin - pivot).Rotate(deltaRadians);
                p.Key.elevationMm = p.Value.elevation;
                p.Key.yawRadians = p.Value.yaw + deltaRadians;
            }
        }

        /// <summary>Checks moved component bounds and object clearances against the board.</summary>
        /// <param name="layout">Layout model to use.</param>
        /// <returns>True when fits holds; otherwise false.</returns>
        public bool Fits(LayoutModel layout) =>
            tracks.All(t => layout.Fits(t))
            && (
                layout.session == null
                || LevelCrossing.MountsFit(layout.session) && LandscapeClearance.Clear(layout.session, tracks)
            );

        /// <summary>Aligns the moved components to a compatible free endpoint within the capture distance.</summary>
        /// <param name="layout">Layout model to use.</param>
        /// <param name="captureMm">capture in millimetres.</param>
        /// <returns>True when snap holds; otherwise false.</returns>
        public bool Snap(LayoutModel layout, double captureMm = 25)
        {
            TrackEnd? source = null,
                target = null;
            double best = captureMm;
            foreach (var a in tracks)
            foreach (var b in layout.tracks)
            {
                if (tracks.Contains(b) || !LayoutModel.Compatible(a, b))
                    continue;
                for (int i = 0; i < a.links.Length; i++)
                for (int j = 0; j < b.links.Length; j++)
                {
                    if (!layout.CanConnectEnd(a, i) || !layout.CanConnectEnd(b, j))
                        continue;
                    var from = a.End(i);
                    var to = b.End(j);
                    if (Math.Abs(from.Outward3D.y + to.Outward3D.y) > 1e-8)
                        continue;
                    double distance = (from.Position3D - to.Position3D).Length;
                    if (distance < best)
                    {
                        best = distance;
                        source = a.End(i);
                        target = b.End(j);
                    }
                }
            }
            if (!source.HasValue)
                return false;
            var src = source.Value;
            var dst = target.Value;
            var pivot = src.Position;
            double rotation = Math.Atan2(-dst.Outward.x, -dst.Outward.z) - Math.Atan2(src.Outward.x, src.Outward.z);
            double elevationDelta = dst.Position3D.yMm - src.Position3D.yMm;
            foreach (var t in tracks)
            {
                t.origin = dst.Position + (t.origin - pivot).Rotate(rotation);
                t.elevationMm += elevationDelta;
                t.yawRadians += rotation;
            }
            return true;
        }

        /// <summary>Connects compatible endpoints that touch after the movement is applied.</summary>
        /// <param name="layout">Layout model to use.</param>
        /// <returns>The connect index or integer result.</returns>
        public int Connect(LayoutModel layout)
        {
            int count = 0;
            TrackFittingResult result = null;
            foreach (var t in tracks.OrderBy(t => t.id, StringComparer.Ordinal))
            {
                count += layout.ConnectTouching(t);
                if (layout.lastFitting != null && (result == null || layout.lastFitting.success))
                    result = layout.lastFitting;
            }
            layout.lastFitting = result;
            return count;
        }

        /// <summary>Detaches selected tracks from unselected neighbours while preserving internal links.</summary>
        /// <param name="layout">Layout model to use.</param>
        /// <param name="selected">Hash Set&lt;Track Model&gt; value supplied as selected.</param>
        /// <returns>The detach index or integer result.</returns>
        public static int Detach(LayoutModel layout, HashSet<TrackModel> selected)
        {
            int count = 0;
            var oldStarts = layout.tracks.ToDictionary(t => t, t => t.JointExtensionLength(0));
            foreach (var t in selected)
                for (int e = 0; e < t.links.Length; e++)
                {
                    var link = t.links[e];
                    if (!link.HasValue || selected.Contains(link.Value.track))
                        continue;
                    link.Value.track.links[link.Value.end] = null;
                    link.Value.track.jointAdjustmentsMm[link.Value.end] = 0;
                    t.links[e] = null;
                    t.jointAdjustmentsMm[e] = 0;
                    count++;
                }
            TrackFitting.ShiftContents(layout, oldStarts);
            return count;
        }
    }

    /// <summary>Measures distances along analytic track paths without rendered transforms.</summary>
    public static class RailPath
    {
        /// <summary>Measures the shortest signed distance between two cursors along connected analytic track.</summary>
        /// <param name="from">Track Cursor value supplied as from.</param>
        /// <param name="to">Track Cursor value supplied as to.</param>
        /// <param name="maximumMm">maximum in millimetres.</param>
        /// <param name="signedMm">Output signed distance along the analytic route, in millimetres.</param>
        /// <returns>True when distance holds; otherwise false.</returns>
        public static bool Distance(TrackCursor from, TrackCursor to, double maximumMm, out double signedMm)
        {
            signedMm = 0;
            if (
                from.track == null
                || to.track == null
                || !from.track.RouteOpen(from.route)
                || !to.track.RouteOpen(to.route)
            )
                return false;
            if (from.track == to.track && from.route == to.route)
            {
                double d = (to.distanceMm - from.distanceMm) * from.forward;
                if (Math.Abs(d) <= maximumMm)
                {
                    signedMm = d;
                    return true;
                }
            }
            for (int direction = -1; direction <= 1; direction += 2)
            {
                var cursor = from;
                double travelled = 0;
                for (int guard = 0; guard < 10000; guard++)
                {
                    int sign = cursor.forward * direction;
                    int end = sign > 0 ? cursor.track.spec.RouteEnd(cursor.route) : 0;
                    travelled += sign > 0 ? cursor.LengthMm - cursor.distanceMm : cursor.distanceMm;
                    if (travelled > maximumMm || !cursor.track.links[end].HasValue)
                        break;
                    var next = cursor.track.links[end].Value;
                    if (!next.track.TryEnter(next.end, out int route, out double distanceAtEnd))
                        break;
                    cursor = new TrackCursor(next.track, distanceAtEnd, (next.end == 0 ? 1 : -1) * direction, route);
                    if (cursor.track == to.track && cursor.route == to.route)
                    {
                        double distance = travelled + (next.end == 0 ? to.distanceMm : to.LengthMm - to.distanceMm);
                        if (distance <= maximumMm)
                        {
                            signedMm = distance * direction;
                            return true;
                        }
                    }
                }
            }
            return false;
        }
    }
}
