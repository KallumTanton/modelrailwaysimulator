using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ModelRailway
{
    /// <summary>Builds a grade transition across selected connected track.</summary>
    public static class TrackLift
    {
        /// <summary>Step in millimetres.</summary>
        public const int StepMm = 5;

        /// <summary>Tolerance for this track Lift.</summary>
        const double Tolerance = TrackFitting.GeometryToleranceMm;

        /// <summary>Represents Preview data and behavior.</summary>
        public sealed class Preview
        {
            /// <summary>Gets session for preview.</summary>
            /// <value>Session for preview.</value>
            public LayoutSession Session { get; }

            /// <summary>Gets changed Track IDs for preview.</summary>
            /// <value>Changed Track IDs for preview.</value>
            public IReadOnlyCollection<string> ChangedTrackIds { get; }

            /// <summary>Gets message for preview.</summary>
            /// <value>Message for preview.</value>
            public string Message { get; }

            /// <summary>Gets allowed for preview.</summary>
            /// <value>Allowed for preview.</value>
            public bool Allowed => Session != null;

            /// <summary>Creates a Preview from the supplied values.</summary>
            /// <param name="message">Text used as the message for this operation.</param>
            /// <param name="session">Layout session to use.</param>
            /// <param name="ids">Collection of string values processed by this operation.</param>
            internal Preview(string message, LayoutSession session = null, IReadOnlyCollection<string> ids = null)
            {
                Message = message;
                Session = session;
                ChangedTrackIds = ids ?? Array.Empty<string>();
            }
        }

        /// <summary>Returns the reason a selection cannot be lifted, or null when the selection is valid.</summary>
        /// <param name="tracks">Hash Set&lt;Track Model&gt; value supplied as tracks.</param>
        /// <returns>Validation message when the selection cannot be lifted; otherwise null.</returns>
        static string SelectionError(HashSet<TrackModel> tracks)
        {
            if (tracks.Count == 0)
                return "Select a straight or curve.";
            if (tracks.Any(t => !t.CanGrade))
                return "Select only straights and curves.";
            double height = tracks.First().elevationMm;
            if (tracks.Any(t => t.GradeProfile != null || Math.Abs(t.elevationMm - height) > Tolerance))
                return "Select level track at a shared height.";
            var seen = new HashSet<TrackModel>();
            var open = new Queue<TrackModel>();
            open.Enqueue(tracks.First());
            while (open.Count != 0)
            {
                var track = open.Dequeue();
                if (!seen.Add(track))
                    continue;
                foreach (var link in track.links)
                    if (link.HasValue && tracks.Contains(link.Value.track))
                        open.Enqueue(link.Value.track);
            }
            return seen.Count == tracks.Count ? null : "The selection must be one connected run.";
        }

        /// <summary>Returns the reason a selection cannot be lifted, or null when the selection is valid.</summary>
        /// <param name="selection">Collection of Track Model values processed by this operation.</param>
        /// <returns>Validation message when the selection cannot be lifted; otherwise null.</returns>
        public static string SelectionError(IEnumerable<TrackModel> selection) => SelectionError(selection.ToHashSet());

        /// <summary>Represents Approach data and behavior.</summary>
        sealed class Approach
        {
            /// <summary>Pieces for this approach.</summary>
            public TrackEnd[] Pieces;

            /// <summary>Stores length and Rise for approach.</summary>
            public double Length,
                Rise;
        }

        /// <summary>Returns evaluate from track Lift.</summary>
        /// <param name="live">Layout Session value supplied as live.</param>
        /// <param name="trackIds">Collection of string values processed by this operation.</param>
        /// <param name="deltaMm">delta in millimetres.</param>
        /// <param name="shallow">Whether shallow is enabled.</param>
        /// <returns>The Evaluate Preview returned by this operation.</returns>
        public static Preview Evaluate(LayoutSession live, IEnumerable<string> trackIds, int deltaMm, bool shallow)
        {
            var ids = trackIds.ToHashSet(StringComparer.Ordinal);
            var original = live.layout.tracks.ToDictionary(t => t.id);
            if (ids.Any(id => !original.ContainsKey(id)))
                return new Preview("The track selection changed.");
            var error = SelectionError(ids.Select(id => original[id]));
            if (error != null)
                return new Preview(error);
            if (deltaMm == 0 || deltaMm % StepMm != 0)
                return new Preview("Choose a height change in 5 mm steps.");
            LayoutSession trial;
            try
            {
                trial = LayoutPersistence.CopyForGeometry(live);
            }
            catch (InvalidDataException e)
            {
                return new Preview("Existing layout needs attention: " + e.Message);
            }
            var selected = trial.layout.tracks.Where(t => ids.Contains(t.id)).ToHashSet();
            double height = selected.First().elevationMm + deltaMm;
            if (height < -Tolerance || height > TrackElevation.MaximumSupportHeightMm + Tolerance)
                return new Preview("The selected track must stay between board level and 80 mm.");
            height = Math.Clamp(height, 0, TrackElevation.MaximumSupportHeightMm);
            var boundaries = trial
                .layout.tracks.Where(selected.Contains)
                .SelectMany(t => t.links)
                .Where(link => link.HasValue && !selected.Contains(link.Value.track))
                .Select(link => link.Value)
                .ToArray();
            double maxGrade = shallow ? TrackElevation.ShallowGrade : TrackElevation.NormalGrade;
            var options = boundaries.Select(end => Options(end, selected, height, maxGrade).ToArray()).ToArray();
            if (options.Any(list => list.Length == 0))
            {
                double levelRun = Math.Max(
                    1.5 * Math.Abs(deltaMm) / maxGrade,
                    Math.Sqrt(6 * Math.Abs(deltaMm) / TrackElevation.MaximumGradeChangePerMm)
                );
                return new Preview(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "An approach is too short. A {0} mm lift from level needs about " + "{1:0} mm at {2:0%}.",
                        Math.Abs(deltaMm),
                        Math.Ceiling(levelRun),
                        maxGrade
                    )
                );
            }

            Approach[] approaches = Array.Empty<Approach>();
            if (options.Length == 1)
                approaches = new[] { options[0][0] };
            else if (options.Length == 2)
            {
                var pair = (
                    from a in options[0]
                    from b in options[1]
                    where !a.Pieces.Select(p => p.track).Intersect(b.Pieces.Select(p => p.track)).Any()
                    orderby a.Pieces.Length + b.Pieces.Length
                    select new[] { a, b }
                ).FirstOrDefault();
                if (pair == null)
                    return new Preview("The two approaches need more room between them.");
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
            if (!TrackFitting.Validate(trial.layout, out error))
                return new Preview(error);
            if (!LandscapeClearance.Clear(trial, trial.layout.tracks.Where(t => ids.Contains(t.id))))
                return new Preview("The lift would intersect the landscape. Lower the ground first.");
            foreach (var track in trial.layout.tracks.Where(t => ids.Contains(t.id)))
                if (TrackElevation.CrossingClearance(trial.layout, track) is double clearance)
                    return new Preview(
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "Crossing needs {0:0} mm between track levels. " + "This lift gives {1:0.#} mm.",
                            TrackElevation.MinimumCrossingHeightMm,
                            clearance
                        )
                    );

            foreach (var ramp in trial.ramps.Where(r => ids.Contains(r.cursor.track.id)))
            {
                var cursor = ramp.cursor;
                cursor.distanceMm = RemapDistance(original[cursor.track.id], cursor.track, cursor.distanceMm);
                if (!ramp.Fits(cursor))
                    return new Preview("An uncoupling ramp would no longer fit its track.");
                ramp.cursor = cursor;
            }
            var changed = trial.layout.tracks.Where(t => ids.Contains(t.id)).ToDictionary(t => t.id);
            foreach (var scenic in trial.scenics)
                if (scenic.RailMount is TrackCursor mount && changed.ContainsKey(mount.track.id))
                {
                    var old = original[mount.track.id];
                    mount.distanceMm =
                        mount.distanceMm == old.RouteLength(mount.route)
                            ? mount.LengthMm
                            : RemapDistance(old, mount.track, mount.distanceMm);
                    scenic.RailMount = mount;
                    if (!ScenicSnapService.FitsBoard(scenic, trial.layout))
                        return new Preview("A track accessory would extend beyond the board.");
                }
            if (!LevelCrossing.MountsFit(trial))
                return new Preview("The lift would leave a level crossing without matching straight track.");
            foreach (var anchor in trial.layout.measurements.SelectMany(m => new[] { m.a, m.b }))
                if (anchor.endpoint < 0 && anchor.trackId != null && changed.TryGetValue(anchor.trackId, out var track))
                    anchor.distanceMm = RemapDistance(original[anchor.trackId], track, anchor.distanceMm);

            return new Preview(
                FormattableString.Invariant(
                    $"Selected track at {height:0.#} mm · {ids.Count - selected.Count} approach pieces"
                ),
                trial,
                ids
            );
        }

        /// <summary>Returns options from track Lift.</summary>
        /// <param name="entry">Track End value supplied as entry.</param>
        /// <param name="selected">Hash Set&lt;Track Model&gt; value supplied as selected.</param>
        /// <param name="height">Output height of the terrain or rail surface, in millimetres.</param>
        /// <param name="maxGrade">Numeric max Grade supplied to this operation.</param>
        /// <returns>The collection of Approach values produced by this operation.</returns>
        static IEnumerable<Approach> Options(
            TrackEnd entry,
            HashSet<TrackModel> selected,
            double height,
            double maxGrade
        )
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
                if (next.HasValue && selected.Contains(next.Value.track))
                    yield break;
                double endHeight = exit.Position3D.yMm;
                if (
                    Math.Abs(exit.Outward3D.y) <= Tolerance
                    && endHeight >= -Tolerance
                    && endHeight <= TrackElevation.MaximumSupportHeightMm + Tolerance
                )
                {
                    // The same slope continues over both halves of a fitted joint.
                    // Include those straight extensions when solving for the final rise.
                    double station = 0,
                        factor = 1;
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
                        yield return new Approach
                        {
                            Pieces = pieces.ToArray(),
                            Length = length,
                            Rise = rise,
                        };
                }
                if (!next.HasValue)
                    yield break;
                entry = next.Value;
            }
        }

        /// <summary>Calculates the unit Height from the supplied model values.</summary>
        /// <param name="t">Normalized interpolation fraction from zero to one.</param>
        /// <returns>The calculated unit Height, in millimetres.</returns>
        static double UnitHeight(double t) => t * t * (3 - 2 * t);

        /// <summary>Calculates the unit Grade from the supplied model values.</summary>
        /// <param name="t">Normalized interpolation fraction from zero to one.</param>
        /// <returns>The signed rise-over-run ratio; 0.03 represents a 3% grade.</returns>
        static double UnitGrade(double t) => 6 * t * (1 - t);

        /// <summary>Updates shape for track Lift.</summary>
        /// <param name="approach">Approach value supplied as approach.</param>
        /// <param name="height">Output height of the terrain or rail surface, in millimetres.</param>
        /// <param name="interval">Interval index, count, or option used by this operation.</param>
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
                track.TrySetGrade(
                    reversed ? -rise : rise,
                    reversed ? -gradeOut : gradeIn,
                    reversed ? -gradeIn : gradeOut
                );
                track.SupportSleeperInterval = interval;
                height += rise + gradeOut * track.jointAdjustmentsMm[1 - piece.end];
            }
        }

        /// <summary>Calculates the remap Distance from the supplied model values.</summary>
        /// <param name="old">Track Model value supplied as old.</param>
        /// <param name="revised">Track Model value supplied as revised.</param>
        /// <param name="distance">Numeric distance supplied to this operation.</param>
        /// <returns>The calculated remap Distance, in millimetres.</returns>
        static double RemapDistance(TrackModel old, TrackModel revised, double distance)
        {
            double start = old.JointExtensionLength(0),
                end = old.JointExtensionLength(1);
            double revisedStart = revised.JointExtensionLength(0),
                revisedEnd = revised.JointExtensionLength(1);
            double body = old.GradeProfile?.LengthMm ?? old.spec.LengthMm;
            if (distance < start)
                return distance / start * revisedStart;
            if (distance > start + body && end > 0)
                return revised.RouteLength(0) - (old.RouteLength(0) - distance) / end * revisedEnd;
            double station = old.GradeProfile?.StationAtDistance(distance - start) ?? distance - start;
            return Math.Clamp(
                revisedStart + (revised.GradeProfile?.DistanceAtStation(station) ?? station),
                0,
                revised.RouteLength(0)
            );
        }
    }
}
