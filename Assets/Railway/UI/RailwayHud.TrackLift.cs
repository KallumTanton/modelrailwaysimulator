using System;
using TMPro;
using UnityEngine;

namespace ModelRailway
{
    public sealed partial class RailwayHud
    {
        /// <summary>Lift Toolbar for this railway Hud.</summary>
        RectTransform liftToolbar;

        /// <summary>Lift Readout for this railway Hud.</summary>
        TMP_Text liftReadout;

        /// <summary>Cached Unity UI elements used to build and update the workshop HUD.</summary>
        UnityEngine.UI.Button liftApply,
            liftNormal,
            liftShallow;

        /// <summary>Builds lift Toolbar.</summary>
        void BuildLiftToolbar()
        {
            liftToolbar = Panel(
                "Elevate toolbar",
                canvas,
                0,
                0,
                0,
                GradeToolbarHeight,
                Palette.Ink,
                true
            ).rectTransform;
            liftToolbar.anchorMin = Vector2.zero;
            liftToolbar.anchorMax = new Vector2(1, 0);
            liftReadout = Text("Elevate preview", liftToolbar, "", 12, 2, 560, 23, 14, Palette.Paper);
            liftReadout.rectTransform.anchorMax = Vector2.one;
            liftReadout.rectTransform.sizeDelta = new Vector2(-24, 23);
            Add("Lower by 5 mm", "−5 mm", 0, () => sim.StepLift(-1));
            Add("Raise by 5 mm", "+5 mm", 1, () => sim.StepLift(1));
            liftNormal = Add("Normal approach", "Normal · 3%", 2, () => sim.SetLiftShallow(false));
            liftShallow = Add("Shallow approach", "Shallow · 2%", 3, () => sim.SetLiftShallow(true));
            liftApply = Add("Apply elevation", "Apply [Enter]", 4, sim.ApplyLift);
            Add("Cancel elevation", "Cancel [Esc]", 5, sim.CancelLift);
            liftToolbar.gameObject.SetActive(false);

            UnityEngine.UI.Button Add(string name, string text, int index, Action action)
            {
                var button = Button(name, liftToolbar, text, 0, 0, 120, 32, action);
                var rect = (RectTransform)button.transform;
                rect.anchorMin = new Vector2(index / 6f, 1);
                rect.anchorMax = new Vector2((index + 1) / 6f, 1);
                rect.offsetMin = new Vector2(6, -60);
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

        /// <summary>Refreshes lift Toolbar.</summary>
        /// <param name="left">Numeric left supplied to this operation.</param>
        /// <returns>The Refresh Lift Toolbar float returned by this operation.</returns>
        float RefreshLiftToolbar(float left)
        {
            liftToolbar.gameObject.SetActive(sim.LiftActive);
            if (!sim.LiftActive)
                return 0;
            liftToolbar.offsetMin = new Vector2(left, DockHeight);
            liftToolbar.offsetMax = new Vector2(0, DockHeight + GradeToolbarHeight);
            var preview = sim.LiftPreview;
            bool allowed = preview?.Allowed == true;
            liftReadout.text = FormattableString.Invariant(
                $"Elevate {sim.LiftDeltaMm:+0;-0;0} mm  ·  {preview?.Message}"
            );
            liftReadout.color = allowed ? Palette.Paper : Palette.Fault;
            liftApply.interactable = allowed;
            liftApply.image.color = allowed ? Palette.Green : Palette.Panel;
            liftNormal.image.color = sim.LiftShallow ? Palette.Panel : Palette.Green;
            liftShallow.image.color = sim.LiftShallow ? Palette.Green : Palette.Panel;
            return GradeToolbarHeight;
        }
    }
}
