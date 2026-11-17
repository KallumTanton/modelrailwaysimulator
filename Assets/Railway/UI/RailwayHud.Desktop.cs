using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ModelRailway
{
    public sealed partial class RailwayHud
    {
        /// <summary>Tool Panel for this railway Hud.</summary>
        GameObject toolPanel;

        /// <summary>Tool Title for this railway Hud.</summary>
        TMP_Text toolTitle;

        /// <summary>Next Controller Button for this railway Hud.</summary>
        UnityEngine.UI.Button nextControllerButton;

        /// <summary>Cached Unity UI elements used to build and update the workshop HUD.</summary>
        UnityEngine.UI.Button followButton,
            previousTrain,
            nextTrain,
            previousVehicle,
            nextVehicle;

        /// <summary>Follow Button Label for this railway Hud.</summary>
        TMP_Text followButtonLabel;

        /// <summary>View Buttons for this railway Hud.</summary>
        readonly UnityEngine.UI.Image[] viewButtons = new UnityEngine.UI.Image[3];

        /// <summary>Cached Unity UI elements used to build and update the workshop HUD.</summary>
        const float RailWidth = 96,
            PanelWidth = 328,
            HeaderHeight = 48,
            DockHeight = 176;

        /// <summary>Builds desktop Shell.</summary>
        void BuildDesktopShell()
        {
            var header = Panel("Header", canvas, 0, 0, 0, HeaderHeight, Palette.Ink, true).rectTransform;
            header.anchorMax = new Vector2(1, 1);
            Text("Brand", header, "MODEL RAILWAY / WORKSHOP", 18, 10, 440, 30, 20).fontStyle = FontStyles.Bold;
            overview = Text("Layout summary", header, "", 470, 14, 700, 24, 14, Palette.Muted);
            activeSaveLabel = Text("Active saved layout", header, "UNSAVED LAYOUT", 0, 15, 218, 22, 12, Palette.Muted);
            activeSaveLabel.alignment = TextAlignmentOptions.MidlineRight;
            var saveLabelRect = activeSaveLabel.rectTransform;
            saveLabelRect.anchorMin = saveLabelRect.anchorMax = saveLabelRect.pivot = Vector2.one;
            saveLabelRect.anchoredPosition = new Vector2(-390, -15);
            var actions = Rect("Header actions", header, 0, 8, 368, 32);
            actions.anchorMin = actions.anchorMax = new Vector2(1, 1);
            actions.pivot = new Vector2(1, 1);
            actions.anchoredPosition = new Vector2(-12, -8);
            undoButton = Button("Undo", actions, "Undo", 0, 0, 80, 32, sim.Undo);
            redoButton = Button("Redo", actions, "Redo", 86, 0, 80, 32, sim.Redo);
            Button("Export", actions, "Export CSV", 172, 0, 156, 32, sim.ExportCsv);
            var pause = Button("Open pause menu", actions, "", 334, 0, 34, 32, OpenPauseMenu);
            for (int line = 0; line < 3; line++)
                Panel("Menu line", pause.transform, 9, 8 + line * 7, 16, 2, Palette.Paper);

            var rail = Panel("Tool rail", canvas, 0, 0, RailWidth, 0, Palette.Ink, true).rectTransform;
            rail.anchorMin = Vector2.zero;
            rail.anchorMax = new Vector2(0, 1);
            rail.offsetMin = new Vector2(0, DockHeight);
            rail.offsetMax = new Vector2(RailWidth, -HeaderHeight);
            var railScroll = ScrollArea("Rail scroll", rail, 0);
            var railContent = FixedScrollBody(railScroll, "Rail buttons", RailWidth, 710);
            var names = new[] { "Room", "Board", "Track", "Power", "Rolling Stock", "Planning", "Jobs" };
            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i];
                var button = Button(
                    name + " tool",
                    railContent,
                    "",
                    6,
                    8 + i * 74,
                    84,
                    68,
                    () => ToggleTool(name),
                    Palette.Ink
                );
                DrawToolIcon(button.transform, i);
                var label = button.GetComponentInChildren<TMP_Text>();
                label.text = name == "Rolling Stock" ? "Rolling\nStock" : name;
                label.fontSize = 13;
                label.alignment = TextAlignmentOptions.Center;
                label.rectTransform.anchoredPosition = new Vector2(2, -34);
                label.rectTransform.sizeDelta = new Vector2(80, 32);
                tabImages[name] = button.GetComponent<UnityEngine.UI.Image>();
            }
            Panel("Future tools divider", railContent, 18, 538, 60, 1, Palette.Muted);
            Text("Scenery tools", railContent, "SCENERY", 8, 548, 80, 24, 11, Palette.Muted).alignment =
                TextAlignmentOptions.Center;
            var sceneryButton = Button(
                "Scenics tool",
                railContent,
                "Scenics",
                4,
                576,
                88,
                46,
                () => ToggleTool("Scenics"),
                Palette.Ink
            );
            var sceneryLabel = sceneryButton.GetComponentInChildren<TMP_Text>();
            sceneryLabel.fontSize = 11;
            sceneryLabel.alignment = TextAlignmentOptions.Center;
            sceneryLabel.rectTransform.anchoredPosition = Vector2.zero;
            sceneryLabel.rectTransform.sizeDelta = new Vector2(88, 46);
            tabImages["Scenics"] = sceneryButton.GetComponent<UnityEngine.UI.Image>();
            foreach (var item in new[] { ("Landscaping", 628f) })
            {
                var button = Button(
                    item.Item1 + " reserved",
                    railContent,
                    item.Item1,
                    4,
                    item.Item2,
                    88,
                    46,
                    null,
                    Palette.Ink
                );
                button.interactable = false;
                var label = button.GetComponentInChildren<TMP_Text>();
                label.fontSize = 11;
                label.color = Palette.Muted;
                label.alignment = TextAlignmentOptions.Center;
                label.rectTransform.anchoredPosition = Vector2.zero;
                label.rectTransform.sizeDelta = new Vector2(88, 46);
            }

            var panel = Panel("Tool flyout", canvas, 0, 0, PanelWidth, 0, Palette.Panel, true).rectTransform;
            panel.anchorMin = new Vector2(0, 0);
            panel.anchorMax = new Vector2(0, 1);
            panel.offsetMin = new Vector2(RailWidth + 8, DockHeight + 8);
            panel.offsetMax = new Vector2(RailWidth + 8 + PanelWidth, -HeaderHeight - 8);
            toolPanel = panel.gameObject;
            toolTitle = Text("Tool title", panel, "", 14, 8, 252, 28, 16, Palette.Muted);
            Button("Close tool panel", panel, "×", 282, 4, 36, 32, CloseToolPanel);
            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i];
                var scroll = ScrollArea(name + " scroll", panel, 46);
                float height =
                    name == "Planning" ? 800
                    : name == "Rolling Stock" ? 470 + 54 * RollingStockCatalogue.Parts.Count
                    : name == "Power" ? 870
                    : name == "Track" ? 2100
                    : name == "Jobs" ? 800
                    : 560;
                var content = FixedScrollBody(scroll, name + " content", 320, height);
                tabs[name] = scroll.gameObject;
                switch (name)
                {
                    case "Room":
                        BuildRoom(content);
                        break;
                    case "Board":
                        BuildBoard(content);
                        break;
                    case "Track":
                        BuildTracks(content);
                        break;
                    case "Power":
                        BuildPower(content);
                        break;
                    case "Rolling Stock":
                        BuildStock(content);
                        break;
                    case "Planning":
                        BuildPlanning(content);
                        break;
                    case "Jobs":
                        BuildJobs(content);
                        break;
                }
            }
            var scenicScroll = ScrollArea("Scenics scroll", panel, 46);
            var scenicContent = FixedScrollBody(scenicScroll, "Scenics content", 320, 560);
            tabs["Scenics"] = scenicScroll.gameObject;
            BuildScenics(scenicContent);
            var landscapeScroll = ScrollArea("Landscape scroll", panel, 46);
            tabs["Landscape"] = landscapeScroll.gameObject;
            BuildLandscape(FixedScrollBody(landscapeScroll, "Landscape content", 320, 608));
            BuildOperatingDock();
            BuildGradeToolbar();
            BuildLiftToolbar();
        }

        /// <summary>Returns scroll Area from railway Hud.</summary>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <param name="parent">Rect Transform value supplied as parent.</param>
        /// <param name="top">Numeric top supplied to this operation.</param>
        /// <returns>The Scroll Area Unity Engine.UI.Scroll Rect returned by this operation.</returns>
        UnityEngine.UI.ScrollRect ScrollArea(string name, RectTransform parent, float top)
        {
            var root = Rect(name, parent, 0, 0, 0, 0);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = new Vector2(0, -top);
            var scroll = root.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28;
            var viewport = Panel("Viewport", root, 0, 0, 0, 0, Color.white, true).rectTransform;
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = viewport.offsetMax = Vector2.zero;
            viewport.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;
            var content = Rect("Content", viewport, 0, 0, 0, 0);
            content.anchorMax = new Vector2(1, 1);
            var layout = content.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>().verticalFit = UnityEngine
                .UI
                .ContentSizeFitter
                .FitMode
                .PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            return scroll;
        }

        /// <summary>Returns fixed Scroll Body from railway Hud.</summary>
        /// <param name="scroll">Unity Engine.UI.Scroll Rect value supplied as scroll.</param>
        /// <param name="name">Text used as the name for this operation.</param>
        /// <param name="width">Numeric width supplied to this operation.</param>
        /// <param name="height">Output height of the terrain or rail surface, in millimetres.</param>
        /// <returns>The Fixed Scroll Body Rect Transform returned by this operation.</returns>
        RectTransform FixedScrollBody(UnityEngine.UI.ScrollRect scroll, string name, float width, float height)
        {
            var body = Rect(name, scroll.content, 0, 0, width, height);
            var size = body.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            size.preferredWidth = width;
            size.preferredHeight = height;
            return body;
        }

        /// <summary>Updates draw Tool Icon for railway Hud.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="kind">Kind index, count, or option used by this operation.</param>
        void DrawToolIcon(Transform parent, int kind)
        {
            var icon = Rect("Icon", parent, 30, 8, 24, 24);
            void Line(float x, float y, float w, float h, float angle = 0)
            {
                var r = Panel("Stroke", icon, x, y, w, h, Palette.Paper).rectTransform;
                r.localRotation = Quaternion.Euler(0, 0, angle);
            }
            switch (kind)
            {
                case 0:
                    Line(2, 11, 2, 12);
                    Line(20, 11, 2, 12);
                    Line(2, 22, 20, 2);
                    Line(1, 11, 16, 2, 42);
                    Line(12, 1, 16, 2, -42);
                    break;
                case 1:
                    Line(0, 5, 24, 3);
                    Line(2, 8, 2, 14);
                    Line(20, 8, 2, 14);
                    Line(2, 16, 20, 2);
                    break;
                case 2:
                    Line(5, 0, 2, 24);
                    Line(17, 0, 2, 24);
                    for (int y = 3; y < 24; y += 6)
                        Line(2, y, 20, 2);
                    break;
                case 3:
                    Line(5, 3, 14, 2);
                    Line(5, 3, 2, 9);
                    Line(5, 11, 14, 2);
                    Line(17, 11, 2, 10);
                    Line(5, 20, 14, 2);
                    break;
                case 4:
                    Line(2, 5, 20, 12);
                    Line(5, 19, 4, 4);
                    Line(16, 19, 4, 4);
                    Line(4, 1, 9, 3);
                    break;
                case 5:
                    Line(1, 4, 22, 3);
                    Line(1, 17, 22, 3);
                    for (int x = 2; x < 24; x += 5)
                        Line(x, 7, 2, 5);
                    break;
                case 6:
                    Line(2, 2, 20, 3);
                    Line(2, 8, 20, 3);
                    Line(2, 14, 20, 3);
                    Line(2, 20, 20, 3);
                    break;
            }
        }

        /// <summary>Toggles tool.</summary>
        /// <param name="name">Text used as the name for this operation.</param>
        void ToggleTool(string name)
        {
            if (toolPanel.activeSelf && currentTab == name)
                CloseToolPanel();
            else
                ShowTab(name);
        }

        /// <summary>Updates close Tool Panel for railway Hud.</summary>
        public void CloseToolPanel()
        {
            if (sim.PlanningMode)
                sim.ExitPlanningMode();
            sim.ExitLandscaping();
            toolPanel.SetActive(false);
            foreach (var image in tabImages.Values)
                image.color = Palette.Ink;
            EventSystem.current?.SetSelectedGameObject(null);
        }

        /// <summary>Builds room.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        void BuildRoom(Transform parent)
        {
            Text("Heading", parent, "YOUR WORKSHOP", 14, 0, 292, 34, 23, Palette.Accent);
            roomDescription = Text("Room description", parent, "", 14, 54, 292, 45, 19, Palette.Paper);
            ShowRoom();
            Text("Room help", parent, "Rotate the room around the board.", 14, 105, 292, 31, 14, Palette.Muted);
            Button("Rotate room left", parent, "Rotate left 90°", 14, 139, 141, 34, () => sim.RotateRoom(false));
            Button("Rotate room right", parent, "Rotate right 90°", 165, 139, 141, 34, () => sim.RotateRoom(true));
            Button("Templates", parent, "Templates", 14, 184, 292, 42, OpenTemplates, Palette.Green);
            Text(
                "Template help",
                parent,
                "Running loops, sidings and shunting layouts. Loading is undoable.",
                14,
                238,
                292,
                52,
                14,
                Palette.Muted
            );
            Text("History label", parent, "Undo limit", 14, 318, 110, 30, 15, Palette.Muted);
            historyLimit = Input("Undo limit", parent, sim.historyCapacity.ToString(Invariant), 130, 314, 68);
            Button(
                "Set history limit",
                parent,
                "Apply",
                207,
                314,
                99,
                37,
                () =>
                {
                    if (int.TryParse(historyLimit.text, out int n))
                        sim.SetHistoryCapacity(n);
                    else
                        sim.SetMessage("Enter an integer undo limit.");
                }
            );
            Text(
                "Fitting shortcut hint",
                parent,
                "Use Board to set dimensions and physical track fitting limits.",
                14,
                370,
                292,
                58,
                14,
                Palette.Muted
            );
            Button(
                "Room fitting shortcut",
                parent,
                "Physical track fitting → Board",
                14,
                440,
                292,
                36,
                () => ShowTab("Board")
            );
        }

        /// <summary>Builds board.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        void BuildBoard(Transform parent)
        {
            Text("Board heading", parent, "HARDWOOD BASEBOARD", 14, 0, 292, 34, 21, Palette.Accent);
            Text("Board description", parent, "Authored dimensions / millimetres", 14, 44, 292, 26, 14, Palette.Muted);
            Text("Width label", parent, "Width / mm", 14, 86, 140, 24, 14, Palette.Muted);
            Text("Depth label", parent, "Depth / mm", 166, 86, 140, 24, 14, Palette.Muted);
            width = Input("Width", parent, sim.Layout.widthMm.ToString("R", Invariant), 14, 116, 140);
            depth = Input("Depth", parent, sim.Layout.depthMm.ToString("R", Invariant), 166, 116, 140);
            Button(
                "Build board",
                parent,
                "Apply board dimensions",
                14,
                168,
                292,
                40,
                () =>
                {
                    if (Number(width.text, out double w) && Number(depth.text, out double d))
                        sim.ResizeBoard(w, d);
                    else
                        sim.SetMessage("Enter dimensions as millimetres using a decimal point.");
                },
                Palette.Green
            );
            Text("Fitting heading", parent, "PHYSICAL TRACK FITTING", 14, 244, 292, 26, 18, Palette.Accent);
            Text("Joint limit label", parent, "Per joint / mm", 14, 284, 140, 24, 14, Palette.Muted);
            Text("Circuit limit label", parent, "Per circuit / mm", 166, 284, 140, 24, 14, Palette.Muted);
            jointLimit = Input(
                "Joint fitting limit",
                parent,
                sim.Layout.fitting.defaultProfile.longitudinalAdjustmentPerJointMm.ToString("R", Invariant),
                14,
                314,
                140
            );
            circuitLimit = Input(
                "Circuit fitting limit",
                parent,
                sim.Layout.fitting.defaultProfile.maximumCircuitAdjustmentMm.ToString("R", Invariant),
                166,
                314,
                140
            );
            Button(
                "Apply fitting limits",
                parent,
                "Apply default fitting limits",
                14,
                366,
                292,
                36,
                () =>
                {
                    if (Number(jointLimit.text, out double joint) && Number(circuitLimit.text, out double circuit))
                        sim.SetFittingLimits(joint, circuit);
                    else
                        sim.SetMessage("Enter finite fitting limits in millimetres.");
                }
            );
            Text(
                "Fitting help",
                parent,
                "Limits apply to new fitting proposals. Existing joints retain their adjustments.",
                14,
                420,
                292,
                58,
                14,
                Palette.Muted
            );
            ShowFittingLimits();
        }

        /// <summary>Builds operating Dock.</summary>
        void BuildOperatingDock()
        {
            var dock = Panel("Operating dock", canvas, 0, 0, 0, DockHeight, Palette.Ink, true).rectTransform;
            dock.anchorMin = Vector2.zero;
            dock.anchorMax = new Vector2(1, 0);
            dock.pivot = Vector2.zero;
            dock.anchoredPosition = Vector2.zero;
            Panel("Dock rule", dock, 0, 0, 1920, 2, Palette.Green);
            var control = Rect("Active controller", dock, 18, 12, 700, 116);
            controllerName = Text("Controller name", control, "", 0, 0, 410, 24, 17, Palette.Accent);
            nextControllerButton = Button(
                "Next controller",
                control,
                "Next [Tab]",
                430,
                0,
                122,
                28,
                sim.NextController
            );
            feeder = Text("Feeder status", control, "", 0, 29, 552, 32, 13, Palette.Muted);
            left = Button("Left", control, "Left [A]", 0, 66, 105, 34, () => SetDirection(TravelDirection.Left))
                .GetComponent<UnityEngine.UI.Image>();
            off = Button("Off", control, "Off [Space]", 113, 66, 124, 34, () => SetDirection(TravelDirection.Off))
                .GetComponent<UnityEngine.UI.Image>();
            right = Button("Right", control, "Right [D]", 245, 66, 110, 34, () => SetDirection(TravelDirection.Right))
                .GetComponent<UnityEngine.UI.Image>();
            percent = Text("Throttle value", control, "0%", 380, 60, 116, 42, 30, Palette.Accent);
            var face = Panel("Rotary throttle", control, 574, 0, 108, 108, Palette.Panel, true);
            dial = face.gameObject.AddComponent<RotaryDial>();
            for (int i = 0; i <= 18; i++)
            {
                double a = (-135 + i * 15) * Math.PI / 180;
                var tick = Panel(
                    "Dial tick",
                    face.transform,
                    0,
                    0,
                    2,
                    6,
                    i == 0 || i == 18 ? Palette.Accent : Palette.Muted
                ).rectTransform;
                tick.anchorMin = tick.anchorMax = tick.pivot = new Vector2(0.5f, 0.5f);
                tick.anchoredPosition = new Vector2((float)(Math.Sin(a) * 46), (float)(Math.Cos(a) * 46));
                tick.localRotation = Quaternion.Euler(0, 0, (float)(-a * 180 / Math.PI));
            }
            var pointer = Rect("Dial pointer pivot", face.transform, 0, 0, 1, 1);
            pointer.anchorMin = pointer.anchorMax = pointer.pivot = new Vector2(0.5f, 0.5f);
            pointer.anchoredPosition = Vector2.zero;
            // The unrotated pointer faces the upper midpoint of the notched arc.
            var needle = Panel("Pointer", pointer, 0, 0, 4, 30, Palette.Accent).rectTransform;
            needle.anchorMin = needle.anchorMax = new Vector2(0.5f, 0.5f);
            needle.pivot = new Vector2(0.5f, 0);
            needle.anchoredPosition = new Vector2(0, 8);
            dial.pointer = pointer;
            dial.started = sim.BeginDialEdit;
            dial.changed = sim.SetThrottle;
            dial.ended = sim.EndDialEdit;
            telemetry = Text("Electrical telemetry", control, "", 0, 107, 685, 20, 12, Palette.Muted);

            Panel("Point divider", dock, 738, 14, 1, 116, Palette.Panel);
            var points = Rect("Point operation", dock, 760, 12, 420, 116);
            Text("Points heading", points, "POINT STATUS", 0, 0, 420, 22, 15, Palette.Accent);
            pointSwitchButton = Button(
                "Switch selected point",
                points,
                "Select a point to switch [U]",
                0,
                30,
                420,
                32,
                sim.ToggleSelectedSwitches
            );
            pointPower = Text("Point power status", points, "", 0, 72, 420, 54, 13, Palette.Muted);

            Panel("View divider", dock, 1204, 14, 1, 116, Palette.Panel);
            var views = Rect("View controls", dock, 1226, 12, 676, 116);
            modeText = Text("View name", views, "", 0, 0, 660, 22, 15, Palette.Accent);
            var labels = new[] { "Physical", "Connections", "Conduction" };
            for (int i = 0; i < labels.Length; i++)
            {
                int mode = i;
                viewButtons[i] = Button(
                        "View " + labels[i],
                        views,
                        labels[i],
                        i * 166,
                        30,
                        158,
                        32,
                        () => sim.SetView(mode)
                    )
                    .GetComponent<UnityEngine.UI.Image>();
            }
            Button("Top view", views, "Top [T]", 0, 72, 126, 32, sim.ToggleTopView);
            Button("Reset camera", views, "Reset [Home]", 134, 72, 164, 32, sim.ResetCamera);
            Button("Zoom in", views, "Zoom +", 306, 72, 94, 32, () => sim.ApplyZoom(24));
            Button("Zoom out", views, "Zoom −", 408, 72, 94, 32, () => sim.ApplyZoom(-24));
            followButton = Button("Train follow", views, "Follow train", 0, 106, 144, 25, sim.ToggleTrainFollow);
            followButtonLabel = followButton.GetComponentInChildren<TMP_Text>();
            previousTrain = Button(
                "Previous consist",
                views,
                "‹ Train",
                150,
                106,
                102,
                25,
                () => sim.CycleFollowTrain(-1)
            );
            nextTrain = Button("Next consist", views, "Train ›", 258, 106, 102, 25, () => sim.CycleFollowTrain(1));
            previousVehicle = Button(
                "Previous vehicle",
                views,
                "‹ Vehicle",
                366,
                106,
                112,
                25,
                () => sim.CycleFollowStock(-1)
            );
            nextVehicle = Button("Next vehicle", views, "Vehicle ›", 484, 106, 112, 25, () => sim.CycleFollowStock(1));
            status = Text("Status", dock, "", 18, 143, 1878, 26, 14, Palette.Accent);
        }

        /// <summary>Refreshes desktop Shell.</summary>
        void RefreshDesktopShell()
        {
            float width = canvas.rect.width,
                height = canvas.rect.height;
            float left = toolPanel.activeSelf ? RailWidth + PanelWidth + 16 : RailWidth + 8;
            float bottom = DockHeight + RefreshGradeToolbar(left) + RefreshLiftToolbar(left);
            sim.SetWorkspaceViewport(
                new Rect(
                    left / width,
                    bottom / height,
                    (width - left) / width,
                    Mathf.Max(1, height - bottom - HeaderHeight) / height
                )
            );
            for (int i = 0; i < viewButtons.Length; i++)
                viewButtons[i].color = sim.ViewMode == i ? Palette.Green : Palette.Panel;
            nextControllerButton.interactable = sim.Session.controllers.Count > 1;
            var following = sim.FollowTarget;
            followButton.interactable = sim.Session.Stock.Any(v => v.placed && !v.dragging);
            followButton.image.color = following == null ? Palette.Panel : Palette.Green;
            followButtonLabel.text = following == null ? "Follow train" : "Stop follow";
            previousTrain.interactable = nextTrain.interactable = following != null;
            previousVehicle.interactable = nextVehicle.interactable =
                following != null && sim.Session.couplings.Any(link => link.a == following || link.b == following);
            RefreshActiveSaveName();
        }
    }
}
