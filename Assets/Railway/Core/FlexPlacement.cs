using System;

namespace ModelRailway
{
    /// <summary>Represents Flex Placement data and behavior.</summary>
    internal static class FlexPlacement
    {
        /// <summary>Returns preview from flex Placement.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <param name="anchor">Endpoint Reference value supplied as anchor.</param>
        /// <param name="aim">Aim position in board X/Z millimetres.</param>
        /// <param name="exitAdjustment">Numeric exit Adjustment supplied to this operation.</param>
        /// <param name="snapExit">Whether snap Exit is enabled.</param>
        /// <param name="exit">Output Endpoint Reference? stored in exit.</param>
        /// <returns>The Preview Placement Assessment returned by this operation.</returns>
        internal static PlacementAssessment Preview(
            LayoutSession session,
            EndpointReference anchor,
            MmPoint aim,
            double exitAdjustment,
            bool snapExit,
            out EndpointReference? exit
        )
        {
            exit = null;
            var entry = anchor.Resolve(session.layout);
            if (!entry.HasValue || !session.layout.CanConnectEnd(entry.Value.track, entry.Value.end))
                return Reject("Choose a free start endpoint.");
            var start = entry.Value;
            double height = start.Position3D.yMm;
            if (
                Math.Abs(start.Outward3D.y) > TrackFitting.GeometryToleranceMm
                || height < -TrackFitting.GeometryToleranceMm
                || height > TrackElevation.MaximumSupportHeightMm
            )
                return Reject("Flex track needs a level start between board height and 80 mm.");

            TrackEnd? target = null;
            if (snapExit)
            {
                double closest = PlacementValidation.IntentCaptureMm;
                foreach (var track in session.layout.tracks)
                {
                    if (!LayoutModel.Compatible(start.track, track))
                        continue;
                    for (int port = 0; port < track.links.Length; port++)
                    {
                        if (!session.layout.CanConnectEnd(track, port) || track == start.track && port == start.end)
                            continue;
                        var end = track.End(port);
                        double distance = (end.Position - aim).Length;
                        if (
                            distance >= closest
                            || Math.Abs(end.Position3D.yMm - height) > TrackFitting.GeometryToleranceMm
                            || Math.Abs(end.Outward3D.y) > TrackFitting.GeometryToleranceMm
                        )
                            continue;
                        target = end;
                        closest = distance;
                    }
                }
            }
            double yaw = Math.Atan2(start.Outward.x, start.Outward.z);
            var endPoint = ((target?.Position ?? aim) - start.Position).Rotate(-yaw);
            double chordYaw = Math.Atan2(endPoint.x, endPoint.z);
            double exitYaw = target.HasValue
                ? Math.Atan2(-target.Value.Outward.x, -target.Value.Outward.z) - yaw
                : chordYaw * 2 + exitAdjustment;
            double cos = Math.Cos(chordYaw / 2);
            double handle = endPoint.Length / (3 * cos * cos);
            var exitDirection = new MmPoint(Math.Sin(exitYaw), Math.Cos(exitYaw));
            var shape = FlexTrackShape.Create(handle, endPoint - exitDirection * handle, endPoint);
            if (shape == null)
                return Reject("Aim ahead of the start and turn the exit toward the run.");
            if (target.HasValue)
                exit = new EndpointReference(target.Value.track.id, target.Value.end);
            var source = start.track.spec;
            var spec = TrackDefinition.FlexPart(shape, source.scaleId, source.trackSystemId, source.catalogueId);
            var candidate = new TrackModel(spec, start.Position, yaw)
            {
                elevationMm = height,
                SupportSleeperInterval = start.track.SupportSleeperInterval,
            };
            return PlacementValidation.Evaluate(session, candidate, anchor, flexExit: exit);
        }

        /// <summary>Returns reject from flex Placement.</summary>
        /// <param name="message">Text used as the message for this operation.</param>
        /// <returns>The Reject Placement Assessment returned by this operation.</returns>
        static PlacementAssessment Reject(string message) =>
            new PlacementAssessment { kind = PlacementKind.Rejected, message = message };
    }
}
