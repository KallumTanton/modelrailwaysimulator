using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ModelRailway
{
    public enum PlacementKind { Disconnected, Exact, Fitted, Rejected }
    public readonly struct EndpointReference
    {
        public readonly string trackId;
        public readonly int port;
        public EndpointReference(string trackId, int port) { this.trackId = trackId; this.port = port; }
        public TrackEnd? Resolve(LayoutModel layout)
        {
            string id = trackId; var t = layout.tracks.Find(t => t.id == id);
            return t != null && port >= 0 && port < t.links.Length ? t.End(port) : (TrackEnd?)null;
        }
    }
    public sealed class PlacementConnection
    {
        public int sourcePort;
        public EndpointReference target;
        public PlacementKind kind;
    }
    public sealed class PlacementAssessment
    {
        public PlacementKind kind;
        public string message;
        public TrackModel preview;
        public readonly List<PlacementConnection> connections = new List<PlacementConnection>();
        internal LayoutSession proposal;
        public bool Allowed => kind != PlacementKind.Rejected;
    }

    // Both placement modes evaluate on an isolated layout snapshot. No live poses,
    // links, stock cursors, electrical state or history can be touched by a preview.
    public static class PlacementValidation
    {
        public const double IntentCaptureMm = 25;
        static PlacementAssessment Reject(PlacementAssessment result, string reason)
        { result.kind = PlacementKind.Rejected; result.message = reason; result.proposal = null; return result; }
        public static PlacementAssessment Evaluate(LayoutSession session, TrackModel candidate, EndpointReference? anchor = null, int entryPort = 0, bool disconnected = false, EndpointReference? flexExit = null)
        {
            var result = new PlacementAssessment { kind = PlacementKind.Disconnected, preview = candidate };
            if (candidate == null || !double.IsFinite(candidate.origin.x) || !double.IsFinite(candidate.origin.z) || !double.IsFinite(candidate.elevationMm) || !double.IsFinite(candidate.yawRadians))
                return Reject(result, "Invalid track pose.");
            if (candidate.spec.Flex?.PlacementError is string flexError) return Reject(result, flexError);
            if (!candidate.CanGrade && candidate.spec.Flex == null && TrackElevation.IsElevated(candidate))
                return Reject(result, "This piece needs level track at board height.");
            if (!session.layout.Fits(candidate)) return Reject(result, "Track would extend beyond the board.");
            if (session.layout.tracks.Any(t => t.id == candidate.id)) return Reject(result, "This track is already placed.");
            LayoutSession trial;
            try { trial = LayoutPersistence.CopyForGeometry(session); }
            catch (InvalidDataException e) { return Reject(result, "Existing layout needs attention: " + e.Message); }
            var placed = new TrackModel(candidate.spec, candidate.origin, candidate.yawRadians)
            {
                id = candidate.id, elevationMm = candidate.elevationMm, GradeProfile = candidate.GradeProfile,
                SupportSleeperInterval = candidate.SupportSleeperInterval,
                selectedRoute = candidate.selectedRoute, fittingOverride = candidate.fittingOverride?.Copy()
            };
            trial.layout.tracks.Add(placed);
            return ConnectInSnapshot(trial, placed, anchor, entryPort, disconnected, flexExit);
        }

        internal static PlacementAssessment ConnectInSnapshot(LayoutSession trial, TrackModel placed,
            EndpointReference? anchor = null, int entryPort = 0, bool disconnected = false, EndpointReference? flexExit = null)
        {
            var result = new PlacementAssessment { kind = PlacementKind.Disconnected, preview = placed };
            if (!trial.layout.Fits(placed)) return Reject(result, "Track would extend beyond the board.");
            if (!disconnected)
            {
                if (anchor.HasValue)
                {
                    var target = anchor.Value.Resolve(trial.layout);
                    if (!target.HasValue || entryPort < 0 || entryPort >= placed.links.Length ||
                        !trial.layout.CanConnectEnd(target.Value.track,target.Value.end))
                        return Reject(result, "The selected construction endpoint is no longer free.");
                    if (!Connect(trial, placed.End(entryPort), target.Value, result)) return result;
                }
                if (flexExit.HasValue)
                {
                    var target = flexExit.Value.Resolve(trial.layout);
                    if (!target.HasValue || !trial.layout.CanConnectEnd(target.Value.track,target.Value.end))
                        return Reject(result, "The flex exit is no longer free.");
                    if ((placed.End(1).Position3D - target.Value.Position3D).Length > TrackFitting.GeometryToleranceMm)
                        return Reject(result, "The flex exit must meet its target exactly.");
                    if (!Connect(trial, placed.End(1), target.Value, result)) return result;
                }
                // Exact joints first: the primary placement is established before fitting a closing seam.
                for (int pass = 0; placed.spec.Flex == null && pass < 2; pass++) for (int e = 0; e < placed.links.Length; e++)
                {
                    if (placed.links[e].HasValue) continue;
                    var source = placed.End(e);
                    var targets = trial.layout.tracks.Where(t => t != placed)
                        .SelectMany(t => Enumerable.Range(0, t.links.Length).Where(p => trial.layout.CanConnectEnd(t,p)).Select(t.End))
                        .Where(t => TrackFitting.CanMatchHeight(source,t) &&
                            (source.Position3D - t.Position3D).Length <= IntentCaptureMm && TrackVector3.Dot(source.Outward3D,t.Outward3D) < -0.98)
                        .OrderBy(t => (source.Position3D - t.Position3D).Length).ThenBy(t => t.track.id, StringComparer.Ordinal).ThenBy(t => t.end).ToList();
                    if (targets.Count == 0) continue;
                    var target = targets[0]; double gap = (source.Position - target.Position).Length;
                    if (pass == 0 && gap > TrackFitting.GeometryToleranceMm) continue;
                    if (!Connect(trial, source, target, result)) return result;
                }
            }
            if (!TrackFitting.Validate(trial.layout, out var error)) return Reject(result, error);
            if (!LandscapeClearance.Clear(trial, trial.layout.Component(placed)))
                return Reject(result, "Track would intersect the landscape. Lower the ground first.");
            if (TrackElevation.CrossingClearance(trial.layout, placed) is double clearance)
                return Reject(result, clearance <= TrackFitting.GeometryToleranceMm
                    ? "The new route is too close to another track."
                    : FormattableString.Invariant($"Crossing needs {TrackElevation.MinimumCrossingHeightMm:0} mm between track levels. This placement gives {clearance:0.#} mm."));
            if(LevelCrossing.RailConflicts(trial,placed))
                return Reject(result,"Track would overlap a level crossing base.");
            result.proposal = trial;
            result.message = result.kind == PlacementKind.Fitted ? "Physically fitted connection; adjustments remain within the joint and circuit limits." :
                result.connections.Count > 0 ? "Exact connection. " + result.connections.Count + " joint(s)." : "Disconnected placement; endpoints remain open.";
            return result;
        }
        static bool Connect(LayoutSession trial, TrackEnd source, TrackEnd target, PlacementAssessment result)
        {
            var connection = new PlacementConnection { sourcePort = source.end, target = new EndpointReference(target.track.id, target.end), kind = PlacementKind.Rejected };
            result.connections.Add(connection);
            if (!LayoutModel.Compatible(source.track, target.track)) { Reject(result, "Incompatible track system or gauge at the intended joint."); return false; }
            if (!TrackFitting.CanMatchHeight(source,target)) { Reject(result, "Endpoint heights cannot meet along the existing slope."); return false; }
            if ((source.Outward3D + target.Outward3D).Length > 1e-8) { Reject(result, "Endpoint angles do not match. Rotate/reverse the part, or use disconnected placement [G]."); return false; }
            double gap = (source.Position - target.Position).Length;
            if ((source.Position3D-target.Position3D).Length <= TrackFitting.GeometryToleranceMm)
            {
                source.track.links[source.end] = target; target.track.links[target.end] = source;
                if (TrackFitting.Validate(trial.layout, out _))
                { connection.kind = PlacementKind.Exact; if (result.kind != PlacementKind.Fitted) result.kind = PlacementKind.Exact; return true; }
                source.track.links[source.end] = null; target.track.links[target.end] = null;
            }
            double maximum = Math.Min(trial.layout.fitting.Resolve(source.track).maximumCircuitAdjustmentMm,
                trial.layout.fitting.Resolve(target.track).maximumCircuitAdjustmentMm);
            if (gap > maximum + TrackFitting.GeometryToleranceMm &&
                !trial.layout.Component(source.track).Contains(target.track) &&
                !trial.scenics.Any(s=>s.CrossingOwnsTracks && s.CrossingCompanion!=null))
            {
                Reject(result,"Endpoint gap is " + TrackFitting.RequiredMm(gap) +
                    " mm. Circuit fitting limit is " + TrackFitting.RequiredMm(maximum) + " mm.");
                return false;
            }
            var fit = TrackFitting.TryConnect(trial.layout,source,target);
            if (!fit.success) { Reject(result, fit.message); return false; }
            connection.kind = PlacementKind.Fitted; result.kind = PlacementKind.Fitted; return true;
        }
        public static PlacementAssessment Commit(LayoutSession session, TrackModel candidate, EndpointReference? anchor = null, int entryPort = 0, bool disconnected = false, EndpointReference? flexExit = null)
        {
            var result = Evaluate(session, candidate, anchor, entryPort, disconnected, flexExit);
            if (!result.Allowed) return result;
            ApplySnapshot(session,result.proposal,new[]{candidate});
            session.layout.lastFitting = new TrackFittingResult { success = true, adjusted = result.kind == PlacementKind.Fitted, message = result.message,
                totalAdjustmentMm = session.layout.Component(candidate).Sum(t => t.jointAdjustmentsMm.Sum()) / 2 };
            result.preview = candidate; return result;
        }

        internal static void ApplySnapshot(LayoutSession session, LayoutSession trial, TrackModel[] added)
        {
            session.layout.tracks.AddRange(added);
            var map = session.layout.tracks.ToDictionary(t => t.id);
            foreach (var copy in trial.layout.tracks)
            {
                var t = map[copy.id]; t.origin = copy.origin; t.elevationMm=copy.elevationMm; t.yawRadians = copy.yawRadians;
                Array.Copy(copy.jointAdjustmentsMm, t.jointAdjustmentsMm, t.links.Length);
                for (int e = 0; e < t.links.Length; e++) t.links[e] = copy.links[e].HasValue ? map[copy.links[e].Value.track.id].End(copy.links[e].Value.end) : (TrackEnd?)null;
            }
            TrackCursor Remap(TrackCursor at) => new TrackCursor(map[at.track.id], at.distanceMm, at.forward, at.route);
            var stock = trial.Stock.ToDictionary(s => s.id); foreach (var s in session.Stock) if (s.placed) s.cursor = Remap(stock[s.id].cursor);
            var ramps = trial.ramps.ToDictionary(r => r.id); foreach (var ramp in session.ramps) ramp.cursor = Remap(ramps[ramp.id].cursor);
            var accessories = trial.scenics.Where(s => s.RailMount.HasValue).ToDictionary(s => s.id);
            foreach (var scenic in session.scenics)
                if (accessories.TryGetValue(scenic.id,out var copy)) scenic.RailMount = Remap(copy.RailMount.Value);
            for(int i=0;i<session.layout.measurements.Count;i++)
            {
                var live=session.layout.measurements[i];var fitted=trial.layout.measurements[i];
                live.a.distanceMm=fitted.a.distanceMm;live.b.distanceMm=fitted.b.distanceMm;
            }
        }
    }
}
