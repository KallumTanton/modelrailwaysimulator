using TMPro;
using UnityEngine;

namespace ModelRailway
{
    public sealed partial class RailwayHud
    {
        /// <summary>Landscape Side for this railway Hud.</summary>
        TMP_InputField landscapeSide;

        /// <summary>Landscape Tools for this railway Hud.</summary>
        RectTransform landscapeTools;

        /// <summary>Cached Unity UI elements used to build and update the workshop HUD.</summary>
        UnityEngine.UI.Button landscapeApply,
            landscapeMove;

        /// <summary>Landscape Move Modal for this railway Hud.</summary>
        GameObject landscapeMoveModal;

        /// <summary>Landscape Tool Buttons for this railway Hud.</summary>
        readonly UnityEngine.UI.Image[] landscapeToolButtons = new UnityEngine.UI.Image[7];

        /// <summary>Builds landscape.</summary>
        /// <param name="panel">Transform value supplied as panel.</param>
        void BuildLandscape(Transform panel)
        {
            Text("Landscape heading", panel, "LANDSCAPE CANVAS", 14, 0, 292, 32, 21, Palette.Accent);
            Text("Canvas side label", panel, "Square side (mm)", 14, 43, 145, 31, 14, Palette.Muted);
            landscapeSide = Input("Canvas side", panel, sim.LandscapePlacementSize.ToString(Invariant), 167, 40, 139);
            Button(
                "Add landscape canvas",
                panel,
                "Add canvas",
                14,
                86,
                141,
                36,
                () =>
                {
                    if (!ReadSide(out double side))
                        return;
                    sim.LandscapePlacementSize = side;
                    sim.BeginLandscape();
                },
                Palette.Green
            );
            Button(
                "Preview landscape resize",
                panel,
                "Preview resize",
                165,
                86,
                141,
                36,
                () =>
                {
                    if (ReadSide(out double side))
                        sim.PreviewLandscapeSize(side);
                }
            );

            landscapeTools = Rect("Landscape tools", panel, 0, 135, 320, 468);
            string[] labels = { "Raise", "Lower", "Smooth", "Roughen", "Flatten", "Meet Track", "Create Slopes" };
            for (int i = 0; i < labels.Length; i++)
            {
                var tool = (LandscapeTool)i;
                bool last = i == labels.Length - 1;
                var button = Button(
                    "Landscape " + labels[i],
                    landscapeTools,
                    labels[i],
                    i % 2 == 0 ? 14 : 165,
                    i / 2 * 37,
                    last ? 292 : 141,
                    33,
                    () => sim.SelectLandscapeTool(tool)
                );
                landscapeToolButtons[i] = button.GetComponent<UnityEngine.UI.Image>();
            }
            LandscapeSlider(
                landscapeTools,
                "Diameter",
                149,
                1,
                50,
                sim.LandscapeDiameter,
                true,
                " mm",
                value => sim.LandscapeDiameter = value
            );
            LandscapeSlider(
                landscapeTools,
                "Hardness",
                198,
                0,
                100,
                sim.LandscapeHardness * 100,
                true,
                "%",
                value => sim.LandscapeHardness = value / 100
            );
            LandscapeSlider(
                landscapeTools,
                "Strength",
                247,
                1,
                100,
                sim.LandscapeStrength * 100,
                true,
                "%",
                value => sim.LandscapeStrength = value / 100
            );
            LandscapeSlider(
                landscapeTools,
                "Side slope",
                296,
                0,
                4,
                sim.LandscapeSlope,
                false,
                "",
                value => sim.LandscapeSlope = value
            );

            landscapeApply = Button(
                "Apply landscape preview",
                landscapeTools,
                "Apply preview",
                14,
                352,
                141,
                35,
                sim.ApplyLandscapeDraft,
                Palette.Green
            );
            Button("Focus landscape", landscapeTools, "Focus canvas", 165, 352, 141, 35, sim.FocusLandscape);
            Button(
                "Pick terrain profile",
                landscapeTools,
                "Pick profile line",
                14,
                391,
                141,
                35,
                sim.PickLandscapeProfile
            );
            Button("Export terrain", landscapeTools, "Export terrain", 165, 391, 141, 35, sim.ExportLandscape);
            landscapeMove = Button(
                "Move Canvas",
                landscapeTools,
                "Move Canvas",
                14,
                430,
                141,
                35,
                () =>
                {
                    if (sim.SelectedLandscape != null)
                        OpenModal(landscapeMoveModal);
                }
            );
            Button("Remove landscape", landscapeTools, "Remove canvas", 165, 430, 141, 35, sim.DeleteLandscape);

            landscapeMoveModal = PauseShade("Confirm landscape move");
            var confirm = PauseWindow(landscapeMoveModal, "Move landscape window", 470, 152);
            Text("Landscape move question", confirm, "Move this landscape canvas?", 24, 24, 422, 40, 26, Palette.Paper);
            Button("Cancel landscape move", confirm, "Cancel", 24, 82, 205, 46, CloseModal);
            Button(
                "Confirm Move Canvas",
                confirm,
                "Move Canvas",
                241,
                82,
                205,
                46,
                () =>
                {
                    CloseModal();
                    sim.BeginLandscapeMove();
                },
                Palette.Green
            );
        }

        /// <summary>Reads side.</summary>
        /// <param name="side">Output double stored in side.</param>
        /// <returns>True when read Side holds; otherwise false.</returns>
        bool ReadSide(out double side)
        {
            if (
                Number(landscapeSide.text, out side)
                && side >= LandscapeCanvas.MinimumSideMm
                && side <= LandscapeCanvas.MaximumSideMm
            )
                return true;
            sim.SetMessage(
                $"Enter a side length of {LandscapeCanvas.MinimumSideMm}–{LandscapeCanvas.MaximumSideMm} mm."
            );
            return false;
        }

        /// <summary>Updates landscape Slider for railway Hud.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="label">Text used as the label for this operation.</param>
        /// <param name="y">Numeric y supplied to this operation.</param>
        /// <param name="min">Lower or upper bound used by the operation.</param>
        /// <param name="max">Lower or upper bound used by the operation.</param>
        /// <param name="current">Numeric current supplied to this operation.</param>
        /// <param name="whole">Whether whole is enabled.</param>
        /// <param name="units">Text used as the units for this operation.</param>
        /// <param name="change">System.Action&lt;double&gt; value supplied as change.</param>
        void LandscapeSlider(
            Transform parent,
            string label,
            float y,
            float min,
            float max,
            double current,
            bool whole,
            string units,
            System.Action<double> change
        )
        {
            var reading = Text(label + " reading", parent, "", 14, y, 292, 22, 14, Palette.Paper);
            var root = Rect(label + " slider", parent, 14, y + 23, 292, 19);
            var groove = Panel("Track", root, 0, 7, 292, 5, Palette.Ink, true);
            var handles = Rect("Handle area", root, 7, 0, 278, 19);
            var thumb = Panel("Handle", handles, 0, 0, 14, 19, Palette.Accent, true);
            thumb.rectTransform.anchorMin = Vector2.zero;
            thumb.rectTransform.anchorMax = Vector2.up;
            thumb.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            thumb.rectTransform.anchoredPosition = Vector2.zero;
            thumb.rectTransform.sizeDelta = new Vector2(14, 0);
            var slider = root.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.targetGraphic = groove;
            slider.handleRect = thumb.rectTransform;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = whole;
            slider.value = (float)current;
            void Read(float value)
            {
                reading.text =
                    label == "Side slope"
                        ? value == 0
                            ? "Side slope   Vertical"
                            : "Side slope   1:" + value.ToString("0.##", Invariant)
                        : label + "   " + value.ToString("0", Invariant) + units;
            }
            Read(slider.value);
            slider.onValueChanged.AddListener(value =>
            {
                if (!whole && value != 0)
                    value = Mathf.Max(0.5f, Mathf.Round(value * 4) / 4);
                slider.SetValueWithoutNotify(value);
                change(value);
                Read(value);
            });
        }

        /// <summary>Updates show Landscape for railway Hud.</summary>
        public void ShowLandscape()
        {
            ShowTab("Landscape");
            double side = sim.SelectedLandscape?.SideMm ?? sim.LandscapePlacementSize;
            landscapeSide.SetTextWithoutNotify(side.ToString("R", Invariant));
            RefreshLandscape();
        }

        /// <summary>Refreshes landscape.</summary>
        void RefreshLandscape()
        {
            if (currentTab != "Landscape" || !toolPanel.activeSelf)
                return;
            var canvas = sim.SelectedLandscape;

            landscapeTools.gameObject.SetActive(canvas != null);
            landscapeApply.interactable = sim.LandscapeDraft && !sim.MovingLandscape;
            landscapeMove.interactable = !sim.MovingLandscape;
            for (int i = 0; i < landscapeToolButtons.Length; i++)
                landscapeToolButtons[i].color = (int)sim.LandscapingTool == i ? Palette.Green : Palette.Ink;
        }
    }
}
