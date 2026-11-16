using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;
namespace ModelRailway
{
    [Serializable]
    public sealed class RailwayKeyBindings
    {
        public Key nextController=Key.Tab,left=Key.A,off=Key.Space,right=Key.D,increase=Key.UpArrow,decrease=Key.DownArrow;
        public Key abstractView=Key.V,abstractLayer=Key.B,rotateLeft=Key.Q,rotateRight=Key.R,reverseLoco=Key.F,topView=Key.T,resetView=Key.Home;
        public Key delete=Key.Delete,undo=Key.Z,redo=Key.Y,toggleRamp=Key.U;
    }
    public sealed partial class RailwaySimulator : MonoBehaviour
    {
        public TMP_FontAsset uiFont;
        public Camera sceneCamera;
        public GameObject workshopPreview;
        public RailwayKeyBindings keys=new RailwayKeyBindings();
        [Min(1)] public int historyCapacity=10;
        [Min(0.0001f)] public float zoomSensitivity=0.005f;
        public LayoutSession Session { get; private set; }=new LayoutSession();
        public LayoutModel Layout=>Session.layout;
        public ControllerModel ActiveController=>Session.controllers.Count==0?null:Session.controllers[Math.Clamp(activeController,0,Session.controllers.Count-1)];
        public TrackModel SelectedTrack=>Layout.tracks.FirstOrDefault(t=>t.id==primarySelection&&selected.Contains(t.id))??Layout.tracks.FirstOrDefault(t=>selected.Contains(t.id));
        public ScenicModel SelectedScenic=>Session.scenics.FirstOrDefault(s=>s.id==primarySelection&&selected.Contains(s.id))??Session.scenics.FirstOrDefault(s=>selected.Contains(s.id));
        public IEnumerable<TrackModel> SelectedTracks=>Layout.tracks.Where(t=>selected.Contains(t.id));
        public IReadOnlyCollection<string> SelectedIds=>selected;
        public string Message { get; private set; }="Choose a board size, then drag from the catalogue.";
        public int ViewMode { get; private set; }
        public double ElapsedSimulation { get; private set; }
        public int TickCount { get; private set; }
        public static bool IsPaused { get; internal set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPause()=>IsPaused=false;
        public bool HasPlacement=>heldTrack!=null||heldController!=null||heldStock!=null||heldRamp!=null||heldScenic!=null||movement!=null;
        public string PlacementName=>heldTrack?.spec.label??heldStock?.Label??heldScenic?.Definition?.label??(heldController!=null?"Analogue controller":heldRamp!=null?"Uncoupling ramp":movement!=null?"Moving circuit":connecting?"Select feeder":"Select / drag");
        public string SavePath=>WorkshopLaunch.LegacySavePath;
        public string NamedSavesPath=>WorkshopLaunch.NamedSavesPath;
        public string ActiveSaveId=>activeSaveId;
        public string ActiveSaveName=>activeSaveName;
        public IReadOnlyList<NamedLayoutSummary> SavedLayouts=>SaveStore.List();
        public string CsvPath=>Path.Combine(Application.persistentDataPath,"Layouts","garage-construction.csv");
        public LayoutHistory History { get; }=new LayoutHistory();
        readonly Dictionary<string,TrackView> trackViews=new Dictionary<string,TrackView>();
        readonly Dictionary<string,ControllerView> controllerViews=new Dictionary<string,ControllerView>();
        readonly Dictionary<string,RollingStockView> stockViews=new Dictionary<string,RollingStockView>();
        readonly Dictionary<string,UncouplingRampView> rampViews=new Dictionary<string,UncouplingRampView>();
        readonly Dictionary<string,ScenicView> scenicViews=new Dictionary<string,ScenicView>();
        readonly HashSet<string> selected=new HashSet<string>();
        readonly IElectricalSystem electrical=new AnalogueDcSystem();
        readonly CouplingSystem coupling=new CouplingSystem();
        Transform worldRoot,roomRoot,boardRoot,entities;Camera viewCamera;RailwayHud hud;
        RoomDefinition presentedRoom;
        int activeController,previousAbstract=1;
        string activeSaveId,activeSaveName,editBeforeSaveId,editBeforeSaveName;
        bool editTracksSaveContext;
        OperatingJobProgress activeJob;
        public OperatingJobProgress ActiveJob=>activeJob;
        NamedLayoutStore SaveStore=>WorkshopLaunch.SaveStore;
        Vector3 cameraTarget=new Vector3(0,0.95f,0);float cameraYaw,cameraPitch=57,cameraDistance=2.8f;
        void Start()
        {
            Application.runInBackground=true;if(workshopPreview)workshopPreview.SetActive(false);
            if(WorkshopLaunch.TryTake(out var session,out var save))
            {
                Session=session;activeSaveId=save?.id;activeSaveName=save?.name;
                Message=save==null?"Choose track from the catalogue.":"Loaded layout: "+save.name+". Controllers are Off.";
            }
            worldRoot=new GameObject("Model railway workshop").transform;
            roomRoot=new GameObject("Room").transform;roomRoot.SetParent(worldRoot,false);
            boardRoot=new GameObject("Baseboard construction").transform;boardRoot.SetParent(worldRoot,false);
            entities=new GameObject("Layout entities").transform;entities.SetParent(worldRoot,false);
            var go=sceneCamera?sceneCamera.gameObject:new GameObject("Workshop camera");viewCamera=sceneCamera?sceneCamera:go.AddComponent<Camera>();go.tag="MainCamera";
            viewCamera.clearFlags=CameraClearFlags.SolidColor;viewCamera.nearClipPlane=0.01f;viewCamera.farClipPlane=40;viewCamera.fieldOfView=43;
            if(!go.GetComponent<AudioListener>())go.AddComponent<AudioListener>();
            RenderSettings.skybox=null;RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=Palette.Wall*0.8f;RenderSettings.fog=false;
            var sun=new GameObject("Daylight");sun.transform.SetParent(worldRoot,false);var light=sun.AddComponent<Light>();light.type=LightType.Directional;light.color=Palette.Paper;light.intensity=1.8f;light.shadows=LightShadows.Soft;sun.transform.rotation=Quaternion.Euler(48,-38,0);
            var bounce=new GameObject("Window bounce");bounce.transform.SetParent(worldRoot,false);bounce.transform.position=new Vector3(-1.8f,2.3f,-1);var fill=bounce.AddComponent<Light>();fill.type=LightType.Point;fill.color=Palette.Paper;fill.intensity=2;fill.range=6;
            RebuildBoard();ResetCamera();
            hud=gameObject.AddComponent<RailwayHud>();hud.Build(this,uiFont);SyncViews();History.Capacity=historyCapacity;
        }
        void Update()
        {
            if(!viewCamera)return;
            var mouse=Mouse.current;var keyboard=Keyboard.current;
            bool escape=keyboard?.escapeKey.wasPressedThisFrame??false;
            if(IsPaused)
            {
                if(escape)hud.CloseModal();
                hud.Refresh();return;
            }
            double dt=Time.deltaTime;ElapsedSimulation+=dt;TickCount++;History.Capacity=Math.Max(1,historyCapacity);History.Trim();
            if(hud.ModalOpen)
            {
                if(escape)hud.CloseModal();
                electrical.Solve(Layout,Session.controllers,Session.locomotives);Present(0);hud.Refresh();return;
            }
            if(escape&&!hud.InputFocused)
            {
                if(Landscaping)HandleLandscapeEscape();
                else if(LiftActive)CancelLift();
                else if(HasPlacement||Construction.Active||connecting||pendingDrag!=null)CancelPlacement();
                else if(MeasurementPending)CancelMeasurement();
                else if(PlanningMode)ExitPlanningMode();
                else if(deleteArmed)deleteArmed=false;
                else hud.OpenPauseMenu();
                hud.Refresh();return;
            }
            if (LiftActive)
            {
                if (keyboard != null && keyboard[Key.Enter].wasPressedThisFrame) ApplyLift();
                if (mouse != null && !(EventSystem.current?.IsPointerOverGameObject() ?? false)) MoveCameraFromPointer(mouse);
                UpdateCamera();
                electrical.Solve(Layout,Session.controllers,Session.locomotives);
                Present(0); hud.Refresh(); return;
            }
            if(mouse!=null&&keyboard!=null)
            {
                bool ui=EventSystem.current!=null&&EventSystem.current.IsPointerOverGameObject();
                bool typing=hud!=null&&hud.InputFocused;
                if(!typing)
                {
                    if (!ui && Construction.FlexMode) UpdateFlexPointer(!keyboard.shiftKey.isPressed);
                    bool ctrl=keyboard.ctrlKey.isPressed;
                    if(ctrl&&keyboard[keys.undo].wasPressedThisFrame){if(keyboard.shiftKey.isPressed)Redo();else Undo();}
                    else if(ctrl&&keyboard[keys.redo].wasPressedThisFrame)Redo();
                    if(ctrl&&keyboard[Key.S].wasPressedThisFrame)Save();
                    if(keyboard[keys.delete].wasPressedThisFrame)DeleteSelected();
                    if(!ctrl)
                    {
                        if(!Landscaping&&keyboard[Key.E].wasPressedThisFrame)ToggleConstruction();
                        if(keyboard[Key.G].wasPressedThisFrame)ToggleDisconnectedPlacement();
                        if(Construction.Active)
                        {
                            if(keyboard[Key.F].wasPressedThisFrame)FlipConstruction();
                            if(keyboard[Key.C].wasPressedThisFrame)ToggleConstructionBranch();
                            if(keyboard[Key.Enter].wasPressedThisFrame)PlaceConstruction();
                        }
                        if(keyboard[keys.nextController].wasPressedThisFrame)NextController();
                        if(keyboard[keys.left].wasPressedThisFrame)SetDirection(TravelDirection.Left);
                        if(keyboard[keys.off].wasPressedThisFrame)SetDirection(TravelDirection.Off);
                        if(keyboard[keys.right].wasPressedThisFrame)SetDirection(TravelDirection.Right);
                        if(ActiveController!=null&&(keyboard[keys.increase].isPressed||keyboard[keys.decrease].isPressed))
                        {
                            BeginControlEdit();double delta=(keyboard[keys.increase].isPressed?1:0)-(keyboard[keys.decrease].isPressed?1:0);
                            ActiveController.throttle=Math.Clamp(ActiveController.throttle+delta*dt*0.35,0,1);
                        }
                        else if(!dialEditing)EndControlEdit();
                        if(keyboard[keys.abstractView].wasPressedThisFrame)SetView(ViewMode==0?previousAbstract:0);
                        if(keyboard[keys.abstractLayer].wasPressedThisFrame)SetView(ViewMode==1?2:1);
                        if(keyboard[keys.toggleRamp].wasPressedThisFrame)ToggleSelectedSwitches();
                        if(keyboard[keys.topView].wasPressedThisFrame)ToggleTopView();
                        if(keyboard[keys.resetView].wasPressedThisFrame)ResetCamera();
                        int turn=(keyboard[keys.rotateRight].wasPressedThisFrame?1:0)-(keyboard[keys.rotateLeft].wasPressedThisFrame?1:0);
                        if (Construction.FlexMode) { if (turn != 0) TurnFlexExit(turn); }
                        else rotationRadians+=turn*22.5*Math.PI/180;
                        if((heldStock!=null||heldScenic?.IsSignal==true)&&keyboard[keys.reverseLoco].wasPressedThisFrame)reverseStock=!reverseStock;
                    }
                }
                if(!ui&&!typing)
                    MoveCameraFromPointer(mouse);
                UpdateCamera();
                if (Landscaping)
                    UpdateLandscapePointer(mouse, keyboard, ui || typing, Time.unscaledDeltaTime);
                else if(!HasPlacement&&mouse.leftButton.wasPressedThisFrame&&!ui&&!typing)
                {
                    if(PlanningMode)PlanningClick();
                    else if(Construction.FlexMode && Construction.Endpoint.HasValue)
                    { UpdateFlexPointer(!keyboard.shiftKey.isPressed); PlaceConstruction(); }
                    else if(Construction.Active){if(!PickFreeEndpoint())PlaceConstruction();}
                    else if(connecting||keyboard.ctrlKey.isPressed||!hud.TrackTabOpen||!PickFreeEndpoint())Pick(keyboard.ctrlKey.isPressed);
                }
                if(!Construction.Active&&pendingDrag!=null&&mouse.leftButton.isPressed&&!ui&&Vector2.Distance(pointerStart,mouse.position.ReadValue())>5)StartObjectDrag();
                if(HasPlacement)
                {
                    if(PointerBoard(out var point))
                    {
                        var railPoint = heldStock != null || heldRamp != null || heldScenic?.IsBufferStop == true ||
                            (heldScenic?.IsCrossing == true && !heldScenic.CrossingOwnsTracks)
                            ? PointerElevatedRail() : null;
                        UpdatePlacement(point, heldScenic != null && keyboard.shiftKey.isPressed, railPoint);
                    }
                    if(mouse.leftButton.wasReleasedThisFrame&&!ui)CommitPlacement();
                }
                if(mouse.leftButton.wasReleasedThisFrame)pendingDrag=null;
            }
            UpdateMeasurementPreview();
            electrical.Solve(Layout,Session.controllers,Session.locomotives);
            if(!HasPlacement&&!Construction.Active&&!LandscapeDraft)coupling.Tick(Session,dt);
            activeJob?.Tick(Session);
            UpdateFollowCamera();
            Present(dt);hud.Refresh();
        }
        public void ApplyZoom(float scroll){if(scroll!=0)cameraDistance=Mathf.Clamp(cameraDistance*Mathf.Exp(-scroll*zoomSensitivity),Landscaping?0.04f:0.22f,12);}
        void MoveCameraFromPointer(Mouse mouse)
        {
            var delta=mouse.delta.ReadValue();
            if(mouse.rightButton.isPressed){cameraYaw+=delta.x*0.25f;cameraPitch=Mathf.Clamp(cameraPitch-delta.y*0.2f,15,89.8f);}
            if(mouse.middleButton.isPressed && delta.sqrMagnitude > 0)
            {
                StopTrainFollow();
                cameraTarget+=(-viewCamera.transform.right*delta.x-Vector3.Cross(viewCamera.transform.right,Vector3.up)*delta.y)*cameraDistance*0.001f;
            }
            ApplyZoom(mouse.scroll.ReadValue().y);
        }
        public void NextController(){if(Session.controllers.Count==0)return;EndControlEdit();activeController=(activeController+1)%Session.controllers.Count;}
        public void ToggleTopView(){StopTrainFollow();cameraPitch=cameraPitch>85?57:89.8f;UpdateCamera();}
        public void ResetCamera(){StopTrainFollow();cameraTarget=new Vector3(0,0.95f,0);cameraYaw=0;cameraPitch=57;cameraDistance=(float)Math.Max(2.8,Math.Max(Layout.widthMm*0.00145,Layout.depthMm*0.00155));UpdateCamera();}
        public void SetWorkspaceViewport(Rect viewport){if(viewCamera)viewCamera.rect=viewport;}
        void UpdateCamera(){var rotation=Quaternion.Euler(cameraPitch,cameraYaw,0);viewCamera.transform.SetPositionAndRotation(cameraTarget+rotation*new Vector3(0,0,-cameraDistance),rotation);}
        bool PointerBoard(out MmPoint p)
        {
            var ray=viewCamera.ScreenPointToRay(Mouse.current.position.ReadValue());var plane=new Plane(Vector3.up,new Vector3(0,(float)RailVisual.BoardTop,0));
            if(plane.Raycast(ray,out float hit)){var point=ray.GetPoint(hit);p=new MmPoint((double)point.x*1000,(double)point.z*1000);return true;}p=default;return false;
        }
        T View<T>(string name) where T:Component{var go=new GameObject(name);go.transform.SetParent(entities,false);return go.AddComponent<T>();}
        public void SetMessage(string message)=>Message=message;
        public void SetView(int mode){if(mode!=0&&Landscaping)hud.CloseToolPanel();ViewMode=mode;if(mode!=0)previousAbstract=mode;}
        void Present(double dt)
        {
            foreach(var v in trackViews.Values){v.RefreshPose();v.Present(ViewMode,selected.Contains(v.Model.id)||landscapeTracks.Contains(v.Model.id)||movement!=null&&movement.tracks.Contains(v.Model),movement==null||valid);}
            foreach(var v in controllerViews.Values)v.Present(v.Model==ActiveController,selected.Contains(v.Model.id));
            foreach(var v in stockViews.Values)if(v.Model!=heldStock)v.Present(dt,Session,selected.Contains(v.Model.id));
            foreach(var v in rampViews.Values)if(v.Model!=heldRamp)v.Present(selected.Contains(v.Model.id));
            foreach(var v in scenicViews.Values)if(v.Model!=heldScenic)v.Present(selected.Contains(v.Model.id));
            if(trackPreview)trackPreview.Present(ViewMode,true,valid,true);
            if(controllerPreview)controllerPreview.Present(true);
            PresentConstruction();
            PresentPlanning();
            PresentLandscapes();
        }
        void SyncViews()
        {
            Sync(trackViews,Layout.tracks,t=>t.id,(v,t)=>v.Rebind(t),t=>{var v=View<TrackView>(t.spec.label);v.Build(t);return v;});
            Sync(controllerViews,Session.controllers,c=>c.id,(v,c)=>v.Rebind(c),c=>{var v=View<ControllerView>("Analogue controller");v.Build(c);return v;});
            Sync(stockViews,Session.Stock,s=>s.id,(v,s)=>v.Rebind(s),s=>{RollingStockView v=s.Powered?(RollingStockView)View<LocomotiveView>(s.Label):View<WagonView>(s.Label);v.Build(s);return v;});
            Sync(rampViews,Session.ramps,r=>r.id,(v,r)=>v.Rebind(r),r=>{var v=View<UncouplingRampView>("Uncoupling ramp");v.Build(r);return v;});
            Sync(scenicViews,Session.scenics,s=>s.id,(v,s)=>v.Rebind(s),s=>{var v=View<ScenicView>(s.Definition.label);v.Build(s);return v;});
            SyncLandscapes();
            var ids=new HashSet<string>(Layout.tracks.Select(t=>t.id).Concat(Session.controllers.Select(c=>c.id)).Concat(Session.Stock.Select(s=>s.id)).Concat(Session.ramps.Select(r=>r.id)).Concat(Session.scenics.Select(s=>s.id)));
            selected.IntersectWith(ids);hud?.ShowPose();
        }
        static void Sync<T,V>(Dictionary<string,V> views,IEnumerable<T> models,Func<T,string> id,Action<V,T> bind,Func<T,V> build) where V:Component
        {
            var wanted=models.ToDictionary(id);
            foreach(string key in views.Keys.ToArray())if(!wanted.ContainsKey(key)){views[key].gameObject.SetActive(false);Destroy(views[key].gameObject);views.Remove(key);}
            foreach(var pair in wanted)if(views.TryGetValue(pair.Key,out var view))bind(view,pair.Value);else views.Add(pair.Key,build(pair.Value));
        }
        void OnDestroy(){ResetPause();if(worldRoot)Destroy(worldRoot.gameObject);if(viewCamera&&!sceneCamera)Destroy(viewCamera.gameObject);}
    }
}

