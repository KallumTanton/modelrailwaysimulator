using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;

namespace ModelRailway
{
    public sealed partial class RailwayHud
    {
        /// <summary>Cached Unity UI elements used to build and update the workshop HUD.</summary>
        TMP_Text planningMeasurements,
            planningFindings;

        /// <summary>Cached Unity UI elements used to build and update the workshop HUD.</summary>
        TMP_InputField trackClearance,
            edgeClearance;

        /// <summary>Planning Rows for this railway Hud.</summary>
        Transform planningRows;

        /// <summary>Planning Rows Key for this railway Hud.</summary>
        string planningRowsKey;

        /// <summary>Measure Button for this railway Hud.</summary>
        UnityEngine.UI.Button measureButton;

        /// <summary>Gets whether the Planning tab is visible.</summary>
        /// <value>True when the Planning tab is visible; otherwise false.</value>
        public bool PlanningTabOpen => toolPanel != null && toolPanel.activeSelf && currentTab == "Planning";

        /// <summary>Builds planning.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        void BuildPlanning(Transform parent)
        {
            Text("Planning heading", parent, "LAYOUT PLANNING", 14, 0, 292, 32, 22, Palette.Accent);
            measureButton = Button(
                "Toggle planning",
                parent,
                "Measure points [click twice]",
                14,
                40,
                292,
                36,
                sim.TogglePlanningMode,
                Palette.Green
            );
            Text(
                "Planning hint",
                parent,
                "Click two board points. Anchors snap to track endpoints within 25 mm. Press T for top-down view.",
                14,
                82,
                292,
                54,
                13,
                Palette.Muted
            );
            Button(
                    "Export planning CSV",
                    parent,
                    "Export inventory / report CSV",
                    14,
                    142,
                    292,
                    32,
                    () =>
                    {
                        sim.ExportPlanningReport();
                    }
                )
                .GetComponentInChildren<TMP_Text>()
                .fontSize = 13;
            Text("Clearance heading", parent, "ADVISORY CLEARANCES / mm", 14, 182, 292, 26, 15, Palette.Accent);
            trackClearance = Input(
                "Track clearance threshold",
                parent,
                sim.Layout.trackClearanceThresholdMm.ToString("R", CultureInfo.InvariantCulture),
                14,
                211,
                140
            );
            edgeClearance = Input(
                "Edge clearance threshold",
                parent,
                sim.Layout.edgeClearanceThresholdMm.ToString("R", CultureInfo.InvariantCulture),
                162,
                211,
                144
            );
            Button(
                "Apply planning thresholds",
                parent,
                "Apply thresholds",
                14,
                253,
                292,
                30,
                () =>
                {
                    if (Number(trackClearance.text, out var a) && Number(edgeClearance.text, out var b))
                        sim.SetClearanceThresholds(a, b);
                }
            );
            var rows = Rect("Planning rows", parent, 14, 294, 292, 350);
            var scroll = rows.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            scroll.horizontal = false;
            var viewport = Panel("Review viewport", rows, 0, 0, 292, 350, Color.white, true).rectTransform;
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = viewport.offsetMax = Vector2.zero;
            viewport.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;
            var content = Rect("Review content", viewport, 0, 0, 0, 350);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0, 1);
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28;
            scroll.viewport = viewport;
            scroll.content = content;
            planningRows = content.transform;
            planningMeasurements = Text("Measurements", planningRows, "", 0, 0, 1, 1, 12, Palette.Paper);
            planningMeasurements.gameObject.SetActive(false);
            planningFindings = Text("Clearance findings", planningRows, "", 0, 0, 1, 1, 12, Palette.Muted);
            planningFindings.gameObject.SetActive(false);
        }

        /// <summary>Refreshes planning.</summary>
        public void RefreshPlanning()
        {
            if (!PlanningTabOpen || InputFocused)
                return;
            measureButton.GetComponentInChildren<TMP_Text>().text = sim.PlanningMode
                ? (sim.MeasurementPending ? "Cancel measurement [Esc]" : "Exit measuring [Esc]")
                : "Measure points [click twice]";
            measureButton.GetComponent<UnityEngine.UI.Image>().color = sim.PlanningMode ? Palette.Green : Palette.Panel;
            planningMeasurements.text =
                "MEASUREMENTS\n"
                + string.Join(
                    "\n",
                    sim.Layout.measurements.Select(
                        (m, i) =>
                            $"{i + 1}. {m.label}: {m.DistanceMm(sim.Layout).ToString("0.##", CultureInfo.InvariantCulture)} mm"
                    )
                );
            var findings = sim.PlanningFindings.ToArray();
            planningFindings.text =
                "CLEARANCE FINDINGS\n"
                + string.Join(
                    "\n",
                    findings.Select(f =>
                        $"{f.firstTrackId}{(f.secondTrackId == null ? "" : " / " + f.secondTrackId)}: "
                        + $"{f.distanceMm.ToString("0.##", CultureInfo.InvariantCulture)} mm"
                    )
                );
            string key =
                string.Join(
                    "|",
                    sim.Layout.measurements.Select(m =>
                        m.id
                        + ":"
                        + m.label
                        + ":"
                        + m.DistanceMm(sim.Layout).ToString("R", CultureInfo.InvariantCulture)
                    )
                )
                + "#"
                + string.Join(
                    "|",
                    findings.Select(f =>
                        f.firstTrackId
                        + ":"
                        + f.secondTrackId
                        + ":"
                        + f.distanceMm.ToString("R", CultureInfo.InvariantCulture)
                    )
                )
                + "#"
                + string.Join("|", sim.SelectedFindingIds);
            if (key == planningRowsKey)
                return;
            planningRowsKey = key;
            foreach (Transform child in planningRows.Cast<Transform>().ToArray())
                if (child != planningMeasurements.transform && child != planningFindings.transform)
                    Destroy(child.gameObject);
            float y = 0;
            Text("Measurements label", planningRows, "MEASUREMENTS", 0, y, 292, 22, 14, Palette.Accent);
            y += 24;
            foreach (var m in sim.Layout.measurements)
            {
                var item = m;
                Input("Edit " + m.id, planningRows, m.label, 0, y, 188)
                    .onEndEdit.AddListener(v => sim.RenameMeasurement(item.id, v));
                Button("Remove " + m.id, planningRows, "×", 194, y, 36, 34, () => sim.RemoveMeasurement(item.id));
                Text(
                    "Distance " + m.id,
                    planningRows,
                    m.DistanceMm(sim.Layout).ToString("0.##", CultureInfo.InvariantCulture) + " mm",
                    232,
                    y,
                    58,
                    32,
                    11,
                    Palette.Muted
                );
                y += 39;
            }
            y += 4;
            Text(
                "Clearance findings label",
                planningRows,
                "CLEARANCE / click to select",
                0,
                y,
                292,
                22,
                14,
                Palette.Accent
            );
            y += 24;
            foreach (var finding in findings)
            {
                var f = finding;
                string ShortId(string id) => id.Substring(0, System.Math.Min(6, id.Length));
                string label =
                    $"{ShortId(f.firstTrackId)}{(f.secondTrackId == null ? "" : " / " + ShortId(f.secondTrackId))} "
                    + $"· {f.distanceMm:0.##} mm";
                var button = Button(
                    "Finding " + f.firstTrackId + f.secondTrackId,
                    planningRows,
                    label,
                    0,
                    y,
                    292,
                    30,
                    () => sim.SelectFinding(f)
                );
                button.GetComponentInChildren<TMP_Text>().fontSize = 11;
                button.GetComponent<UnityEngine.UI.Image>().color = sim.IsFindingSelected(f)
                    ? Palette.Green
                    : Palette.Panel;
                y += 33;
            }
            ((RectTransform)planningRows).SetSizeWithCurrentAnchors(
                RectTransform.Axis.Vertical,
                System.Math.Max(350, y)
            );
        }
    }
}
