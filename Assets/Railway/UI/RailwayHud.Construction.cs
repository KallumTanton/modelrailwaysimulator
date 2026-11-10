using System;
using System.Linq;
using TMPro;
using UnityEngine;
namespace ModelRailway
{
    public sealed partial class RailwayHud
    {
        TMP_InputField catalogueSearch;
        TMP_Text constructionHelp;
        UnityEngine.UI.Button recentButton, extendButton, freeButton, branchButton, entryButton;
        RectTransform trackControls;
        bool recentOnly;
        public bool TrackTabOpen => toolPanel!=null && toolPanel.activeSelf && currentTab == "Track";
        void BuildTracks(Transform parent)
        {
            Text("Heading",parent,"TRACK CATALOGUE",14,0,292,30,23,Palette.Accent);
            catalogueSearch=Input("Search track labels and dimensions",parent,"",14,30,292);
            var hint=Text("Search hint",catalogueSearch.transform,"Search name / mm / degrees",7,0,278,37,14,Palette.Muted);
            catalogueSearch.placeholder=hint;
            catalogueSearch.onValueChanged.AddListener(_=>RefreshCatalogue());
            string[] filters={"Straight","Curve","Point"};
            for(int i=0;i<filters.Length;i++)
            {string f=filters[i];filterButtons[f]=Button("Filter "+f,parent,f,14+i*99,70,94,26,()=>SetCatalogueFilter(f)).GetComponent<UnityEngine.UI.Image>();}
            recentButton=Button("Recent track",parent,"Recent",14,102,292,26,()=>{recentOnly=!recentOnly;RefreshCatalogue();});
            foreach(var spec in RailwayCatalogue.Tracks)
            {
                var button=DragButton(parent,spec.label+"\n<size=12>"+spec.Dimensions+"</size>",0,()=>sim.BeginTrack(spec));
                button.gameObject.name="Track "+spec.id;button.GetComponentInChildren<TMP_Text>().fontSize=14;
                ((RectTransform)button.transform).sizeDelta=new Vector2(292,38);catalogueButtons[spec.id]=button;
            }
            trackControls=Rect("Track construction controls",parent,0,0,320,520);
            extendButton=Button("Extend track",trackControls,"Extend from endpoint [E]",14,0,292,28,sim.ToggleConstruction,Palette.Green);
            entryButton=Button("Reverse entry",trackControls,"Entry / flip [F]",14,32,144,28,sim.FlipConstruction);entryButton.GetComponentInChildren<TMP_Text>().fontSize=13;
            branchButton=Button("Branch continuation",trackControls,"Branch [C]",162,32,144,28,sim.ToggleConstructionBranch);branchButton.GetComponentInChildren<TMP_Text>().fontSize=13;
            freeButton=Button("Disconnected placement",trackControls,"Connections on [G]",14,64,292,26,sim.ToggleDisconnectedPlacement);
            constructionHelp=Text("Construction help",trackControls,"",14,94,292,38,13,Palette.Muted);
            selection=Text("Selected track",trackControls,"EXACT POSE / no selection",14,140,292,20,14,Palette.Accent);
            Text("Pose labels",trackControls,"X / mm            Z / mm           Yaw / deg",14,168,292,14,12,Palette.Muted);
            poseX=Input("X mm",trackControls,"0",14,190,92);poseZ=Input("Z mm",trackControls,"0",112,190,92);poseYaw=Input("Yaw degrees",trackControls,"0",210,190,96);
            Button("Apply exact pose",trackControls,"Apply exact pose",14,235,292,30,()=>
            {if(Number(poseX.text,out double x)&&Number(poseZ.text,out double z)&&Number(poseYaw.text,out double yaw))sim.ApplyPose(x,z,yaw);else sim.SetMessage("Enter finite decimal measurements.");});
            RefreshCatalogue();
        }
        public void SetCatalogueFilter(string filter)
        {if(filter!="Straight"&&filter!="Curve"&&filter!="Point")return;CatalogueFilter=filter;RefreshCatalogue();}
        public void RefreshCatalogue()
        {
            if(catalogueSearch==null)return;
            var matches=sim.Construction.Catalogue.Search(CatalogueFilter,catalogueSearch.text,recentOnly).ToList();
            foreach(var b in catalogueButtons.Values)b.gameObject.SetActive(false);
            int row=0;foreach(var spec in matches)
            {var b=catalogueButtons[spec.id];b.gameObject.SetActive(true);((RectTransform)b.transform).anchoredPosition=new Vector2(14,-(136+44*row++));}
            trackControls.anchoredPosition=new Vector2(0,-(142+44*row));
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
