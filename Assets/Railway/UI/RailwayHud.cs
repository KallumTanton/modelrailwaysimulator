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
    /// <summary>Builds and updates the workshop user interface.</summary>
    public sealed partial class RailwayHud : MonoBehaviour
    {
        /// <summary>Sim for this railway Hud.</summary>
        RailwaySimulator sim;

        /// <summary>Font for this railway Hud.</summary>
        TMP_FontAsset font;

        /// <summary>Canvas for this railway Hud.</summary>
        RectTransform canvas;

        /// <summary>Tabs for this railway Hud.</summary>
        readonly Dictionary<string, GameObject> tabs = new Dictionary<string, GameObject>();

        /// <summary>Tab Images for this railway Hud.</summary>
        readonly Dictionary<string, UnityEngine.UI.Image> tabImages = new Dictionary<string, UnityEngine.UI.Image>();

        /// <summary>Text labels used to present workshop status and controls.</summary>
        TMP_Text status,
            telemetry,
            controllerName,
            percent,
            feeder,
            selection,
            modeText,
            overview;

        /// <summary>Cached Unity UI elements used to build and update the workshop HUD.</summary>
        TMP_InputField width,
            depth,
            poseX,
            poseZ,
            poseYaw,
            historyLimit,
            jointLimit,
            circuitLimit;

        /// <summary>Cached Unity UI elements used to build and update the workshop HUD.</summary>
        UnityEngine.UI.Button undoButton,
            redoButton;

        /// <summary>Point Switch Button for this railway Hud.</summary>
        UnityEngine.UI.Button pointSwitchButton;

        /// <summary>Point Power for this railway Hud.</summary>
        TMP_Text pointPower;

        /// <summary>Catalogue Buttons for this railway Hud.</summary>
        readonly Dictionary<string, UnityEngine.UI.Button> catalogueButtons =
            new Dictionary<string, UnityEngine.UI.Button>();

        /// <summary>Filter Buttons for this railway Hud.</summary>
        readonly Dictionary<string, UnityEngine.UI.Image> filterButtons =
            new Dictionary<string, UnityEngine.UI.Image>();

        /// <summary>Gets or sets catalogue Filter for railway Hud.</summary>
        /// <value>Catalogue Filter for railway Hud.</value>
        public string CatalogueFilter { get; private set; } = "Straight";

        /// <summary>Dial for this railway Hud.</summary>
        RotaryDial dial;

        /// <summary>Templates Modal for this railway Hud.</summary>
        GameObject templatesModal;

        /// <summary>Workshop Input for this railway Hud.</summary>
        CanvasGroup workshopInput;

        /// <summary>Template Feedback for this railway Hud.</summary>
        TMP_Text templateFeedback;

        /// <summary>Cached Unity UI elements used to build and update the workshop HUD.</summary>
        GameObject saveNameModal,
            loadLayoutsModal,
            activeModal;

        /// <summary>Cached Unity UI elements used to build and update the workshop HUD.</summary>
        Action modalBack,
            saveCompleted;

        /// <summary>Save Name Input for this railway Hud.</summary>
        TMP_InputField saveNameInput;

        /// <summary>Cached Unity UI elements used to build and update the workshop HUD.</summary>
        TMP_Text saveNameFeedback,
            loadLayoutsFeedback;

        /// <summary>Saved Layouts Content for this railway Hud.</summary>
        RectTransform savedLayoutsContent;

        /// <summary>Active Save Label for this railway Hud.</summary>
        TMP_Text activeSaveLabel;

        /// <summary>Gets modal Open for railway Hud.</summary>
        /// <value>Modal Open for railway Hud.</value>
        public bool ModalOpen => activeModal != null && activeModal.activeSelf;

        /// <summary>Text Inputs for this railway Hud.</summary>
        readonly List<TMP_InputField> textInputs = new List<TMP_InputField>();

        /// <summary>Gets input Focused for railway Hud.</summary>
        /// <value>Input Focused for railway Hud.</value>
        public bool InputFocused
        {
            get
            {
                textInputs.RemoveAll(f => !f);
                if (textInputs.Any(f => f.isActiveAndEnabled && f.isFocused))
                    return true;
                var events = UnityEngine.EventSystems.EventSystem.current;
                if (!events)
                    return false;
                var selected = events.currentSelectedGameObject;
                if (!selected)
                    return false;
                var tmp = selected.GetComponentInParent<TMP_InputField>();
                var legacy = selected.GetComponentInParent<UnityEngine.UI.InputField>();
                return tmp && tmp.isFocused || legacy && legacy.isFocused;
            }
        }

        /// <summary>Cached Unity UI elements used to build and update the workshop HUD.</summary>
        UnityEngine.UI.Image left,
            off,
            right;

        /// <summary>Current Tab for this railway Hud.</summary>
        string currentTab = "Track";

        /// <summary>Last Controller for this railway Hud.</summary>
        ControllerModel lastController;

        /// <summary>Invariant for this railway Hud.</summary>
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>Returns rect from railway Hud.</summary>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="x">Numeric x supplied to this operation.</param>
        /// <param name="y">Numeric y supplied to this operation.</param>
        /// <param name="w">Numeric w supplied to this operation.</param>
        /// <param name="h">Numeric h supplied to this operation.</param>
        /// <returns>The Rect Rect Transform returned by this operation.</returns>
        RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(0, 1);
            r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        /// <summary>Returns panel from railway Hud.</summary>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="x">Numeric x supplied to this operation.</param>
        /// <param name="y">Numeric y supplied to this operation.</param>
        /// <param name="w">Numeric w supplied to this operation.</param>
        /// <param name="h">Numeric h supplied to this operation.</param>
        /// <param name="color">Color value supplied as color.</param>
        /// <param name="hit">Whether hit is enabled.</param>
        /// <returns>The Panel Unity Engine.UI.Image returned by this operation.</returns>
        UnityEngine.UI.Image Panel(
            string name,
            Transform parent,
            float x,
            float y,
            float w,
            float h,
            Color color,
            bool hit = false
        )
        {
            var r = Rect(name, parent, x, y, w, h);
            var image = r.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = hit;
            return image;
        }

        /// <summary>Returns text from railway Hud.</summary>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="value">Text used as the value for this operation.</param>
        /// <param name="x">Numeric x supplied to this operation.</param>
        /// <param name="y">Numeric y supplied to this operation.</param>
        /// <param name="w">Numeric w supplied to this operation.</param>
        /// <param name="h">Numeric h supplied to this operation.</param>
        /// <param name="size">Numeric size supplied to this operation.</param>
        /// <param name="color">Color? value supplied as color.</param>
        /// <returns>The Text TMP_Text returned by this operation.</returns>
        TMP_Text Text(
            string name,
            Transform parent,
            string value,
            float x,
            float y,
            float w,
            float h,
            float size = 17,
            Color? color = null
        )
        {
            var r = Rect(name, parent, x, y, w, h);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.text = value;
            t.fontSize = size;
            t.color = color ?? Palette.Paper;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Truncate;
            t.characterSpacing = 1;
            t.fontStyle = FontStyles.Normal;
            return t;
        }

        /// <summary>Returns button from railway Hud.</summary>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="label">Text used as the label for this operation.</param>
        /// <param name="x">Numeric x supplied to this operation.</param>
        /// <param name="y">Numeric y supplied to this operation.</param>
        /// <param name="w">Numeric w supplied to this operation.</param>
        /// <param name="h">Numeric h supplied to this operation.</param>
        /// <param name="click">Action value supplied as click.</param>
        /// <param name="color">Color? value supplied as color.</param>
        /// <returns>The Button Unity Engine.UI.Button returned by this operation.</returns>
        UnityEngine.UI.Button Button(
            string name,
            Transform parent,
            string label,
            float x,
            float y,
            float w,
            float h,
            Action click = null,
            Color? color = null
        )
        {
            var image = Panel(name, parent, x, y, w, h, color ?? Palette.Panel, true);
            var button = image.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = Palette.Muted;
            colors.pressedColor = Palette.Accent;
            button.colors = colors;
            var text = Text("Label", image.transform, label, 10, 0, w - 20, h, 16);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            if (click != null)
                button.onClick.AddListener(() =>
                {
                    EventSystem.current?.SetSelectedGameObject(null);
                    click();
                });
            return button;
        }

        /// <summary>Returns input from railway Hud.</summary>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="value">Text used as the value for this operation.</param>
        /// <param name="x">Numeric x supplied to this operation.</param>
        /// <param name="y">Numeric y supplied to this operation.</param>
        /// <param name="w">Numeric w supplied to this operation.</param>
        /// <returns>The Input TMP_Input Field returned by this operation.</returns>
        TMP_InputField Input(string name, Transform parent, string value, float x, float y, float w)
        {
            var image = Panel(name, parent, x, y, w, 37, Palette.Ink, true);
            var field = image.gameObject.AddComponent<TMP_InputField>();
            var area = Rect("Text viewport", image.transform, 7, 2, w - 14, 33);
            area.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var text = Text("Value", area, value, 0, 0, w - 14, 33, 16);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            field.textViewport = area;
            field.textComponent = (TextMeshProUGUI)text;
            field.text = value;
            field.contentType = TMP_InputField.ContentType.Standard;
            field.characterLimit = 80;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.selectionColor = Palette.Green;
            textInputs.Add(field);
            return field;
        }

        /// <summary>Returns drag Button from railway Hud.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="label">Text used as the label for this operation.</param>
        /// <param name="y">Numeric y supplied to this operation.</param>
        /// <param name="action">Action value supplied as action.</param>
        /// <returns>The Drag Button Unity Engine.UI.Button returned by this operation.</returns>
        UnityEngine.UI.Button DragButton(Transform parent, string label, float y, Action action)
        {
            var b = Button("Catalogue item", parent, label, 14, y, 292, 46);
            var drag = b.gameObject.AddComponent<PlacementButton>();
            drag.begin = () =>
            {
                EventSystem.current?.SetSelectedGameObject(null);
                action();
            };
            return b;
        }

        /// <summary>Updates build for railway Hud.</summary>
        /// <param name="simulator">Railway Simulator value supplied as simulator.</param>
        /// <param name="chosenFont">TMP_Font Asset value supplied as chosen Font.</param>
        public void Build(RailwaySimulator simulator, TMP_FontAsset chosenFont)
        {
            sim = simulator;
            font = chosenFont ? chosenFont : TMP_Settings.defaultFontAsset;
            var go = new GameObject(
                "Workshop UI",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler),
                typeof(UnityEngine.UI.GraphicRaycaster)
            );
            canvas = (RectTransform)go.transform;
            canvas.SetParent(transform, false);
            workshopInput = go.AddComponent<CanvasGroup>();
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 20;
            var scaler = go.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0;
            var eventGo = new GameObject("Workshop EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventGo.transform.SetParent(transform, false);
            BuildDesktopShell();
            BuildTemplates();
            BuildNamedSaveDialogs();
            BuildPauseMenus();
            ShowTab("Track");
            RefreshActiveSaveName();
        }

        /// <summary>Builds templates.</summary>
        void BuildTemplates()
        {
            var shade = Panel("Templates modal", canvas, 0, 0, 0, 0, new Color(0, 0, 0, 0.72f), true);
            templatesModal = shade.gameObject;
            var cover = shade.rectTransform;
            cover.anchorMin = Vector2.zero;
            cover.anchorMax = Vector2.one;
            cover.offsetMin = cover.offsetMax = Vector2.zero;
            var modalInput = shade.gameObject.AddComponent<CanvasGroup>();
            modalInput.ignoreParentGroups = true;
            var window = Panel("Templates window", shade.transform, 0, 0, 850, 650, Palette.Ink, true).rectTransform;
            window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
            window.pivot = new Vector2(0.5f, 0.5f);
            window.anchoredPosition = Vector2.zero;
            Text("Templates title", window, "LAYOUT TEMPLATES", 24, 20, 610, 34, 25, Palette.Accent);
            Button("Close templates", window, "Close [Esc]", 698, 20, 128, 36, CloseTemplates);
            Text(
                "Template instructions",
                window,
                "Choose a layout to load. This replaces the current layout; Undo restores it.\n"
                    + "The board grows if needed. Trains pause while this window is open.",
                24,
                64,
                802,
                44,
                14,
                Palette.Muted
            );
            for (int i = 0; i < LayoutTemplates.All.Count; i++)
            {
                var template = LayoutTemplates.All[i];
                string label =
                    template.label
                    + "\n<size=13>"
                    + template.description
                    + "</size>\n<size=12><color=#A7BCBD>Minimum board: "
                    + template.minimumWidthMm.ToString("0", Invariant)
                    + " × "
                    + template.minimumDepthMm.ToString("0", Invariant)
                    + " mm</color></size>";
                Button(
                    "Template " + template.id,
                    window,
                    label,
                    24,
                    116 + i * 74,
                    802,
                    68,
                    () =>
                    {
                        if (sim.CreateTemplate(template.id))
                            CloseTemplates();
                        else
                            templateFeedback.text = sim.Message;
                    }
                );
            }
            templateFeedback = Text("Template feedback", window, "", 24, 574, 802, 48, 14, Palette.Accent);
            templatesModal.SetActive(false);
        }

        /// <summary>Updates open Templates for railway Hud.</summary>
        public void OpenTemplates()
        {
            OpenModal(templatesModal);
            templateFeedback.text =
                "Current board: "
                + sim.Layout.widthMm.ToString("0.###", Invariant)
                + " × "
                + sim.Layout.depthMm.ToString("0.###", Invariant)
                + " mm. Controllers in new layouts start Off.";
        }

        /// <summary>Updates close Templates for railway Hud.</summary>
        public void CloseTemplates()
        {
            if (activeModal == templatesModal)
                CloseModal();
            else
                templatesModal.SetActive(false);
        }

        /// <summary>Updates open Modal for railway Hud.</summary>
        /// <param name="modal">Game Object value supplied as modal.</param>
        /// <param name="back">Action value supplied as back.</param>
        void OpenModal(GameObject modal, Action back = null)
        {
            if (!ModalOpen)
                sim.PrepareForModal();
            if (activeModal && activeModal != modal)
                activeModal.SetActive(false);
            activeModal = modal;
            modalBack = back;
            workshopInput.interactable = false;
            modal.SetActive(true);
            modal.transform.SetAsLastSibling();
            EventSystem.current?.SetSelectedGameObject(null);
        }

        /// <summary>Updates close Modal for railway Hud.</summary>
        public void CloseModal()
        {
            if (modalBack != null)
            {
                modalBack();
                return;
            }
            if (activeModal)
                activeModal.SetActive(false);
            activeModal = null;
            workshopInput.interactable = true;
            RailwaySimulator.IsPaused = false;
            EventSystem.current?.SetSelectedGameObject(null);
        }

        /// <summary>Updates open Save Name Dialog for railway Hud.</summary>
        public void OpenSaveNameDialog() => OpenSaveNameDialog(null, null);

        /// <summary>Updates open Save Name Dialog for railway Hud.</summary>
        /// <param name="completed">Action value supplied as completed.</param>
        /// <param name="back">Action value supplied as back.</param>
        void OpenSaveNameDialog(Action completed, Action back)
        {
            saveCompleted = completed;
            saveNameInput.SetTextWithoutNotify("");
            saveNameFeedback.text = "";
            OpenModal(saveNameModal, back);
            saveNameInput.Select();
            saveNameInput.ActivateInputField();
        }

        /// <summary>Refreshes active Save Name.</summary>
        public void RefreshActiveSaveName()
        {
            if (!activeSaveLabel)
                return;
            string name = sim?.ActiveSaveName;
            activeSaveLabel.text = string.IsNullOrEmpty(name) ? "UNSAVED LAYOUT" : "SAVED · " + name;
            activeSaveLabel.color = string.IsNullOrEmpty(name) ? Palette.Muted : Palette.Accent;
        }

        /// <summary>Updates commit Save Name for railway Hud.</summary>
        void CommitSaveName()
        {
            if (!sim.CreateNamedSave(saveNameInput.text))
            {
                saveNameFeedback.text = sim.Message;
                return;
            }
            var completed = saveCompleted;
            saveCompleted = null;
            if (completed != null)
                completed();
            else
                CloseModal();
        }

        /// <summary>Refreshes saved Layouts.</summary>
        void RefreshSavedLayouts()
        {
            foreach (Transform child in savedLayoutsContent)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            try
            {
                var saves = sim.SavedLayouts;
                if (saves.Count == 0)
                {
                    var empty = Text(
                        "No saved layouts",
                        savedLayoutsContent,
                        "No named layouts yet. Save this layout to create one.",
                        8,
                        0,
                        650,
                        48,
                        15,
                        Palette.Muted
                    );
                    empty.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 48;
                    return;
                }
                foreach (var save in saves)
                {
                    string safeName = (save.name ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
                    string when = DateTime.TryParse(
                        save.savedAtUtc,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal,
                        out var date
                    )
                        ? date.ToLocalTime().ToString("dd MMM yyyy  HH:mm", CultureInfo.CurrentCulture)
                        : "Saved layout";
                    bool current = save.id == sim.ActiveSaveId;
                    string label =
                        "<b>"
                        + safeName
                        + "</b>\n<size=12>"
                        + (save.available ? when : save.error ?? "Unavailable")
                        + (current ? "  ·  CURRENT" : "")
                        + "</size>";
                    System.Action load = null;
                    if (save.available)
                        load = () => ConfirmDeparture(() => LoadFromPause(save.id));
                    var row = Button(
                        "Saved layout " + save.id,
                        savedLayoutsContent,
                        label,
                        0,
                        0,
                        680,
                        58,
                        load,
                        current ? Palette.Green
                            : save.available ? Palette.Panel
                            : Palette.Ink
                    );
                    row.interactable = save.available;
                    var rowText = row.GetComponentInChildren<TMP_Text>();
                    rowText.fontSize = 14;
                    rowText.textWrappingMode = TextWrappingModes.Normal;
                    rowText.rectTransform.sizeDelta = new Vector2(660, 58);
                    var element = row.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                    element.preferredWidth = 680;
                    element.preferredHeight = 58;
                }
            }
            catch (Exception e)
            {
                loadLayoutsFeedback.text = "Could not list saved layouts: " + e.Message;
            }
        }

        /// <summary>Room Description for this railway Hud.</summary>
        TMP_Text roomDescription;

        /// <summary>Updates show Room for railway Hud.</summary>
        void ShowRoom()
        {
            if (roomDescription)
                roomDescription.text =
                    sim.Layout.Room.Name
                    + " · "
                    + sim.Layout.Room.SizeLabel
                    + " · "
                    + (RoomDefinition.QuarterTurns(sim.Layout.RoomYawRadians) * 90)
                    + "°";
        }

        /// <summary>Updates show Board Dimensions for railway Hud.</summary>
        public void ShowBoardDimensions()
        {
            width.SetTextWithoutNotify(sim.Layout.widthMm.ToString("R", Invariant));
            depth.SetTextWithoutNotify(sim.Layout.depthMm.ToString("R", Invariant));
            ShowFittingLimits();
            ShowRoom();
        }

        /// <summary>Updates show Fitting Limits for railway Hud.</summary>
        public void ShowFittingLimits()
        {
            jointLimit?.SetTextWithoutNotify(
                sim.Layout.fitting.defaultProfile.longitudinalAdjustmentPerJointMm.ToString("R", Invariant)
            );
            circuitLimit?.SetTextWithoutNotify(
                sim.Layout.fitting.defaultProfile.maximumCircuitAdjustmentMm.ToString("R", Invariant)
            );
        }

        /// <summary>Builds power.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        void BuildPower(Transform parent)
        {
            Text("Heading", parent, "POWER & CONTROL", 14, 0, 292, 34, 23, Palette.Accent);
            Text(
                "Power description",
                parent,
                "Two-rail analogue DC\nFeed any track to power its connected circuit.",
                14,
                45,
                292,
                80,
                16,
                Palette.Muted
            );
            DragButton(
                parent,
                "Analogue controller\n<size=12>Direction switch + 270° throttle</size>",
                139,
                sim.BeginController
            );
            Button(
                "Connect feeder",
                parent,
                "Connect feeder → select track",
                14,
                207,
                292,
                45,
                sim.ConnectFeeder,
                Palette.Green
            );
            Button(
                "Disconnect feeder",
                parent,
                "Disconnect feeder",
                14,
                263,
                292,
                40,
                () => sim.ChangeController("Disconnect feeder", c => c.feeder = null)
            );
            Button(
                "Reverse feeder",
                parent,
                "Reverse feeder polarity",
                14,
                314,
                292,
                40,
                () => sim.ChangeController("Reverse feeder polarity", c => c.feederPolarity *= -1)
            );
            Button("Remove controller", parent, "Remove active controller", 14, 365, 292, 40, sim.RemoveController);
            Text("Signals heading", parent, "SIGNALS", 14, 428, 292, 26, 18, Palette.Accent);
            DragButton(
                parent,
                "Semaphore signal\n<size=12>Stop / clear · select + U</size>",
                460,
                () => sim.BeginScenic("signal-semaphore")
            ).name = "Power semaphore signal";
            DragButton(
                parent,
                "Three-aspect light signal\n<size=12>Stop / caution / clear · select + U</size>",
                514,
                () => sim.BeginScenic("signal-light")
            ).name = "Power light signal";
            Text("Keys heading", parent, "KEYBOARD", 14, 593, 292, 30, 18, Palette.Accent);
            Text(
                "Key help",
                parent,
                "Tab    Next controller\nA / D    Left / right\nSpace    Centre off\n"
                    + "↑ / ↓    Increase / decrease throttle\n\n"
                    + "Active controller has an amber outline.\n"
                    + "Key bindings are editable on the scene's RailwaySimulator component.",
                14,
                634,
                292,
                180,
                15,
                Palette.Muted
            );
        }

        /// <summary>Builds stock.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        void BuildStock(Transform parent)
        {
            Text("Heading", parent, "ROLLING STOCK", 14, 0, 292, 34, 23, Palette.Accent);
            Text(
                "Stock description",
                parent,
                "OO · Radius / clearance W × H / weight",
                14,
                43,
                292,
                40,
                14,
                Palette.Muted
            );
            float y = 91;
            foreach (var part in RollingStockCatalogue.Parts)
            {
                string label = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}\n<size=12>R{1:0} · {2:0} × {3:0} mm · {4:0} g</size>",
                    part.Label,
                    part.MinimumRadiusMm,
                    part.ClearanceWidthMm,
                    part.ClearanceHeightMm,
                    part.WeightGrams
                );
                var entry = DragButton(parent, label, y, () => sim.BeginStock(part.Id));
                entry.name = "Stock " + part.Id;
                y += 54;
            }
            DragButton(
                parent,
                "Uncoupling ramp\n<size=12>40 mm · straight track · select + U</size>",
                y,
                sim.BeginRamp
            );
            Text(
                "Stock instructions",
                parent,
                "Drag onto clear rails. F reverses stock.\nTouch tension-lock ends to couple.\n\n"
                    + "Stop slack couplers over a raised ramp to release them. "
                    + "Pulling trains stay coupled; buffers still push with hooks raised.",
                14,
                y + 64,
                292,
                140,
                15
            );
            Button(
                "Toggle ramp",
                parent,
                "Raise / lower selected ramp [U]",
                14,
                y + 216,
                292,
                40,
                sim.ToggleSelectedRamps
            );
            Button(
                "Shunting demo",
                parent,
                "Templates / shunting layouts",
                14,
                y + 268,
                292,
                42,
                OpenTemplates,
                Palette.Green
            );
            Button("Remove stock", parent, "Return all rolling stock", 14, y + 322, 292, 40, sim.RemoveLocomotives);
        }

        /// <summary>Updates show Tab for railway Hud.</summary>
        /// <param name="name">Text used as the name for this operation.</param>
        public void ShowTab(string name)
        {
            if (name == "Stock")
                name = "Rolling Stock";
            if (name == "Plan")
                name = "Planning";
            if (!tabs.ContainsKey(name))
                return;
            if (name != "Planning" && sim.PlanningMode)
                sim.ExitPlanningMode();
            if (name != "Landscape")
                sim.ExitLandscaping();
            currentTab = name;
            foreach (var pair in tabs)
                pair.Value.SetActive(pair.Key == name);
            toolPanel.SetActive(true);
            toolTitle.text = name.ToUpperInvariant();
            foreach (var pair in tabImages)
                pair.Value.color =
                    (pair.Key == name || name == "Landscape" && pair.Key == "Scenics") ? Palette.Green : Palette.Ink;
            EventSystem.current?.SetSelectedGameObject(null);
        }

        /// <summary>Checks whether number is allowed by the current model state.</summary>
        /// <param name="text">Text used as the text for this operation.</param>
        /// <param name="value">Output double stored in value.</param>
        /// <returns>True when number holds; otherwise false.</returns>
        static bool Number(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, Invariant, out value)
            && !double.IsNaN(value)
            && !double.IsInfinity(value);

        /// <summary>Sets direction.</summary>
        /// <param name="direction">Travel Direction value supplied as direction.</param>
        void SetDirection(TravelDirection direction) => sim.SetDirection(direction);

        /// <summary>Updates show Pose for railway Hud.</summary>
        public void ShowPose()
        {
            if (selection == null)
                return;
            var t = sim.SelectedTrack;
            var scenic = sim.SelectedScenic;
            selection.text =
                t != null ? "EXACT POSE / " + t.spec.label
                : scenic != null ? "SCENIC / " + scenic.Definition.label
                : "EXACT POSE / no selection";
            if (t == null)
                return;
            poseX.SetTextWithoutNotify(t.origin.x.ToString("R", Invariant));
            poseZ.SetTextWithoutNotify(t.origin.z.ToString("R", Invariant));
            poseYaw.SetTextWithoutNotify((t.yawRadians * 180 / Math.PI).ToString("R", Invariant));
        }

        /// <summary>Updates refresh for railway Hud.</summary>
        public void Refresh()
        {
            RefreshDesktopShell();
            RefreshLandscape();
            RefreshConstructionControls();
            RefreshPlanning();
            if (currentTab == "Jobs")
                RefreshJobs();
            modeText.text =
                sim.ViewMode == 0 ? "WORKSHOP / physical view"
                : sim.ViewMode == 1 ? "ABSTRACT / track connections"
                : "ABSTRACT / electrical conduction";
            if (sim.FollowTarget is RollingStockModel following)
                modeText.text = "FOLLOWING / " + following.Label;
            int joins = 0;
            foreach (var t in sim.Layout.tracks)
            foreach (var l in t.links)
                if (l.HasValue)
                    joins++;
            overview.text =
                sim.Layout.tracks.Count
                + " track · "
                + sim.Session.Stock.Count()
                + " stock · "
                + sim.Session.scenics.Count
                + " scenic · "
                + sim.SelectedIds.Count
                + " selected | Undo "
                + sim.History.UndoCount
                + " / Redo "
                + sim.History.RedoCount;
            undoButton.interactable = sim.History.UndoCount > 0;
            redoButton.interactable = sim.History.RedoCount > 0;
            bool point = sim.SelectedTrack != null && sim.SelectedTrack.spec.IsPoint;
            var signal = sim.SelectedScenic;
            bool hasSignal = signal?.IsSignal == true;
            bool hasCrossing = signal?.IsCrossing == true;
            pointSwitchButton.interactable = (point || hasSignal || hasCrossing) && !sim.HasPlacement;
            pointSwitchButton.GetComponentInChildren<TMP_Text>().text =
                hasCrossing ? (signal.CrossingClosed ? "Road closed / open [U]" : "Road open / close [U]")
                : hasSignal ? "Signal: " + signal.AspectLabel + " / cycle [U]"
                : point ? "Point: " + (sim.SelectedTrack.selectedRoute == 0 ? "Through" : "Branch") + " / switch [U]"
                : "Select a point, signal or crossing [U]";
            pointPower.gameObject.SetActive(true);
            if (hasSignal || hasCrossing)
            {
                pointPower.text = signal.Definition.label;
                pointPower.color = Palette.Muted;
            }
            else if (!point)
            {
                pointPower.text = "Select a turnout to inspect its route and power.";
                pointPower.color = Palette.Muted;
            }
            else
            {
                var track = sim.SelectedTrack;
                int route = track.selectedRoute;
                bool isolated =
                    !track.Fault(route)
                    && Math.Abs(track.Drive(route)) < 1e-9
                    && Math.Abs(track.Drive(1 - route)) > 1e-9;
                pointPower.color = isolated ? Palette.Accent : Palette.Muted;
                pointPower.text =
                    (route == 0 ? "Through" : "Branch")
                    + " route: "
                    + (Math.Abs(track.Drive(route)) * 12).ToString("0.0", Invariant)
                    + " V\n";
                if (isolated)
                    pointPower.text +=
                        (route == 0 ? "Branch" : "Straight")
                        + " heel is live; common toe is isolated.\nPower > Connect feeder; click this point.";
                else
                    pointPower.text += track.Fault(route)
                        ? "FAULT: check controller supplies."
                        : "The common toe feeds the selected exit.";
            }
            var c = sim.ActiveController;
            if (c != lastController)
            {
                lastController = c;
                EventSystem.current?.SetSelectedGameObject(null);
            }
            controllerName.text =
                c == null
                    ? "NO ACTIVE CONTROLLER"
                    : "CONTROLLER " + (sim.Session.controllers.IndexOf(c) + 1) + "  /  ACTIVE";
            controllerName.color = c != null && c.fault ? Palette.Fault : Palette.Accent;
            feeder.text =
                c == null ? "Drag one from Power catalogue"
                : c.fault ? "FAULT · competing supplies / polarity"
                : c.feeder == null ? "NO FEEDER / choose Connect feeder"
                : "FEEDER / " + c.feeder.spec.label + " / " + (c.feederPolarity > 0 ? "+ / −" : "− / +");
            feeder.color = c != null && c.fault ? Palette.Fault : Palette.Muted;
            double throttle = c?.throttle ?? 0;
            dial.SetValue(throttle);
            percent.text = (throttle * 100).ToString("0", Invariant) + "%";
            left.color = c != null && c.direction == TravelDirection.Left ? Palette.Green : Palette.Panel;
            off.color = c == null || c.direction == TravelDirection.Off ? Palette.Green : Palette.Panel;
            right.color = c != null && c.direction == TravelDirection.Right ? Palette.Green : Palette.Panel;
            telemetry.text =
                (c?.voltageVolts ?? 0).ToString("0.0", Invariant)
                + " V  /  "
                + (c?.currentAmps ?? 0).ToString("0.00", Invariant)
                + " A est.  /  "
                + (sim.ViewMode == 2 ? "AMBER +  /  CYAN −" : "V / B diagnostic views");
        }
    }
}
