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
        MeasurementAnchor measuringPreview;
        GameObject measurementPreviewObject;
        LineRenderer measurementPreviewLine;
        TMPro.TextMeshPro measurementPreviewLabel;
        GameObject measurementSnapMarker;
        GameObject findingMarker;
        string selectedFindingTrackId,selectedFindingSecondId;
        List<ClearanceFinding> cachedPlanningFindings;int lastPlanningCheck=-100;
        readonly Dictionary<string,GameObject> measurementViews=new Dictionary<string,GameObject>();
        public void TogglePlanningMode(){CancelLift();if(PlanningMode)ExitPlanningMode();else{PlanningMode=true;measuringFrom=null;Message="Planning: click two points; endpoints and board edges snap within 25 mm. Esc cancels.";}}
        public void ExitPlanningMode(){PlanningMode=false;measuringFrom=null;measuringPreview=null;if(measurementPreviewObject)measurementPreviewObject.SetActive(false);if(measurementSnapMarker)measurementSnapMarker.SetActive(false);Message="Planning overlay hidden.";}
        public void CancelMeasurement(){measuringFrom=null;measuringPreview=null;Message="Measurement cancelled.";}
        public bool MeasurementPending=>measuringFrom!=null;
        public void UpdateMeasurementPreview()
        {
            if(!PlanningMode||measuringFrom==null||UnityEngine.EventSystems.EventSystem.current?.IsPointerOverGameObject()==true||!PointerBoard(out var p))
            {measuringPreview=null;if(measurementPreviewObject)measurementPreviewObject.SetActive(false);if(measurementSnapMarker)measurementSnapMarker.SetActive(false);return;}
            measuringPreview=AnchorAt(p);
            if(measurementPreviewObject==null)
            {
                measurementPreviewObject=new GameObject("Measurement preview");measurementPreviewObject.transform.SetParent(entities,false);
                measurementPreviewLine=measurementPreviewObject.AddComponent<LineRenderer>();measurementPreviewLine.positionCount=2;measurementPreviewLine.widthMultiplier=.002f;measurementPreviewLine.sharedMaterial=RailVisual.Material(Palette.Accent);
                var label=new GameObject("Preview label");label.transform.SetParent(measurementPreviewObject.transform,false);measurementPreviewLabel=label.AddComponent<TMPro.TextMeshPro>();measurementPreviewLabel.fontSize=3;measurementPreviewLabel.color=Palette.Accent;measurementPreviewLabel.alignment=TMPro.TextAlignmentOptions.Center;
            }
            var a=measuringFrom.Resolve(Layout);var b=measuringPreview.Resolve(Layout);measurementPreviewLine.SetPosition(0,a.Render(1.06));measurementPreviewLine.SetPosition(1,b.Render(1.06));
            measurementPreviewLabel.text=FormatLength((a-b).Length);measurementPreviewLabel.transform.position=((a+b)*.5).Render(1.08);measurementPreviewLabel.transform.rotation=viewCamera.transform.rotation;measurementPreviewObject.SetActive(true);
            if(measuringPreview.snapped)
            {
                if(!measurementSnapMarker){measurementSnapMarker=GameObject.CreatePrimitive(PrimitiveType.Sphere);measurementSnapMarker.name="Measurement snap target";UnityEngine.Object.Destroy(measurementSnapMarker.GetComponent<Collider>());measurementSnapMarker.transform.SetParent(entities,false);measurementSnapMarker.transform.localScale=Vector3.one*.022f;measurementSnapMarker.GetComponent<Renderer>().sharedMaterial=RailVisual.Material(Palette.Accent);}
                measurementSnapMarker.transform.position=b.Render(1.07);measurementSnapMarker.SetActive(true);
            }
            else if(measurementSnapMarker)measurementSnapMarker.SetActive(false);
        }
        MeasurementAnchor AnchorAt(MmPoint p)
        {
            TrackEnd? best=null;double distance=25;
            foreach(var t in Layout.tracks)for(int e=0;e<t.links.Length;e++){var end=t.End(e);double d=(end.Position-p).Length;if(d<distance){distance=d;best=end;}}
            if(!best.HasValue)
            {
                double left=Math.Abs(p.x+Layout.widthMm/2),right=Math.Abs(p.x-Layout.widthMm/2),front=Math.Abs(p.z+Layout.depthMm/2),back=Math.Abs(p.z-Layout.depthMm/2);
                double d=Math.Min(Math.Min(left,right),Math.Min(front,back));if(d<=25){if(d==left)p.x=-Layout.widthMm/2;else if(d==right)p.x=Layout.widthMm/2;else if(d==front)p.z=-Layout.depthMm/2;else p.z=Layout.depthMm/2;}
                return new MeasurementAnchor{point=p,snapped=d<=25};
            }
            var x=best.Value;int route=x.end==0?x.track.selectedRoute:x.end==2?1:0;
            return new MeasurementAnchor{trackId=x.track.id,route=route,endpoint=x.end,distanceMm=x.end==0?0:x.track.RouteLength(route),point=x.Position,snapped=true};
        }
        void PlanningClick()
        {
            if(!PointerBoard(out var p))return;var anchor=AnchorAt(p);measuringPreview=anchor;
            if(measuringFrom==null){measuringFrom=anchor;Message="Measurement start set. Click the second point.";return;}
            string before=LayoutPersistence.Serialize(Session);
            Layout.measurements.Add(new MeasurementAnnotation{label="Measurement "+(Layout.measurements.Count+1),a=measuringFrom,b=anchor});measuringFrom=null;measuringPreview=null;if(measurementPreviewObject)measurementPreviewObject.SetActive(false);
            History.Record("Add measurement",before,LayoutPersistence.Serialize(Session));SyncPlanningViews();hud.Refresh();
        }
        public void RemoveMeasurement(string id)
        {var m=Layout.measurements.FirstOrDefault(x=>x.id==id);if(m==null)return;string before=LayoutPersistence.Serialize(Session);Layout.measurements.Remove(m);History.Record("Remove measurement",before,LayoutPersistence.Serialize(Session));SyncPlanningViews();}
        public void RenameMeasurement(string id,string label){var m=Layout.measurements.FirstOrDefault(x=>x.id==id);if(m==null||string.IsNullOrWhiteSpace(label)||label.Length>512||m.label==label)return;string before=LayoutPersistence.Serialize(Session);m.label=label.Trim();History.Record("Rename measurement",before,LayoutPersistence.Serialize(Session));}
        public void SetClearanceThresholds(double track,double edge)
        {if(!double.IsFinite(track)||!double.IsFinite(edge)||track<0||edge<0){Message="Clearance thresholds must be non-negative millimetres.";return;}string before=LayoutPersistence.Serialize(Session);Layout.trackClearanceThresholdMm=track;Layout.edgeClearanceThresholdMm=edge;History.Record("Change planning thresholds",before,LayoutPersistence.Serialize(Session));hud.Refresh();}
        public string ExportPlanningReport()
        {try{var path=Path.Combine(Application.persistentDataPath,"Layouts","layout-planning.csv");PlanningDeliverables.Export(Session,path);return Message="Planning report exported: "+path;}catch(Exception e){return Message="Planning report failed: "+e.Message;}}
        public IReadOnlyList<ClearanceFinding> PlanningFindings
        {get{if(cachedPlanningFindings==null||TickCount-lastPlanningCheck>=30){cachedPlanningFindings=LayoutDiagnostics.Inspect(Layout,Layout.trackClearanceThresholdMm,Layout.edgeClearanceThresholdMm);lastPlanningCheck=TickCount;}return cachedPlanningFindings;}}
        public void SelectFinding(ClearanceFinding f){var t=Layout.tracks.Find(x=>x.id==f.firstTrackId);if(t==null)return;selected.Clear();selected.Add(t.id);primarySelection=t.id;if(f.secondTrackId!=null){selected.Add(f.secondTrackId);}selectedFindingTrackId=f.firstTrackId;selectedFindingSecondId=f.secondTrackId;if(!findingMarker){findingMarker=GameObject.CreatePrimitive(PrimitiveType.Sphere);findingMarker.name="Selected clearance finding";Destroy(findingMarker.GetComponent<Collider>());findingMarker.transform.SetParent(entities,false);findingMarker.transform.localScale=Vector3.one*.026f;findingMarker.GetComponent<Renderer>().sharedMaterial=RailVisual.Material(Palette.Fault);}findingMarker.transform.position=f.location.Render(1.08);hud.ShowPose();Message=f.message+" "+f.distanceMm.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture)+" mm.";}
        public bool IsFindingSelected(ClearanceFinding f)=>f.firstTrackId==selectedFindingTrackId&&f.secondTrackId==selectedFindingSecondId;
        public IEnumerable<string> SelectedFindingIds=>new[]{selectedFindingTrackId,selectedFindingSecondId};
        void PresentPlanning(){SyncPlanningViews();}
        void SyncPlanningViews()
        {
            var live=new HashSet<string>();foreach(var m in Layout.measurements){live.Add(m.id);var a=m.a.Resolve(Layout);var b=m.b.Resolve(Layout);if(!measurementViews.TryGetValue(m.id,out var go)){go=new GameObject("Measurement "+m.id);go.transform.SetParent(entities,false);var line=go.AddComponent<LineRenderer>();line.positionCount=2;line.widthMultiplier=0.002f;line.sharedMaterial=RailVisual.Material(Palette.Accent);var label=new GameObject("Dimension label");label.transform.SetParent(go.transform,false);label.AddComponent<TextMesh>();measurementViews[m.id]=go;}var lr=go.GetComponent<LineRenderer>();lr.SetPosition(0,a.Render(1.06));lr.SetPosition(1,b.Render(1.06));var text=go.GetComponentInChildren<TextMesh>();text.text=FormatLength((a-b).Length);text.characterSize=0.012f;text.anchor=TextAnchor.MiddleCenter;text.transform.position=((a+b)*0.5).Render(1.075);text.transform.rotation=viewCamera.transform.rotation;go.SetActive(PlanningMode);}
            foreach(var id in measurementViews.Keys.Where(id=>!live.Contains(id)).ToArray()){Destroy(measurementViews[id]);measurementViews.Remove(id);}
        }
        static string FormatLength(double mm)=>mm>=1000?(mm/1000).ToString("0.###",System.Globalization.CultureInfo.InvariantCulture)+" m":mm>=100?(mm/10).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+" cm":mm.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+" mm";
    }
}
