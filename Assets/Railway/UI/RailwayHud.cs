using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
namespace ModelRailway
{
    public sealed class RailwayHud : MonoBehaviour
    {
        RailwaySimulator sim; TMP_FontAsset font;RectTransform canvas;
        readonly Dictionary<string,GameObject> tabs=new Dictionary<string,GameObject>();
        readonly Dictionary<string,UnityEngine.UI.Image> tabImages=new Dictionary<string,UnityEngine.UI.Image>();
        TMP_Text status,telemetry,controllerName,percent,feeder,selection,modeText,overview;
        TMP_InputField width,depth,poseX,poseZ,poseYaw,historyLimit,jointLimit,circuitLimit;
        UnityEngine.UI.Button undoButton,redoButton;
        UnityEngine.UI.Button pointSwitchButton;
        TMP_Text pointPower;
        readonly Dictionary<string,UnityEngine.UI.Button> catalogueButtons=new Dictionary<string,UnityEngine.UI.Button>();
        readonly Dictionary<string,UnityEngine.UI.Image> filterButtons=new Dictionary<string,UnityEngine.UI.Image>();
        public string CatalogueFilter { get; private set; }="Straight";
        RotaryDial dial;
        GameObject templatesModal;
        CanvasGroup workshopInput;
        TMP_Text templateFeedback;
        public bool ModalOpen=>templatesModal!=null&&templatesModal.activeSelf;
        UnityEngine.UI.Image left,off,right;
        string currentTab="Track"; ControllerModel lastController;
        static readonly CultureInfo Invariant=CultureInfo.InvariantCulture;
        RectTransform Rect(string name,Transform parent,float x,float y,float w,float h)
        {
            var go=new GameObject(name,typeof(RectTransform));var r=(RectTransform)go.transform;r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
        }
        UnityEngine.UI.Image Panel(string name,Transform parent,float x,float y,float w,float h,Color color,bool hit=false)
        {var r=Rect(name,parent,x,y,w,h);var image=r.gameObject.AddComponent<UnityEngine.UI.Image>();image.color=color;image.raycastTarget=hit;return image;}
        TMP_Text Text(string name,Transform parent,string value,float x,float y,float w,float h,float size=17,Color? color=null)
        {
            var r=Rect(name,parent,x,y,w,h);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.text=value;t.fontSize=size;t.color=color??Palette.Paper;
            t.raycastTarget=false;t.textWrappingMode=TextWrappingModes.Normal;t.overflowMode=TextOverflowModes.Truncate;t.characterSpacing=1;t.fontStyle=FontStyles.Normal;return t;
        }
        UnityEngine.UI.Button Button(string name,Transform parent,string label,float x,float y,float w,float h,Action click=null,Color? color=null)
        {
            var image=Panel(name,parent,x,y,w,h,color??Palette.Panel,true);var button=image.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic=image;var colors=button.colors;colors.highlightedColor=Palette.Muted;colors.pressedColor=Palette.Accent;button.colors=colors;
            var text=Text("Label",image.transform,label,10,0,w-20,h,16);text.alignment=TextAlignmentOptions.MidlineLeft;
            if(click!=null)button.onClick.AddListener(()=>{click();EventSystem.current?.SetSelectedGameObject(null);});
            return button;
        }
        TMP_InputField Input(string name,Transform parent,string value,float x,float y,float w)
        {
            var image=Panel(name,parent,x,y,w,37,Palette.Ink,true);var field=image.gameObject.AddComponent<TMP_InputField>();
            var area=Rect("Text viewport",image.transform,7,2,w-14,33);area.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var text=Text("Value",area,value,0,0,w-14,33,16);text.alignment=TextAlignmentOptions.MidlineLeft;
            field.textViewport=area;field.textComponent=(TextMeshProUGUI)text;field.text=value;
            field.contentType=TMP_InputField.ContentType.Standard;field.characterLimit=80;field.lineType=TMP_InputField.LineType.SingleLine;
            field.selectionColor=Palette.Green;return field;
        }
        UnityEngine.UI.Button DragButton(Transform parent,string label,float y,Action action)
        {
            var b=Button("Catalogue item",parent,label,14,y,292,46);
            var drag=b.gameObject.AddComponent<PlacementButton>();drag.begin=()=>{EventSystem.current?.SetSelectedGameObject(null);action();};
            return b;
        }
        public void Build(RailwaySimulator simulator,TMP_FontAsset chosenFont)
        {
            sim=simulator;font=chosenFont?chosenFont:TMP_Settings.defaultFontAsset;
            var go=new GameObject("Workshop UI",typeof(RectTransform),typeof(Canvas),typeof(UnityEngine.UI.CanvasScaler),typeof(UnityEngine.UI.GraphicRaycaster));
            canvas=(RectTransform)go.transform;canvas.SetParent(transform,false);
            workshopInput=go.AddComponent<CanvasGroup>();
            var c=go.GetComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=20;
            var scaler=go.GetComponent<UnityEngine.UI.CanvasScaler>();scaler.uiScaleMode=UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1600,900);scaler.matchWidthOrHeight=0.5f;
            var eventGo=new GameObject("Workshop EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));eventGo.transform.SetParent(transform,false);
            var header=Panel("Header",canvas,0,0,1600,70,Palette.Ink,true);
            header.rectTransform.anchorMax=new Vector2(1,1);header.rectTransform.sizeDelta=new Vector2(0,70);
            Text("Brand",header.transform,"MODEL RAILWAY / WORKSHOP",24,13,630,35,26).fontStyle=FontStyles.Bold;
            Text("Subtitle",header.transform,"GARAGE  /  OO  /  ANALOGUE DC",25,46,650,20,12,Palette.Muted);
            var actions=Rect("Header actions",header.transform,0,14,690,42);actions.anchorMin=actions.anchorMax=new Vector2(1,1);actions.pivot=new Vector2(1,1);actions.anchoredPosition=new Vector2(-20,-14);
            undoButton=Button("Undo",actions,"Undo",0,0,80,40,sim.Undo);
            redoButton=Button("Redo",actions,"Redo",88,0,80,40,sim.Redo);
            Button("Save",actions,"Save",176,0,80,40,sim.Save);
            Button("Load",actions,"Load",264,0,80,40,sim.Load);
            Button("Export",actions,"Export CSV",352,0,118,40,sim.ExportCsv);
            Button("Physical",actions,"View  [V / B]",478,0,200,40,()=>sim.SetView((sim.ViewMode+1)%3));
            var sidebar=Panel("Catalogue sidebar",canvas,18,88,320,704,Palette.Panel,true);
            sidebar.rectTransform.anchorMin=new Vector2(0,0);sidebar.rectTransform.anchorMax=new Vector2(0,1);
            sidebar.rectTransform.offsetMin=new Vector2(18,100);sidebar.rectTransform.offsetMax=new Vector2(338,-88);
            var names=new[]{"Room","Track","Power","Stock"};
            for(int i=0;i<names.Length;i++)
            {
                string name=names[i];var b=Button(name+" tab",sidebar.transform,name,8+i*78,8,74,38,()=>ShowTab(name));
                tabImages[name]=b.GetComponent<UnityEngine.UI.Image>();
                var content=Rect(name+" content",sidebar.transform,0,57,320,680);tabs[name]=content.gameObject;
            }
            BuildRoom(tabs["Room"].transform);BuildTracks(tabs["Track"].transform);BuildPower(tabs["Power"].transform);BuildStock(tabs["Stock"].transform);
            var control=Panel("Active controller",canvas,0,0,310,310,Palette.Ink,true);
            control.rectTransform.anchorMin=control.rectTransform.anchorMax=new Vector2(1,0);control.rectTransform.pivot=new Vector2(1,0);control.rectTransform.anchoredPosition=new Vector2(-20,100);
            controllerName=Text("Controller name",control.transform,"NO CONTROLLER",18,12,275,27,18,Palette.Accent);
            feeder=Text("Feeder status",control.transform,"Place an analogue controller",18,43,275,39,13,Palette.Muted);
            left=Button("Left",control.transform,"Left [A]",18,88,87,35,()=>SetDirection(TravelDirection.Left)).GetComponent<UnityEngine.UI.Image>();
            off=Button("Off",control.transform,"Off [Space]",111,88,91,35,()=>SetDirection(TravelDirection.Off)).GetComponent<UnityEngine.UI.Image>();
            right=Button("Right",control.transform,"Right [D]",208,88,84,35,()=>SetDirection(TravelDirection.Right)).GetComponent<UnityEngine.UI.Image>();
            foreach(var button in new[]{left,off,right})button.GetComponentInChildren<TMP_Text>().fontSize=13;
            var face=Panel("Rotary throttle",control.transform,24,143,124,124,Palette.Panel,true);
            dial=face.gameObject.AddComponent<RotaryDial>();
            for(int i=0;i<=18;i++)
            {
                double a=(-135+i*15)*Math.PI/180;
                var tick=Panel("Dial tick",face.transform,0,0,3,8,i==0||i==18?Palette.Accent:Palette.Muted);
                tick.rectTransform.anchorMin=tick.rectTransform.anchorMax=new Vector2(0.5f,0.5f);tick.rectTransform.pivot=new Vector2(0.5f,0.5f);
                tick.rectTransform.anchoredPosition=new Vector2((float)(Math.Sin(a)*53),(float)(Math.Cos(a)*53));
                tick.rectTransform.localRotation=Quaternion.Euler(0,0,(float)(-a*180/Math.PI));
            }
            var pointerPivot=Rect("Dial pointer pivot",face.transform,0,0,1,1);pointerPivot.anchorMin=pointerPivot.anchorMax=new Vector2(0.5f,0.5f);pointerPivot.pivot=new Vector2(0.5f,0.5f);pointerPivot.anchoredPosition=Vector2.zero;
            Panel("Pointer",pointerPivot,-2,-6,4,36,Palette.Accent);
            dial.pointer=pointerPivot;dial.started=sim.BeginDialEdit;dial.changed=sim.SetThrottle;dial.ended=sim.EndDialEdit;
            percent=Text("Throttle value",control.transform,"0%",173,148,120,50,36,Palette.Accent);
            Text("Throttle label",control.transform,"ANALOGUE\n270° / 0–100%",171,204,123,48,13,Palette.Muted);
            telemetry=Text("Electrical telemetry",control.transform,"",18,277,280,22,12,Palette.Muted);
            var footer=Panel("Footer",canvas,0,0,1600,82,Palette.Ink,true);
            footer.rectTransform.anchorMin=new Vector2(0,0);footer.rectTransform.anchorMax=new Vector2(1,0);footer.rectTransform.pivot=new Vector2(0,0);footer.rectTransform.anchoredPosition=Vector2.zero;footer.rectTransform.sizeDelta=new Vector2(0,82);
            status=Text("Status",footer.transform,"",20,8,1560,39,15,Palette.Accent);
            Text("Controls",footer.transform,"Click / Ctrl-click selects · Drag moves circuit · Delete detaches / deletes | Ctrl+Z undo · Ctrl+Y redo | RMB orbit · MMB pan · Wheel zoom | Q/R rotate · F reverse · U switch · Tab controller",20,50,1560,24,13,Palette.Muted);
            var viewPanel=Panel("View caption",canvas,365,88,650,60,Palette.Paper).rectTransform;
            modeText=Text("View name",viewPanel,"",10,4,630,25,18,Palette.Ink);
            overview=Text("Layout summary",viewPanel,"",10,32,630,22,13,Palette.Ink);
            BuildTemplates();
            ShowTab("Track");
        }
        void BuildRoom(Transform parent)
        {
            Text("Heading",parent,"YOUR WORKSHOP",14,0,292,34,23,Palette.Accent);
            Text("Room description",parent,"Choose a room",14,40,292,24,15,Palette.Muted);
            Button("Garage",parent,"Garage · 5000 × 6000 mm",14,71,292,46,()=>sim.SetMessage("Garage selected. Board remains centred in the room."),Palette.Green);
            Text("Future rooms",parent,"More rooms can be added later.",14,129,292,42,14,Palette.Muted);
            Text("Board heading",parent,"HARDWOOD BASEBOARD",14,190,292,32,20,Palette.Accent);
            Text("Width label",parent,"Width / mm",14,240,140,24,14,Palette.Muted);
            Text("Depth label",parent,"Depth / mm",166,240,140,24,14,Palette.Muted);
            width=Input("Width",parent,"1800",14,269,140);depth=Input("Depth",parent,"1200",166,269,140);
            Button("Build board",parent,"Apply board dimensions",14,324,292,45,()=>
            {
                if(Number(width.text,out double w)&&Number(depth.text,out double d))sim.ResizeBoard(w,d);
                else sim.SetMessage("Enter dimensions as millimetres using a decimal point.");
            },Palette.Green);
            Text("Fitting heading",parent,"PHYSICAL TRACK FITTING",14,386,292,26,18,Palette.Accent);
            Text("Joint limit label",parent,"Per joint / mm",14,416,140,24,14,Palette.Muted);
            Text("Circuit limit label",parent,"Per circuit / mm",166,416,140,24,14,Palette.Muted);
            jointLimit=Input("Joint fitting limit",parent,"0.25",14,444,140);circuitLimit=Input("Circuit fitting limit",parent,"2",166,444,140);
            Button("Apply fitting limits",parent,"Apply default fitting limits",14,488,292,34,()=>
            {
                if(Number(jointLimit.text,out double joint)&&Number(circuitLimit.text,out double circuit))sim.SetFittingLimits(joint,circuit);
                else sim.SetMessage("Enter finite fitting limits in millimetres.");
            });
            Button("Templates",parent,"Templates",14,532,292,46,OpenTemplates,Palette.Green);
            Text("Template help",parent,"Try running loops, sidings and shunting layouts. Loading is undoable.",14,588,292,40,13,Palette.Muted);
            Text("History label",parent,"Undo limit",14,635,110,30,15,Palette.Muted);
            historyLimit=Input("Undo limit",parent,sim.historyCapacity.ToString(Invariant),130,630,68);
            Button("Set history limit",parent,"Apply",207,630,99,37,()=>{if(int.TryParse(historyLimit.text,out int n))sim.SetHistoryCapacity(n);else sim.SetMessage("Enter an integer undo limit.");});
        }
        void BuildTemplates()
        {
            var shade=Panel("Templates modal",canvas,0,0,0,0,new Color(0,0,0,0.72f),true);
            templatesModal=shade.gameObject;var cover=shade.rectTransform;cover.anchorMin=Vector2.zero;cover.anchorMax=Vector2.one;cover.offsetMin=cover.offsetMax=Vector2.zero;
            var modalInput=shade.gameObject.AddComponent<CanvasGroup>();modalInput.ignoreParentGroups=true;
            var window=Panel("Templates window",shade.transform,0,0,850,650,Palette.Ink,true).rectTransform;
            window.anchorMin=window.anchorMax=new Vector2(0.5f,0.5f);window.pivot=new Vector2(0.5f,0.5f);window.anchoredPosition=Vector2.zero;
            Text("Templates title",window,"LAYOUT TEMPLATES",24,20,610,34,25,Palette.Accent);
            Button("Close templates",window,"Close [Esc]",698,20,128,36,CloseTemplates);
            Text("Template instructions",window,"Choose a layout to load. This replaces the current layout; Undo restores it.\nThe board grows if needed. Trains pause while this window is open.",24,64,802,44,14,Palette.Muted);
            for(int i=0;i<LayoutTemplates.All.Count;i++)
            {
                var template=LayoutTemplates.All[i];
                string label=template.label+"\n<size=13>"+template.description+"</size>\n<size=12><color=#A7BCBD>Minimum board: "+template.minimumWidthMm.ToString("0",Invariant)+" × "+template.minimumDepthMm.ToString("0",Invariant)+" mm</color></size>";
                Button("Template "+template.id,window,label,24,116+i*74,802,68,()=>
                {
                    if(sim.CreateTemplate(template.id))CloseTemplates();else templateFeedback.text=sim.Message;
                });
            }
            templateFeedback=Text("Template feedback",window,"",24,574,802,48,14,Palette.Accent);
            templatesModal.SetActive(false);
        }
        public void OpenTemplates()
        {
            sim.PrepareForModal();workshopInput.interactable=false;templatesModal.SetActive(true);templatesModal.transform.SetAsLastSibling();
            templateFeedback.text="Current board: "+sim.Layout.widthMm.ToString("0.###",Invariant)+" × "+sim.Layout.depthMm.ToString("0.###",Invariant)+" mm. Controllers in new layouts start Off.";
            EventSystem.current?.SetSelectedGameObject(null);
        }
        public void CloseTemplates()
        {templatesModal.SetActive(false);workshopInput.interactable=true;EventSystem.current?.SetSelectedGameObject(null);}
        public void ShowBoardDimensions()
        {width.SetTextWithoutNotify(sim.Layout.widthMm.ToString("R",Invariant));depth.SetTextWithoutNotify(sim.Layout.depthMm.ToString("R",Invariant));ShowFittingLimits();}
        public void ShowFittingLimits()
        {jointLimit?.SetTextWithoutNotify(sim.Layout.fitting.defaultProfile.longitudinalAdjustmentPerJointMm.ToString("R",Invariant));circuitLimit?.SetTextWithoutNotify(sim.Layout.fitting.defaultProfile.maximumCircuitAdjustmentMm.ToString("R",Invariant));}
        void BuildTracks(Transform parent)
        {
            Text("Heading",parent,"TRACK CATALOGUE",14,0,292,34,23,Palette.Accent);
            Text("Track scale",parent,"OO  /  16.5 mm rails  /  1:76.2",14,35,292,26,14,Palette.Muted);
            string[] filters={"Straight","Curve","Point"};
            for(int i=0;i<filters.Length;i++)
            {
                string filter=filters[i];filterButtons[filter]=Button("Filter "+filter,parent,filter,14+i*99,68,94,34,()=>SetCatalogueFilter(filter)).GetComponent<UnityEngine.UI.Image>();
            }
            for(int i=0;i<RailwayCatalogue.Tracks.Count;i++)
            {
                var spec=RailwayCatalogue.Tracks[i];
                catalogueButtons[spec.id]=DragButton(parent,spec.label+"\n<size=12><color=#A7BCBD>"+spec.Dimensions+"</color></size>",116+i*49,()=>sim.BeginTrack(spec));
            }
            SetCatalogueFilter(CatalogueFilter);
            pointPower=Text("Point power status",parent,"",14,326,292,80,13,Palette.Muted);
            pointSwitchButton=Button("Switch selected point",parent,"Select a point to switch [U]",14,421,292,37,sim.ToggleSelectedSwitches);
            Text("Instructions",parent,"Click / Ctrl-click selects. Drag moves circuit.\nDelete detaches, then removes. Q/R rotates.",14,471,292,45,13,Palette.Muted);
            selection=Text("Selected track",parent,"EXACT POSE / no selection",14,525,292,26,15,Palette.Accent);
            Text("Pose labels",parent,"X / mm            Z / mm           Yaw / deg",14,556,292,22,12,Palette.Muted);
            poseX=Input("X mm",parent,"0",14,581,92);poseZ=Input("Z mm",parent,"0",112,581,92);poseYaw=Input("Yaw degrees",parent,"0",210,581,96);
            Button("Apply exact pose",parent,"Apply exact pose",14,630,292,37,()=>
            {
                if(Number(poseX.text,out double x)&&Number(poseZ.text,out double z)&&Number(poseYaw.text,out double yaw))sim.ApplyPose(x,z,yaw);
                else sim.SetMessage("Enter finite decimal measurements.");
            });
        }
        public void SetCatalogueFilter(string filter)
        {
            if(filter!="Straight"&&filter!="Curve"&&filter!="Point")return;
            CatalogueFilter=filter;int row=0;
            foreach(var spec in RailwayCatalogue.Tracks)
            {
                if(!catalogueButtons.TryGetValue(spec.id,out var button))continue;
                bool visible=spec.Category==filter;button.gameObject.SetActive(visible);
                if(visible)((RectTransform)button.transform).anchoredPosition=new Vector2(14,-(116+49*row++));
            }
            foreach(var pair in filterButtons)pair.Value.color=pair.Key==filter?Palette.Green:Palette.Ink;
        }
        void BuildPower(Transform parent)
        {
            Text("Heading",parent,"POWER & CONTROL",14,0,292,34,23,Palette.Accent);
            Text("Power description",parent,"Two-rail analogue DC\nFeed any track to power its connected circuit.",14,45,292,80,16,Palette.Muted);
            DragButton(parent,"Analogue controller\n<size=12>Direction switch + 270° throttle</size>",139,sim.BeginController);
            Button("Connect feeder",parent,"Connect feeder → select track",14,207,292,45,sim.ConnectFeeder,Palette.Green);
            Button("Disconnect feeder",parent,"Disconnect feeder",14,263,292,40,()=>sim.ChangeController("Disconnect feeder",c=>c.feeder=null));
            Button("Reverse feeder",parent,"Reverse feeder polarity",14,314,292,40,()=>sim.ChangeController("Reverse feeder polarity",c=>c.feederPolarity*=-1));
            Button("Remove controller",parent,"Remove active controller",14,365,292,40,sim.RemoveController);
            Text("Keys heading",parent,"KEYBOARD",14,442,292,30,18,Palette.Accent);
            Text("Key help",parent,"Tab    Next controller\nA / D    Left / right\nSpace    Centre off\n↑ / ↓    Increase / decrease throttle\n\nActive controller has an amber outline.\nKey bindings are editable on the scene's RailwaySimulator component.",14,483,292,180,15,Palette.Muted);
        }
        void BuildStock(Transform parent)
        {
            Text("Heading",parent,"ROLLING STOCK",14,0,292,34,23,Palette.Accent);
            Text("Stock description",parent,"OO / tension-lock couplings",14,43,292,30,15,Palette.Muted);
            DragButton(parent,"0-4-0 tank locomotive\n<size=12>Four driving wheels · 32 mm wheelbase</size>",99,sim.BeginLocomotive);
            DragButton(parent,"Open mineral wagon\n<size=12>Four wheels · 36 mm wheelbase</size>",153,()=>sim.BeginWagon("open-wagon"));
            DragButton(parent,"Covered goods van\n<size=12>Four wheels · 42 mm wheelbase</size>",207,()=>sim.BeginWagon("goods-van"));
            DragButton(parent,"Uncoupling ramp\n<size=12>40 mm · straight track · select + U</size>",261,sim.BeginRamp);
            Text("Stock instructions",parent,"Drag onto clear rails. F reverses stock.\nTouch tension-lock ends to couple.\n\nStop slack couplers over a raised ramp to release them. Pulling trains stay coupled; buffers still push with hooks raised.",14,325,292,140,15);
            Button("Toggle ramp",parent,"Raise / lower selected ramp [U]",14,477,292,40,sim.ToggleSelectedRamps);
            Button("Shunting demo",parent,"Templates / shunting layouts",14,529,292,42,OpenTemplates,Palette.Green);
            Button("Remove stock",parent,"Return all rolling stock",14,583,292,40,sim.RemoveLocomotives);
            Text("Future stock",parent,"Templates include a shunting oval with coupled stock. Two- and four-wheel bogies supported.",14,634,292,40,13,Palette.Muted);
        }
        public void ShowTab(string name)
        {
            currentTab=name;
            foreach(var pair in tabs)pair.Value.SetActive(pair.Key==name);
            foreach(var pair in tabImages)pair.Value.color=pair.Key==name?Palette.Green:Palette.Ink;
        }
        static bool Number(string text,out double value)=>double.TryParse(text,NumberStyles.Float,Invariant,out value)&&!double.IsNaN(value)&&!double.IsInfinity(value);
        void SetDirection(TravelDirection direction)=>sim.SetDirection(direction);
        public void ShowPose()
        {
            if(selection==null)return;
            var t=sim.SelectedTrack;selection.text=t==null?"EXACT POSE / no selection":"EXACT POSE / "+t.spec.label;
            if(t==null)return;
            poseX.SetTextWithoutNotify(t.origin.x.ToString("R",Invariant));poseZ.SetTextWithoutNotify(t.origin.z.ToString("R",Invariant));
            poseYaw.SetTextWithoutNotify((t.yawRadians*180/Math.PI).ToString("R",Invariant));
        }
        public void Refresh()
        {
            status.text=sim.Message;
            modeText.text=sim.ViewMode==0?"WORKSHOP / physical view":sim.ViewMode==1?"ABSTRACT / track connections":"ABSTRACT / electrical conduction";
            int joins=0;foreach(var t in sim.Layout.tracks)foreach(var l in t.links)if(l.HasValue)joins++;
            overview.text=sim.Layout.tracks.Count+" track · "+sim.Session.Stock.Count()+" stock · "+sim.SelectedIds.Count+" selected | Undo "+sim.History.UndoCount+" / Redo "+sim.History.RedoCount;
            undoButton.interactable=sim.History.UndoCount>0;redoButton.interactable=sim.History.RedoCount>0;
            bool point=sim.SelectedTrack!=null&&sim.SelectedTrack.spec.IsPoint;
            pointSwitchButton.interactable=point&&!sim.HasPlacement;
            pointSwitchButton.GetComponentInChildren<TMP_Text>().text=point?"Point: "+(sim.SelectedTrack.selectedRoute==0?"Through":"Branch")+" / switch [U]":"Select a point to switch [U]";
            pointPower.gameObject.SetActive(point&&CatalogueFilter=="Point");
            if(point)
            {
                var track=sim.SelectedTrack;int route=track.selectedRoute;
                bool isolated=!track.Fault(route)&&Math.Abs(track.Drive(route))<1e-9&&Math.Abs(track.Drive(1-route))>1e-9;
                pointPower.color=isolated?Palette.Accent:Palette.Muted;
                pointPower.text=(route==0?"Through":"Branch")+" route: "+(Math.Abs(track.Drive(route))*12).ToString("0.0",Invariant)+" V\n";
                if(isolated)pointPower.text+=(route==0?"Branch":"Straight")+" heel is live; common toe is isolated.\nPower > Connect feeder; click this point.";
                else pointPower.text+=track.Fault(route)?"FAULT: check controller supplies.":"The common toe feeds the selected exit.";
            }
            var c=sim.ActiveController;
            if(c!=lastController){lastController=c;EventSystem.current?.SetSelectedGameObject(null);}
            controllerName.text=c==null?"NO ACTIVE CONTROLLER":"CONTROLLER "+(sim.Session.controllers.IndexOf(c)+1)+"  /  ACTIVE";
            controllerName.color=c!=null&&c.fault?Palette.Fault:Palette.Accent;
            feeder.text=c==null?"Drag one from Power catalogue":c.fault?"FAULT · competing supplies / polarity":c.feeder==null?"NO FEEDER / choose Connect feeder":"FEEDER / "+c.feeder.spec.label+" / "+(c.feederPolarity>0?"+ / −":"− / +");
            feeder.color=c!=null&&c.fault?Palette.Fault:Palette.Muted;
            double throttle=c?.throttle??0;dial.SetValue(throttle);percent.text=(throttle*100).ToString("0",Invariant)+"%";
            left.color=c!=null&&c.direction==TravelDirection.Left?Palette.Green:Palette.Panel;
            off.color=c==null||c.direction==TravelDirection.Off?Palette.Green:Palette.Panel;
            right.color=c!=null&&c.direction==TravelDirection.Right?Palette.Green:Palette.Panel;
            telemetry.text=(c?.voltageVolts??0).ToString("0.0",Invariant)+" V  /  "+(c?.currentAmps??0).ToString("0.00",Invariant)+" A est.  /  "+(sim.ViewMode==2?"AMBER +  /  CYAN −":"V / B diagnostic views");
        }
    }
}
