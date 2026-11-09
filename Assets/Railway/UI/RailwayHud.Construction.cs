using System;
using System.Linq;
using TMPro;
using UnityEngine;
namespace ModelRailway
{
    public sealed partial class RailwayHud
    {
        TMP_InputField catalogueSearch;
        TMP_Text cataloguePage, constructionHelp;
        UnityEngine.UI.Button recentButton, extendButton, freeButton, branchButton, entryButton;
        int page; bool recentOnly;
        public bool TrackTabOpen => currentTab == "Track";
        void BuildTracks(Transform parent)
        {
            Text("Heading",parent,"TRACK CATALOGUE",14,0,292,30,23,Palette.Accent);
            catalogueSearch=Input("Search track labels and dimensions",parent,"",14,30,292);
            var hint=Text("Search hint",catalogueSearch.transform,"Search name / mm / degrees",7,0,278,37,14,Palette.Muted);
            catalogueSearch.placeholder=hint;
            catalogueSearch.onValueChanged.AddListener(_=>{page=0;RefreshCatalogue();});
            string[] filters={"Straight","Curve","Point"};
            for(int i=0;i<filters.Length;i++)
            {string f=filters[i];filterButtons[f]=Button("Filter "+f,parent,f,14+i*99,70,94,26,()=>SetCatalogueFilter(f)).GetComponent<UnityEngine.UI.Image>();}
            foreach(var spec in RailwayCatalogue.Tracks)
            {
                var button=DragButton(parent,spec.label+"\n<size=12>"+spec.Dimensions+"</size>",110,()=>sim.BeginTrack(spec));
                button.gameObject.name="Track "+spec.id;button.GetComponentInChildren<TMP_Text>().fontSize=14;
                ((RectTransform)button.transform).sizeDelta=new Vector2(292,38);catalogueButtons[spec.id]=button;
            }
            Button("Previous catalogue page",parent,"<",14,222,36,26,()=>{page=Math.Max(0,page-1);RefreshCatalogue();});
            cataloguePage=Text("Catalogue page",parent,"",54,222,69,26,12,Palette.Muted);
            Button("Next catalogue page",parent,">",126,222,36,26,()=>{page++;RefreshCatalogue();});
            recentButton=Button("Recent track",parent,"Recent",170,222,136,26,()=>{recentOnly=!recentOnly;page=0;RefreshCatalogue();});
            extendButton=Button("Extend track",parent,"Extend from endpoint [E]",14,252,292,28,sim.ToggleConstruction,Palette.Green);
            entryButton=Button("Reverse entry",parent,"Entry / flip [F]",14,284,144,28,sim.FlipConstruction);entryButton.GetComponentInChildren<TMP_Text>().fontSize=13;
            branchButton=Button("Branch continuation",parent,"Branch [C]",162,284,144,28,sim.ToggleConstructionBranch);branchButton.GetComponentInChildren<TMP_Text>().fontSize=13;
            freeButton=Button("Disconnected placement",parent,"Connections on [G]",14,316,292,26,sim.ToggleDisconnectedPlacement);
            constructionHelp=Text("Construction help",parent,"",14,346,292,30,13,Palette.Muted);
            pointSwitchButton=Button("Switch selected point",parent,"Select a point to switch [U]",14,380,292,28,sim.ToggleSelectedSwitches);
            pointSwitchButton.GetComponentInChildren<TMP_Text>().fontSize=13;
            pointPower=Text("Point power status",parent,"",14,412,292,34,11,Palette.Muted);
            selection=Text("Selected track",parent,"EXACT POSE / no selection",14,450,292,20,14,Palette.Accent);
            Text("Pose labels",parent,"X / mm            Z / mm           Yaw / deg",14,472,292,14,12,Palette.Muted);
            poseX=Input("X mm",parent,"0",14,490,92);poseZ=Input("Z mm",parent,"0",112,490,92);poseYaw=Input("Yaw degrees",parent,"0",210,490,96);
            Button("Apply exact pose",parent,"Apply exact pose",14,531,292,30,()=>
            {if(Number(poseX.text,out double x)&&Number(poseZ.text,out double z)&&Number(poseYaw.text,out double yaw))sim.ApplyPose(x,z,yaw);else sim.SetMessage("Enter finite decimal measurements.");});
            RefreshCatalogue();
        }
        public void SetCatalogueFilter(string filter)
        {if(filter!="Straight"&&filter!="Curve"&&filter!="Point")return;CatalogueFilter=filter;page=0;RefreshCatalogue();}
        public void RefreshCatalogue()
        {
            if(catalogueSearch==null)return;
            var matches=sim.Construction.Catalogue.Search(CatalogueFilter,catalogueSearch.text,recentOnly).ToList();
            int pages=Math.Max(1,(matches.Count+2)/3);page=Math.Clamp(page,0,pages-1);
            foreach(var b in catalogueButtons.Values)b.gameObject.SetActive(false);
            int row=0;foreach(var spec in matches.Skip(page*3).Take(3))
            {var b=catalogueButtons[spec.id];b.gameObject.SetActive(true);((RectTransform)b.transform).anchoredPosition=new Vector2(14,-(100+40*row++));}
            cataloguePage.text=matches.Count==0?"No parts":(page+1)+" / "+pages;
            recentButton.GetComponent<UnityEngine.UI.Image>().color=recentOnly?Palette.Green:Palette.Panel;
            recentButton.GetComponentInChildren<TMP_Text>().text=recentOnly?"Recent: on":"Recent";
            foreach(var pair in filterButtons)pair.Value.color=pair.Key==CatalogueFilter?Palette.Green:Palette.Ink;
        }
        void RefreshConstructionControls()
        {
            constructionHelp.text=sim.ConstructionStatus;
            extendButton.GetComponentInChildren<TMP_Text>().text=sim.Construction.Active?"Exit construction [Esc / E]":"Extend from endpoint [E]";
            freeButton.GetComponentInChildren<TMP_Text>().text=sim.PlaceDisconnected?"Disconnected placement [G]":"Connections on [G]";
            entryButton.interactable=branchButton.interactable=sim.Construction.Active;
            branchButton.GetComponentInChildren<TMP_Text>().text=sim.Construction.BranchContinuation?"Through [C]":"Branch [C]";
            var assessment=sim.PlacementAssessment;status.text=assessment?.message??sim.Message;
            status.color=assessment!=null&&!assessment.Allowed?Palette.Fault:Palette.Accent;
        }
    }
}
