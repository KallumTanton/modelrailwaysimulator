using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
namespace ModelRailway
{
    public sealed partial class RailwaySimulator
    {
        public bool PlanningMode { get; private set; }
        MeasurementAnchor measuringFrom;
        List<ClearanceFinding> cachedPlanningFindings;int lastPlanningCheck=-100;
        readonly Dictionary<string,GameObject> measurementViews=new Dictionary<string,GameObject>();
        public void TogglePlanningMode(){PlanningMode=!PlanningMode;measuringFrom=null;Message=PlanningMode?"Planning: click two points; nearby track endpoints snap automatically.":"Planning overlay hidden.";}
        MeasurementAnchor AnchorAt(MmPoint p)
        {
            TrackEnd? best=null;double distance=25;
            foreach(var t in Layout.tracks)for(int e=0;e<t.links.Length;e++){var end=t.End(e);double d=(end.Position-p).Length;if(d<distance){distance=d;best=end;}}
            if(!best.HasValue)
            {
                double left=Math.Abs(p.x+Layout.widthMm/2),right=Math.Abs(p.x-Layout.widthMm/2),front=Math.Abs(p.z+Layout.depthMm/2),back=Math.Abs(p.z-Layout.depthMm/2);
                double d=Math.Min(Math.Min(left,right),Math.Min(front,back));if(d<=25){if(d==left)p.x=-Layout.widthMm/2;else if(d==right)p.x=Layout.widthMm/2;else if(d==front)p.z=-Layout.depthMm/2;else p.z=Layout.depthMm/2;}
                return new MeasurementAnchor{point=p};
            }
            var x=best.Value;int route=x.end==0?x.track.selectedRoute:x.end==2?1:0;
            return new MeasurementAnchor{trackId=x.track.id,route=route,distanceMm=x.end==0?0:x.track.RouteLength(route),point=x.Position};
        }
        void PlanningClick()
        {
            if(!PointerBoard(out var p))return;var anchor=AnchorAt(p);
            if(measuringFrom==null){measuringFrom=anchor;Message="Measurement start set. Click the second point.";return;}
            string before=LayoutPersistence.Serialize(Session);
            Layout.measurements.Add(new MeasurementAnnotation{label="Measurement "+(Layout.measurements.Count+1),a=measuringFrom,b=anchor});measuringFrom=null;
            History.Record("Add measurement",before,LayoutPersistence.Serialize(Session));SyncPlanningViews();hud.Refresh();
        }
        public void RemoveMeasurement(string id)
        {var m=Layout.measurements.FirstOrDefault(x=>x.id==id);if(m==null)return;string before=LayoutPersistence.Serialize(Session);Layout.measurements.Remove(m);History.Record("Remove measurement",before,LayoutPersistence.Serialize(Session));SyncPlanningViews();}
        public void RenameMeasurement(string id,string label){var m=Layout.measurements.FirstOrDefault(x=>x.id==id);if(m==null||string.IsNullOrWhiteSpace(label)||m.label==label)return;string before=LayoutPersistence.Serialize(Session);m.label=label.Trim();History.Record("Rename measurement",before,LayoutPersistence.Serialize(Session));}
        public void SetClearanceThresholds(double track,double edge)
        {if(!double.IsFinite(track)||!double.IsFinite(edge)||track<0||edge<0){Message="Clearance thresholds must be non-negative millimetres.";return;}string before=LayoutPersistence.Serialize(Session);Layout.trackClearanceThresholdMm=track;Layout.edgeClearanceThresholdMm=edge;History.Record("Change planning thresholds",before,LayoutPersistence.Serialize(Session));hud.Refresh();}
        public string ExportPlanningReport()
        {try{var path=Path.Combine(Application.persistentDataPath,"Layouts","layout-planning.csv");LayoutPersistence.SaveAtomic(path,ConstructionReport.Csv(Layout));return Message="Planning report exported: "+path;}catch(Exception e){return Message="Planning report failed: "+e.Message;}}
        public IReadOnlyList<ClearanceFinding> PlanningFindings
        {get{if(cachedPlanningFindings==null||TickCount-lastPlanningCheck>=30){cachedPlanningFindings=LayoutDiagnostics.Inspect(Layout,Layout.trackClearanceThresholdMm,Layout.edgeClearanceThresholdMm);lastPlanningCheck=TickCount;}return cachedPlanningFindings;}}
        public void SelectFinding(ClearanceFinding f){var t=Layout.tracks.Find(x=>x.id==f.firstTrackId);if(t==null)return;selected.Clear();selected.Add(t.id);primarySelection=t.id;if(f.secondTrackId!=null){selected.Add(f.secondTrackId);}hud.ShowPose();Message=f.message+" "+f.distanceMm.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture)+" mm.";}
        void PresentPlanning(){SyncPlanningViews();}
        void SyncPlanningViews()
        {
            var live=new HashSet<string>();foreach(var m in Layout.measurements){live.Add(m.id);var a=m.a.Resolve(Layout);var b=m.b.Resolve(Layout);if(!measurementViews.TryGetValue(m.id,out var go)){go=new GameObject("Measurement "+m.id);go.transform.SetParent(entities,false);var line=go.AddComponent<LineRenderer>();line.positionCount=2;line.widthMultiplier=0.002f;line.sharedMaterial=RailVisual.Material(Palette.Accent);var label=new GameObject("Dimension label");label.transform.SetParent(go.transform,false);label.AddComponent<TextMesh>();measurementViews[m.id]=go;}var lr=go.GetComponent<LineRenderer>();lr.SetPosition(0,a.Render(1.06));lr.SetPosition(1,b.Render(1.06));var text=go.GetComponentInChildren<TextMesh>();text.text=FormatLength((a-b).Length);text.characterSize=0.012f;text.anchor=TextAnchor.MiddleCenter;text.transform.position=((a+b)*0.5).Render(1.075);text.transform.rotation=viewCamera.transform.rotation;go.SetActive(PlanningMode);}
            foreach(var id in measurementViews.Keys.Where(id=>!live.Contains(id)).ToArray()){Destroy(measurementViews[id]);measurementViews.Remove(id);}
        }
        static string FormatLength(double mm)=>mm>=1000?(mm/1000).ToString("0.###",System.Globalization.CultureInfo.InvariantCulture)+" m":mm>=100?(mm/10).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+" cm":mm.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+" mm";
    }
}
