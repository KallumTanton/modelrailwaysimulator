using System;
using System.Collections.Generic;
using System.Linq;
namespace ModelRailway
{
    // Complete committed edit transactions, independent of the ongoing simulation.
    public sealed class LayoutHistory
    {
        public sealed class Entry
        {
            public string label, before, after;
            public bool hasSaveContext;
            public string beforeSaveId, beforeSaveName, afterSaveId, afterSaveName;
        }
        readonly List<Entry> entries = new List<Entry>();
        int position;
        public int Capacity { get; set; } = 10;
        public int UndoCount => position;
        public int RedoCount => entries.Count - position;
        public Entry LastTransition { get; private set; }
        public string UndoLabel => position > 0 ? entries[position - 1].label : "";
        public string RedoLabel => position < entries.Count ? entries[position].label : "";
        public void Record(string label, string before, string after)
            => Record(label,before,after,false,null,null,null,null);
        public void RecordWithSaveContext(string label,string before,string after,string beforeId,string beforeName,string afterId,string afterName)
            => Record(label,before,after,true,beforeId,beforeName,afterId,afterName);
        void Record(string label,string before,string after,bool hasSaveContext,string beforeId,string beforeName,string afterId,string afterName)
        {
            bool saveContextChanged=hasSaveContext&&(!string.Equals(beforeId,afterId,StringComparison.Ordinal)||!string.Equals(beforeName,afterName,StringComparison.Ordinal));
            if(before == after&&!saveContextChanged) return;
            if(position < entries.Count) entries.RemoveRange(position, entries.Count - position);
            entries.Add(new Entry { label=label,before=before,after=after,hasSaveContext=hasSaveContext,
                beforeSaveId=beforeId,beforeSaveName=beforeName,afterSaveId=afterId,afterSaveName=afterName }); position++;
            Trim();
        }
        public void Trim()
        {
            Capacity = Math.Max(1, Capacity);
            while(entries.Count > Capacity) { entries.RemoveAt(0); position = Math.Max(0, position - 1); }
        }
        public string Undo()
        { if(position<=0){LastTransition=null;return null;}LastTransition=entries[--position];return LastTransition.before; }
        public string Redo()
        { if(position>=entries.Count){LastTransition=null;return null;}LastTransition=entries[position++];return LastTransition.after; }
    }
    // A rigid operation on complete connected components. No rendered transforms are read.
    public sealed class TrackMovement
    {
        public readonly HashSet<TrackModel> tracks = new HashSet<TrackModel>();
        readonly Dictionary<TrackModel, (MmPoint origin, double elevation, double yaw)> original = new Dictionary<TrackModel, (MmPoint, double, double)>();
        public readonly TrackModel anchor;
        public TrackMovement(LayoutModel layout, IEnumerable<TrackModel> selection, TrackModel anchor)
        {
            this.anchor = anchor;
            foreach(var t in selection) tracks.UnionWith(layout.Component(t));
            if(layout.session?.scenics.Any(s=>s.CrossingOwnsTracks)==true)
            {
                int previous;
                do
                {
                    previous=tracks.Count;
                    var before=new HashSet<TrackModel>(tracks);
                    LevelCrossing.IncludeOwnedRails(layout.session,tracks);
                    foreach(var rail in tracks.Where(t=>!before.Contains(t)).ToArray())
                        tracks.UnionWith(layout.Component(rail));
                } while(tracks.Count>previous);
            }
            foreach(var t in tracks) original[t] = (t.origin, t.elevationMm, t.yawRadians);
        }
        public void Restore() { foreach(var p in original) { p.Key.origin = p.Value.origin; p.Key.elevationMm=p.Value.elevation; p.Key.yawRadians = p.Value.yaw; } }
        public void Apply(MmPoint anchorPosition, double deltaRadians)
        {
            var pivot = original[anchor].origin;
            foreach(var p in original)
            {
                p.Key.origin = anchorPosition + (p.Value.origin - pivot).Rotate(deltaRadians);
                p.Key.elevationMm = p.Value.elevation;
                p.Key.yawRadians = p.Value.yaw + deltaRadians;
            }
        }
        public bool Fits(LayoutModel layout) => tracks.All(t => layout.Fits(t)) &&
            (layout.session == null || LevelCrossing.MountsFit(layout.session) &&
                LandscapeClearance.Clear(layout.session, tracks));
        public bool Snap(LayoutModel layout, double captureMm = 25)
        {
            TrackEnd? source = null, target = null; double best = captureMm;
            foreach(var a in tracks) foreach(var b in layout.tracks)
            {
                if(tracks.Contains(b) || !LayoutModel.Compatible(a,b)) continue;
                for(int i=0;i<a.links.Length;i++) for(int j=0;j<b.links.Length;j++)
                {
                    if(!layout.CanConnectEnd(a,i) || !layout.CanConnectEnd(b,j)) continue;
                    var from = a.End(i); var to = b.End(j);
                    if (Math.Abs(from.Outward3D.y + to.Outward3D.y) > 1e-8) continue;
                    double distance = (from.Position3D - to.Position3D).Length;
                    if(distance < best) { best = distance; source = a.End(i); target = b.End(j); }
                }
            }
            if(!source.HasValue) return false;
            var src = source.Value; var dst = target.Value; var pivot = src.Position;
            double rotation = Math.Atan2(-dst.Outward.x,-dst.Outward.z) - Math.Atan2(src.Outward.x,src.Outward.z);
            double elevationDelta=dst.Position3D.yMm-src.Position3D.yMm;
            foreach(var t in tracks) { t.origin = dst.Position + (t.origin-pivot).Rotate(rotation); t.elevationMm+=elevationDelta; t.yawRadians += rotation; }
            return true;
        }
        public int Connect(LayoutModel layout)
        {
            int count = 0; TrackFittingResult result = null;
            foreach(var t in tracks.OrderBy(t => t.id, StringComparer.Ordinal))
            { count += layout.ConnectTouching(t); if(layout.lastFitting != null && (result == null || layout.lastFitting.success)) result = layout.lastFitting; }
            layout.lastFitting = result; return count;
        }
        public static int Detach(LayoutModel layout, HashSet<TrackModel> selected)
        {
            int count = 0;
            var oldStarts = layout.tracks.ToDictionary(t => t, t => t.JointExtensionLength(0));
            foreach(var t in selected) for(int e=0;e<t.links.Length;e++)
            {
                var link = t.links[e]; if(!link.HasValue || selected.Contains(link.Value.track)) continue;
                link.Value.track.links[link.Value.end] = null; link.Value.track.jointAdjustmentsMm[link.Value.end] = 0; t.links[e] = null; t.jointAdjustmentsMm[e] = 0; count++;
            }
            TrackFitting.ShiftContents(layout, oldStarts);
            return count;
        }
    }
    public static class RailPath
    {
        public static bool Distance(TrackCursor from, TrackCursor to, double maximumMm, out double signedMm)
        {
            signedMm = 0; if(from.track == null || to.track == null||!from.track.RouteOpen(from.route)||!to.track.RouteOpen(to.route)) return false;
            if(from.track == to.track&&from.route==to.route)
            {
                double d = (to.distanceMm-from.distanceMm)*from.forward;
                if(Math.Abs(d) <= maximumMm) { signedMm = d; return true; }
            }
            for(int direction=-1;direction<=1;direction+=2)
            {
                var cursor = from; double travelled = 0;
                for(int guard=0;guard<10000;guard++)
                {
                    int sign = cursor.forward*direction; int end = sign > 0 ? cursor.track.spec.RouteEnd(cursor.route) : 0;
                    travelled += sign > 0 ? cursor.LengthMm-cursor.distanceMm : cursor.distanceMm;
                    if(travelled > maximumMm || !cursor.track.links[end].HasValue) break;
                    var next = cursor.track.links[end].Value;
                    if(!next.track.TryEnter(next.end,out int route,out double distanceAtEnd))break;
                    cursor = new TrackCursor(next.track,distanceAtEnd,(next.end == 0 ? 1 : -1)*direction,route);
                    if(cursor.track == to.track&&cursor.route==to.route)
                    {
                        double distance = travelled + (next.end == 0 ? to.distanceMm : to.LengthMm-to.distanceMm);
                        if(distance <= maximumMm) { signedMm = distance*direction; return true; }
                    }
                }
            }
            return false;
        }
    }
}
