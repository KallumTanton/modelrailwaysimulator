using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace ModelRailway.Editor
{
    public static class ScenicPlanningVerification
    {
        static int checks;
        static void Check(bool condition,string message){checks++;if(!condition)throw new Exception(message);}
        [MenuItem("Railway/Verify scenic editing")]
        public static void RunMenu()=>Debug.Log(RunAll());
        static void VerifyRailwayAccessories()
        {
            var session = new LayoutSession();
            var track = new TrackModel(RailwayCatalogue.Track("s168"), default) { elevationMm = 25 };
            session.layout.tracks.Add(track);
            var buffer = new ScenicModel(ScenicCatalogue.BufferStop.id, new MmPoint(2,170));
            var placement = ScenicSnapService.Propose(buffer, session);
            Check(placement.Allowed && ScenicSnapService.Commit(placement,session), "buffer snaps to the exact endpoint");
            buffer = session.scenics[0];
            Check(buffer.RailMount?.distanceMm == track.RouteLength(0) && buffer.BaseMm == 25 && buffer.Position.Equals(track.End(1).Position),
                "buffer inherits the track endpoint pose");
            Check(session.layout.CanConnectEnd(track,1), "buffer does not change track topology");
            Check(!ScenicSnapService.Propose(new ScenicModel(buffer.definitionId,buffer.Position),session).Allowed,
                "a second buffer cannot occupy that end");
            var candidate = new TrackModel(track.spec, buffer.Position) { elevationMm = 25 };
            Check(PlacementValidation.Evaluate(session,candidate,new EndpointReference(track.id,1)).Allowed,
                "construction still attaches at a buffered endpoint");
            var curve = new TrackModel(RailwayCatalogue.Track("r2-45"),new MmPoint(-400,0));
            session.layout.tracks.Add(curve);
            var mid = curve.Point(90);
            var interior = ScenicSnapService.Propose(new ScenicModel(buffer.definitionId,mid),session);
            Check(interior.Allowed && interior.candidate.RailMount?.track == curve &&
                Math.Abs(interior.candidate.RailMount.Value.distanceMm-90) < 1e-5,"buffer snaps partway along a curve");
            track.origin = new MmPoint(40,-20);
            track.yawRadians = .25;
            Check(buffer.Position.Equals(track.End(1).Position) && Math.Abs(buffer.YawRadians-.25)<1e-10, "buffer follows track motion");
            var semaphore = new ScenicModel("signal-semaphore",new MmPoint(80,120));
            var aimed = track.Point(85);
            var right = new MmPoint(Math.Cos(track.yawRadians),-Math.Sin(track.yawRadians));
            var lightProposal = ScenicSnapService.Propose(new ScenicModel("signal-light",aimed+right*40),session);
            var opposite = ScenicSnapService.Propose(new ScenicModel("signal-light",aimed-right*40),session);
            Check(lightProposal.Allowed && opposite.Allowed && lightProposal.candidate.SignalSide == 1 &&
                opposite.candidate.SignalSide == -1,"signal snaps on the cursor side");
            Check(!ScenicSnapService.Propose(new ScenicModel("signal-light",new MmPoint(750,400)),session).Allowed,
                "unsnapped signal is rejected");
            var neighbor = new TrackModel(track.spec,track.origin+right*64,track.yawRadians) {elevationMm=25};
            session.layout.tracks.Add(neighbor);
            Check(!ScenicSnapService.Propose(new ScenicModel("signal-light",aimed+right*28),session).Allowed,
                "signal placement protects the adjacent running path");
            session.layout.tracks.Remove(neighbor);
            var light = lightProposal.candidate;
            session.scenics.Add(semaphore); session.scenics.Add(light);
            semaphore.CycleSignal();
            Check(semaphore.AspectLabel=="Clear","semaphore raises its arm");
            semaphore.CycleSignal();
            Check(semaphore.AspectLabel=="Stop","semaphore returns to stop");
            light.CycleSignal();
            Check(light.AspectLabel=="Caution","light advances to caution");
            light.CycleSignal();
            Check(light.AspectLabel=="Clear","light advances to clear");
            string saved=LayoutPersistence.Serialize(session);
            var loaded=LayoutPersistence.Deserialize(saved);
            Check(LayoutPersistence.Serialize(loaded)==saved && loaded.scenics[0].RailMount?.track==loaded.layout.tracks[0] &&
                loaded.scenics[2].SignalAspect==2 && loaded.scenics[2].RailMount.HasValue,"rail mounts and signal states round trip");
            loaded.scenics[2].CycleSignal();
            Check(loaded.scenics[2].SignalAspect==0,"light wraps to stop");
            loaded.scenics.RemoveAt(0);
            Check(loaded.layout.CanConnectEnd(loaded.layout.tracks[0],1),"removing a buffer frees its endpoint");
        }
        public static string RunAll()
        {
            checks=0;var s=new LayoutSession();s.layout.widthMm=300;s.layout.depthMm=600;
            VerifyRailwayAccessories();
            var a=new ScenicModel("platform-straight",new MmPoint(100,0));
            Check(ScenicSnapService.FitsBoard(a,s.layout),"Rotated rectangle must not use a bounding circle");
            a.yawRadians=Math.PI/2;Check(!ScenicSnapService.FitsBoard(a,s.layout),"Rotated footprint must fit board");
            a.yawRadians=0;a.xMm=0;s.layout.widthMm=1800;s.layout.depthMm=1200;
            var straight=new TrackModel(RailwayCatalogue.Track("s168"),new MmPoint(0,0));s.layout.tracks.Add(straight);
            var cursor=new MmPoint(50,80);var snapped=ScenicSnapService.ProposeTrackEdge(new ScenicModel("platform-straight"),s,cursor);
            Check(snapped.Allowed&&snapped.trackEdgeSnapped,"Shift track-edge proposal is accepted");
            Near(snapped.candidate.yawRadians,0,1e-10,"Straight track alignment keeps its analytic tangent");
            Near(snapped.candidate.xMm,74.45,1e-7,"Platform edge includes modeled rail outer width and clearance");
            Near(snapped.candidate.zMm,80,1e-6,"Cursor position follows the nearest point along the straight");
            var fittedEdge=snapped.candidate.Position.x-snapped.trackSide.x*snapped.candidate.Definition.widthMm/2;
            var railEdge=snapped.socketPoint.x+snapped.trackSide.x*(snapped.trackGaugeMm/2+snapped.railOuterOffsetMm);
            Near(Math.Abs(fittedEdge-railEdge),ScenicSnapService.DefaultTrackClearanceMm,1e-7,"Displayed gap equals configured rail-edge clearance");
            Check(!s.scenics.Any(o=>o.id==snapped.candidate.id),"Track-edge preview does not mutate the session");
            var tooClose=ScenicSnapService.Propose(new ScenicModel("platform-straight",new MmPoint(60,80)),s);
            Check(!tooClose.Allowed&&tooClose.reason.Contains("rail-edge clearance"),"Free platform placement rejects insufficient rail clearance");
            var clear=ScenicSnapService.Propose(new ScenicModel("platform-straight",new MmPoint(74.45,80)),s);
            Check(clear.Allowed,"Free platform placement accepts the minimum rail clearance");
            s.layout.tracks.Clear();var curve=new TrackModel(RailwayCatalogue.Track("r2-45"),new MmPoint(120,-60),0.37);s.layout.tracks.Add(curve);
            double along=curve.RouteLength(0)*0.61;var curvePoint=curve.Point(along,0);var curveTangent=curve.LocalTangent(along,0).Rotate(curve.yawRadians);
            var curveNormal=new MmPoint(curveTangent.z,-curveTangent.x);var curveCursor=curvePoint+curveNormal*140;
            var curved=ScenicSnapService.ProposeTrackEdge(new ScenicModel("platform-straight"),s,curveCursor);
            Check(curved.trackEdgeSnapped&&curved.trackLabel.Contains(curve.spec.label),"Curved route is selected from the cursor");
            Check(!curved.Allowed&&curved.reason.Contains("rail-edge clearance"),"Long platform is rejected when its footprint crowds the tight curve");
            Near((curved.candidate.Position-(curvePoint+curveNormal*(curved.trackGaugeMm/2+curved.railOuterOffsetMm+ScenicSnapService.DefaultTrackClearanceMm+40))).Length,0,1e-5,"Curved track offset follows analytic normal");
            Near(Math.Abs(Math.Atan2(Math.Sin(curved.candidate.yawRadians-Math.Atan2(curveTangent.x,curveTangent.z)),Math.Cos(curved.candidate.yawRadians-Math.Atan2(curveTangent.x,curveTangent.z)))),0,1e-7,"Scenic yaw follows the curved route tangent");
            s.layout.tracks.Clear();s.scenics.Add(a);
            var b=new ScenicModel("platform-straight",new MmPoint(0,300));s.scenics.Add(b);
            Check(!ScenicSnapService.PlatformOverlap(a,b),"Touching platform ends are allowed");
            b.zMm=299;Check(ScenicSnapService.PlatformOverlap(a,b),"Overlapping platform ends are rejected");b.zMm=300;
            foreach(var socket in a.Definition.Sockets)if(socket.position.z>0)Check(ScenicSnapService.Occupied(a,socket,s.scenics,null),"Joined socket is occupied");
            Check(!ScenicSnapService.PlatformOverlap(a,new ScenicModel("person-standing")),"Intentional non-platform overlap is allowed");
            s.layout.widthMm=1800;s.layout.depthMm=1200;
            var track=new TrackModel(RailwayCatalogue.Track("s168"),new MmPoint(100,100));s.layout.tracks.Add(track);
            var anchor=new MeasurementAnchor{trackId=track.id,distanceMm=20,point=new MmPoint(-99,-99)};
            track.origin=new MmPoint(200,100);var last=anchor.Resolve(s.layout);anchor.Detach(s.layout);s.layout.tracks.Remove(track);
            Check(anchor.trackId==null&&(anchor.Resolve(s.layout)-last).Length==0,"Deleted anchor retains latest analytic position");
            var json=LayoutPersistence.Serialize(s);Check(LayoutPersistence.Serialize(LayoutPersistence.Deserialize(json))==json,"Scenic round trip");
            var request=new ScenicModel("platform-straight",new MmPoint(0,299));var before=LayoutPersistence.Serialize(s);
            var proposal=ScenicSnapService.Propose(request,s);Check(!proposal.Allowed&&proposal.reason.Contains("occupied"),"Occupied socket proposal explains rejection");
            Check(!ScenicSnapService.Commit(proposal,s)&&before==LayoutPersistence.Serialize(s),"Rejected proposal cannot mutate session");
            request.zMm=-299;proposal=ScenicSnapService.Propose(request,s);Check(proposal.Allowed&&proposal.sourceSocketId!=null,"Free socket proposal");
            Check(before==LayoutPersistence.Serialize(s),"Preview leaves session untouched");
            a.xMm=10;Check(!ScenicSnapService.Commit(proposal,s),"Stale target pose rejected");a.xMm=0;
            Check(ScenicSnapService.Commit(proposal,s),"Valid proposal commits");
            var ramp=new ScenicModel("platform-ramp",new MmPoint(0,-525));Check(ramp.Definition.Sockets.Count()==1&&ramp.Definition.Sockets.Single().id=="high-end","Ramp only connects at high end");
            var rp=ScenicSnapService.Propose(ramp,s);Check(rp.Allowed&&ScenicSnapService.Commit(rp,s),"Asymmetric ramp joins station");
            var person=ScenicSnapService.Propose(new ScenicModel("person-standing"),s);Check(person.Allowed&&person.candidate.baseMm==14,"Intentional platform support");
            Check(person.candidate.Definition.heightMm==23,"Model-scale figure height");
            json=LayoutPersistence.Serialize(s);Check(LayoutPersistence.Serialize(LayoutPersistence.Deserialize(json))==json,"Authored sockets and geometry round trip");
            var legacy=LayoutPersistence.Deserialize(json.Replace("\"version\":16","\"version\":7"));Check(legacy.scenics[0].Definition.heightMm==45,"Legacy dimensions preserved");
            Check(LayoutPersistence.Deserialize(LayoutPersistence.Serialize(legacy)).scenics[0].Definition.heightMm==45,"Legacy dimensions survive upgrade");
            return "PASS: "+checks+" scenic assertions: scenic footprint, platform overlap, occupied sockets, intentional overlap, anchor detach and persistence regressions";
        }
        static void Near(double actual,double expected,double tolerance,string message)=>Check(Math.Abs(actual-expected)<=tolerance,message+": "+actual+" / "+expected);
        // Run in a disposable Play session. Focus is checked on the next frame.
        public static string PrepareLiveEditing()
        {
            var sim=UnityEngine.Object.FindAnyObjectByType<RailwaySimulator>();
            sim.Session.scenics.Add(new ScenicModel("platform-straight",new MmPoint(700,0)));
            double width=sim.Layout.widthMm;sim.ResizeBoard(1000,sim.Layout.depthMm);Check(sim.Layout.widthMm==width,"Resize includes scenery");
            LayoutPersistence.Deserialize(LayoutPersistence.Serialize(sim.Session));
            for(int i=0;i<30;i++)sim.Layout.measurements.Add(new MeasurementAnnotation{label="Long list "+i,a=new MeasurementAnchor(),b=new MeasurementAnchor{point=new MmPoint(123,321)}});
            var hud=sim.GetComponent<RailwayHud>();hud.ShowTab("Planning");hud.RefreshPlanning();Canvas.ForceUpdateCanvases();
            var content=hud.GetComponentsInChildren<RectTransform>().First(r=>r.name=="Review content");Check(content.rect.height>1000&&content.rect.width>250,"Long list sizing");
            var field=hud.GetComponentsInChildren<TMPro.TMP_InputField>().First(f=>f.name.StartsWith("Edit "));field.Select();field.ActivateInputField();return "PASS: resize/reload/list; text focus queued";
        }
        public static string CheckLiveFocus(){Check(UnityEngine.Object.FindAnyObjectByType<RailwayHud>().InputFocused,"Dynamic text field focus");return "PASS: dynamic text focus";}
    }
}

