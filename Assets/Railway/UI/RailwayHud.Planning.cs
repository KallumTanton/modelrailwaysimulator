using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
namespace ModelRailway
{
    public sealed partial class RailwayHud
    {
        TMP_Text planningMeasurements,planningFindings;
        TMP_InputField trackClearance,edgeClearance;
        Transform planningRows;string planningRowsKey;
        public bool PlanningTabOpen=>toolPanel!=null && toolPanel.activeSelf && currentTab=="Planning";
        void BuildPlanning(Transform parent)
        {
            Text("Planning heading",parent,"LAYOUT PLANNING",14,0,292,32,22,Palette.Accent);
            Button("Toggle planning",parent,"Measure points [click twice]",14,40,292,36,sim.TogglePlanningMode,Palette.Green);
            Text("Planning hint",parent,"Click two board points. Anchors snap to track endpoints within 25 mm. Press T for top-down view.",14,82,292,54,13,Palette.Muted);
            Button("Export planning CSV",parent,"Export inventory / report CSV",14,142,292,32,()=>{sim.ExportPlanningReport();}).GetComponentInChildren<TMP_Text>().fontSize=13;
            Text("Clearance heading",parent,"ADVISORY CLEARANCES / mm",14,182,292,26,15,Palette.Accent);
            trackClearance=Input("Track clearance threshold",parent,sim.Layout.trackClearanceThresholdMm.ToString("R",CultureInfo.InvariantCulture),14,211,140);
            edgeClearance=Input("Edge clearance threshold",parent,sim.Layout.edgeClearanceThresholdMm.ToString("R",CultureInfo.InvariantCulture),162,211,144);
            Button("Apply planning thresholds",parent,"Apply thresholds",14,253,292,30,()=>{if(Number(trackClearance.text,out var a)&&Number(edgeClearance.text,out var b))sim.SetClearanceThresholds(a,b);});
            var rows=Rect("Planning rows",parent,14,294,292,350);planningRows=rows.transform;
            planningMeasurements=Text("Measurements",planningRows,"",0,0,1,1,12,Palette.Paper);planningMeasurements.gameObject.SetActive(false);
            planningFindings=Text("Clearance findings",planningRows,"",0,0,1,1,12,Palette.Muted);planningFindings.gameObject.SetActive(false);
        }
        public void RefreshPlanning()
        {
            if(!PlanningTabOpen)return;
            planningMeasurements.text="MEASUREMENTS\n"+string.Join("\n",sim.Layout.measurements.Select((m,i)=>$"{i+1}. {m.label}: {m.DistanceMm(sim.Layout).ToString("0.##",CultureInfo.InvariantCulture)} mm"));
            var findings=sim.PlanningFindings.Take(10).ToArray();planningFindings.text="CLEARANCE FINDINGS (first 10)\n"+string.Join("\n",findings.Select(f=>$"{f.firstTrackId}{(f.secondTrackId==null?"":" / "+f.secondTrackId)}: {f.distanceMm.ToString("0.##",CultureInfo.InvariantCulture)} mm"));
            string key=string.Join("|",sim.Layout.measurements.Select(m=>m.id+":"+m.label+":"+m.DistanceMm(sim.Layout).ToString("R",CultureInfo.InvariantCulture)))+"#"+string.Join("|",findings.Select(f=>f.firstTrackId+":"+f.secondTrackId+":"+f.distanceMm.ToString("R",CultureInfo.InvariantCulture)));
            if(key==planningRowsKey)return;planningRowsKey=key;
            foreach(Transform child in planningRows.Cast<Transform>().ToArray())if(child!=planningMeasurements.transform&&child!=planningFindings.transform)Destroy(child.gameObject);
            float y=0;Text("Measurements label",planningRows,"MEASUREMENTS",0,y,292,22,14,Palette.Accent);y+=24;
            foreach(var m in sim.Layout.measurements.Take(5)){var item=m;Input("Edit "+m.id,planningRows,m.label,0,y,188).onEndEdit.AddListener(v=>sim.RenameMeasurement(item.id,v));Button("Remove "+m.id,planningRows,"×",194,y,36,34,()=>sim.RemoveMeasurement(item.id));Text("Distance "+m.id,planningRows,m.DistanceMm(sim.Layout).ToString("0.##",CultureInfo.InvariantCulture)+" mm",232,y,58,32,11,Palette.Muted);y+=39;}
            y+=4;Text("Clearance findings label",planningRows,"CLEARANCE / click to select",0,y,292,22,14,Palette.Accent);y+=24;
            foreach(var finding in findings.Take(7)){var f=finding;string label=$"{f.firstTrackId}{(f.secondTrackId==null?"":" / "+f.secondTrackId)} · {f.distanceMm:0.##} mm";Button("Finding "+f.firstTrackId+f.secondTrackId,planningRows,label,0,y,292,30,()=>sim.SelectFinding(f)).GetComponentInChildren<TMP_Text>().fontSize=11;y+=33;}
        }
    }
}
