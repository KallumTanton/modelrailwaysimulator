using System.Collections.Generic;
using UnityEngine;
namespace ModelRailway
{
    public sealed class LocomotiveView : MonoBehaviour
    {
        public LocomotiveModel Model { get; private set; }
        Transform body; readonly List<Transform> axles=new List<Transform>();
        readonly List<Transform> wheels=new List<Transform>();
        double roll;
        bool previewTinted;
        readonly Dictionary<Renderer,Material> bodyMaterials = new Dictionary<Renderer,Material>();
        public void Build(LocomotiveModel model)
        {
            Model=model;
            body=new GameObject("0-4-0 tank locomotive").transform;body.SetParent(transform,false);
            RailVisual.Shape("Running plate",body,new Vector3(0,0.014f,0),new Vector3(0.028f,0.005f,0.082f),Palette.Ink,collider:true);
            var boiler=RailVisual.Shape("Boiler",body,new Vector3(0,0.026f,0.01f),new Vector3(0.021f,0.025f,0.021f),Palette.Green,PrimitiveType.Cylinder);
            boiler.transform.localRotation=Quaternion.Euler(90,0,0);
            RailVisual.Shape("Cab",body,new Vector3(0,0.03f,-0.025f),new Vector3(0.027f,0.027f,0.024f),Palette.Green);
            RailVisual.Shape("Cab window",body,new Vector3(0,0.036f,-0.025f),new Vector3(0.028f,0.009f,0.012f),Palette.Negative);
            RailVisual.Shape("Cab roof",body,new Vector3(0,0.045f,-0.025f),new Vector3(0.032f,0.003f,0.03f),Palette.Ink);
            RailVisual.Shape("Chimney",body,new Vector3(0,0.042f,0.027f),new Vector3(0.008f,0.013f,0.008f),Palette.Ink,PrimitiveType.Cylinder);
            RailVisual.Shape("Steam dome",body,new Vector3(0,0.039f,0.005f),new Vector3(0.009f,0.006f,0.009f),Palette.Accent,PrimitiveType.Sphere);
            for(int sign=-1;sign<=1;sign+=2)
                RailVisual.Shape("Buffer beam",body,new Vector3(0,0.012f,sign*0.043f),new Vector3(0.03f,0.006f,0.004f),Palette.Fault);
            foreach(var renderer in body.GetComponentsInChildren<Renderer>())bodyMaterials[renderer]=renderer.sharedMaterial;
            foreach(var bogie in model.bogies) foreach(double unused in bogie.AxleOffsets())
            {
                var axle=new GameObject("Spline-following wheelset").transform;axle.SetParent(transform,false);axles.Add(axle);
                float half=(float)((RailwayCatalogue.Scale(model.scaleId).gaugeMm/2+0.6)/1000);
                for(int side=-1;side<=1;side+=2)
                {
                    var wheel=RailVisual.Shape("Driving wheel",axle,new Vector3(side*half,0,0),new Vector3(0.013f,0.0015f,0.013f),Palette.Ink,PrimitiveType.Cylinder);
                    wheel.transform.localRotation=Quaternion.Euler(0,0,90); wheels.Add(wheel.transform);
                    RailVisual.Shape("Brass hub",axle,new Vector3(side*(half+0.0016f),0,0),new Vector3(0.003f,0.001f,0.003f),Palette.Accent,PrimitiveType.Cylinder).transform.localRotation=Quaternion.Euler(0,0,90);
                }
            }
        }
        public void Preview(MmPoint p, bool valid)
        {
            body.position=p.Render(RailVisual.RailTop);
            body.rotation=Quaternion.identity;RailVisual.Tint(body.gameObject,valid?Palette.Green:Palette.Fault);previewTinted=true;
            foreach(var axle in axles) axle.gameObject.SetActive(false);
        }
        public void Present(double dt)
        {
            if(!Model.placed||Model.dragging)return;
            if(previewTinted){foreach(var pair in bodyMaterials)pair.Key.sharedMaterial=pair.Value;previewTinted=false;}
            Model.CanOccupy(Model.cursor,Model.axles);
            body.position=Model.cursor.Position.Render(RailVisual.RailTop);
            body.rotation=Quaternion.LookRotation(Model.cursor.Tangent.Render(0));
            roll+=Model.speedMmPerSecond*dt/6.5*180/System.Math.PI;
            for(int i=0;i<axles.Count&&i<Model.axles.Count;i++)
            {
                axles[i].gameObject.SetActive(true);var a=Model.axles[i];
                axles[i].position=a.Position.Render(RailVisual.RailTop+0.0065);
                axles[i].rotation=Quaternion.LookRotation(a.Tangent.Render(0));
            }
            for(int i=0;i<wheels.Count;i++) wheels[i].localRotation=Quaternion.Euler((float)roll,0,90);
        }
    }
}

