using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ModelRailway
{
    public static class LevelCrossing
    {
        public const double TrackSpacingMm = 67;
        const double MountToleranceMm = TrackFitting.GeometryToleranceMm;
        const double CaptureMm = 42;

        static bool Supports(TrackModel track,double length) =>
            !track.spec.IsPoint && !track.spec.IsCurve && track.GradeProfile == null &&
            track.spec.scaleId == "oo" && track.spec.LengthMm >= length;

        public static ScenicProposal PlanTrackPiece(ScenicModel request,LayoutSession session,bool disconnected=false)
        {
            var crossing=request.Copy();
            crossing.CrossingOwnsTracks=true;
            var definition=crossing.Definition;
            double offset=definition.crossingTracks==2 ? TrackSpacingMm/2 : 0;
            var spec=RailwayCatalogue.Track("s168");
            var tracks=new TrackModel[definition.crossingTracks];
            double yaw=request.yawRadians, elevation=0;
            var origin=request.Position-new MmPoint(offset,definition.lengthMm/2).Rotate(yaw);
            tracks[0]=new TrackModel(spec,origin,yaw){id=crossing.id+"-rail-1"};
            if(tracks.Length==2)
                tracks[1]=new TrackModel(spec,origin+new MmPoint(TrackSpacingMm,0).Rotate(yaw),yaw)
                    {id=crossing.id+"-rail-2"};

            if(!disconnected)
            {
                double nearest=double.PositiveInfinity;
                double snappedYaw=yaw;
                for(int i=0;i<tracks.Length;i++)
                {
                    var probe=new TrackModel(spec,tracks[i].origin,yaw);
                    if(!session.layout.SnapPose(probe,out double distance)||distance>=nearest)continue;
                    nearest=distance;
                    origin=probe.origin-new MmPoint(i*TrackSpacingMm,0).Rotate(probe.yawRadians);
                    elevation=probe.elevationMm;
                    snappedYaw=probe.yawRadians;
                }
                yaw=snappedYaw;
            }
            for(int i=0;i<tracks.Length;i++)
            {
                tracks[i].origin=origin+new MmPoint(i*TrackSpacingMm,0).Rotate(yaw);
                tracks[i].elevationMm=elevation;
                tracks[i].yawRadians=yaw;
            }
            crossing.RailMount=new TrackCursor(tracks[0],definition.lengthMm/2,1,0);
            crossing.CrossingCompanion=tracks.Length==2?tracks[1]:null;
            var proposal=new ScenicProposal{candidate=crossing,crossingTracks=tracks};
            if(session.scenics.Any(s=>s.id==crossing.id)||session.layout.tracks.Any(t=>tracks.Any(r=>r.id==t.id)))
            {proposal.reason="This crossing is already placed.";return proposal;}
            if(!ScenicSnapService.FitsBoard(crossing,session.layout))
            {proposal.reason="The crossing base extends beyond the board.";return proposal;}

            LayoutSession trial;
            try{trial=LayoutPersistence.Deserialize(LayoutPersistence.Serialize(session));}
            catch(InvalidDataException e){proposal.reason="Existing layout needs attention: "+e.Message;return proposal;}
            trial.layout.tracks.AddRange(tracks);
            trial.scenics.Add(crossing);
            foreach(var rail in tracks)
            {
                var assessed=PlacementValidation.ConnectInSnapshot(trial,rail,disconnected:disconnected);
                if(!assessed.Allowed){proposal.reason=assessed.message;return proposal;}
            }
            proposal.reason=MountFailure(crossing,trial.layout);
            if(proposal.Allowed&&trial.layout.tracks.Any(t=>Obstructs(crossing,t)))
                proposal.reason="Existing track overlaps the crossing base.";
            if(proposal.Allowed)proposal.crossingLayout=trial;
            return proposal;
        }

        public static bool CommitTrackPiece(ScenicModel request,LayoutSession session,bool disconnected,out ScenicProposal proposal)
        {
            proposal=PlanTrackPiece(request,session,disconnected);
            if(!proposal.Allowed)return false;
            PlacementValidation.ApplySnapshot(session,proposal.crossingLayout,proposal.crossingTracks);
            session.scenics.Add(proposal.candidate);
            return true;
        }

        internal static bool OwnsRail(LayoutSession session,TrackModel rail) =>
            session.scenics.Any(c=>c.CrossingOwnsTracks&&(c.RailMount?.track==rail||c.CrossingCompanion==rail));

        internal static bool RailConflicts(LayoutSession session,TrackModel rail) =>
            session.scenics.Any(c=>c.CrossingOwnsTracks&&Obstructs(c,rail));

        static bool Obstructs(ScenicModel crossing,TrackModel rail)
        {
            if(rail==crossing.RailMount?.track||rail==crossing.CrossingCompanion)return false;
            var centre=crossing.Position;
            double width=crossing.Definition.widthMm/2+15, length=crossing.Definition.lengthMm/2-MountToleranceMm;
            double reach=rail.spec.RouteCount==1?rail.RouteLength(0):Math.Max(rail.RouteLength(0),rail.RouteLength(1));
            if((rail.origin-centre).Length>reach+Math.Sqrt(width*width+length*length))return false;
            double yaw=crossing.YawRadians, height=crossing.BaseMm;
            foreach(var sample in TrackElevation.SampleTrack(rail))
            {
                if(Math.Abs(sample.yMm-height)>=TrackElevation.MinimumCrossingHeightMm)continue;
                var local=(sample.Ground-centre).Rotate(-yaw);
                if(Math.Abs(local.x)<width&&Math.Abs(local.z)<length)return true;
            }
            return false;
        }

        internal static void IncludeOwnedRails(LayoutSession session,HashSet<TrackModel> selection,ISet<string> selectedObjects=null)
        {
            foreach(var crossing in session.scenics.Where(s=>s.CrossingOwnsTracks))
            {
                var primary=crossing.RailMount.Value.track;
                var companion=crossing.CrossingCompanion;
                if(!selection.Contains(primary)&&!selection.Contains(companion)&&selectedObjects?.Contains(crossing.id)!=true)continue;
                selection.Add(primary);
                if(companion!=null)selection.Add(companion);
            }
        }

        public static ScenicProposal Propose(ScenicModel moving,LayoutSession session,TrackPoint3? aim)
        {
            var preview = moving.Copy();
            preview.RailMount = null;
            preview.CrossingCompanion = null;
            preview.baseMm = 0;
            var proposal = new ScenicProposal { candidate = preview };
            var pointer = preview.Position;
            double length = preview.Definition.lengthMm, half = length/2;
            bool doubleTrack = preview.Definition.crossingTracks == 2;
            double best = double.PositiveInfinity;
            TrackCursor? fallback = null;
            double fallbackDistance = double.PositiveInfinity;

            foreach(var track in session.layout.tracks)
            {
                if(!Supports(track,length))continue;
                var local = (pointer-track.origin).Rotate(-track.yawRadians);
                double z = Math.Clamp(local.z,0,track.spec.LengthMm);
                double dy = aim.HasValue ? aim.Value.yMm-track.elevationMm : 0;
                double distance = Math.Sqrt(local.x*local.x+(local.z-z)*(local.z-z)+dy*dy);
                if(distance>CaptureMm)continue;
                double station = Math.Clamp(z,half,track.spec.LengthMm-half);
                var mount = new TrackCursor(track,track.JointExtensionLength(0)+station,1,0);
                if(distance<fallbackDistance){fallback=mount;fallbackDistance=distance;}

                var companion = doubleTrack ? session.layout.tracks.FirstOrDefault(other=>ParallelAt(mount,other,length)) : null;
                if(doubleTrack&&companion==null||distance>=best)continue;
                best=distance;
                preview.RailMount=mount;
                preview.CrossingCompanion=companion;
            }
            preview.RailMount ??= fallback;
            proposal.reason=ScenicSnapService.Validate(proposal,session);
            return proposal;
        }

        static bool ParallelAt(TrackCursor mount,TrackModel other,double length)
        {
            if(other==mount.track||!Supports(other,length)||Math.Abs(other.elevationMm-mount.Position3D.yMm)>MountToleranceMm)return false;
            var local = (mount.Position-other.origin).Rotate(-other.yawRadians);
            double relative = mount.track.yawRadians-other.yawRadians;
            return Math.Abs(Math.Sin(relative))<=1e-8 &&
                Math.Abs(Math.Abs(local.x)-TrackSpacingMm)<=MountToleranceMm &&
                local.z>=length/2-MountToleranceMm && local.z<=other.spec.LengthMm-length/2+MountToleranceMm;
        }

        public static string MountFailure(ScenicModel crossing,LayoutModel layout)
        {
            double length = crossing.Definition.lengthMm;
            if(!(crossing.RailMount is TrackCursor at) || !layout.tracks.Contains(at.track) ||
                at.route!=0 || !Supports(at.track,length))
                return "Aim at a level straight with 168 mm of track.";
            double station = at.distanceMm-at.track.JointExtensionLength(0);
            if(!double.IsFinite(station) || station<length/2-MountToleranceMm || station>at.track.spec.LengthMm-length/2+MountToleranceMm)
                return "The crossing needs 168 mm of straight track.";
            if(crossing.CrossingOwnsTracks && (at.track.spec.LengthMm!=length ||
                Math.Abs(station-length/2)>MountToleranceMm ||
                crossing.CrossingCompanion is TrackModel second && (second.spec.LengthMm!=length ||
                    Math.Cos(second.yawRadians-at.track.yawRadians)<1-1e-12)))
                return "The crossing rails must keep their fixed positions in the base.";
            if(crossing.Definition.crossingTracks==2 &&
                (crossing.CrossingCompanion==null || !layout.tracks.Contains(crossing.CrossingCompanion) ||
                !ParallelAt(at,crossing.CrossingCompanion,length)))
                return "Double crossings need two level parallel straights on 67 mm centres.";
            return null;
        }

        internal static bool MountsFit(LayoutSession session) =>
            session.scenics.All(s=>!s.IsCrossing ||
                MountFailure(s,session.layout)==null&&ScenicSnapService.FitsBoard(s,session.layout)&&
                (!s.CrossingOwnsTracks||!session.layout.tracks.Any(t=>Obstructs(s,t))));
    }
}
