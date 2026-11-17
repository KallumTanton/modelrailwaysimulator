using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ModelRailway
{
    /// <summary>Stores the keyboard keys assigned to workshop and simulation actions.</summary>
    [Serializable]
    public sealed class RailwayKeyBindings
    {
        /// <summary>Keyboard bindings for workshop and simulation actions.</summary>
        public Key nextController = Key.Tab,
            left = Key.A,
            off = Key.Space,
            right = Key.D,
            increase = Key.UpArrow,
            decrease = Key.DownArrow;

        /// <summary>Keyboard bindings for workshop and simulation actions.</summary>
        public Key abstractView = Key.V,
            abstractLayer = Key.B,
            rotateLeft = Key.Q,
            rotateRight = Key.R,
            reverseLoco = Key.F,
            topView = Key.T,
            resetView = Key.Home;

        /// <summary>Keyboard bindings for workshop and simulation actions.</summary>
        public Key delete = Key.Delete,
            undo = Key.Z,
            redo = Key.Y,
            toggleRamp = Key.U;
    }

    /// <summary>Coordinates workshop input, model edits, simulation, and Unity views.</summary>
    public sealed partial class RailwaySimulator : MonoBehaviour
    {
        /// <summary>Ui Font for this railway Simulator.</summary>
        public TMP_FontAsset uiFont;

        /// <summary>Scene Camera for this railway Simulator.</summary>
        public Camera sceneCamera;

        /// <summary>Workshop Preview for this railway Simulator.</summary>
        public GameObject workshopPreview;

        /// <summary>Keys for this railway Simulator.</summary>
        public RailwayKeyBindings keys = new RailwayKeyBindings();

        /// <summary>History Capacity for this railway Simulator.</summary>
        [Min(1)]
        public int historyCapacity = 10;

        /// <summary>Zoom Sensitivity for this railway Simulator.</summary>
        [Min(0.0001f)]
        public float zoomSensitivity = 0.005f;

        /// <summary>Gets or sets the current editable layout session.</summary>
        /// <value>The current editable layout session.</value>
        public LayoutSession Session { get; private set; } = new LayoutSession();

        /// <summary>Gets the layout model in the current session.</summary>
        /// <value>The layout model in the current session.</value>
        public LayoutModel Layout => Session.layout;

        /// <summary>Gets the currently active controller, or null when no controller exists.</summary>
        /// <value>The currently active controller, or null when no controller exists.</value>
        public ControllerModel ActiveController =>
            Session.controllers.Count == 0
                ? null
                : Session.controllers[Math.Clamp(activeController, 0, Session.controllers.Count - 1)];

        /// <summary>Gets the primary selected track, or the first selected track.</summary>
        /// <value>The primary selected track, or the first selected track.</value>
        public TrackModel SelectedTrack =>
            Layout.tracks.FirstOrDefault(t => t.id == primarySelection && selected.Contains(t.id))
            ?? Layout.tracks.FirstOrDefault(t => selected.Contains(t.id));

        /// <summary>Gets the primary selected scenery item, or the first selected item.</summary>
        /// <value>The primary selected scenery item, or the first selected item.</value>
        public ScenicModel SelectedScenic =>
            Session.scenics.FirstOrDefault(s => s.id == primarySelection && selected.Contains(s.id))
            ?? Session.scenics.FirstOrDefault(s => selected.Contains(s.id));

        /// <summary>Gets the selected track models in layout order.</summary>
        /// <value>The selected track models in layout order.</value>
        public IEnumerable<TrackModel> SelectedTracks => Layout.tracks.Where(t => selected.Contains(t.id));

        /// <summary>Gets the stable IDs of selected layout objects.</summary>
        /// <value>The stable IDs of selected layout objects.</value>
        public IReadOnlyCollection<string> SelectedIds => selected;

        /// <summary>Gets or sets the latest user-facing workshop status or validation message.</summary>
        /// <value>The latest user-facing workshop status or validation message.</value>
        public string Message { get; private set; } = "Choose a board size, then drag from the catalogue.";

        /// <summary>Gets or sets the currently displayed workshop view mode.</summary>
        /// <value>The currently displayed workshop view mode.</value>
        public int ViewMode { get; private set; }

        /// <summary>Gets or sets elapsed simulation time in seconds.</summary>
        /// <value>Elapsed simulation time in seconds.</value>
        public double ElapsedSimulation { get; private set; }

        /// <summary>Gets or sets the number of simulation ticks processed.</summary>
        /// <value>The number of simulation ticks processed.</value>
        public int TickCount { get; private set; }

        /// <summary>Gets or sets whether workshop simulation and train motion are paused.</summary>
        /// <value>True when workshop simulation and train motion are paused; otherwise false.</value>
        public static bool IsPaused { get; internal set; }

        /// <summary>Resets pause.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPause() => IsPaused = false;

        /// <summary>Gets whether an item or connected track movement is currently held for placement.</summary>
        /// <value>True when an item or connected track movement is currently held for placement; otherwise false.</value>
        public bool HasPlacement =>
            heldTrack != null
            || heldController != null
            || heldStock != null
            || heldRamp != null
            || heldScenic != null
            || movement != null;

        /// <summary>Gets the user-facing name of the current held placement or movement.</summary>
        /// <value>The user-facing name of the current held placement or movement.</value>
        public string PlacementName =>
            heldTrack?.spec.label
            ?? heldStock?.Label
            ?? heldScenic?.Definition?.label
            ?? (
                heldController != null ? "Analogue controller"
                : heldRamp != null ? "Uncoupling ramp"
                : movement != null ? "Moving circuit"
                : connecting ? "Select feeder"
                : "Select / drag"
            );

        /// <summary>Gets the legacy single-layout save path.</summary>
        /// <value>The legacy single-layout save path.</value>
        public string SavePath => WorkshopLaunch.LegacySavePath;

        /// <summary>Gets the directory containing named layout files.</summary>
        /// <value>The directory containing named layout files.</value>
        public string NamedSavesPath => WorkshopLaunch.NamedSavesPath;

        /// <summary>Gets the stable identifier of the active named save.</summary>
        /// <value>The stable identifier of the active named save.</value>
        public string ActiveSaveId => activeSaveId;

        /// <summary>Gets the display name of the active named save.</summary>
        /// <value>The display name of the active named save.</value>
        public string ActiveSaveName => activeSaveName;

        /// <summary>Gets the named layouts currently listed by the save store.</summary>
        /// <value>The named layouts currently listed by the save store.</value>
        public IReadOnlyList<NamedLayoutSummary> SavedLayouts => SaveStore.List();

        /// <summary>Gets the default construction CSV export path.</summary>
        /// <value>The default construction CSV export path.</value>
        public string CsvPath => Path.Combine(Application.persistentDataPath, "Layouts", "garage-construction.csv");

        /// <summary>Gets the session-local undo and redo history.</summary>
        /// <value>The session-local undo and redo history.</value>
        public LayoutHistory History { get; } = new LayoutHistory();

        /// <summary>Track Views for this railway Simulator.</summary>
        readonly Dictionary<string, TrackView> trackViews = new Dictionary<string, TrackView>();

        /// <summary>Controller Views for this railway Simulator.</summary>
        readonly Dictionary<string, ControllerView> controllerViews = new Dictionary<string, ControllerView>();

        /// <summary>Stock Views for this railway Simulator.</summary>
        readonly Dictionary<string, RollingStockView> stockViews = new Dictionary<string, RollingStockView>();

        /// <summary>Ramp Views for this railway Simulator.</summary>
        readonly Dictionary<string, UncouplingRampView> rampViews = new Dictionary<string, UncouplingRampView>();

        /// <summary>Scenic Views for this railway Simulator.</summary>
        readonly Dictionary<string, ScenicView> scenicViews = new Dictionary<string, ScenicView>();

        /// <summary>Selected for this railway Simulator.</summary>
        readonly HashSet<string> selected = new HashSet<string>();

        /// <summary>Electrical for this railway Simulator.</summary>
        readonly IElectricalSystem electrical = new AnalogueDcSystem();

        /// <summary>Coupling for this railway Simulator.</summary>
        readonly CouplingSystem coupling = new CouplingSystem();

        /// <summary>Unity transforms, camera, and HUD for the workshop scene.</summary>
        Transform worldRoot,
            roomRoot,
            boardRoot,
            entities;

        /// <summary>View Camera for this railway Simulator.</summary>
        Camera viewCamera;

        /// <summary>Hud for this railway Simulator.</summary>
        RailwayHud hud;

        /// <summary>Presented Room for this railway Simulator.</summary>
        RoomDefinition presentedRoom;

        /// <summary>Stores active Controller and previous Abstract for railway Simulator.</summary>
        int activeController,
            previousAbstract = 1;

        /// <summary>Active save identity and edit context.</summary>
        string activeSaveId,
            activeSaveName,
            editBeforeSaveId,
            editBeforeSaveName;

        /// <summary>Edit Tracks Save Context for this railway Simulator.</summary>
        bool editTracksSaveContext;

        /// <summary>Active Job for this railway Simulator.</summary>
        OperatingJobProgress activeJob;

        /// <summary>Gets the progress state for the currently active operating job.</summary>
        /// <value>The progress state for the currently active operating job.</value>
        public OperatingJobProgress ActiveJob => activeJob;

        /// <summary>Gets store used to list and access named layout files.</summary>
        /// <value>Store used to list and access named layout files.</value>
        NamedLayoutStore SaveStore => WorkshopLaunch.SaveStore;

        /// <summary>Camera Target for this railway Simulator.</summary>
        Vector3 cameraTarget = new Vector3(0, 0.95f, 0);

        /// <summary>Orbit camera yaw, pitch, and distance.</summary>
        float cameraYaw,
            cameraPitch = 57,
            cameraDistance = 2.8f;

        /// <summary>Updates start for railway Simulator.</summary>
        void Start()
        {
            Application.runInBackground = true;
            if (workshopPreview)
                workshopPreview.SetActive(false);
            if (WorkshopLaunch.TryTake(out var session, out var save))
            {
                Session = session;
                activeSaveId = save?.id;
                activeSaveName = save?.name;
                Message =
                    save == null
                        ? "Choose track from the catalogue."
                        : "Loaded layout: " + save.name + ". Controllers are Off.";
            }
            worldRoot = new GameObject("Model railway workshop").transform;
            roomRoot = new GameObject("Room").transform;
            roomRoot.SetParent(worldRoot, false);
            boardRoot = new GameObject("Baseboard construction").transform;
            boardRoot.SetParent(worldRoot, false);
            entities = new GameObject("Layout entities").transform;
            entities.SetParent(worldRoot, false);
            var go = sceneCamera ? sceneCamera.gameObject : new GameObject("Workshop camera");
            viewCamera = sceneCamera ? sceneCamera : go.AddComponent<Camera>();
            go.tag = "MainCamera";
            viewCamera.clearFlags = CameraClearFlags.SolidColor;
            viewCamera.nearClipPlane = 0.01f;
            viewCamera.farClipPlane = 40;
            viewCamera.fieldOfView = 43;
            if (!go.GetComponent<AudioListener>())
                go.AddComponent<AudioListener>();
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Palette.Wall * 0.8f;
            RenderSettings.fog = false;
            var sun = new GameObject("Daylight");
            sun.transform.SetParent(worldRoot, false);
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = Palette.Paper;
            light.intensity = 1.8f;
            light.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48, -38, 0);
            var bounce = new GameObject("Window bounce");
            bounce.transform.SetParent(worldRoot, false);
            bounce.transform.position = new Vector3(-1.8f, 2.3f, -1);
            var fill = bounce.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.color = Palette.Paper;
            fill.intensity = 2;
            fill.range = 6;
            RebuildBoard();
            ResetCamera();
            hud = gameObject.AddComponent<RailwayHud>();
            hud.Build(this, uiFont);
            SyncViews();
            History.Capacity = historyCapacity;
        }

        /// <summary>Updates update for railway Simulator.</summary>
        void Update()
        {
            if (!viewCamera)
                return;
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            bool escape = keyboard?.escapeKey.wasPressedThisFrame ?? false;
            if (IsPaused)
            {
                if (escape)
                    hud.CloseModal();
                hud.Refresh();
                return;
            }
            double dt = Time.deltaTime;
            ElapsedSimulation += dt;
            TickCount++;
            History.Capacity = Math.Max(1, historyCapacity);
            History.Trim();
            if (hud.ModalOpen)
            {
                if (escape)
                    hud.CloseModal();
                electrical.Solve(Layout, Session.controllers, Session.locomotives);
                Present(0);
                hud.Refresh();
                return;
            }
            if (escape && !hud.InputFocused)
            {
                if (Landscaping)
                    HandleLandscapeEscape();
                else if (LiftActive)
                    CancelLift();
                else if (HasPlacement || Construction.Active || connecting || pendingDrag != null)
                    CancelPlacement();
                else if (MeasurementPending)
                    CancelMeasurement();
                else if (PlanningMode)
                    ExitPlanningMode();
                else if (deleteArmed)
                    deleteArmed = false;
                else
                    hud.OpenPauseMenu();
                hud.Refresh();
                return;
            }
            if (LiftActive)
            {
                if (keyboard != null && keyboard[Key.Enter].wasPressedThisFrame)
                    ApplyLift();
                if (mouse != null && !(EventSystem.current?.IsPointerOverGameObject() ?? false))
                    MoveCameraFromPointer(mouse);
                UpdateCamera();
                electrical.Solve(Layout, Session.controllers, Session.locomotives);
                Present(0);
                hud.Refresh();
                return;
            }
            if (mouse != null && keyboard != null)
            {
                bool ui = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                bool typing = hud != null && hud.InputFocused;
                if (!typing)
                {
                    if (!ui && Construction.FlexMode)
                        UpdateFlexPointer(!keyboard.shiftKey.isPressed);
                    bool ctrl = keyboard.ctrlKey.isPressed;
                    if (ctrl && keyboard[keys.undo].wasPressedThisFrame)
                    {
                        if (keyboard.shiftKey.isPressed)
                            Redo();
                        else
                            Undo();
                    }
                    else if (ctrl && keyboard[keys.redo].wasPressedThisFrame)
                        Redo();
                    if (ctrl && keyboard[Key.S].wasPressedThisFrame)
                        Save();
                    if (keyboard[keys.delete].wasPressedThisFrame)
                        DeleteSelected();
                    if (!ctrl)
                    {
                        if (!Landscaping && keyboard[Key.E].wasPressedThisFrame)
                            ToggleConstruction();
                        if (keyboard[Key.G].wasPressedThisFrame)
                            ToggleDisconnectedPlacement();
                        if (Construction.Active)
                        {
                            if (keyboard[Key.F].wasPressedThisFrame)
                                FlipConstruction();
                            if (keyboard[Key.C].wasPressedThisFrame)
                                ToggleConstructionBranch();
                            if (keyboard[Key.Enter].wasPressedThisFrame)
                                PlaceConstruction();
                        }
                        if (keyboard[keys.nextController].wasPressedThisFrame)
                            NextController();
                        if (keyboard[keys.left].wasPressedThisFrame)
                            SetDirection(TravelDirection.Left);
                        if (keyboard[keys.off].wasPressedThisFrame)
                            SetDirection(TravelDirection.Off);
                        if (keyboard[keys.right].wasPressedThisFrame)
                            SetDirection(TravelDirection.Right);
                        if (
                            ActiveController != null
                            && (keyboard[keys.increase].isPressed || keyboard[keys.decrease].isPressed)
                        )
                        {
                            BeginControlEdit();
                            double delta =
                                (keyboard[keys.increase].isPressed ? 1 : 0)
                                - (keyboard[keys.decrease].isPressed ? 1 : 0);
                            ActiveController.throttle = Math.Clamp(ActiveController.throttle + delta * dt * 0.35, 0, 1);
                        }
                        else if (!dialEditing)
                            EndControlEdit();
                        if (keyboard[keys.abstractView].wasPressedThisFrame)
                            SetView(ViewMode == 0 ? previousAbstract : 0);
                        if (keyboard[keys.abstractLayer].wasPressedThisFrame)
                            SetView(ViewMode == 1 ? 2 : 1);
                        if (keyboard[keys.toggleRamp].wasPressedThisFrame)
                            ToggleSelectedSwitches();
                        if (keyboard[keys.topView].wasPressedThisFrame)
                            ToggleTopView();
                        if (keyboard[keys.resetView].wasPressedThisFrame)
                            ResetCamera();
                        int turn =
                            (keyboard[keys.rotateRight].wasPressedThisFrame ? 1 : 0)
                            - (keyboard[keys.rotateLeft].wasPressedThisFrame ? 1 : 0);
                        if (Construction.FlexMode)
                        {
                            if (turn != 0)
                                TurnFlexExit(turn);
                        }
                        else
                            rotationRadians += turn * 22.5 * Math.PI / 180;
                        if (
                            (heldStock != null || heldScenic?.IsSignal == true)
                            && keyboard[keys.reverseLoco].wasPressedThisFrame
                        )
                            reverseStock = !reverseStock;
                    }
                }
                if (!ui && !typing)
                    MoveCameraFromPointer(mouse);
                UpdateCamera();
                if (Landscaping)
                    UpdateLandscapePointer(mouse, keyboard, ui || typing, Time.unscaledDeltaTime);
                else if (!HasPlacement && mouse.leftButton.wasPressedThisFrame && !ui && !typing)
                {
                    if (PlanningMode)
                        PlanningClick();
                    else if (Construction.FlexMode && Construction.Endpoint.HasValue)
                    {
                        UpdateFlexPointer(!keyboard.shiftKey.isPressed);
                        PlaceConstruction();
                    }
                    else if (Construction.Active)
                    {
                        if (!PickFreeEndpoint())
                            PlaceConstruction();
                    }
                    else if (connecting || keyboard.ctrlKey.isPressed || !hud.TrackTabOpen || !PickFreeEndpoint())
                        Pick(keyboard.ctrlKey.isPressed);
                }
                if (
                    !Construction.Active
                    && pendingDrag != null
                    && mouse.leftButton.isPressed
                    && !ui
                    && Vector2.Distance(pointerStart, mouse.position.ReadValue()) > 5
                )
                    StartObjectDrag();
                if (HasPlacement)
                {
                    if (PointerBoard(out var point))
                    {
                        var railPoint =
                            heldStock != null
                            || heldRamp != null
                            || heldScenic?.IsBufferStop == true
                            || (heldScenic?.IsCrossing == true && !heldScenic.CrossingOwnsTracks)
                                ? PointerElevatedRail()
                                : null;
                        UpdatePlacement(point, heldScenic != null && keyboard.shiftKey.isPressed, railPoint);
                    }
                    if (mouse.leftButton.wasReleasedThisFrame && !ui)
                        CommitPlacement();
                }
                if (mouse.leftButton.wasReleasedThisFrame)
                    pendingDrag = null;
            }
            UpdateMeasurementPreview();
            electrical.Solve(Layout, Session.controllers, Session.locomotives);
            if (!HasPlacement && !Construction.Active && !LandscapeDraft)
                coupling.Tick(Session, dt);
            activeJob?.Tick(Session);
            UpdateFollowCamera();
            Present(dt);
            hud.Refresh();
        }

        /// <summary>Applies zoom.</summary>
        /// <param name="scroll">Numeric scroll supplied to this operation.</param>
        public void ApplyZoom(float scroll)
        {
            if (scroll != 0)
                cameraDistance = Mathf.Clamp(
                    cameraDistance * Mathf.Exp(-scroll * zoomSensitivity),
                    Landscaping ? 0.04f : 0.22f,
                    12
                );
        }

        /// <summary>Moves camera From Pointer.</summary>
        /// <param name="mouse">Mouse value supplied as mouse.</param>
        void MoveCameraFromPointer(Mouse mouse)
        {
            var delta = mouse.delta.ReadValue();
            if (mouse.rightButton.isPressed)
            {
                cameraYaw += delta.x * 0.25f;
                cameraPitch = Mathf.Clamp(cameraPitch - delta.y * 0.2f, 15, 89.8f);
            }
            if (mouse.middleButton.isPressed && delta.sqrMagnitude > 0)
            {
                StopTrainFollow();
                cameraTarget +=
                    (
                        -viewCamera.transform.right * delta.x
                        - Vector3.Cross(viewCamera.transform.right, Vector3.up) * delta.y
                    )
                    * cameraDistance
                    * 0.001f;
            }
            ApplyZoom(mouse.scroll.ReadValue().y);
        }

        /// <summary>Updates next Controller for railway Simulator.</summary>
        public void NextController()
        {
            if (Session.controllers.Count == 0)
                return;
            EndControlEdit();
            activeController = (activeController + 1) % Session.controllers.Count;
        }

        /// <summary>Toggles top View.</summary>
        public void ToggleTopView()
        {
            StopTrainFollow();
            cameraPitch = cameraPitch > 85 ? 57 : 89.8f;
            UpdateCamera();
        }

        /// <summary>Resets camera.</summary>
        public void ResetCamera()
        {
            StopTrainFollow();
            cameraTarget = new Vector3(0, 0.95f, 0);
            cameraYaw = 0;
            cameraPitch = 57;
            cameraDistance = (float)Math.Max(2.8, Math.Max(Layout.widthMm * 0.00145, Layout.depthMm * 0.00155));
            UpdateCamera();
        }

        /// <summary>Sets workspace Viewport.</summary>
        /// <param name="viewport">Rect value supplied as viewport.</param>
        public void SetWorkspaceViewport(Rect viewport)
        {
            if (viewCamera)
                viewCamera.rect = viewport;
        }

        /// <summary>Updates camera.</summary>
        void UpdateCamera()
        {
            var rotation = Quaternion.Euler(cameraPitch, cameraYaw, 0);
            viewCamera.transform.SetPositionAndRotation(
                cameraTarget + rotation * new Vector3(0, 0, -cameraDistance),
                rotation
            );
        }

        /// <summary>Evaluates the point on er Board.</summary>
        /// <param name="p">Output millimetre Point stored in p.</param>
        /// <returns>True when pointer Board holds; otherwise false.</returns>
        bool PointerBoard(out MmPoint p)
        {
            var ray = viewCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            var plane = new Plane(Vector3.up, new Vector3(0, (float)RailVisual.BoardTop, 0));
            if (plane.Raycast(ray, out float hit))
            {
                var point = ray.GetPoint(hit);
                p = new MmPoint((double)point.x * 1000, (double)point.z * 1000);
                return true;
            }
            p = default;
            return false;
        }

        /// <summary>Returns view from railway Simulator.</summary>
        /// <typeparam name="T">Unity component type to add to a new workshop view object.</typeparam>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <returns>The View T returned by this operation.</returns>
        T View<T>(string name)
            where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(entities, false);
            return go.AddComponent<T>();
        }

        /// <summary>Sets message.</summary>
        /// <param name="message">Text used as the message for this operation.</param>
        public void SetMessage(string message) => Message = message;

        /// <summary>Sets view.</summary>
        /// <param name="mode">Mode index, count, or option used by this operation.</param>
        public void SetView(int mode)
        {
            if (mode != 0 && Landscaping)
                hud.CloseToolPanel();
            ViewMode = mode;
            if (mode != 0)
                previousAbstract = mode;
        }

        /// <summary>Updates present for railway Simulator.</summary>
        /// <param name="dt">Elapsed time for the update, in seconds.</param>
        void Present(double dt)
        {
            foreach (var v in trackViews.Values)
            {
                v.RefreshPose();
                v.Present(
                    ViewMode,
                    selected.Contains(v.Model.id)
                        || landscapeTracks.Contains(v.Model.id)
                        || movement != null && movement.tracks.Contains(v.Model),
                    movement == null || valid
                );
            }
            foreach (var v in controllerViews.Values)
                v.Present(v.Model == ActiveController, selected.Contains(v.Model.id));
            foreach (var v in stockViews.Values)
                if (v.Model != heldStock)
                    v.Present(dt, Session, selected.Contains(v.Model.id));
            foreach (var v in rampViews.Values)
                if (v.Model != heldRamp)
                    v.Present(selected.Contains(v.Model.id));
            foreach (var v in scenicViews.Values)
                if (v.Model != heldScenic)
                    v.Present(selected.Contains(v.Model.id));
            if (trackPreview)
                trackPreview.Present(ViewMode, true, valid, true);
            if (controllerPreview)
                controllerPreview.Present(true);
            PresentConstruction();
            PresentPlanning();
            PresentLandscapes();
        }

        /// <summary>Updates sync Views for railway Simulator.</summary>
        void SyncViews()
        {
            Sync(
                trackViews,
                Layout.tracks,
                t => t.id,
                (v, t) => v.Rebind(t),
                t =>
                {
                    var v = View<TrackView>(t.spec.label);
                    v.Build(t);
                    return v;
                }
            );
            Sync(
                controllerViews,
                Session.controllers,
                c => c.id,
                (v, c) => v.Rebind(c),
                c =>
                {
                    var v = View<ControllerView>("Analogue controller");
                    v.Build(c);
                    return v;
                }
            );
            Sync(
                stockViews,
                Session.Stock,
                s => s.id,
                (v, s) => v.Rebind(s),
                s =>
                {
                    RollingStockView v = s.Powered
                        ? (RollingStockView)View<LocomotiveView>(s.Label)
                        : View<WagonView>(s.Label);
                    v.Build(s);
                    return v;
                }
            );
            Sync(
                rampViews,
                Session.ramps,
                r => r.id,
                (v, r) => v.Rebind(r),
                r =>
                {
                    var v = View<UncouplingRampView>("Uncoupling ramp");
                    v.Build(r);
                    return v;
                }
            );
            Sync(
                scenicViews,
                Session.scenics,
                s => s.id,
                (v, s) => v.Rebind(s),
                s =>
                {
                    var v = View<ScenicView>(s.Definition.label);
                    v.Build(s);
                    return v;
                }
            );
            SyncLandscapes();
            var ids = new HashSet<string>(
                Layout
                    .tracks.Select(t => t.id)
                    .Concat(Session.controllers.Select(c => c.id))
                    .Concat(Session.Stock.Select(s => s.id))
                    .Concat(Session.ramps.Select(r => r.id))
                    .Concat(Session.scenics.Select(s => s.id))
            );
            selected.IntersectWith(ids);
            hud?.ShowPose();
        }

        /// <summary>Updates sync for railway Simulator.</summary>
        /// <typeparam name="T">Model type in the layout collection being synchronized.</typeparam>
        /// <typeparam name="V">Unity component type used to present the model.</typeparam>
        /// <param name="views">Dictionary&lt;string, V&gt; value supplied as views.</param>
        /// <param name="models">Collection of T values processed by this operation.</param>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <param name="bind">Action&lt;V, T&gt; value supplied as bind.</param>
        /// <param name="build">Func&lt;T, V&gt; value supplied as build.</param>
        static void Sync<T, V>(
            Dictionary<string, V> views,
            IEnumerable<T> models,
            Func<T, string> id,
            Action<V, T> bind,
            Func<T, V> build
        )
            where V : Component
        {
            var wanted = models.ToDictionary(id);
            foreach (string key in views.Keys.ToArray())
                if (!wanted.ContainsKey(key))
                {
                    views[key].gameObject.SetActive(false);
                    Destroy(views[key].gameObject);
                    views.Remove(key);
                }
            foreach (var pair in wanted)
                if (views.TryGetValue(pair.Key, out var view))
                    bind(view, pair.Value);
                else
                    views.Add(pair.Key, build(pair.Value));
        }

        /// <summary>Unsubscribes from input and UI callbacks when the workshop component is destroyed.</summary>
        void OnDestroy()
        {
            ResetPause();
            if (worldRoot)
                Destroy(worldRoot.gameObject);
            if (viewCamera && !sceneCamera)
                Destroy(viewCamera.gameObject);
        }
    }
}
