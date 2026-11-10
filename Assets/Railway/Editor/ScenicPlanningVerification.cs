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
        public static string RunAll()
        {
            checks=0;var s=new LayoutSession();s.layout.widthMm=300;s.layout.depthMm=600;
            var a=new ScenicModel("platform-straight",new MmPoint(100,0));
            Check(ScenicSnapService.FitsBoard(a,s.layout),"Rotated rectangle must not use a bounding circle");
            a.yawRadians=Math.PI/2;Check(!ScenicSnapService.FitsBoard(a,s.layout),"Rotated footprint must fit board");
            a.yawRadians=0;a.xMm=0;s.scenics.Add(a);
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
            var legacy=LayoutPersistence.Deserialize(json.Replace("\"version\":8","\"version\":7"));Check(legacy.scenics[0].Definition.heightMm==45,"Legacy dimensions preserved");
            Check(LayoutPersistence.Deserialize(LayoutPersistence.Serialize(legacy)).scenics[0].Definition.heightMm==45,"Legacy dimensions survive upgrade");
            return "PASS: "+checks+" scenic assertions: scenic footprint, platform overlap, occupied sockets, intentional overlap, anchor detach and persistence regressions";
        }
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

