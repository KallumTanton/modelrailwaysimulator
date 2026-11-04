using System;
using System.Collections.Generic;
using System.Linq;
namespace ModelRailway
{
    public sealed class CouplerLink
    {
        public RollingStockModel a, b;
        public int endA, endB;
        public bool tension;
        public CouplerLink(RollingStockModel a, int endA, RollingStockModel b, int endB)
        { this.a=a; this.endA=endA; this.b=b; this.endB=endB; }
    }
    public sealed class UncouplingRampModel
    {
        public string id = Guid.NewGuid().ToString("N");
        public TrackCursor cursor;
        public double lengthMm = 40;
        public bool raised = true;
        public bool Fits(TrackCursor at) => at.track != null && !at.track.spec.IsCurve && at.distanceMm >= lengthMm/2 && at.distanceMm+lengthMm/2 <= at.track.spec.LengthMm;
        public bool Covers(TrackCursor at) => raised && RailPath.Distance(cursor,at,lengthMm/2,out _);
    }
    public sealed class CouplingSystem
    {
        public const double CaptureMm = 3;
        public static int Sign(int end) => end == 0 ? -1 : 1;
        public static List<RollingStockModel> Component(RollingStockModel seed, IEnumerable<CouplerLink> links)
        {
            var seen=new HashSet<RollingStockModel>{seed};var queue=new Queue<RollingStockModel>();queue.Enqueue(seed);
            while(queue.Count>0)
            {
                var item=queue.Dequeue();
                foreach(var link in links)
                {
                    var next=link.a==item?link.b:link.b==item?link.a:null;
                    if(next!=null&&seen.Add(next))queue.Enqueue(next);
                }
            }
            return seen.ToList();
        }
        public static bool Free(LayoutSession session, RollingStockModel stock, int end) => !session.couplings.Any(c=>c.a==stock&&c.endA==end||c.b==stock&&c.endB==end);
        public static bool Touching(RollingStockModel a,int ea,RollingStockModel b,int eb)
        {
            if(a==b||!a.placed||!b.placed||a.dragging||b.dragging||a.scaleId!=b.scaleId) return false;
            if(!a.Coupler(ea,out var ca)||!b.Coupler(eb,out var cb))return false;
            if(!RailPath.Distance(ca,cb,CaptureMm,out _))return false;
            return MmPoint.Dot(ca.Tangent*Sign(ea),cb.Tangent*Sign(eb)) < -0.98;
        }
        public static bool OnRamp(LayoutSession session,CouplerLink link) =>
            link.a.Coupler(link.endA,out var a)&&session.ramps.Any(r=>r.Covers(a)) ||
            link.b.Coupler(link.endB,out var b)&&session.ramps.Any(r=>r.Covers(b));
        public static bool TryCouple(LayoutSession session,RollingStockModel a,int ea,RollingStockModel b,int eb)
        {
            if(!Free(session,a,ea)||!Free(session,b,eb)||!Touching(a,ea,b,eb)||Component(a,session.couplings).Contains(b))return false;
            var link=new CouplerLink(a,ea,b,eb);
            if(OnRamp(session,link))return false;
            if(!a.cursor.Offset(Sign(ea)*(a.CouplingSpanMm+b.CouplingSpanMm)/2,out var expected))return false;
            expected.forward*=ea==eb?-1:1;if(!b.CanOccupy(expected))return false;
            session.couplings.Add(link);return true;
        }
        public static bool Overlaps(LayoutSession session,RollingStockModel moving,TrackCursor at)
        {
            foreach(var other in session.Stock)
            {
                if(other==moving||!other.placed||other.dragging)continue;
                double clearance=(moving.CouplingSpanMm+other.CouplingSpanMm)/2;
                if(RailPath.Distance(at,other.cursor,clearance-CaptureMm,out _))return true;
            }
            return false;
        }
        public static void RemoveStock(LayoutSession session,RollingStockModel stock)
        {
            session.couplings.RemoveAll(c=>c.a==stock||c.b==stock);
            if(stock is LocomotiveModel loco)session.locomotives.Remove(loco);
            if(stock is WagonModel wagon)session.wagons.Remove(wagon);
        }
        public void Tick(LayoutSession session,double dt)
        {
            if(dt<=0)return;
            int steps=Math.Max(1,(int)Math.Ceiling(dt/0.01));double step=dt/steps;
            for(int n=0;n<steps;n++) Step(session,step);
        }
        void Step(LayoutSession session,double dt)
        {
            var stock=session.Stock.Where(s=>s.placed&&!s.dragging).ToArray();
            var contacts=new List<CouplerLink>();
            // Hooks cannot lift under tension. Stopping removes drawbar load; pushing also slackens them.
            var releases=session.couplings.Where(c=>OnRamp(session,c)&&(!c.tension||Math.Abs(c.a.speedMmPerSecond)<0.5||Component(c.a,session.couplings).Where(s=>s.Powered).All(s=>Math.Abs(Command(s))<1e-9))).ToArray();
            foreach(var link in releases)session.couplings.Remove(link);
            for(int i=0;i<stock.Length;i++)for(int j=i+1;j<stock.Length;j++)for(int ea=0;ea<2;ea++)for(int eb=0;eb<2;eb++)
            {
                var a=stock[i];var b=stock[j];
                if(!Free(session,a,ea)||!Free(session,b,eb)||!Touching(a,ea,b,eb))continue;
                var link=new CouplerLink(a,ea,b,eb);
                if(OnRamp(session,link))
                {
                    // Buffers still transmit compression while the hooks are raised; pulling away separates them.
                    double closing=Intent(session,a)*Sign(ea)+Intent(session,b)*Sign(eb);
                    if(closing>1e-9&&!Component(a,session.couplings.Concat(contacts)).Contains(b)) contacts.Add(link);
                }
                else TryCouple(session,a,ea,b,eb);
            }
            var allLinks=session.couplings.Concat(contacts).ToArray();var done=new HashSet<RollingStockModel>();
            foreach(var item in stock)
            {
                if(done.Contains(item))continue;
                var group=Component(item,allLinks);foreach(var member in group)done.Add(member);
                var leader=group.FirstOrDefault(s=>s.Powered)??item;
                var offsets=new Dictionary<RollingStockModel,(double offset,int facing)>{{leader,(0,1)}};
                var queue=new Queue<RollingStockModel>();queue.Enqueue(leader);
                while(queue.Count>0)
                {
                    var parent=queue.Dequeue();var info=offsets[parent];
                    foreach(var link in allLinks)
                    {
                        bool a=link.a==parent;var child=a?link.b:link.b==parent?link.a:null;
                        if(child==null||offsets.ContainsKey(child))continue;
                        int e=a?link.endA:link.endB, ce=a?link.endB:link.endA;
                        double offset=info.offset+info.facing*Sign(e)*(parent.CouplingSpanMm+child.CouplingSpanMm)/2;
                        offsets[child]=(offset,info.facing*(e==ce?-1:1));queue.Enqueue(child);
                    }
                }
                double target=Command(leader);
                if(group.Where(s=>s.Powered).Any(s=>Math.Abs(Command(s))<1e-9||Command(s)*offsets[s].facing*target<0))target=0;
                double speed=Math.Abs(target)<1e-9?0:leader.speedMmPerSecond+Math.Clamp(target-leader.speedMmPerSecond,-leader.accelerationMmPerSecond2*dt,leader.accelerationMmPerSecond2*dt);
                double delta=speed*dt;
                bool Plan(double fraction,out Dictionary<RollingStockModel,TrackCursor> result)
                {
                    result=new Dictionary<RollingStockModel,TrackCursor>();
                    if(!leader.cursor.Offset(delta*fraction,out var root))return false;
                    foreach(var pair in offsets)
                    {
                        if(!root.Offset(pair.Value.offset,out var cursor))return false;
                        cursor.forward*=pair.Value.facing;
                        if(!pair.Key.CanOccupy(cursor))return false;
                        result[pair.Key]=cursor;
                    }
                    return true;
                }
                if(!Plan(1,out var positions))
                {
                    double lo=0,hi=1;
                    for(int i=0;i<36;i++){double mid=(lo+hi)/2;if(Plan(mid,out _))lo=mid;else hi=mid;}
                    if(!Plan(lo,out positions))positions.Clear();speed=0;
                }
                foreach(var pair in positions){pair.Key.cursor=pair.Value;pair.Key.speedMmPerSecond=speed*offsets[pair.Key].facing;pair.Key.CanOccupy(pair.Value,pair.Key.axles);}
                foreach(var link in session.couplings.Where(c=>offsets.ContainsKey(c.a)))
                {
                    double midpoint=offsets[link.a].offset+offsets[link.a].facing*Sign(link.endA)*link.a.CouplingSpanMm/2;
                    link.tension=Math.Abs(speed)>0.5&&speed*midpoint<0;
                }
            }
        }
        static double Command(RollingStockModel stock) => stock.Powered&&stock.placed?stock.cursor.track.drive*stock.cursor.forward*stock.maxSpeedMmPerSecond:0;
        static double Intent(LayoutSession session,RollingStockModel stock)
        {
            var facing=new Dictionary<RollingStockModel,int>{{stock,1}};var queue=new Queue<RollingStockModel>();queue.Enqueue(stock);
            while(queue.Count>0)
            {
                var parent=queue.Dequeue();if(parent.Powered)return Command(parent)*facing[parent];
                foreach(var link in session.couplings)
                {
                    var next=link.a==parent?link.b:link.b==parent?link.a:null;if(next==null||facing.ContainsKey(next))continue;
                    facing[next]=facing[parent]*(link.endA==link.endB?-1:1);queue.Enqueue(next);
                }
            }
            return 0;
        }
    }
}
