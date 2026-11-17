using System;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;

namespace ModelRailway
{
    public sealed partial class RailwayHud
    {
        /// <summary>Catalogue Search for this railway Hud.</summary>
        TMP_InputField catalogueSearch;

        /// <summary>Construction Help for this railway Hud.</summary>
        TMP_Text constructionHelp;

        /// <summary>Cached Unity UI elements used to build and update the workshop HUD.</summary>
        UnityEngine.UI.Button recentButton,
            extendButton,
            freeButton,
            branchButton,
            entryButton,
            elevateButton;

        /// <summary>Track Controls for this railway Hud.</summary>
        RectTransform trackControls;

        /// <summary>Grade Toolbar for this railway Hud.</summary>
        RectTransform gradeToolbar;

        /// <summary>Grade Readout for this railway Hud.</summary>
        TMP_Text gradeReadout;

        /// <summary>Flex Help for this railway Hud.</summary>
        TMP_Text flexHelp;

        /// <summary>Cached Unity UI elements used to build and update the workshop HUD.</summary>
        UnityEngine.UI.Button flexButton,
            flexPlace,
            flexLeft,
            flexRight;

        /// <summary>Grade Buttons for this railway Hud.</summary>
        readonly UnityEngine.UI.Button[] gradeButtons = new UnityEngine.UI.Button[5];

        /// <summary>Grade Modes for this railway Hud.</summary>
        static readonly TrackGradeMode[] GradeModes =
        {
            TrackGradeMode.Increase,
            TrackGradeMode.ShallowIncrease,
            TrackGradeMode.Level,
            TrackGradeMode.ShallowDecrease,
            TrackGradeMode.Decrease,
        };

        /// <summary>Grade Toolbar Height for this railway Hud.</summary>
        const float GradeToolbarHeight = 66;

        /// <summary>Recent Only for this railway Hud.</summary>
        bool recentOnly;

        /// <summary>Gets track Tab Open for railway Hud.</summary>
        /// <value>Track Tab Open for railway Hud.</value>
        public bool TrackTabOpen => toolPanel != null && toolPanel.activeSelf && currentTab == "Track";

        /// <summary>Builds tracks.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        void BuildTracks(Transform parent)
        {
            Text("Heading", parent, "TRACK CATALOGUE", 14, 0, 292, 30, 23, Palette.Accent);
            catalogueSearch = Input("Search track labels and dimensions", parent, "", 14, 30, 292);
            var hint = Text(
                "Search hint",
                catalogueSearch.transform,
                "Search name / mm / degrees",
                7,
                0,
                278,
                37,
                14,
                Palette.Muted
            );
            catalogueSearch.placeholder = hint;
            catalogueSearch.onValueChanged.AddListener(_ => RefreshCatalogue());
            string[] filters = { "Straight", "Curve", "Point" };
            for (int i = 0; i < filters.Length; i++)
            {
                string f = filters[i];
                filterButtons[f] = Button(
                        "Filter " + f,
                        parent,
                        f,
                        14 + i * 99,
                        70,
                        94,
                        26,
                        () => SetCatalogueFilter(f)
                    )
                    .GetComponent<UnityEngine.UI.Image>();
            }
            recentButton = Button(
                "Recent track",
                parent,
                "Recent",
                14,
                102,
                125,
                26,
                () =>
                {
                    recentOnly = !recentOnly;
                    RefreshCatalogue();
                }
            );
            flexButton = Button(
                "Manual flex track",
                parent,
                "Flex track",
                145,
                102,
                161,
                26,
                sim.ToggleFlexConstruction
            );
            foreach (var spec in RailwayCatalogue.Tracks)
            {
                var button = DragButton(
                    parent,
                    spec.label + "\n<size=12>" + spec.Dimensions + "</size>",
                    0,
                    () => sim.BeginTrack(spec)
                );
                button.gameObject.name = "Track " + spec.id;
                button.GetComponentInChildren<TMP_Text>().fontSize = 14;
                ((RectTransform)button.transform).sizeDelta = new Vector2(292, 38);
                catalogueButtons[spec.id] = button;
            }
            trackControls = Rect("Track construction controls", parent, 0, 0, 320, 642);
            extendButton = Button(
                "Extend track",
                trackControls,
                "Extend from endpoint [E]",
                14,
                0,
                292,
                28,
                sim.ToggleConstruction,
                Palette.Green
            );
            entryButton = Button(
                "Reverse entry",
                trackControls,
                "Entry / flip [F]",
                14,
                32,
                144,
                28,
                sim.FlipConstruction
            );
            entryButton.GetComponentInChildren<TMP_Text>().fontSize = 13;
            branchButton = Button(
                "Branch continuation",
                trackControls,
                "Branch [C]",
                162,
                32,
                144,
                28,
                sim.ToggleConstructionBranch
            );
            branchButton.GetComponentInChildren<TMP_Text>().fontSize = 13;
            freeButton = Button(
                "Disconnected placement",
                trackControls,
                "Connections on [G]",
                14,
                64,
                292,
                26,
                sim.ToggleDisconnectedPlacement
            );
            constructionHelp = Text("Construction help", trackControls, "", 14, 94, 292, 38, 13, Palette.Muted);
            selection = Text(
                "Selected track",
                trackControls,
                "EXACT POSE / no selection",
                14,
                140,
                292,
                20,
                14,
                Palette.Accent
            );
            Text(
                "Pose labels",
                trackControls,
                "X / mm            Z / mm           Yaw / deg",
                14,
                168,
                292,
                14,
                12,
                Palette.Muted
            );
            poseX = Input("X mm", trackControls, "0", 14, 190, 92);
            poseZ = Input("Z mm", trackControls, "0", 112, 190, 92);
            poseYaw = Input("Yaw degrees", trackControls, "0", 210, 190, 96);
            Button(
                "Apply exact pose",
                trackControls,
                "Apply exact pose",
                14,
                235,
                292,
                30,
                () =>
                {
                    if (
                        Number(poseX.text, out double x)
                        && Number(poseZ.text, out double z)
                        && Number(poseYaw.text, out double yaw)
                    )
                        sim.ApplyPose(x, z, yaw);
                    else
                        sim.SetMessage("Enter finite decimal measurements.");
                }
            );
            elevateButton = Button(
                "Elevate selection",
                trackControls,
                "Elevate selected track",
                14,
                272,
                292,
                32,
                sim.BeginLift
            );
            Text("Track accessories", trackControls, "TRACK ACCESSORIES", 14, 318, 292, 24, 16, Palette.Accent);
            DragButton(
                trackControls,
                "Buffer stop\n<size=12>Snaps along straights and curves</size>",
                348,
                () => sim.BeginScenic(ScenicCatalogue.BufferStop.id)
            ).name = "Track buffer stop";
            Text("Level crossings", trackControls, "LEVEL CROSSING TRACK", 14, 400, 292, 24, 16, Palette.Accent);
            float accessoryY = 430;
            foreach (var crossing in ScenicCatalogue.Crossings)
            {
                string fit =
                    crossing.crossingTracks == 1 ? "168 mm · track included" : "168 mm · two tracks on 67 mm centres";
                var entry = DragButton(
                    trackControls,
                    crossing.label + "\n<size=12>" + fit + "</size>",
                    accessoryY,
                    () => sim.BeginScenic(crossing.id)
                );
                entry.name = "Track " + crossing.id;
                entry.GetComponentInChildren<TMP_Text>().fontSize = 14;
                accessoryY += 52;
            }
            RefreshCatalogue();
        }

        /// <summary>Sets catalogue Filter.</summary>
        /// <param name="filter">Text used as the filter for this operation.</param>
        public void SetCatalogueFilter(string filter)
        {
            if (filter != "Straight" && filter != "Curve" && filter != "Point")
                return;
            CatalogueFilter = filter;
            RefreshCatalogue();
        }

        /// <summary>Builds grade Toolbar.</summary>
        void BuildGradeToolbar()
        {
            gradeToolbar = Panel(
                "Construction grade toolbar",
                canvas,
                0,
                0,
                0,
                GradeToolbarHeight,
                Palette.Ink,
                true
            ).rectTransform;
            gradeToolbar.anchorMin = Vector2.zero;
            gradeToolbar.anchorMax = new Vector2(1, 0);
            gradeReadout = Text("Grade preview", gradeToolbar, "", 12, 2, 560, 23, 14, Palette.Paper);
            gradeReadout.rectTransform.anchorMax = Vector2.one;
            gradeReadout.rectTransform.sizeDelta = new Vector2(-24, 23);
            string[] labels = { "Increase", "Shallow Increase", "Level", "Shallow Decrease", "Decrease" };
            for (int i = 0; i < GradeModes.Length; i++)
            {
                TrackGradeMode mode = GradeModes[i];
                var button = Button(
                    labels[i] + " grade",
                    gradeToolbar,
                    labels[i],
                    0,
                    0,
                    120,
                    32,
                    () => sim.SetConstructionGrade(mode)
                );
                var rect = (RectTransform)button.transform;
                rect.anchorMin = new Vector2(i / 5f, 1);
                rect.anchorMax = new Vector2((i + 1) / 5f, 1);
                rect.offsetMin = new Vector2(6, -60);
                rect.offsetMax = new Vector2(-6, -27);
                var label = button.GetComponentInChildren<TMP_Text>();
                label.fontSize = 15;
                label.alignment = TextAlignmentOptions.Center;
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(4, 0);
                label.rectTransform.offsetMax = new Vector2(-4, 0);
                gradeButtons[i] = button;
            }
            flexHelp = Text(
                "Flex controls help",
                gradeToolbar,
                "Aim with the pointer · Shift holds the exit free",
                12,
                31,
                490,
                26,
                14,
                Palette.Muted
            );
            flexLeft = FlexAction("Turn flex exit left", "Turn left [Q]", 0.55f, 0.70f, () => sim.TurnFlexExit(-1));
            flexRight = FlexAction("Turn flex exit right", "Turn right [R]", 0.70f, 0.85f, () => sim.TurnFlexExit(1));
            flexPlace = FlexAction("Place flex track", "Place [Enter]", 0.85f, 1, sim.PlaceConstruction);
            gradeToolbar.gameObject.SetActive(false);

            UnityEngine.UI.Button FlexAction(string name, string text, float from, float to, Action action)
            {
                var button = Button(name, gradeToolbar, text, 0, 0, 120, 32, action);
                var rect = (RectTransform)button.transform;
                rect.anchorMin = new Vector2(from, 1);
                rect.anchorMax = new Vector2(to, 1);
                rect.offsetMin = new Vector2(4, -60);
                rect.offsetMax = new Vector2(-6, -27);
                var label = button.GetComponentInChildren<TMP_Text>();
                label.fontSize = 15;
                label.alignment = TextAlignmentOptions.Center;
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(4, 0);
                label.rectTransform.offsetMax = new Vector2(-4, 0);
                return button;
            }
        }

        /// <summary>Refreshes grade Toolbar.</summary>
        /// <param name="left">Numeric left supplied to this operation.</param>
        /// <returns>The Refresh Grade Toolbar float returned by this operation.</returns>
        float RefreshGradeToolbar(float left)
        {
            bool visible = sim.Construction.Active;
            gradeToolbar.gameObject.SetActive(visible);
            if (!visible)
                return 0;
            gradeToolbar.offsetMin = new Vector2(left, DockHeight);
            gradeToolbar.offsetMax = new Vector2(0, DockHeight + GradeToolbarHeight);
            bool flexMode = sim.Construction.FlexMode;
            foreach (var button in gradeButtons)
                button.gameObject.SetActive(!flexMode);
            flexHelp.gameObject.SetActive(flexMode);
            flexLeft.gameObject.SetActive(flexMode);
            flexRight.gameObject.SetActive(flexMode);
            flexPlace.gameObject.SetActive(flexMode);
            if (flexMode)
            {
                var flexAssessment = sim.Construction.Assessment;
                var flex = flexAssessment?.preview?.spec.Flex;
                bool snapped = sim.Construction.FlexExitSnapped;
                flexLeft.interactable = flexRight.interactable = sim.Construction.Endpoint.HasValue && !snapped;
                flexPlace.interactable = flexAssessment?.Allowed == true;
                flexPlace.image.color = flexPlace.interactable ? Palette.Green : Palette.Panel;
                string radius =
                    flex == null ? ""
                    : double.IsFinite(flex.TightestRadiusMm)
                        ? FormattableString.Invariant($"R {flex.TightestRadiusMm:0} mm")
                    : "straight";
                gradeReadout.text =
                    flex == null
                        ? flexAssessment?.message ?? "Flex track · Choose a free level endpoint"
                        : FormattableString.Invariant(
                            $"Flex cut {flex.LengthMm:0.##} mm  ·  Tightest radius {radius}  ·  {(snapped ? "Exit snapped" : "Free exit")}"
                        );
                gradeReadout.color = flexAssessment?.Allowed == false ? Palette.Fault : Palette.Paper;
                return GradeToolbarHeight;
            }
            gradeReadout.color = Palette.Paper;
            bool plain = sim.Construction.Selected?.IsPoint != true;
            for (int i = 0; i < GradeModes.Length; i++)
            {
                var button = gradeButtons[i];
                button.interactable = plain || GradeModes[i] == TrackGradeMode.Level;
                button.image.color = GradeModes[i] == sim.Construction.GradeMode ? Palette.Green : Palette.Panel;
            }
            var assessment = sim.Construction.Assessment;
            var preview = assessment?.preview;
            if (preview == null || preview.spec.IsPoint)
            {
                gradeReadout.text = plain
                    ? "Gradient  ·  Choose an endpoint and track piece"
                    : "Points need level track at board height";
                return GradeToolbarHeight;
            }
            var exit = preview.End(1 - sim.Construction.EntryPort);
            var direction = exit.Outward3D;
            double slope = direction.y / Math.Sqrt(direction.x * direction.x + direction.z * direction.z);
            string height = exit.Position3D.yMm.ToString("0.#", CultureInfo.InvariantCulture);
            string grade = slope.ToString("+0.#%;-0.#%;0%", CultureInfo.InvariantCulture);
            gradeReadout.text =
                "End height "
                + height
                + " mm  ·  Grade "
                + grade
                + "  ·  Supports every "
                + preview.SupportSleeperInterval
                + " sleepers";
            return GradeToolbarHeight;
        }

        /// <summary>Refreshes catalogue.</summary>
        public void RefreshCatalogue()
        {
            if (catalogueSearch == null)
                return;
            var matches = sim.Construction.Catalogue.Search(CatalogueFilter, catalogueSearch.text, recentOnly).ToList();
            foreach (var b in catalogueButtons.Values)
                b.gameObject.SetActive(false);
            int row = 0;
            foreach (var spec in matches)
            {
                var b = catalogueButtons[spec.id];
                b.gameObject.SetActive(true);
                ((RectTransform)b.transform).anchoredPosition = new Vector2(14, -(136 + 44 * row++));
            }
            trackControls.anchoredPosition = new Vector2(0, -(142 + 44 * row));
            recentButton.GetComponent<UnityEngine.UI.Image>().color = recentOnly ? Palette.Green : Palette.Panel;
            recentButton.GetComponentInChildren<TMP_Text>().text = recentOnly ? "Recent: on" : "Recent";
            foreach (var pair in filterButtons)
                pair.Value.color = pair.Key == CatalogueFilter ? Palette.Green : Palette.Ink;
        }

        /// <summary>Refreshes construction Controls.</summary>
        void RefreshConstructionControls()
        {
            constructionHelp.text = sim.ConstructionStatus;
            extendButton.GetComponentInChildren<TMP_Text>().text = sim.Construction.Active
                ? "Exit construction [Esc / E]"
                : "Extend from endpoint [E]";
            freeButton.GetComponentInChildren<TMP_Text>().text = sim.PlaceDisconnected
                ? "Disconnected placement [G]"
                : "Connections on [G]";
            entryButton.interactable = branchButton.interactable =
                sim.Construction.Active && !sim.Construction.FlexMode;
            flexButton.image.color = sim.Construction.FlexMode ? Palette.Green : Palette.Panel;
            elevateButton.interactable =
                !sim.Construction.Active
                && !sim.HasPlacement
                && !sim.LiftActive
                && !sim.PlanningMode
                && sim.LiftSelectionError == null;
            branchButton.GetComponentInChildren<TMP_Text>().text = sim.Construction.BranchContinuation
                ? "Through [C]"
                : "Branch [C]";
            var assessment = sim.PlacementAssessment;
            status.text = assessment?.message ?? sim.Message;
            status.color = assessment != null && !assessment.Allowed ? Palette.Fault : Palette.Accent;
        }
    }
}
