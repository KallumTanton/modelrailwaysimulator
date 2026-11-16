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
    public sealed partial class RailwayHud : MonoBehaviour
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
        GameObject saveNameModal,loadLayoutsModal,activeModal;
        Action modalBack, saveCompleted;
        TMP_InputField saveNameInput;
        TMP_Text saveNameFeedback,loadLayoutsFeedback;
        RectTransform savedLayoutsContent;
        TMP_Text activeSaveLabel;
        public bool ModalOpen=>activeModal!=null&&activeModal.activeSelf;
        readonly List<TMP_InputField> textInputs=new List<TMP_InputField>();
        public bool InputFocused { get {
            textInputs.RemoveAll(f=>!f);
            if(textInputs.Any(f=>f.isActiveAndEnabled&&f.isFocused))return true;
            var events=UnityEngine.EventSystems.EventSystem.current;if(!events)return false;
            var selected=events.currentSelectedGameObject;if(!selected)return false;
            var tmp=selected.GetComponentInParent<TMP_InputField>();var legacy=selected.GetComponentInParent<UnityEngine.UI.InputField>();
            return tmp&&tmp.isFocused||legacy&&legacy.isFocused;
        } }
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
            if(click!=null)button.onClick.AddListener(()=>{EventSystem.current?.SetSelectedGameObject(null);click();});
            return button;
        }
        TMP_InputField Input(string name,Transform parent,string value,float x,float y,float w)
        {
            var image=Panel(name,parent,x,y,w,37,Palette.Ink,true);var field=image.gameObject.AddComponent<TMP_InputField>();
            var area=Rect("Text viewport",image.transform,7,2,w-14,33);area.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var text=Text("Value",area,value,0,0,w-14,33,16);text.alignment=TextAlignmentOptions.MidlineLeft;
            field.textViewport=area;field.textComponent=(TextMeshProUGUI)text;field.text=value;
            field.contentType=TMP_InputField.ContentType.Standard;field.characterLimit=80;field.lineType=TMP_InputField.LineType.SingleLine;
            field.selectionColor=Palette.Green;textInputs.Add(field);return field;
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
            scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=0;
            var eventGo=new GameObject("Workshop EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));eventGo.transform.SetParent(transform,false);
            BuildDesktopShell();
            BuildTemplates();
            BuildNamedSaveDialogs();
            BuildPauseMenus();
            ShowTab("Track");
            RefreshActiveSaveName();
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
            OpenModal(templatesModal);
            templateFeedback.text="Current board: "+sim.Layout.widthMm.ToString("0.###",Invariant)+" × "+sim.Layout.depthMm.ToString("0.###",Invariant)+" mm. Controllers in new layouts start Off.";
        }
        public void CloseTemplates()
        {if(activeModal==templatesModal)CloseModal();else templatesModal.SetActive(false);}
        void OpenModal(GameObject modal, Action back=null)
        {
            if(!ModalOpen)sim.PrepareForModal();
            if(activeModal&&activeModal!=modal)activeModal.SetActive(false);
            activeModal=modal;modalBack=back;workshopInput.interactable=false;modal.SetActive(true);modal.transform.SetAsLastSibling();
            EventSystem.current?.SetSelectedGameObject(null);
        }
        public void CloseModal()
        {
            if(modalBack!=null){modalBack();return;}
            if(activeModal)activeModal.SetActive(false);
            activeModal=null;workshopInput.interactable=true;RailwaySimulator.IsPaused=false;EventSystem.current?.SetSelectedGameObject(null);
        }
        public void OpenSaveNameDialog()=>OpenSaveNameDialog(null,null);
        void OpenSaveNameDialog(Action completed, Action back)
        {
            saveCompleted=completed;saveNameInput.SetTextWithoutNotify("");saveNameFeedback.text="";OpenModal(saveNameModal,back);saveNameInput.Select();saveNameInput.ActivateInputField();
        }
        public void RefreshActiveSaveName()
        {
            if(!activeSaveLabel)return;
            string name=sim?.ActiveSaveName;
            activeSaveLabel.text=string.IsNullOrEmpty(name)?"UNSAVED LAYOUT":"SAVED · "+name;
            activeSaveLabel.color=string.IsNullOrEmpty(name)?Palette.Muted:Palette.Accent;
        }
        void CommitSaveName()
        {
            if(!sim.CreateNamedSave(saveNameInput.text)){saveNameFeedback.text=sim.Message;return;}
            var completed=saveCompleted;saveCompleted=null;
            if(completed!=null)completed();
            else CloseModal();
        }
        void RefreshSavedLayouts()
        {
            foreach(Transform child in savedLayoutsContent){child.gameObject.SetActive(false);Destroy(child.gameObject);}
            try
            {
                var saves=sim.SavedLayouts;
                if(saves.Count==0)
                {
                    var empty=Text("No saved layouts",savedLayoutsContent,"No named layouts yet. Save this layout to create one.",8,0,650,48,15,Palette.Muted);
                    empty.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight=48;
                    return;
                }
                foreach(var save in saves)
                {
                    string safeName=(save.name??"").Replace("&","&amp;").Replace("<","&lt;").Replace(">","&gt;");
                    string when=DateTime.TryParse(save.savedAtUtc,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var date)
                        ?date.ToLocalTime().ToString("dd MMM yyyy  HH:mm",CultureInfo.CurrentCulture):"Saved layout";
                    bool current=save.id==sim.ActiveSaveId;
                    string label="<b>"+safeName+"</b>\n<size=12>"+(save.available?when:save.error??"Unavailable")+(current?"  ·  CURRENT":"")+"</size>";
                    System.Action load=null;
                    if(save.available)load=()=>ConfirmDeparture(()=>LoadFromPause(save.id));
                    var row=Button("Saved layout "+save.id,savedLayoutsContent,label,0,0,680,58,load,
                        current?Palette.Green:save.available?Palette.Panel:Palette.Ink);
                    row.interactable=save.available;
                    var rowText=row.GetComponentInChildren<TMP_Text>();rowText.fontSize=14;rowText.textWrappingMode=TextWrappingModes.Normal;
                    rowText.rectTransform.sizeDelta=new Vector2(660,58);
                    var element=row.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();element.preferredWidth=680;element.preferredHeight=58;
                }
            }
            catch(Exception e){loadLayoutsFeedback.text="Could not list saved layouts: "+e.Message;}
        }
        TMP_Text roomDescription;
        void ShowRoom()
        {
            if(roomDescription)roomDescription.text=sim.Layout.Room.Name+" · "+sim.Layout.Room.SizeLabel+" · "+(RoomDefinition.QuarterTurns(sim.Layout.RoomYawRadians)*90)+"°";
        }
        public void ShowBoardDimensions()
        {width.SetTextWithoutNotify(sim.Layout.widthMm.ToString("R",Invariant));depth.SetTextWithoutNotify(sim.Layout.depthMm.ToString("R",Invariant));ShowFittingLimits();ShowRoom();}
        public void ShowFittingLimits()
        {jointLimit?.SetTextWithoutNotify(sim.Layout.fitting.defaultProfile.longitudinalAdjustmentPerJointMm.ToString("R",Invariant));circuitLimit?.SetTextWithoutNotify(sim.Layout.fitting.defaultProfile.maximumCircuitAdjustmentMm.ToString("R",Invariant));}
        void BuildPower(Transform parent)
        {
            Text("Heading",parent,"POWER & CONTROL",14,0,292,34,23,Palette.Accent);
            Text("Power description",parent,"Two-rail analogue DC\nFeed any track to power its connected circuit.",14,45,292,80,16,Palette.Muted);
            DragButton(parent,"Analogue controller\n<size=12>Direction switch + 270° throttle</size>",139,sim.BeginController);
            Button("Connect feeder",parent,"Connect feeder → select track",14,207,292,45,sim.ConnectFeeder,Palette.Green);
            Button("Disconnect feeder",parent,"Disconnect feeder",14,263,292,40,()=>sim.ChangeController("Disconnect feeder",c=>c.feeder=null));
            Button("Reverse feeder",parent,"Reverse feeder polarity",14,314,292,40,()=>sim.ChangeController("Reverse feeder polarity",c=>c.feederPolarity*=-1));
            Button("Remove controller",parent,"Remove active controller",14,365,292,40,sim.RemoveController);
            Text("Signals heading",parent,"SIGNALS",14,428,292,26,18,Palette.Accent);
            DragButton(parent,"Semaphore signal\n<size=12>Stop / clear · select + U</size>",460,()=>sim.BeginScenic("signal-semaphore")).name="Power semaphore signal";
            DragButton(parent,"Three-aspect light signal\n<size=12>Stop / caution / clear · select + U</size>",514,()=>sim.BeginScenic("signal-light")).name="Power light signal";
            Text("Keys heading",parent,"KEYBOARD",14,593,292,30,18,Palette.Accent);
            Text("Key help",parent,"Tab    Next controller\nA / D    Left / right\nSpace    Centre off\n↑ / ↓    Increase / decrease throttle\n\nActive controller has an amber outline.\nKey bindings are editable on the scene's RailwaySimulator component.",14,634,292,180,15,Palette.Muted);
        }
        void BuildStock(Transform parent)
        {
            Text("Heading",parent,"ROLLING STOCK",14,0,292,34,23,Palette.Accent);
            Text("Stock description",parent,"OO · Radius / clearance W × H / weight",14,43,292,40,14,Palette.Muted);
            float y = 91;
            foreach (var part in RollingStockCatalogue.Parts)
            {
                string label = FormattableString.Invariant(
                    $"{part.Label}\n<size=12>R{part.MinimumRadiusMm:0} · {part.ClearanceWidthMm:0} × {part.ClearanceHeightMm:0} mm · {part.WeightGrams:0} g</size>");
                var entry = DragButton(parent,label,y,()=>sim.BeginStock(part.Id));
                entry.name = "Stock " + part.Id;
                y += 54;
            }
            DragButton(parent,"Uncoupling ramp\n<size=12>40 mm · straight track · select + U</size>",y,sim.BeginRamp);
            Text("Stock instructions",parent,"Drag onto clear rails. F reverses stock.\nTouch tension-lock ends to couple.\n\nStop slack couplers over a raised ramp to release them. Pulling trains stay coupled; buffers still push with hooks raised.",14,y+64,292,140,15);
            Button("Toggle ramp",parent,"Raise / lower selected ramp [U]",14,y+216,292,40,sim.ToggleSelectedRamps);
            Button("Shunting demo",parent,"Templates / shunting layouts",14,y+268,292,42,OpenTemplates,Palette.Green);
            Button("Remove stock",parent,"Return all rolling stock",14,y+322,292,40,sim.RemoveLocomotives);
        }
        public void ShowTab(string name)
        {
            if(name=="Stock")name="Rolling Stock";
            if(name=="Plan")name="Planning";
            if(!tabs.ContainsKey(name))return;
            if(name!="Planning"&&sim.PlanningMode)sim.ExitPlanningMode();
            if (name != "Landscape") sim.ExitLandscaping();
            currentTab=name;
            foreach(var pair in tabs)pair.Value.SetActive(pair.Key==name);
            toolPanel.SetActive(true);
            toolTitle.text=name.ToUpperInvariant();
            foreach(var pair in tabImages)pair.Value.color=(pair.Key==name||name=="Landscape"&&pair.Key=="Scenics")?Palette.Green:Palette.Ink;
            EventSystem.current?.SetSelectedGameObject(null);
        }
        static bool Number(string text,out double value)=>double.TryParse(text,NumberStyles.Float,Invariant,out value)&&!double.IsNaN(value)&&!double.IsInfinity(value);
        void SetDirection(TravelDirection direction)=>sim.SetDirection(direction);
        public void ShowPose()
        {
            if(selection==null)return;
            var t=sim.SelectedTrack;var scenic=sim.SelectedScenic;
            selection.text=t!=null?"EXACT POSE / "+t.spec.label:scenic!=null?"SCENIC / "+scenic.Definition.label:"EXACT POSE / no selection";
            if(t==null)return;
            poseX.SetTextWithoutNotify(t.origin.x.ToString("R",Invariant));poseZ.SetTextWithoutNotify(t.origin.z.ToString("R",Invariant));
            poseYaw.SetTextWithoutNotify((t.yawRadians*180/Math.PI).ToString("R",Invariant));
        }
        public void Refresh()
        {
            RefreshDesktopShell();
            RefreshLandscape();
            RefreshConstructionControls();
            RefreshPlanning();
            if(currentTab=="Jobs")RefreshJobs();
            modeText.text=sim.ViewMode==0?"WORKSHOP / physical view":sim.ViewMode==1?"ABSTRACT / track connections":"ABSTRACT / electrical conduction";
            if(sim.FollowTarget is RollingStockModel following)modeText.text="FOLLOWING / "+following.Label;
            int joins=0;foreach(var t in sim.Layout.tracks)foreach(var l in t.links)if(l.HasValue)joins++;
            overview.text=sim.Layout.tracks.Count+" track · "+sim.Session.Stock.Count()+" stock · "+sim.Session.scenics.Count+" scenic · "+sim.SelectedIds.Count+" selected | Undo "+sim.History.UndoCount+" / Redo "+sim.History.RedoCount;
            undoButton.interactable=sim.History.UndoCount>0;redoButton.interactable=sim.History.RedoCount>0;
            bool point=sim.SelectedTrack!=null&&sim.SelectedTrack.spec.IsPoint;
            var signal=sim.SelectedScenic;
            bool hasSignal=signal?.IsSignal==true;
            bool hasCrossing=signal?.IsCrossing==true;
            pointSwitchButton.interactable=(point||hasSignal||hasCrossing)&&!sim.HasPlacement;
            pointSwitchButton.GetComponentInChildren<TMP_Text>().text=hasCrossing?
                (signal.CrossingClosed?"Road closed / open [U]":"Road open / close [U]"):
                hasSignal?"Signal: "+signal.AspectLabel+" / cycle [U]":
                point?"Point: "+(sim.SelectedTrack.selectedRoute==0?"Through":"Branch")+" / switch [U]":"Select a point, signal or crossing [U]";
            pointPower.gameObject.SetActive(true);
            if(hasSignal||hasCrossing){pointPower.text=signal.Definition.label;pointPower.color=Palette.Muted;}
            else if(!point){pointPower.text="Select a turnout to inspect its route and power.";pointPower.color=Palette.Muted;}
            else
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
