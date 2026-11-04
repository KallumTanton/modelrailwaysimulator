using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;
namespace ModelRailway
{
    [Serializable]
    public sealed class RailwayKeyBindings
    {
        public Key nextController = Key.Tab, left = Key.A, off = Key.Space, right = Key.D;
        public Key increase = Key.UpArrow, decrease = Key.DownArrow;
        public Key abstractView = Key.V, abstractLayer = Key.B, rotateLeft = Key.Q, rotateRight = Key.R;
        public Key reverseLoco = Key.F, topView = Key.T, resetView = Key.Home;
    }
    public sealed class RailwaySimulator : MonoBehaviour
    {
        public TMP_FontAsset uiFont;
        public Camera sceneCamera;
        public GameObject workshopPreview;
        public RailwayKeyBindings keys = new RailwayKeyBindings();
        public LayoutSession Session { get; private set; } = new LayoutSession();
        public LayoutModel Layout => Session.layout;
        public ControllerModel ActiveController => Session.controllers.Count == 0 ? null : Session.controllers[Math.Clamp(activeController,0,Session.controllers.Count-1)];
        public TrackModel SelectedTrack { get; private set; }
        public string Message { get; private set; } = "Choose a board size, then drag a piece from the catalogue.";
        public int ViewMode { get; private set; }
        public string PlacementName => placingTrack != null ? placingTrack.spec.label : placingController != null ? "Analogue controller" : placingLoco != null ? "0-4-0 tank locomotive" : connecting ? "Select feeder track" : "Select / move";
        public string SavePath => Path.Combine(Application.persistentDataPath,"Layouts","garage-layout.json");
        public string CsvPath => Path.Combine(Application.persistentDataPath,"Layouts","garage-construction.csv");
        public double ElapsedSimulation { get; private set; }
        public int TickCount { get; private set; }
        public bool HasPlacement => placingTrack != null || placingController != null || placingLoco != null;
        readonly Dictionary<TrackModel,TrackView> trackViews = new Dictionary<TrackModel,TrackView>();
        readonly Dictionary<ControllerModel,ControllerView> controllerViews = new Dictionary<ControllerModel,ControllerView>();
        readonly Dictionary<LocomotiveModel,LocomotiveView> locoViews = new Dictionary<LocomotiveModel,LocomotiveView>();
        IElectricalSystem electrical = new AnalogueDcSystem();
        Transform worldRoot, boardRoot, entities;
        Camera viewCamera; RailwayHud hud;
        TrackModel placingTrack; ControllerModel placingController; LocomotiveModel placingLoco;
        TrackView trackPreview; ControllerView controllerPreview; LocomotiveView locoPreview;
        bool existing, valid, connecting;
        MmPoint originalPosition, grabOffset;
        double originalYaw, placementYaw;
        TrackCursor originalCursor;
        bool originalPlaced;
        int activeController, previousAbstract=1;
        Vector3 cameraTarget = new Vector3(0,0.95f,0);
        float cameraYaw=0, cameraPitch=57, cameraDistance=2.8f;
        void Start()
        {
            Application.runInBackground=true;
            if(workshopPreview)workshopPreview.SetActive(false);
            worldRoot=new GameObject("Model railway workshop").transform;
            RailVisual.Room(worldRoot);
            boardRoot=new GameObject("Baseboard construction").transform;boardRoot.SetParent(worldRoot,false);
            entities=new GameObject("Layout entities").transform;entities.SetParent(worldRoot,false);
            RailVisual.Board(boardRoot,Layout);
            var cam=sceneCamera?sceneCamera.gameObject:new GameObject("Workshop camera");viewCamera=sceneCamera?sceneCamera:cam.AddComponent<Camera>();cam.tag="MainCamera";
            viewCamera.clearFlags=CameraClearFlags.SolidColor;viewCamera.backgroundColor=Palette.Floor;
            viewCamera.nearClipPlane=0.01f;viewCamera.farClipPlane=40;viewCamera.fieldOfView=43;
            viewCamera.rect=new Rect(0.225f,0.075f,0.775f,0.84f);
            if(!cam.GetComponent<AudioListener>())cam.AddComponent<AudioListener>();
            RenderSettings.skybox=null;RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=Palette.Wall*0.8f;RenderSettings.fog=false;
            var lightGo=new GameObject("Garage daylight");var light=lightGo.AddComponent<Light>();
            light.type=LightType.Directional;light.color=Palette.Paper;light.intensity=1.8f;light.shadows=LightShadows.Soft;
            lightGo.transform.rotation=Quaternion.Euler(48,-38,0);
            var fillGo=new GameObject("Window bounce");var fill=fillGo.AddComponent<Light>();fill.type=LightType.Point;
            fill.color=Palette.Paper;fill.intensity=2;fill.range=6;fillGo.transform.position=new Vector3(-1.8f,2.3f,-1);
            hud=gameObject.AddComponent<RailwayHud>();hud.Build(this,uiFont);
            UpdateCamera();
            Debug.Log("Railway workshop ready. Authoritative geometry: double millimetres; render: metres.");
        }
        void Update()
        {
            if(viewCamera==null)return;
            var mouse=Mouse.current;var keyboard=Keyboard.current;if(mouse==null||keyboard==null)return;
            bool ui=EventSystem.current!=null&&EventSystem.current.IsPointerOverGameObject();
            bool typing=EventSystem.current!=null&&EventSystem.current.currentSelectedGameObject!=null &&
                EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>()!=null;
            double dt=Time.deltaTime; ElapsedSimulation+=dt;TickCount++;
            if(!typing)
            {
                if(keyboard[Key.Escape].wasPressedThisFrame)CancelPlacement();
                if(keyboard[keys.nextController].wasPressedThisFrame && Session.controllers.Count>0)activeController=(activeController+1)%Session.controllers.Count;
                var c=ActiveController;
                if(c!=null)
                {
                    if(keyboard[keys.left].wasPressedThisFrame)c.direction=TravelDirection.Left;
                    if(keyboard[keys.off].wasPressedThisFrame)c.direction=TravelDirection.Off;
                    if(keyboard[keys.right].wasPressedThisFrame)c.direction=TravelDirection.Right;
                    if(keyboard[keys.increase].isPressed)c.throttle=Math.Min(1,c.throttle+dt*0.35);
                    if(keyboard[keys.decrease].isPressed)c.throttle=Math.Max(0,c.throttle-dt*0.35);
                }
                if(keyboard[keys.abstractView].wasPressedThisFrame)SetView(ViewMode==0?previousAbstract:0);
                if(keyboard[keys.abstractLayer].wasPressedThisFrame)SetView(ViewMode==1?2:1);
                if(keyboard[keys.topView].wasPressedThisFrame)cameraPitch=cameraPitch>85?57:89.8f;
                if(keyboard[keys.resetView].wasPressedThisFrame){cameraTarget=new Vector3(0,0.95f,0);cameraPitch=57;cameraYaw=0;cameraDistance=2.8f;}
                double rotation=(keyboard[keys.rotateRight].wasPressedThisFrame?22.5:0)-(keyboard[keys.rotateLeft].wasPressedThisFrame?22.5:0);
                if(placingTrack!=null)placementYaw+=rotation*Math.PI/180;
                if(placingLoco!=null&&keyboard[keys.reverseLoco].wasPressedThisFrame)placementYaw=placementYaw==0?Math.PI:0;
                if(keyboard[Key.Delete].wasPressedThisFrame && !HasPlacement)DeleteSelected();
                if(keyboard[Key.S].wasPressedThisFrame&&(keyboard.ctrlKey.isPressed))Save();
            }
            if(!ui&&!typing)
            {
                var delta=mouse.delta.ReadValue();
                if(mouse.rightButton.isPressed){cameraYaw+=delta.x*0.25f;cameraPitch=Mathf.Clamp(cameraPitch-delta.y*0.2f,15,89.8f);}
                if(mouse.middleButton.isPressed)
                {
                    Vector3 right=viewCamera.transform.right;Vector3 forward=Vector3.Cross(right,Vector3.up);
                    cameraTarget+=(-right*delta.x-forward*delta.y)*cameraDistance*0.001f;
                }
                float scroll=mouse.scroll.ReadValue().y;
                if(scroll!=0)cameraDistance=Mathf.Clamp(cameraDistance*Mathf.Exp(-scroll*0.001f),0.22f,12);
            }
            UpdateCamera();
            if(HasPlacement)
            {
                if(PointerBoard(out MmPoint point))UpdatePlacement(point);
                if(mouse.leftButton.wasReleasedThisFrame&&!ui)CommitPlacement();
            }
            else if(mouse.leftButton.wasPressedThisFrame&&!ui&&!typing)Pick();
            electrical.Solve(Layout,Session.controllers,Session.locomotives);
            foreach(var l in Session.locomotives){l.Tick(dt);locoViews[l].Present(dt);}
            foreach(var pair in trackViews)pair.Value.Present(ViewMode,pair.Key==SelectedTrack);
            if(trackPreview)trackPreview.Present(ViewMode,true,valid,true);
            foreach(var pair in controllerViews)pair.Value.Present(pair.Key==ActiveController);
            if(controllerPreview)controllerPreview.Present(true);
            hud.Refresh();
        }
        void UpdateCamera()
        {
            var rotation=Quaternion.Euler(cameraPitch,cameraYaw,0);
            viewCamera.transform.SetPositionAndRotation(cameraTarget+rotation*new Vector3(0,0,-cameraDistance),rotation);
        }
        bool PointerBoard(out MmPoint point)
        {
            var ray=viewCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            // Float pointer ray is an input boundary. Committed joins are recomputed from exact authored geometry.
            var plane=new Plane(Vector3.up,new Vector3(0,(float)RailVisual.BoardTop,0));
            if(plane.Raycast(ray,out float hit))
            {
                var p=ray.GetPoint(hit);point=new MmPoint((double)p.x*1000,(double)p.z*1000);return true;
            }
            point=default;return false;
        }
        T View<T>(string name) where T:Component
        {var go=new GameObject(name);go.transform.SetParent(entities,false);return go.AddComponent<T>();}
        public void SetMessage(string message)=>Message=message;
        public void SetView(int mode){ViewMode=mode;if(mode!=0)previousAbstract=mode;}
        public void BeginTrack(TrackDefinition definition)
        {
            CancelPlacement();placingTrack=new TrackModel(definition,new MmPoint(0,0));placementYaw=0;
            trackPreview=View<TrackView>("Placing "+definition.label);trackPreview.Build(placingTrack);
            Message="Drag onto the board. Q / R rotates 22.5°. Touch an endpoint, then release to snap. Esc cancels.";
        }
        public void BeginController()
        {
            CancelPlacement();placingController=new ControllerModel();controllerPreview=View<ControllerView>("Placing controller");controllerPreview.Build(placingController);
            Message="Drag the analogue controller onto the baseboard, then release.";
        }
        public void BeginLocomotive()
        {
            CancelPlacement();placingLoco=new LocomotiveModel();placementYaw=0;locoPreview=View<LocomotiveView>("Placing 0-4-0");locoPreview.Build(placingLoco);
            Message="Drag onto track. Both axles must fit. F reverses the locomotive. Release to place.";
        }
        void Pick()
        {
            var ray=viewCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            if(Physics.Raycast(ray,out var hit,50))
            {
                var track=hit.collider.GetComponentInParent<TrackView>();
                if(track!=null)
                {
                    if(connecting){ActiveController.feeder=track.Model;connecting=false;Message="Controller connected to "+track.Model.spec.label+".";return;}
                    SelectedTrack=track.Model;hud.ShowPose();
                    if(IsOccupied(SelectedTrack)){Message="Remove the locomotive before moving track in its connected circuit.";return;}
                    existing=true;placingTrack=SelectedTrack;originalPosition=placingTrack.origin;originalYaw=placingTrack.yawRadians;
                    placementYaw=originalYaw;PointerBoard(out var point);grabOffset=point-placingTrack.origin;Layout.Disconnect(placingTrack);
                    trackPreview=trackViews[placingTrack];trackViews.Remove(placingTrack);Layout.tracks.Remove(placingTrack);
                    return;
                }
                var controller=hit.collider.GetComponentInParent<ControllerView>();
                if(controller!=null)
                {
                    activeController=Session.controllers.IndexOf(controller.Model);
                    existing=true;placingController=controller.Model;originalPosition=placingController.position;
                    PointerBoard(out var point);grabOffset=point-placingController.position;controllerPreview=controllerViews[placingController];
                    controllerViews.Remove(placingController);Session.controllers.Remove(placingController);hud.ShowTab("Power");return;
                }
                var loco=hit.collider.GetComponentInParent<LocomotiveView>();
                if(loco!=null)
                {
                    existing=true;placingLoco=loco.Model;originalCursor=placingLoco.cursor;originalPlaced=placingLoco.placed;
                    placingLoco.dragging=true;placingLoco.speedMmPerSecond=0;locoPreview=locoViews[placingLoco];
                    locoViews.Remove(placingLoco);Session.locomotives.Remove(placingLoco);placementYaw=originalCursor.forward<0?Math.PI:0;
                    return;
                }
            }
        }
        bool IsOccupied(TrackModel track)
        {
            var component=Layout.Component(track);
            foreach(var l in Session.locomotives)if(l.placed&&component.Contains(l.cursor.track))return true;
            return false;
        }
        void UpdatePlacement(MmPoint point)
        {
            if(placingTrack!=null)
            {
                placingTrack.origin=point-grabOffset;placingTrack.yawRadians=placementYaw;Layout.SnapPose(placingTrack);
                valid=Layout.Fits(placingTrack);trackPreview.RefreshPose();
            }
            else if(placingController!=null)
            {
                placingController.position=point-grabOffset;
                valid=Math.Abs(placingController.position.x)+70<=Layout.widthMm/2&&Math.Abs(placingController.position.z)+50<=Layout.depthMm/2;
                controllerPreview.Present(true);
            }
            else if(placingLoco!=null)
            {
                valid=Layout.Nearest(point,out var at);
                if(valid){at.forward=placementYaw==0?1:-1;valid=placingLoco.CanOccupy(at);}
                if(valid){placingLoco.cursor=at;placingLoco.placed=true;placingLoco.dragging=false;locoPreview.Present(0);placingLoco.dragging=true;}
                else locoPreview.Preview(point,false);
            }
        }
        public void CommitPlacement()
        {
            if(!valid){Message="Placement does not fit. Keep every rail and wheelset on the board / track.";return;}
            if(placingTrack!=null)
            {
                Layout.tracks.Add(placingTrack);int joins=Layout.ConnectTouching(placingTrack);trackViews.Add(placingTrack,trackPreview);SelectedTrack=placingTrack;
                Message=$"Placed {placingTrack.spec.label}. {joins} endpoint connection(s).";placingTrack=null;trackPreview=null;hud.ShowPose();
            }
            else if(placingController!=null)
            {
                Session.controllers.Add(placingController);controllerViews.Add(placingController,controllerPreview);activeController=Session.controllers.Count-1;
                placingController=null;controllerPreview=null;Message="Controller placed. Choose Connect feeder, then click a track.";hud.ShowTab("Power");
            }
            else if(placingLoco!=null)
            {
                placingLoco.placed=true;placingLoco.dragging=false;Session.locomotives.Add(placingLoco);locoViews.Add(placingLoco,locoPreview);
                placingLoco=null;locoPreview=null;Message="Locomotive placed. Select direction and increase the controller dial.";
            }
            existing=false;valid=false;grabOffset=default;
        }
        public void CancelPlacement()
        {
            if(existing)
            {
                if(placingTrack!=null){placingTrack.origin=originalPosition;placingTrack.yawRadians=originalYaw;Layout.tracks.Add(placingTrack);Layout.ConnectTouching(placingTrack);trackPreview.RefreshPose();trackViews[placingTrack]=trackPreview;}
                if(placingController!=null){placingController.position=originalPosition;Session.controllers.Add(placingController);controllerViews[placingController]=controllerPreview;}
                if(placingLoco!=null){placingLoco.cursor=originalCursor;placingLoco.placed=originalPlaced;placingLoco.dragging=false;Session.locomotives.Add(placingLoco);locoViews[placingLoco]=locoPreview;}
            }
            else
            {
                if(trackPreview)Destroy(trackPreview.gameObject);if(controllerPreview)Destroy(controllerPreview.gameObject);if(locoPreview)Destroy(locoPreview.gameObject);
            }
            placingTrack=null;placingController=null;placingLoco=null;trackPreview=null;controllerPreview=null;locoPreview=null;
            existing=false;valid=false;connecting=false;grabOffset=default;
        }
        public void ConnectFeeder()
        {
            CancelPlacement();if(ActiveController==null){Message="Place a controller first.";return;}
            connecting=true;Message="Click a track to attach the active controller's feeder. Esc cancels.";
        }
        public void RemoveController()
        {
            CancelPlacement();var c=ActiveController;if(c==null)return;
            Destroy(controllerViews[c].gameObject);controllerViews.Remove(c);Session.controllers.Remove(c);activeController=0;Message="Controller removed.";
        }
        public void RemoveLocomotives()
        {
            CancelPlacement();foreach(var v in locoViews.Values)Destroy(v.gameObject);locoViews.Clear();Session.locomotives.Clear();Message="Rolling stock returned to catalogue.";
        }
        public void DeleteSelected()
        {
            if(SelectedTrack==null)return;if(IsOccupied(SelectedTrack)){Message="Remove rolling stock before editing this circuit.";return;}
            Layout.Disconnect(SelectedTrack);Layout.tracks.Remove(SelectedTrack);
            foreach(var c in Session.controllers)if(c.feeder==SelectedTrack)c.feeder=null;
            Destroy(trackViews[SelectedTrack].gameObject);trackViews.Remove(SelectedTrack);SelectedTrack=null;Message="Track removed.";
        }
        public void ApplyPose(double xMm,double zMm,double yawDegrees)
        {
            if(SelectedTrack==null||HasPlacement)return;
            if(IsOccupied(SelectedTrack)){Message="Remove rolling stock before editing this circuit.";return;}
            if(!double.IsFinite(xMm)||!double.IsFinite(zMm)||!double.IsFinite(yawDegrees)){Message="Enter finite measurements.";return;}
            var p=SelectedTrack.origin;double yaw=SelectedTrack.yawRadians;Layout.Disconnect(SelectedTrack);
            SelectedTrack.origin=new MmPoint(xMm,zMm);SelectedTrack.yawRadians=yawDegrees*Math.PI/180;
            if(!Layout.Fits(SelectedTrack)){SelectedTrack.origin=p;SelectedTrack.yawRadians=yaw;Message="Pose extends beyond board.";}
            else Message="Exact double-precision pose applied.";
            Layout.ConnectTouching(SelectedTrack);trackViews[SelectedTrack].RefreshPose();hud.ShowPose();
        }
        public void ResizeBoard(double widthMm,double depthMm)
        {
            CancelPlacement();
            if(!double.IsFinite(widthMm)||!double.IsFinite(depthMm)||widthMm<300||depthMm<300||widthMm>4500||depthMm>5500){Message="Garage board: width 300–4500 mm; depth 300–5500 mm.";return;}
            double w=Layout.widthMm,d=Layout.depthMm;Layout.widthMm=widthMm;Layout.depthMm=depthMm;
            foreach(var t in Layout.tracks)if(!Layout.Fits(t)){Layout.widthMm=w;Layout.depthMm=d;Message="Board cannot shrink past existing track.";return;}
            foreach(var c in Session.controllers)if(Math.Abs(c.position.x)+70>widthMm/2||Math.Abs(c.position.z)+50>depthMm/2)
            {Layout.widthMm=w;Layout.depthMm=d;Message="Board cannot shrink past a controller.";return;}
            foreach(Transform child in boardRoot)Destroy(child.gameObject);RailVisual.Board(boardRoot,Layout);Message=$"Hardwood board: {widthMm:0.###} × {depthMm:0.###} × 12 mm. Legs: 1000 mm.";
        }
        public void Save()
        {
            CancelPlacement();try{LayoutPersistence.SaveAtomic(SavePath,LayoutPersistence.Serialize(Session));Message="Saved full-precision layout: "+SavePath;}
            catch(Exception e){Message="Save failed: "+e.Message;}
        }
        public void Load()
        {
            try
            {
                var loaded=LayoutPersistence.Deserialize(File.ReadAllText(SavePath));CancelPlacement();
                foreach(var v in trackViews.Values)Destroy(v.gameObject);foreach(var v in controllerViews.Values)Destroy(v.gameObject);foreach(var v in locoViews.Values)Destroy(v.gameObject);
                trackViews.Clear();controllerViews.Clear();locoViews.Clear();Session=loaded;SelectedTrack=null;activeController=0;
                foreach(Transform child in boardRoot)Destroy(child.gameObject);RailVisual.Board(boardRoot,Layout);
                foreach(var t in Layout.tracks){var v=View<TrackView>(t.spec.label);v.Build(t);trackViews.Add(t,v);}
                foreach(var c in Session.controllers){c.direction=TravelDirection.Off;var v=View<ControllerView>("Analogue controller");v.Build(c);controllerViews.Add(c,v);}
                foreach(var l in Session.locomotives){var v=View<LocomotiveView>("0-4-0 locomotive");v.Build(l);locoViews.Add(l,v);}
                Message="Layout loaded. Controllers set to Off.";hud.ShowPose();
            }
            catch(Exception e){Message="Load failed: "+e.Message;}
        }
        public void ExportCsv()
        {
            try{LayoutPersistence.SaveAtomic(CsvPath,LayoutPersistence.ConstructionCsv(Layout));Message="Construction CSV exported: "+CsvPath;}
            catch(Exception e){Message="Export failed: "+e.Message;}
        }
        public void CreateDemo()
        {
            CancelPlacement();
            if(Layout.tracks.Count>0||Session.controllers.Count>0){Message="Starter circle requires an empty board. Existing work has been preserved.";return;}
            if(Layout.widthMm<1000||Layout.depthMm<1100){Message="Use at least a 1000 × 1100 mm board for the starter circle.";return;}
            for(int i=0;i<8;i++)
            {
                double a=i*Math.PI/4;var spec=RailwayCatalogue.Track("r2-45");
                var t=new TrackModel(spec,new MmPoint(-438,0)+spec.Point(spec.LengthMm*i).Rotate(0),a);
                Layout.tracks.Add(t);var v=View<TrackView>(spec.label);v.Build(t);trackViews.Add(t,v);
                Layout.ConnectTouching(t);
            }
            var controller=new ControllerModel{position=new MmPoint(0,-Layout.depthMm/2+80),feeder=Layout.tracks[0]};
            Session.controllers.Add(controller);var cv=View<ControllerView>("Analogue controller");cv.Build(controller);controllerViews.Add(controller,cv);
            var loco=new LocomotiveModel{placed=true,cursor=new TrackCursor(Layout.tracks[0],100,1)};
            loco.CanOccupy(loco.cursor,loco.axles);Session.locomotives.Add(loco);var lv=View<LocomotiveView>("0-4-0 locomotive");lv.Build(loco);locoViews.Add(loco,lv);
            Message="Starter circle ready. D = right, A = left, Space = off. Hold ↑ to increase throttle.";hud.ShowTab("Power");
        }
        void OnDestroy()
        {
            if(worldRoot)Destroy(worldRoot.gameObject);
            if(viewCamera)Destroy(viewCamera.gameObject);
        }
    }
}

