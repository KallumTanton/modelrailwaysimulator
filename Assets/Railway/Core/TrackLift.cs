using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ModelRailway
{
    public static class TrackLift
    {
        public const int StepMm = 5;
        const double Tolerance = TrackFitting.GeometryToleranceMm;

        public sealed class Preview
        {
            public LayoutSession Session { get; }
            public IReadOnlyCollection<string> ChangedTrackIds { get; }
            public string Message { get; }
            public bool Allowed => Session != null;
            internal Preview(string message, LayoutSession session = null, IReadOnlyCollection<string> ids = null)
            { Message = message; Session = session; ChangedTrackIds = ids ?? Array.Empty<string>(); }
        }

        static string SelectionError(HashSet<TrackModel> tracks)
        {
            if (tracks.Count == 0) return "Select a straight or curve.";
            if (tracks.Any(t => !t.CanGrade)) return "Select only straights and curves.";
            double height = tracks.First().elevationMm;
            if (tracks.Any(t => t.GradeProfile != null || Math.Abs(t.elevationMm - height) > Tolerance))
                return "Select level track at a shared height.";
            var seen = new HashSet<TrackModel>();
            var open = new Queue<TrackModel>();
            open.Enqueue(tracks.First());
            while (open.Count != 0)
            {
                var track = open.Dequeue();
                if (!seen.Add(track)) continue;
                foreach (var link in track.links)
                    if (link.HasValue && tracks.Contains(link.Value.track)) open.Enqueue(link.Value.track);
            }
            return seen.Count == tracks.Count ? null : "The selection must be one connected run.";
        }

        public static string SelectionError(IEnumerable<TrackModel> selection) => SelectionError(selection.ToHashSet());

        sealed class Approach
        {
            public TrackEnd[] Pieces;
            public double Length, Rise;
        }

        public static Preview Evaluate(LayoutSession live, IEnumerable<string> trackIds, int deltaMm, bool shallow)
        {
            var ids = trackIds.ToHashSet(StringComparer.Ordinal);
            var original = live.layout.tracks.ToDictionary(t => t.id);
            if (ids.Any(id => !original.ContainsKey(id))) return new Preview("The track selection changed.");
            var error = SelectionError(ids.Select(id => original[id]));
            if (error != null) return new Preview(error);
            if (deltaMm == 0 || deltaMm % StepMm != 0) return new Preview("Choose a height change in 5 mm steps.");
            LayoutSession trial;
            try { trial = LayoutPersistence.CopyForGeometry(live); }
            catch (InvalidDataException e) { return new Preview("Existing layout needs attention: " + e.Message); }
            var selected = trial.layout.tracks.Where(t => ids.Contains(t.id)).ToHashSet();
            double height = selected.First().elevationMm + deltaMm;
            if (height < -Tolerance || height > TrackElevation.MaximumSupportHeightMm + Tolerance)
                return new Preview("The selected track must stay between board level and 80 mm.");
            height = Math.Clamp(height, 0, TrackElevation.MaximumSupportHeightMm);
            var boundaries = trial.layout.tracks.Where(selected.Contains).SelectMany(t => t.links)
                .Where(link => link.HasValue && !selected.Contains(link.Value.track)).Select(link => link.Value).ToArray();
            double maxGrade = shallow ? TrackElevation.ShallowGrade : TrackElevation.NormalGrade;
            var options = boundaries.Select(end => Options(end, selected, height, maxGrade).ToArray()).ToArray();
            if (options.Any(list => list.Length == 0))
            {
                double levelRun = Math.Max(1.5 * Math.Abs(deltaMm) / maxGrade,
                    Math.Sqrt(6 * Math.Abs(deltaMm) / TrackElevation.MaximumGradeChangePerMm));
                return new Preview(FormattableString.Invariant(
                    $"An approach is too short. A {Math.Abs(deltaMm)} mm lift from level needs about {Math.Ceiling(levelRun):0} mm at {maxGrade:0%}."));
            }

            Approach[] approaches = Array.Empty<Approach>();
            if (options.Length == 1) approaches = new[] { options[0][0] };
            else if (options.Length == 2)
            {
                var pair = (from a in options[0] from b in options[1]
                            where !a.Pieces.Select(p => p.track).Intersect(b.Pieces.Select(p => p.track)).Any()
                            orderby a.Pieces.Length + b.Pieces.Length
                            select new[] { a, b }).FirstOrDefault();
                if (pair == null) return new Preview("The two approaches need more room between them.");
                approaches = pair;
            }

            int interval = shallow ? TrackElevation.ShallowSleeperInterval : TrackElevation.NormalSleeperInterval;
            foreach (var track in selected)
            {
                track.elevationMm = height;
                track.SupportSleeperInterval = interval;
            }
            foreach (var approach in approaches)
            {
                Shape(approach, height, interval);
                ids.UnionWith(approach.Pieces.Select(p => p.track.id));
            }
            if (ids.Any(id => TurnoutOperations.Occupied(original[id], live.Stock)))
                return new Preview("Move rolling stock clear of the selection and both approaches.");
            if (!TrackFitting.Validate(trial.layout, out error)) return new Preview(error);
            if (!LandscapeClearance.Clear(trial, trial.layout.tracks.Where(t => ids.Contains(t.id))))
                return new Preview("The lift would intersect the landscape. Lower the ground first.");
            foreach (var track in trial.layout.tracks.Where(t => ids.Contains(t.id)))
                if (TrackElevation.CrossingClearance(trial.layout, track) is double clearance)
                    return new Preview(FormattableString.Invariant(
                        $"Crossing needs {TrackElevation.MinimumCrossingHeightMm:0} mm between track levels. This lift gives {clearance:0.#} mm."));

            foreach (var ramp in trial.ramps.Where(r => ids.Contains(r.cursor.track.id)))
            {
                var cursor = ramp.cursor;
                cursor.distanceMm = RemapDistance(original[cursor.track.id], cursor.track, cursor.distanceMm);
                if (!ramp.Fits(cursor)) return new Preview("An uncoupling ramp would no longer fit its track.");
                ramp.cursor = cursor;
            }
            var changed = trial.layout.tracks.Where(t => ids.Contains(t.id)).ToDictionary(t => t.id);
            foreach (var scenic in trial.scenics)
                if (scenic.RailMount is TrackCursor mount && changed.ContainsKey(mount.track.id))
                {
                    var old = original[mount.track.id];
                    mount.distanceMm = mount.distanceMm == old.RouteLength(mount.route) ? mount.LengthMm :
                        RemapDistance(old,mount.track,mount.distanceMm);
                    scenic.RailMount = mount;
                    if (!ScenicSnapService.FitsBoard(scenic,trial.layout)) return new Preview("A track accessory would extend beyond the board.");
                }
            if(!LevelCrossing.MountsFit(trial))return new Preview("The lift would leave a level crossing without matching straight track.");
            foreach (var anchor in trial.layout.measurements.SelectMany(m => new[] { m.a, m.b }))
                if (anchor.endpoint < 0 && anchor.trackId != null && changed.TryGetValue(anchor.trackId, out var track))
                    anchor.distanceMm = RemapDistance(original[anchor.trackId], track, anchor.distanceMm);

            return new Preview(FormattableString.Invariant(
                $"Selected track at {height:0.#} mm · {ids.Count - selected.Count} approach pieces"), trial, ids);
        }

        static IEnumerable<Approach> Options(TrackEnd entry, HashSet<TrackModel> selected, double height, double maxGrade)
        {
            var visited = new HashSet<TrackModel>();
            var pieces = new List<TrackEnd>();
            double length = 0;
            while (entry.track.CanGrade && !selected.Contains(entry.track) && visited.Add(entry.track))
            {
                pieces.Add(entry);
                length += entry.track.spec.LengthMm;
                var exit = entry.track.End(1 - entry.end);
                var next = exit.track.links[exit.end];
                if (next.HasValue && selected.Contains(next.Value.track)) yield break;
                double endHeight = exit.Position3D.yMm;
                if (Math.Abs(exit.Outward3D.y) <= Tolerance && endHeight >= -Tolerance &&
                    endHeight <= TrackElevation.MaximumSupportHeightMm + Tolerance)
                {
                    // The same slope continues over both halves of a fitted joint.
                    // Include those straight extensions when solving for the final rise.
                    double station = 0, factor = 1;
                    for (int i = 0; i + 1 < pieces.Count; i++)
                    {
                        var part = pieces[i];
                        station += part.track.spec.LengthMm;
                        factor += part.track.jointAdjustmentsMm[1 - part.end] * UnitGrade(station / length) / length;
                    }
                    double difference = endHeight - height;
                    double rise = Math.Abs(difference) <= Tolerance ? 0 : difference / factor;
                    double peak = 1.5 * Math.Abs(rise) / length;
                    double curvature = 6 * Math.Abs(rise) / (length * length);
                    if (peak <= maxGrade + 1e-12 && curvature <= TrackElevation.MaximumGradeChangePerMm + 1e-12)
                        yield return new Approach { Pieces = pieces.ToArray(), Length = length, Rise = rise };
                }
                if (!next.HasValue) yield break;
                entry = next.Value;
            }
        }

        static double UnitHeight(double t) => t * t * (3 - 2 * t);
        static double UnitGrade(double t) => 6 * t * (1 - t);

        static void Shape(Approach approach, double height, int interval)
        {
            double station = 0;
            foreach (var piece in approach.Pieces)
            {
                var track = piece.track;
                double start = station / approach.Length;
                station += track.spec.LengthMm;
                double end = station / approach.Length;
                double rise = approach.Rise * (UnitHeight(end) - UnitHeight(start));
                double gradeIn = approach.Rise / approach.Length * UnitGrade(start);
                double gradeOut = approach.Rise / approach.Length * UnitGrade(end);
                bool reversed = piece.end == 1;
                track.elevationMm = reversed ? height + rise : height;
                track.TrySetGrade(reversed ? -rise : rise, reversed ? -gradeOut : gradeIn, reversed ? -gradeIn : gradeOut);
                track.SupportSleeperInterval = interval;
                height += rise + gradeOut * track.jointAdjustmentsMm[1 - piece.end];
            }
        }

        static double RemapDistance(TrackModel old, TrackModel revised, double distance)
        {
            double start = old.JointExtensionLength(0), end = old.JointExtensionLength(1);
            double revisedStart = revised.JointExtensionLength(0), revisedEnd = revised.JointExtensionLength(1);
            double body = old.GradeProfile?.LengthMm ?? old.spec.LengthMm;
            if (distance < start) return distance / start * revisedStart;
            if (distance > start + body && end > 0)
                return revised.RouteLength(0) - (old.RouteLength(0) - distance) / end * revisedEnd;
            double station = old.GradeProfile?.StationAtDistance(distance - start) ?? distance - start;
            return Math.Clamp(revisedStart + (revised.GradeProfile?.DistanceAtStation(station) ?? station), 0, revised.RouteLength(0));
        }
    }
}
