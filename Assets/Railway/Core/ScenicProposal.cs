using System.Globalization;
namespace ModelRailway
{
    public sealed class ScenicProposal
    {
        public ScenicModel candidate;
        public string sourceSocketId,targetId,targetSocketId,reason;
        public MmPoint socketPoint;
        public string trackLabel;
        public double railEdgeClearanceMm;
        public bool trackEdgeSnapped;
        public MmPoint trackSide;
        public double trackGaugeMm;
        public double railOuterOffsetMm;
        internal LayoutSession crossingLayout;
        internal TrackModel[] crossingTracks;
        public bool Allowed=>reason==null;
        public string Description=>candidate.IsCrossing ? reason ?? "Level crossing aligned. Select it and press U to operate." :
            candidate.IsBufferStop || candidate.IsSignal ? reason ??
            (candidate.IsSignal ? "Signal snapped beside the track. F reverses it." : "Buffer stop aligned to the track.") :
            (trackEdgeSnapped?"Rail edge · "+trackLabel+" · "+railEdgeClearanceMm.ToString("0.###",CultureInfo.InvariantCulture)+" mm clearance":targetId==null?"Free placement":sourceSocketId+" → "+targetId.Substring(0,System.Math.Min(6,targetId.Length))+":"+targetSocketId)+" | yaw "+candidate.yawRadians.ToString("0.###",CultureInfo.InvariantCulture)+" rad | "+(reason??"Ready. Q/R rotates; Esc cancels.");
    }
}
