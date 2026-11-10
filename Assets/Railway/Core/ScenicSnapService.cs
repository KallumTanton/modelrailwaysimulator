using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ModelRailway
{
    public static class ScenicSnapService
    {
        public const double DefaultTrackClearanceMm = 25;
        // TrackView centres the 1.2 mm rail head 0.6 mm beyond half the rail gauge.
        public const double RailOuterOffsetBeyondGaugeMm = 1.2;

        public static ScenicProposal ProposeTrackEdge(ScenicModel moving, LayoutSession session, MmPoint cursor)
        {
            var proposal = new ScenicProposal { candidate = moving?.Copy() };
            if (proposal.candidate?.Definition == null || session == null || session.layout.tracks.Count == 0)
            { proposal.reason = "No track is available for rail-edge snapping."; return proposal; }

            double bestDistanceSquared = double.PositiveInfinity;
            int bestRoute = 0;
            TrackModel bestTrack = null;
            MmPoint bestPoint = default;
            MmPoint bestTangent = default;
            foreach (var track in session.layout.tracks)
            for (int route = 0; route < track.spec.RouteCount; route++)
            {
                double length = track.RouteLength(route);
                if (length <= 0) continue;
                double step = 25;
                int samples = Math.Max(1, (int)Math.Ceiling(length / step));
                double sampleStep = length / samples;
                int nearestIndex = 0;
                double nearestSquared = double.PositiveInfinity;
                for (int i = 0; i <= samples; i++)
                {
                    var point = track.Point(sampleStep * i, route);
                    double dx = point.x - cursor.x, dz = point.z - cursor.z;
                    double distanceSquared = dx * dx + dz * dz;
                    if (distanceSquared < nearestSquared) { nearestSquared = distanceSquared; nearestIndex = i; }
                }

                // Refine the closest sampled interval in double precision. Route curves are
                // smooth, and 25 mm samples keep the global search stable across turnout paths.
                double low = Math.Max(0, sampleStep * (nearestIndex - 1));
                double high = Math.Min(length, sampleStep * (nearestIndex + 1));
                const double ratio = 0.6180339887498948482;
                double left = high - (high - low) * ratio;
                double right = low + (high - low) * ratio;
                double leftValue = DistanceSquared(track.Point(left, route), cursor);
                double rightValue = DistanceSquared(track.Point(right, route), cursor);
                for (int iteration = 0; iteration < 40; iteration++)
                {
                    if (leftValue <= rightValue)
                    {
                        high = right; right = left; rightValue = leftValue;
                        left = high - (high - low) * ratio;
                        leftValue = DistanceSquared(track.Point(left, route), cursor);
                    }
                    else
                    {
                        low = left; left = right; leftValue = rightValue;
                        right = low + (high - low) * ratio;
                        rightValue = DistanceSquared(track.Point(right, route), cursor);
                    }
                }
                double along = (low + high) / 2;
                var candidatePoint = track.Point(along, route);
                double candidateSquared = DistanceSquared(candidatePoint, cursor);
                if (candidateSquared >= bestDistanceSquared) continue;
                bestDistanceSquared = candidateSquared;
                bestRoute = route;
                bestTrack = track;
                bestPoint = candidatePoint;
                bestTangent = track.LocalTangent(along, route).Rotate(track.yawRadians);
            }

            if (bestTrack == null) { proposal.reason = "No track route could be evaluated."; return proposal; }
            var normal = new MmPoint(bestTangent.z, -bestTangent.x);
            double side = MmPoint.Dot(cursor - bestPoint, normal) < 0 ? -1 : 1;
            double yaw = Math.Atan2(bestTangent.x, bestTangent.z);
            double gaugeMm = RailwayCatalogue.Scale(bestTrack.spec.scaleId).gaugeMm;
            double offset = gaugeMm / 2 + RailOuterOffsetBeyondGaugeMm
                + DefaultTrackClearanceMm + proposal.candidate.Definition.widthMm / 2;
            var origin = bestPoint + normal * (side * offset);
            proposal.candidate.xMm = origin.x;
            proposal.candidate.zMm = origin.z;
            proposal.candidate.yawRadians = yaw;
            proposal.trackEdgeSnapped = true;
            proposal.trackLabel = bestTrack.spec.label + " / route " + bestRoute;
            proposal.railEdgeClearanceMm = DefaultTrackClearanceMm;
            proposal.trackSide = normal * side;
            proposal.trackGaugeMm = gaugeMm;
            proposal.railOuterOffsetMm = RailOuterOffsetBeyondGaugeMm;
            proposal.socketPoint = bestPoint;
            proposal.reason = Validate(proposal, session);
            return proposal;
        }

        static double DistanceSquared(MmPoint a, MmPoint b)
        {
            double x = a.x - b.x, z = a.z - b.z;
            return x * x + z * z;
        }

        static double FootprintDistanceSquared(ScenicModel scenic, MmPoint point)
        {
            var local = (point - scenic.Position).Rotate(-scenic.yawRadians);
            double dx = Math.Max(0, Math.Abs(local.x) - scenic.Definition.widthMm / 2);
            double dz = Math.Max(0, Math.Abs(local.z) - scenic.Definition.lengthMm / 2);
            return dx * dx + dz * dz;
        }

        static string TrackClearanceFailure(ScenicModel scenic, LayoutSession session)
        {
            if (scenic.Definition.visualKind != "platform" && scenic.Definition.visualKind != "platform-ramp") return null;
            foreach (var track in session.layout.tracks)
            {
                double requiredCentrelineGap = RailwayCatalogue.Scale(track.spec.scaleId).gaugeMm / 2
                    + RailOuterOffsetBeyondGaugeMm + DefaultTrackClearanceMm;
                for (int route = 0; route < track.spec.RouteCount; route++)
                {
                    double length = track.RouteLength(route);
                    if (length <= 0) continue;
                    int samples = Math.Max(1, (int)Math.Ceiling(length / 5));
                    double step = length / samples;
                    int nearestIndex = 0;
                    double nearestSquared = double.PositiveInfinity;
                    for (int i = 0; i <= samples; i++)
                    {
                        double distanceSquared = FootprintDistanceSquared(scenic, track.Point(step * i, route));
                        if (distanceSquared < nearestSquared) { nearestSquared = distanceSquared; nearestIndex = i; }
                    }

                    // Refine near-threshold samples so the 5 mm scan does not turn into an
                    // overly conservative clearance rule. The objective is distance to the
                    // rotated footprint, evaluated entirely in authored double coordinates.
                    double nearestGap = Math.Sqrt(nearestSquared);
                    if (nearestGap > requiredCentrelineGap + step / 2) continue;
                    double low = Math.Max(0, step * (nearestIndex - 1));
                    double high = Math.Min(length, step * (nearestIndex + 1));
                    const double ratio = 0.6180339887498948482;
                    double left = high - (high - low) * ratio;
                    double right = low + (high - low) * ratio;
                    double leftValue = FootprintDistanceSquared(scenic, track.Point(left, route));
                    double rightValue = FootprintDistanceSquared(scenic, track.Point(right, route));
                    for (int iteration = 0; iteration < 40; iteration++)
                    {
                        if (leftValue <= rightValue)
                        {
                            high = right; right = left; rightValue = leftValue;
                            left = high - (high - low) * ratio;
                            leftValue = FootprintDistanceSquared(scenic, track.Point(left, route));
                        }
                        else
                        {
                            low = left; left = right; leftValue = rightValue;
                            right = low + (high - low) * ratio;
                            rightValue = FootprintDistanceSquared(scenic, track.Point(right, route));
                        }
                    }
                    double gap = Math.Sqrt(Math.Min(nearestSquared, Math.Min(leftValue, rightValue)));
                    if (gap + 1e-6 < requiredCentrelineGap)
                        return "Platform needs at least " + DefaultTrackClearanceMm.ToString("0.###", CultureInfo.InvariantCulture)
                            + " mm rail-edge clearance from " + track.spec.label + ".";
                }
            }
            return null;
        }

        public static ScenicProposal Propose(ScenicModel moving, LayoutSession session, double toleranceMm=80)
        {
            var p=new ScenicProposal { candidate=moving.Copy() };
            double best=toleranceMm,bestAngle=double.PositiveInfinity;
            foreach(var other in session.scenics.Where(o=>o.id!=moving.id))
            foreach(var source in moving.Definition.Sockets)
            foreach(var target in other.Definition.Sockets)
            {
                if(!source.Compatible(target))continue;
                double yaw=other.yawRadians+target.outwardRadians+Math.PI-source.outwardRadians;
                var socketPoint=other.Position+target.position.Rotate(other.yawRadians);
                var origin=socketPoint-source.position.Rotate(yaw);
                double distance=(origin-moving.Position).Length;
                double angle=Math.Abs(Math.Atan2(Math.Sin(yaw-moving.yawRadians),Math.Cos(yaw-moving.yawRadians)));
                if(distance>best||Math.Abs(distance-best)<1e-9&&angle>=bestAngle)continue;
                best=distance;bestAngle=angle;p.sourceSocketId=source.id;p.targetSocketId=target.id;p.targetId=other.id;
                p.candidate.xMm=origin.x;p.candidate.zMm=origin.z;p.candidate.yawRadians=yaw;p.candidate.baseMm=other.baseMm;p.socketPoint=socketPoint;
            }
            if(p.targetId==null) {
                p.candidate.baseMm=0;
                if(p.candidate.Definition.socketType==null)
                    foreach(var platform in session.scenics.Where(o=>o.id!=moving.id&&o.Definition.visualKind=="platform"))
                    {
                        var local=(moving.Position-platform.Position).Rotate(-platform.yawRadians);
                        if(Math.Abs(local.x)<=platform.Definition.widthMm/2&&Math.Abs(local.z)<=platform.Definition.lengthMm/2)
                            p.candidate.baseMm=Math.Max(p.candidate.baseMm,platform.baseMm+platform.Definition.heightMm);
                    }
            }
            p.reason=Validate(p,session);return p;
        }
        public static string Validate(ScenicProposal p,LayoutSession session)
        {
            if(p==null)return "Move the object onto the board first.";
            if(!FitsBoard(p.candidate,session.layout))return "Footprint extends beyond the board.";
            if(p.targetId!=null) {
                var owner=session.scenics.Find(o=>o.id==p.targetId);
                var target=owner?.Definition.Sockets.FirstOrDefault(s=>s.id==p.targetSocketId);
                var source=p.candidate.Definition.Sockets.FirstOrDefault(s=>s.id==p.sourceSocketId);
                if(target==null||source==null||!source.Compatible(target))return "Socket pair is no longer compatible.";
                var a=p.candidate.Position+source.position.Rotate(p.candidate.yawRadians);
                var b=owner.Position+target.position.Rotate(owner.yawRadians);
                double angle=p.candidate.yawRadians+source.outwardRadians-owner.yawRadians-target.outwardRadians;
                if((a-b).Length>1e-6||Math.Abs(Math.Cos(angle)+1)>1e-9||p.candidate.baseMm!=owner.baseMm)return "Socket pose changed; preview again.";
                if(Occupied(owner,target,session.scenics,p.candidate))return "Target socket is occupied.";
            }
            if(session.scenics.Any(o=>PlatformOverlap(p.candidate,o)))return "Platform footprints overlap.";
            var clearanceFailure=TrackClearanceFailure(p.candidate,session);if(clearanceFailure!=null)return clearanceFailure;
            return null;
        }
        public static bool Commit(ScenicProposal p,LayoutSession session)
        {
            if(p==null)return false;p.reason=Validate(p,session);if(p.reason!=null)return false;
            var existing=session.scenics.Find(o=>o.id==p.candidate.id);
            if(existing==null)session.scenics.Add(p.candidate.Copy());
            else {existing.xMm=p.candidate.xMm;existing.zMm=p.candidate.zMm;existing.yawRadians=p.candidate.yawRadians;existing.baseMm=p.candidate.baseMm;}
            return true;
        }
        public static bool Snap(ScenicModel moving,IEnumerable<ScenicModel> placed,double toleranceMm=80)
        {
            var session=new LayoutSession();session.scenics=placed.ToList();session.layout.widthMm=4500;session.layout.depthMm=5500;
            var p=Propose(moving,session,toleranceMm);if(!p.Allowed||p.targetId==null)return false;
            moving.xMm=p.candidate.xMm;moving.zMm=p.candidate.zMm;moving.yawRadians=p.candidate.yawRadians;return true;
        }
        public static bool FitsBoard(ScenicModel model, LayoutModel layout)
        {
            var d=model.Definition;
            if(d==null||!double.IsFinite(model.xMm)||!double.IsFinite(model.zMm)||!double.IsFinite(model.yawRadians)||!double.IsFinite(model.baseMm)||model.baseMm<0||model.baseMm>3000)return false;
            double c=Math.Abs(Math.Cos(model.yawRadians)),s=Math.Abs(Math.Sin(model.yawRadians));
            return Math.Abs(model.xMm)+(d.widthMm*c+d.lengthMm*s)/2<=layout.widthMm/2 && Math.Abs(model.zMm)+(d.widthMm*s+d.lengthMm*c)/2<=layout.depthMm/2;
        }
        public static bool Occupied(ScenicModel owner,ScenicSocket socket,IEnumerable<ScenicModel> placed,ScenicModel ignored)
        {
            var p=owner.Position+socket.position.Rotate(owner.yawRadians);
            return placed.Any(o=>o.id!=owner.id&&(ignored==null||o.id!=ignored.id)&&o.baseMm==owner.baseMm&&o.Definition.Sockets.Any(s=>s.Compatible(socket)&&(o.Position+s.position.Rotate(o.yawRadians)-p).Length<1e-6));
        }
        public static bool PlatformOverlap(ScenicModel a,ScenicModel b)
        {
            if(a==b||a.id==b.id||a.Definition.socketType==null||b.Definition.socketType==null)return false;
            foreach(var axis in new[]{new MmPoint(1,0).Rotate(a.yawRadians),new MmPoint(0,1).Rotate(a.yawRadians),new MmPoint(1,0).Rotate(b.yawRadians),new MmPoint(0,1).Rotate(b.yawRadians)})
            {
                double Radius(ScenicModel m)=>Math.Abs(MmPoint.Dot(axis,new MmPoint(1,0).Rotate(m.yawRadians)))*m.Definition.widthMm/2+Math.Abs(MmPoint.Dot(axis,new MmPoint(0,1).Rotate(m.yawRadians)))*m.Definition.lengthMm/2;
                if(Math.Abs(MmPoint.Dot(b.Position-a.Position,axis))>=Radius(a)+Radius(b)-1e-7)return false;
            }
            return true;
        }
        public static bool Valid(ScenicModel m,LayoutSession session)=>FitsBoard(m,session.layout)&&!session.scenics.Any(o=>PlatformOverlap(m,o));
    }
}
