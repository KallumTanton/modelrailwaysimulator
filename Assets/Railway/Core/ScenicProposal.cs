using System.Globalization;

namespace ModelRailway
{
    /// <summary>Holds an isolated scenery placement candidate and its snap or rejection details.</summary>
    public sealed class ScenicProposal
    {
        /// <summary>The proposed scenery instance with its candidate pose.</summary>
        public ScenicModel candidate;

        /// <summary>The source socket, matched scenery, target socket, and rejection reason, when present.</summary>
        public string sourceSocketId,
            targetId,
            targetSocketId,
            reason;

        /// <summary>Resolved world position of the matched socket.</summary>
        public MmPoint socketPoint;

        /// <summary>Display label of a track used for a rail-edge snap.</summary>
        public string trackLabel;

        /// <summary>Clearance from the rail edge to the proposed footprint, in millimetres.</summary>
        public double railEdgeClearanceMm;

        /// <summary>Whether the candidate is aligned beside a track edge.</summary>
        public bool trackEdgeSnapped;

        /// <summary>World-space lateral direction used to construct a track-edge placement.</summary>
        public MmPoint trackSide;

        /// <summary>Gauge of the track used for the edge snap, in millimetres.</summary>
        public double trackGaugeMm;

        /// <summary>Distance from track centreline to the outer rail edge, in millimetres.</summary>
        public double railOuterOffsetMm;

        /// <summary>Isolated layout used to validate an integrated level-crossing proposal.</summary>
        internal LayoutSession crossingLayout;

        /// <summary>Track pieces created only in the isolated crossing proposal.</summary>
        internal TrackModel[] crossingTracks;

        /// <summary>Gets whether the proposed placement passed validation.</summary>
        /// <value>True when no rejection reason has been recorded.</value>
        public bool Allowed => reason == null;

        /// <summary>Gets the user-facing summary of the snap candidate and its current state.</summary>
        /// <value>Placement guidance, including the rejection reason when the proposal is invalid.</value>
        public string Description =>
            candidate.IsCrossing ? reason ?? "Level crossing aligned. Select it and press U to operate."
            : candidate.IsBufferStop || candidate.IsSignal
                ? reason
                    ?? (
                        candidate.IsSignal
                            ? "Signal snapped beside the track. F reverses it."
                            : "Buffer stop aligned to the track."
                    )
            : (
                trackEdgeSnapped
                    ? "Rail edge · "
                        + trackLabel
                        + " · "
                        + railEdgeClearanceMm.ToString("0.###", CultureInfo.InvariantCulture)
                        + " mm clearance"
                : targetId == null ? "Free placement"
                : sourceSocketId
                    + " → "
                    + targetId.Substring(0, System.Math.Min(6, targetId.Length))
                    + ":"
                    + targetSocketId
            )
                + " | yaw "
                + candidate.yawRadians.ToString("0.###", CultureInfo.InvariantCulture)
                + " rad | "
                + (reason ?? "Ready. Q/R rotates; Esc cancels.");
    }
}
