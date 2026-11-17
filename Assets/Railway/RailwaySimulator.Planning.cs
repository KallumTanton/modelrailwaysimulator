using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ModelRailway
{
    public sealed partial class RailwaySimulator
    {
        /// <summary>Gets or sets whether measurement and planning tools are active.</summary>
        /// <value>True when measurement and planning tools are active; otherwise false.</value>
        public bool PlanningMode { get; private set; }

        /// <summary>Measuring From for this railway Simulator.</summary>
        MeasurementAnchor measuringFrom;

        /// <summary>Measuring Preview for this railway Simulator.</summary>
        MeasurementAnchor measuringPreview;

        /// <summary>Measurement Preview Object for this railway Simulator.</summary>
        GameObject measurementPreviewObject;

        /// <summary>Measurement Preview Line for this railway Simulator.</summary>
        LineRenderer measurementPreviewLine;

        /// <summary>Measurement Preview Label for this railway Simulator.</summary>
        TMPro.TextMeshPro measurementPreviewLabel;

        /// <summary>Measurement Snap Marker for this railway Simulator.</summary>
        GameObject measurementSnapMarker;

        /// <summary>Finding Marker for this railway Simulator.</summary>
        GameObject findingMarker;

        /// <summary>Stores selected Finding Track ID and selected Finding Second ID for railway Simulator.</summary>
        string selectedFindingTrackId,
            selectedFindingSecondId;

        /// <summary>Cached Planning Findings for this railway Simulator.</summary>
        List<ClearanceFinding> cachedPlanningFindings;

        /// <summary>Last Planning Check for this railway Simulator.</summary>
        int lastPlanningCheck = -100;

        /// <summary>Measurement Views for this railway Simulator.</summary>
        readonly Dictionary<string, GameObject> measurementViews = new Dictionary<string, GameObject>();

        /// <summary>Enters or exits planning mode and cancels any active track lift.</summary>
        public void TogglePlanningMode()
        {
            CancelLift();
            if (PlanningMode)
                ExitPlanningMode();
            else
            {
                PlanningMode = true;
                measuringFrom = null;
                Message = "Planning: click two points; endpoints and board edges snap within 25 mm. Esc cancels.";
            }
        }

        /// <summary>Updates exit Planning Mode for railway Simulator.</summary>
        public void ExitPlanningMode()
        {
            PlanningMode = false;
            measuringFrom = null;
            measuringPreview = null;
            if (measurementPreviewObject)
                measurementPreviewObject.SetActive(false);
            if (measurementSnapMarker)
                measurementSnapMarker.SetActive(false);
            Message = "Planning overlay hidden.";
        }

        /// <summary>Clears the pending measurement and its preview.</summary>
        public void CancelMeasurement()
        {
            measuringFrom = null;
            measuringPreview = null;
            Message = "Measurement cancelled.";
        }

        /// <summary>Gets whether the first measurement point has been selected.</summary>
        /// <value>True when the first measurement point has been selected; otherwise false.</value>
        public bool MeasurementPending => measuringFrom != null;

        /// <summary>Updates the measurement preview and snap markers while the pointer moves.</summary>
        public void UpdateMeasurementPreview()
        {
            if (
                !PlanningMode
                || measuringFrom == null
                || UnityEngine.EventSystems.EventSystem.current?.IsPointerOverGameObject() == true
                || !PointerBoard(out var p)
            )
            {
                measuringPreview = null;
                if (measurementPreviewObject)
                    measurementPreviewObject.SetActive(false);
                if (measurementSnapMarker)
                    measurementSnapMarker.SetActive(false);
                return;
            }
            measuringPreview = AnchorAt(p);
            if (measurementPreviewObject == null)
            {
                measurementPreviewObject = new GameObject("Measurement preview");
                measurementPreviewObject.transform.SetParent(entities, false);
                measurementPreviewLine = measurementPreviewObject.AddComponent<LineRenderer>();
                measurementPreviewLine.positionCount = 2;
                measurementPreviewLine.widthMultiplier = .002f;
                measurementPreviewLine.sharedMaterial = RailVisual.Material(Palette.Accent);
                var label = new GameObject("Preview label");
                label.transform.SetParent(measurementPreviewObject.transform, false);
                measurementPreviewLabel = label.AddComponent<TMPro.TextMeshPro>();
                measurementPreviewLabel.fontSize = 3;
                measurementPreviewLabel.color = Palette.Accent;
                measurementPreviewLabel.alignment = TMPro.TextAlignmentOptions.Center;
            }
            var a = measuringFrom.Resolve(Layout);
            var b = measuringPreview.Resolve(Layout);
            measurementPreviewLine.SetPosition(0, a.Render(1.06));
            measurementPreviewLine.SetPosition(1, b.Render(1.06));
            measurementPreviewLabel.text = FormatLength((a - b).Length);
            measurementPreviewLabel.transform.position = ((a + b) * .5).Render(1.08);
            measurementPreviewLabel.transform.rotation = viewCamera.transform.rotation;
            measurementPreviewObject.SetActive(true);
            if (measuringPreview.snapped)
            {
                if (!measurementSnapMarker)
                {
                    measurementSnapMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    measurementSnapMarker.name = "Measurement snap target";
                    UnityEngine.Object.Destroy(measurementSnapMarker.GetComponent<Collider>());
                    measurementSnapMarker.transform.SetParent(entities, false);
                    measurementSnapMarker.transform.localScale = Vector3.one * .022f;
                    measurementSnapMarker.GetComponent<Renderer>().sharedMaterial = RailVisual.Material(Palette.Accent);
                }
                measurementSnapMarker.transform.position = b.Render(1.07);
                measurementSnapMarker.SetActive(true);
            }
            else if (measurementSnapMarker)
                measurementSnapMarker.SetActive(false);
        }

        /// <summary>Finds the nearest track endpoint within 25 mm of a board-space point.</summary>
        /// <param name="p">Board-space X/Z point used to find the nearest track endpoint.</param>
        /// <returns>Measurement anchor at the nearest track endpoint within 25 mm, or a free board point.</returns>
        MeasurementAnchor AnchorAt(MmPoint p)
        {
            TrackEnd? best = null;
            double distance = 25;
            foreach (var t in Layout.tracks)
                for (int e = 0; e < t.links.Length; e++)
                {
                    var end = t.End(e);
                    double d = (end.Position - p).Length;
                    if (d < distance)
                    {
                        distance = d;
                        best = end;
                    }
                }
            if (!best.HasValue)
            {
                double left = Math.Abs(p.x + Layout.widthMm / 2),
                    right = Math.Abs(p.x - Layout.widthMm / 2),
                    front = Math.Abs(p.z + Layout.depthMm / 2),
                    back = Math.Abs(p.z - Layout.depthMm / 2);
                double d = Math.Min(Math.Min(left, right), Math.Min(front, back));
                if (d <= 25)
                {
                    if (d == left)
                        p.x = -Layout.widthMm / 2;
                    else if (d == right)
                        p.x = Layout.widthMm / 2;
                    else if (d == front)
                        p.z = -Layout.depthMm / 2;
                    else
                        p.z = Layout.depthMm / 2;
                }
                return new MeasurementAnchor { point = p, snapped = d <= 25 };
            }
            var x = best.Value;
            int route =
                x.end == 0 ? x.track.selectedRoute
                : x.end == 2 ? 1
                : 0;
            return new MeasurementAnchor
            {
                trackId = x.track.id,
                route = route,
                endpoint = x.end,
                distanceMm = x.end == 0 ? 0 : x.track.RouteLength(route),
                point = x.Position,
                snapped = true,
            };
        }

        /// <summary>Updates planning Click for railway Simulator.</summary>
        void PlanningClick()
        {
            if (!PointerBoard(out var p))
                return;
            var anchor = AnchorAt(p);
            measuringPreview = anchor;
            if (measuringFrom == null)
            {
                measuringFrom = anchor;
                Message = "Measurement start set. Click the second point.";
                return;
            }
            string before = LayoutPersistence.Serialize(Session);
            Layout.measurements.Add(
                new MeasurementAnnotation
                {
                    label = "Measurement " + (Layout.measurements.Count + 1),
                    a = measuringFrom,
                    b = anchor,
                }
            );
            measuringFrom = null;
            measuringPreview = null;
            if (measurementPreviewObject)
                measurementPreviewObject.SetActive(false);
            History.Record("Add measurement", before, LayoutPersistence.Serialize(Session));
            SyncPlanningViews();
            hud.Refresh();
        }

        /// <summary>Removes measurement.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        public void RemoveMeasurement(string id)
        {
            var m = Layout.measurements.FirstOrDefault(x => x.id == id);
            if (m == null)
                return;
            string before = LayoutPersistence.Serialize(Session);
            Layout.measurements.Remove(m);
            History.Record("Remove measurement", before, LayoutPersistence.Serialize(Session));
            SyncPlanningViews();
        }

        /// <summary>Renames measurement.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <param name="label">Text used as the label for this operation.</param>
        public void RenameMeasurement(string id, string label)
        {
            var m = Layout.measurements.FirstOrDefault(x => x.id == id);
            if (m == null || string.IsNullOrWhiteSpace(label) || label.Length > 512 || m.label == label)
                return;
            string before = LayoutPersistence.Serialize(Session);
            m.label = label.Trim();
            History.Record("Rename measurement", before, LayoutPersistence.Serialize(Session));
        }

        /// <summary>Sets clearance Thresholds.</summary>
        /// <param name="track">Track model to use.</param>
        /// <param name="edge">Numeric edge supplied to this operation.</param>
        public void SetClearanceThresholds(double track, double edge)
        {
            if (!double.IsFinite(track) || !double.IsFinite(edge) || track < 0 || edge < 0)
            {
                Message = "Clearance thresholds must be non-negative millimetres.";
                return;
            }
            string before = LayoutPersistence.Serialize(Session);
            Layout.trackClearanceThresholdMm = track;
            Layout.edgeClearanceThresholdMm = edge;
            History.Record("Change planning thresholds", before, LayoutPersistence.Serialize(Session));
            hud.Refresh();
        }

        /// <summary>Exports planning findings and measurements to CSV and returns the status message.</summary>
        /// <returns>Success or failure status message, including the export path or error.</returns>
        public string ExportPlanningReport()
        {
            try
            {
                var path = Path.Combine(Application.persistentDataPath, "Layouts", "layout-planning.csv");
                PlanningDeliverables.Export(Session, path);
                return Message = "Planning report exported: " + path;
            }
            catch (Exception e)
            {
                return Message = "Planning report failed: " + e.Message;
            }
        }

        /// <summary>Gets current layout-advisory findings.</summary>
        /// <value>Current layout-advisory findings.</value>
        public IReadOnlyList<ClearanceFinding> PlanningFindings
        {
            get
            {
                if (cachedPlanningFindings == null || TickCount - lastPlanningCheck >= 30)
                {
                    cachedPlanningFindings = LayoutDiagnostics.Inspect(
                        Layout,
                        Layout.trackClearanceThresholdMm,
                        Layout.edgeClearanceThresholdMm
                    );
                    lastPlanningCheck = TickCount;
                }
                return cachedPlanningFindings;
            }
        }

        /// <summary>Selects the tracks named by an advisory and displays its location and clearance.</summary>
        /// <param name="f">Layout advisory to select or compare with the current selection.</param>
        public void SelectFinding(ClearanceFinding f)
        {
            var t = Layout.tracks.Find(x => x.id == f.firstTrackId);
            if (t == null)
                return;
            selected.Clear();
            selected.Add(t.id);
            primarySelection = t.id;
            if (f.secondTrackId != null)
            {
                selected.Add(f.secondTrackId);
            }
            selectedFindingTrackId = f.firstTrackId;
            selectedFindingSecondId = f.secondTrackId;
            if (!findingMarker)
            {
                findingMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                findingMarker.name = "Selected clearance finding";
                Destroy(findingMarker.GetComponent<Collider>());
                findingMarker.transform.SetParent(entities, false);
                findingMarker.transform.localScale = Vector3.one * .026f;
                findingMarker.GetComponent<Renderer>().sharedMaterial = RailVisual.Material(Palette.Fault);
            }
            findingMarker.transform.position = f.location.Render(1.08);
            hud.ShowPose();
            Message =
                f.message
                + " "
                + f.distanceMm.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
                + " mm.";
        }

        /// <summary>Checks whether the advisory matches the currently selected track pair.</summary>
        /// <param name="f">Layout advisory to select or compare with the current selection.</param>
        /// <returns>True when both finding track IDs match the selected advisory; otherwise false.</returns>
        public bool IsFindingSelected(ClearanceFinding f) =>
            f.firstTrackId == selectedFindingTrackId && f.secondTrackId == selectedFindingSecondId;

        /// <summary>Gets IDs of advisory findings selected in the Planning panel.</summary>
        /// <value>IDs of advisory findings selected in the Planning panel.</value>
        public IEnumerable<string> SelectedFindingIds => new[] { selectedFindingTrackId, selectedFindingSecondId };

        /// <summary>Updates present Planning for railway Simulator.</summary>
        void PresentPlanning()
        {
            SyncPlanningViews();
        }

        /// <summary>Updates sync Planning Views for railway Simulator.</summary>
        void SyncPlanningViews()
        {
            var live = new HashSet<string>();
            foreach (var m in Layout.measurements)
            {
                live.Add(m.id);
                var a = m.a.Resolve(Layout);
                var b = m.b.Resolve(Layout);
                if (!measurementViews.TryGetValue(m.id, out var go))
                {
                    go = new GameObject("Measurement " + m.id);
                    go.transform.SetParent(entities, false);
                    var line = go.AddComponent<LineRenderer>();
                    line.positionCount = 2;
                    line.widthMultiplier = 0.002f;
                    line.sharedMaterial = RailVisual.Material(Palette.Accent);
                    var label = new GameObject("Dimension label");
                    label.transform.SetParent(go.transform, false);
                    label.AddComponent<TextMesh>();
                    measurementViews[m.id] = go;
                }
                var lr = go.GetComponent<LineRenderer>();
                lr.SetPosition(0, a.Render(1.06));
                lr.SetPosition(1, b.Render(1.06));
                var text = go.GetComponentInChildren<TextMesh>();
                text.text = FormatLength((a - b).Length);
                text.characterSize = 0.012f;
                text.anchor = TextAnchor.MiddleCenter;
                text.transform.position = ((a + b) * 0.5).Render(1.075);
                text.transform.rotation = viewCamera.transform.rotation;
                go.SetActive(PlanningMode);
            }
            foreach (var id in measurementViews.Keys.Where(id => !live.Contains(id)).ToArray())
            {
                Destroy(measurementViews[id]);
                measurementViews.Remove(id);
            }
        }

        /// <summary>Formats a millimetre distance as metres, centimetres, or millimetres for display.</summary>
        /// <param name="mm"> in millimetres.</param>
        /// <returns>A display string rounded to the selected metre, centimetre, or millimetre format.</returns>
        static string FormatLength(double mm) =>
            mm >= 1000 ? (mm / 1000).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " m"
            : mm >= 100 ? (mm / 10).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " cm"
            : mm.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " mm";
    }
}
