using System;
using System.Collections.Generic;
using UnityEngine;
namespace ModelRailway
{
    public sealed class TrackView : MonoBehaviour
    {
        public TrackModel Model { get; private set; }
        GameObject physical, abstractRoot;
        readonly List<Renderer> positive = new List<Renderer>(), negative = new List<Renderer>();
        readonly Renderer[] ends = new Renderer[2];
        Renderer centre;
        GameObject pulse;
        public void Build(TrackModel model)
        {
            Model = model;
            physical = new GameObject("Sleepers and rails"); physical.transform.SetParent(transform,false);
            abstractRoot = new GameObject("Abstract track"); abstractRoot.transform.SetParent(transform,false);
            double gauge = RailwayCatalogue.Scale(model.spec.scaleId).gaugeMm;
            int sleepers = Math.Max(2,(int)(model.spec.LengthMm/7));
            for(int i=0;i<=sleepers;i++)
            {
                double s=model.spec.LengthMm*i/sleepers; var p=model.spec.Point(s);
                var tie=RailVisual.Shape("Sleeper",physical.transform,p.Render(RailVisual.BoardTop+0.001),new Vector3(0.031f,0.002f,0.0028f),Palette.Sleeper);
                var tan=model.spec.Tangent(s); tie.transform.localRotation=Quaternion.LookRotation(tan.Render(0));
            }
            int n=Math.Max(1,(int)Math.Ceiling(model.spec.LengthMm/8));
            for(int i=0;i<n;i++)
            {
                double a=model.spec.LengthMm*i/n,b=model.spec.LengthMm*(i+1)/n;
                var pa=model.spec.Point(a);var pb=model.spec.Point(b);
                var ta=model.spec.Tangent(a);var tb=model.spec.Tangent(b);
                var ra=new MmPoint(ta.z,-ta.x);var rb=new MmPoint(tb.z,-tb.x);
                for(int side=-1;side<=1;side+=2)
                {
                    var p1=pa+ra*(side*(gauge/2+0.6));var p2=pb+rb*(side*(gauge/2+0.6));
                    RailVisual.Segment("Rail",physical.transform,p1.Render(1.016),p2.Render(1.016),0.0012f,0.004f,Palette.Rail);
                    var line=RailVisual.Segment("Rail conduction",abstractRoot.transform,p1.Render(1.031),p2.Render(1.031),0.003f,0.003f,Palette.Off);
                    (side>0?positive:negative).Add(line.GetComponent<Renderer>());
                }
                // Collider is present in both physical and abstract views.
                var hit=RailVisual.Segment("Track pick area",transform,pa.Render(1.016),pb.Render(1.016),0.035f,0.008f,Palette.Off,true);
                hit.GetComponent<Renderer>().enabled=false;
            }
            var lineObject=new GameObject("Connection spline");lineObject.transform.SetParent(abstractRoot.transform,false);
            var lr=lineObject.AddComponent<LineRenderer>(); lr.useWorldSpace=false;lr.positionCount=n+1;lr.widthMultiplier=0.003f;lr.sharedMaterial=RailVisual.Material(Palette.Accent);
            for(int i=0;i<=n;i++) lr.SetPosition(i,model.spec.Point(model.spec.LengthMm*i/n).Render(1.029));
            centre=lr;
            for(int i=0;i<2;i++)
                ends[i]=RailVisual.Shape("Endpoint "+i,abstractRoot.transform,model.spec.Point(i==0?0:model.spec.LengthMm).Render(1.034),Vector3.one*0.009f,Palette.Off,PrimitiveType.Sphere).GetComponent<Renderer>();
            pulse=RailVisual.Shape("Conduction indicator",abstractRoot.transform,Vector3.zero,new Vector3(0.008f,0.004f,0.008f),Palette.Accent,PrimitiveType.Sphere);
            RefreshPose();
        }
        public void RefreshPose()
        {
            transform.position=Model.origin.Render(0);
            transform.rotation=Quaternion.Euler(0,(float)(Model.yawRadians*180/Math.PI),0);
        }
        public void Rebind(TrackModel model){Model=model;RefreshPose();}
        public void Present(int mode, bool selected, bool valid=true, bool preview=false)
        {
            physical.SetActive(mode==0);
            abstractRoot.SetActive(mode!=0 || preview || selected);
            Color state= !valid?Palette.Fault : selected||preview?Palette.Accent : Palette.Off;
            centre.enabled=mode==1||selected||preview;
            centre.sharedMaterial=RailVisual.Material(state);
            foreach(var r in positive) { r.enabled=mode==2; r.sharedMaterial=RailVisual.Material(Model.fault?Palette.Fault:Model.drive>0?Palette.Positive:Model.drive<0?Palette.Negative:Palette.Off); }
            foreach(var r in negative) { r.enabled=mode==2; r.sharedMaterial=RailVisual.Material(Model.fault?Palette.Fault:Model.drive>0?Palette.Negative:Model.drive<0?Palette.Positive:Palette.Off); }
            for(int i=0;i<2;i++)
            {
                ends[i].enabled=mode==1||preview||selected;
                ends[i].sharedMaterial=RailVisual.Material(!valid?Palette.Fault:Model.links[i].HasValue?Palette.Green:Palette.Accent);
            }
            pulse.SetActive(mode==2&&Math.Abs(Model.drive)>0);
            if(pulse.activeSelf)
            {
                double phase=Time.timeAsDouble*0.4*Math.Abs(Model.drive)%1;
                if(Model.drive<0)phase=1-phase;
                pulse.transform.localPosition=Model.spec.Point(Model.spec.LengthMm*phase).Render(1.038);
                pulse.transform.localScale=Vector3.one*(Model.loaded?0.009f:0.005f);
            }
        }
    }
}

