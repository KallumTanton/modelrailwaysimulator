using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    public static class ScenicSnapService
    {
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
