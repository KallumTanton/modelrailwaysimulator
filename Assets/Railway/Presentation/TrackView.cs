using System;
using System.Collections.Generic;
using UnityEngine;

namespace ModelRailway
{
    /// <summary>Renders track geometry and its derived visual state.</summary>
    public sealed class TrackView : MonoBehaviour
    {
        /// <summary>Gets or sets model for track View.</summary>
        /// <value>Model for track View.</value>
        public TrackModel Model { get; private set; }

        /// <summary>Stores physical and abstract Root and pick Root for track View.</summary>
        GameObject physical,
            abstractRoot,
            pickRoot;

        /// <summary>Ends for this track View.</summary>
        Renderer[] ends;

        /// <summary>Fitting Root for this track View.</summary>
        GameObject fittingRoot;

        /// <summary>Rendered Adjustments for this track View.</summary>
        double[] renderedAdjustments;

        /// <summary>Rendered Grade for this track View.</summary>
        TrackGradeProfile renderedGrade;

        /// <summary>Rendered Spec for this track View.</summary>
        TrackDefinition renderedSpec;

        /// <summary>Conduction for this track View.</summary>
        readonly List<(Renderer renderer, int route, int side, double distance, float height)> conduction = new();

        /// <summary>Centres for this track View.</summary>
        readonly List<LineRenderer> centres = new List<LineRenderer>();

        /// <summary>Pulses for this track View.</summary>
        readonly List<GameObject> pulses = new List<GameObject>();

        /// <summary>Blades for this track View.</summary>
        readonly List<Transform> blades = new List<Transform>();

        /// <summary>Throwbar for this track View.</summary>
        Transform throwbar;

        /// <summary>Returns right from track View.</summary>
        /// <param name="tangent">Tangent position in board X/Z millimetres.</param>
        /// <returns>The Right millimetre Point returned by this operation.</returns>
        static MmPoint Right(MmPoint tangent) => new MmPoint(tangent.z, -tangent.x);

        /// <summary>Returns offset from track View.</summary>
        /// <param name="point">Point position in world X/Y/Z millimetres.</param>
        /// <param name="offset">Offset position in board X/Z millimetres.</param>
        /// <returns>The Offset Track Point3 returned by this operation.</returns>
        static TrackPoint3 Offset(TrackPoint3 point, MmPoint offset) => point + new TrackVector3(offset.x, 0, offset.z);

        /// <summary>Updates build for track View.</summary>
        /// <param name="model">Track Model value supplied as model.</param>
        public void Build(TrackModel model)
        {
            Model = model;
            var spec = model.spec;
            double gauge = RailwayCatalogue.Scale(spec.scaleId).gaugeMm;
            renderedGrade = model.GradeProfile;
            renderedSpec = model.spec;
            physical = new GameObject("Sleepers and rails");
            physical.transform.SetParent(transform, false);
            abstractRoot = new GameObject("Abstract track");
            abstractRoot.transform.SetParent(transform, false);
            pickRoot = new GameObject("Track pick areas");
            pickRoot.transform.SetParent(transform, false);
            int sleepers = spec.SleeperIntervals;
            for (int i = 0; i <= sleepers; i++)
            {
                double s = spec.LengthMm * i / sleepers;
                var p = spec.Point(s);
                float width = (float)(TrackElevation.SleeperWidthMm / 1000);
                if (spec.IsPoint)
                {
                    double lo = 0,
                        hi = spec.RouteLength(1);
                    for (int j = 0; j < 35; j++)
                    {
                        double mid = (lo + hi) / 2;
                        if (spec.RoutePoint(mid, 1).z < s)
                            lo = mid;
                        else
                            hi = mid;
                    }
                    var branch = spec.RoutePoint((lo + hi) / 2, 1);
                    p = new MmPoint(branch.x / 2, s);
                    width += (float)(Math.Abs(branch.x) / 1000);
                }
                var point = spec.IsPoint ? new TrackPoint3(p.x, 0, p.z) : model.LocalBodyPoint3(s);
                var tie = RailVisual.Shape(
                    "Sleeper",
                    physical.transform,
                    point.Render(RailVisual.BoardTop + 0.001),
                    new Vector3(width, 0.002f, 0.0028f),
                    Palette.Sleeper
                );
                tie.transform.localRotation = Quaternion.LookRotation(model.LocalBodyTangent3(s).Render());
            }
            for (int route = 0; route < spec.RouteCount; route++)
            {
                double length = spec.RouteLength(route);
                int n = Math.Max(1, (int)Math.Ceiling(length / 5));
                for (int i = 0; i < n; i++)
                {
                    double a = length * i / n,
                        b = length * (i + 1) / n,
                        mid = (a + b) / 2;
                    var pa = model.LocalBodyPoint3(a, route);
                    var pb = model.LocalBodyPoint3(b, route);
                    var ra = Right(spec.RouteTangent(a, route));
                    var rb = Right(spec.RouteTangent(b, route));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var p1 = Offset(pa, ra * (side * (gauge / 2 + 0.6)));
                        var p2 = Offset(pb, rb * (side * (gauge / 2 + 0.6)));
                        bool crossing = spec.IsPoint && side == (route == 0 ? spec.handedness : -spec.handedness);
                        bool dead = crossing && model.DeadFrog(mid + model.jointAdjustmentsMm[0] / 2, route);
                        if (route == 0 || a >= spec.toeLeadMm)
                            RailVisual.Segment(
                                dead ? "Insulated frog rail" : "Rail",
                                physical.transform,
                                p1.Render(1.016),
                                p2.Render(1.016),
                                0.0012f,
                                0.004f,
                                dead ? Palette.Ink : Palette.Rail
                            );
                        var line = RailVisual.Segment(
                            "Route " + route + " rail conduction",
                            abstractRoot.transform,
                            p1.Render(1.031),
                            p2.Render(1.031),
                            0.003f,
                            0.003f,
                            Palette.Off
                        );
                        conduction.Add(
                            (line.GetComponent<Renderer>(), route, side, mid, line.transform.localPosition.y)
                        );
                    }
                    var hit = RailVisual.Segment(
                        "Track pick area",
                        pickRoot.transform,
                        pa.Render(1.016),
                        pb.Render(1.016),
                        0.035f,
                        0.008f,
                        Palette.Off,
                        true
                    );
                    hit.GetComponent<Renderer>().enabled = false;
                }
                var lineGo = new GameObject("Route " + route + " spline");
                lineGo.transform.SetParent(abstractRoot.transform, false);
                var lr = lineGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.positionCount = n + 1;
                lr.widthMultiplier = 0.003f;
                lr.sharedMaterial = RailVisual.Material(Palette.Off);
                centres.Add(lr);
                pulses.Add(
                    RailVisual.Shape(
                        "Conduction indicator " + route,
                        abstractRoot.transform,
                        Vector3.zero,
                        Vector3.one * 0.008f,
                        Palette.Accent,
                        PrimitiveType.Sphere
                    )
                );
            }
            ends = new Renderer[spec.EndCount];
            for (int i = 0; i < ends.Length; i++)
                ends[i] = RailVisual
                    .Shape(
                        "Endpoint " + i,
                        abstractRoot.transform,
                        Vector3.zero,
                        Vector3.one * 0.009f,
                        Palette.Off,
                        PrimitiveType.Sphere
                    )
                    .GetComponent<Renderer>();
            if (spec.IsPoint)
            {
                double frogZ = spec.FrogDistance(0);
                RailVisual.Shape(
                    "Plastic insulated frog",
                    physical.transform,
                    new MmPoint(spec.handedness * (gauge / 2 + 0.6), frogZ).Render(1.017),
                    new Vector3(0.004f, 0.002f, 0.008f),
                    Palette.Ink
                );
                throwbar = RailVisual
                    .Shape(
                        "Moving point throwbar",
                        physical.transform,
                        new MmPoint(0, spec.toeLeadMm).Render(1.015),
                        new Vector3(0.039f, 0.002f, 0.004f),
                        Palette.Accent
                    )
                    .transform;
                for (int i = 0; i < 2; i++)
                    blades.Add(
                        RailVisual
                            .Shape(
                                "Moving switch blade " + i,
                                physical.transform,
                                Vector3.zero,
                                Vector3.one,
                                Palette.Rail
                            )
                            .transform
                    );
                RailVisual.Shape(
                    "Point lever",
                    physical.transform,
                    new MmPoint(-0.5 * 39, spec.toeLeadMm).Render(1.019),
                    new Vector3(0.006f, 0.007f, 0.006f),
                    Palette.Accent,
                    PrimitiveType.Sphere
                );
            }
            RefreshPose();
        }

        /// <summary>Updates show Construction Endpoints for track View.</summary>
        /// <param name="show">Whether show is enabled.</param>
        /// <param name="active">Active index, count, or option used by this operation.</param>
        /// <param name="intended">int[] value supplied as intended.</param>
        /// <param name="rejected">Whether rejected is enabled.</param>
        public void ShowConstructionEndpoints(bool show, int active, int[] intended, bool rejected)
        {
            if (show)
                abstractRoot.SetActive(true);
            for (int e = 0; e < ends.Length; e++)
            {
                bool target = Array.IndexOf(intended, e) >= 0;
                if (show && !Model.links[e].HasValue || e == active || target)
                {
                    ends[e].enabled = true;
                    ends[e].sharedMaterial = RailVisual.Material(
                        target ? (rejected ? Palette.Fault : Palette.Negative)
                        : e == active ? Palette.Accent
                        : Palette.Muted
                    );
                }
            }
        }

        /// <summary>Updates rebind for track View.</summary>
        /// <param name="model">Track Model value supplied as model.</param>
        public void Rebind(TrackModel model)
        {
            Model = model;
            RefreshPose();
        }

        /// <summary>Refreshes pose.</summary>
        public void RefreshPose()
        {
            if (renderedSpec != Model.spec || renderedGrade != Model.GradeProfile)
            {
                foreach (var root in new[] { physical, abstractRoot, pickRoot })
                {
                    root.SetActive(false);
                    Destroy(root);
                }
                conduction.Clear();
                centres.Clear();
                pulses.Clear();
                blades.Clear();
                throwbar = null;
                fittingRoot = null;
                renderedAdjustments = null;
                Build(Model);
                return;
            }
            transform.position = Model.Origin3D.Render();
            transform.rotation = Quaternion.Euler(0, (float)(Model.yawRadians * 180 / Math.PI), 0);
            bool changed = renderedAdjustments == null;
            for (int i = 0; !changed && i < Model.links.Length; i++)
                changed = renderedAdjustments[i] != Model.jointAdjustmentsMm[i];
            if (changed)
                RefreshFitting();
        }

        /// <summary>Refreshes fitting.</summary>
        void RefreshFitting()
        {
            if (fittingRoot)
            {
                fittingRoot.SetActive(false);
                Destroy(fittingRoot);
            }
            fittingRoot = new GameObject("Physical rail joiners");
            fittingRoot.transform.SetParent(physical.transform, false);
            renderedAdjustments = (double[])Model.jointAdjustmentsMm.Clone();
            double gauge = RailwayCatalogue.Scale(Model.spec.scaleId).gaugeMm;
            for (int e = 0; e < Model.links.Length; e++)
            {
                var end = Model.LocalEndPoint3(e);
                ends[e].transform.localPosition = end.Render(1.034);
                if (renderedAdjustments[e] <= 0)
                    continue;
                var a = end - Model.LocalEndOutward3D(e) * Model.JointExtensionLength(e);
                var right = Right(Model.spec.EndOutward(e));
                for (int side = -1; side <= 1; side += 2)
                {
                    var offset = right * (side * (gauge / 2 + 0.6));
                    RailVisual.Segment(
                        "Joint extension",
                        fittingRoot.transform,
                        Offset(a, offset).Render(1.016),
                        Offset(end, offset).Render(1.016),
                        0.0012f,
                        0.004f,
                        Palette.Rail
                    );
                }
            }
            for (int route = 0; route < centres.Count; route++)
            {
                var line = centres[route];
                for (int i = 0; i < line.positionCount; i++)
                    line.SetPosition(
                        i,
                        Model.LocalPoint3(Model.RouteLength(route) * i / (line.positionCount - 1), route).Render(1.029)
                    );
            }
        }

        /// <summary>Updates present for track View.</summary>
        /// <param name="mode">Mode index, count, or option used by this operation.</param>
        /// <param name="selected">Whether selected is enabled.</param>
        /// <param name="valid">Whether valid is enabled.</param>
        /// <param name="preview">Whether preview is enabled.</param>
        public void Present(int mode, bool selected, bool valid = true, bool preview = false)
        {
            physical.SetActive(mode == 0);
            abstractRoot.SetActive(mode != 0 || selected || preview);
            for (int route = 0; route < centres.Count; route++)
            {
                bool active = Model.RouteOpen(route);
                var centre = centres[route];
                centre.enabled = mode == 1 || selected || preview;
                centre.transform.localPosition = new Vector3(0, active ? 0.001f : 0, 0);
                centre.widthMultiplier = active ? 0.0035f : 0.002f;
                centre.sharedMaterial = RailVisual.Material(
                    !valid ? Palette.Fault
                    : selected || preview
                        ? active ? Palette.Accent
                            : Palette.Muted
                    : Model.spec.IsPoint && active ? Palette.Green
                    : Palette.Off
                );
                double drive = Model.Drive(route);
                var pulse = pulses[route];
                pulse.SetActive(mode == 2 && active && Math.Abs(drive) > 0 && !Model.Fault(route));
                if (pulse.activeSelf)
                {
                    double phase = Time.timeAsDouble * 0.4 * Math.Abs(drive) % 1;
                    if (drive < 0)
                        phase = 1 - phase;
                    pulse.transform.localPosition = Model
                        .LocalPoint3(Model.RouteLength(route) * phase, route)
                        .Render(1.038);
                    pulse.transform.localScale = Vector3.one * (Model.Loaded(route) ? 0.009f : 0.005f);
                }
            }
            foreach (var item in conduction)
            {
                var r = item.renderer;
                r.enabled =
                    mode == 2
                    && !(
                        Model.spec.IsPoint && item.distance < Model.spec.toeLeadMm && item.route != Model.selectedRoute
                    );
                double drive = Model.Drive(item.route);
                bool active = Model.RouteOpen(item.route);
                // A disconnected heel may have voltage from a loop or another feeder, but it cannot
                // conduct through the switch. Show that voltage at the heel terminals only.
                bool terminal = item.distance >= Model.spec.RouteLength(item.route) - 5;
                bool crossing =
                    Model.spec.IsPoint
                    && item.side == (item.route == 0 ? Model.spec.handedness : -Model.spec.handedness);
                Color c =
                    !active && !terminal ? Palette.Off
                    : Model.Fault(item.route) ? Palette.Fault
                    : crossing && Model.DeadFrog(item.distance + Model.jointAdjustmentsMm[0] / 2, item.route)
                        ? Palette.Ink
                    : drive == 0 ? Palette.Off
                    : drive * item.side > 0 ? Palette.Positive
                    : Palette.Negative;
                r.sharedMaterial = RailVisual.Material(c);
                var position = r.transform.localPosition;
                position.y = Model.GradeProfile == null ? (active ? 1.032f : 1.030f) : item.height + 0.001f;
                r.transform.localPosition = position;
            }
            for (int i = 0; i < ends.Length; i++)
            {
                ends[i].enabled = mode == 1 || selected || preview;
                bool active = !Model.spec.IsPoint || i == 0 || i == Model.spec.RouteEnd(Model.selectedRoute);
                ends[i].sharedMaterial = RailVisual.Material(
                    !valid ? Palette.Fault
                    : Model.links[i].HasValue
                        ? active ? Palette.Green
                            : Palette.Off
                    : Palette.Accent
                );
            }
            if (throwbar)
            {
                var spec = Model.spec;
                int route = Model.selectedRoute;
                double gauge = RailwayCatalogue.Scale(spec.scaleId).gaugeMm / 2 + 0.6;
                throwbar.localPosition = new MmPoint(route == 1 ? spec.handedness * 2 : 0, spec.toeLeadMm).Render(
                    1.015
                );
                for (int i = 0; i < blades.Count; i++)
                {
                    int side = i == 0 ? -1 : 1;
                    double a = spec.toeLeadMm,
                        b = Math.Min(spec.RouteLength(route), a + 45);
                    var pa = spec.RoutePoint(a, route) + Right(spec.RouteTangent(a, route)) * (side * gauge);
                    var pb = spec.RoutePoint(b, route) + Right(spec.RouteTangent(b, route)) * (side * gauge);
                    Vector3 start = pa.Render(1.019),
                        end = pb.Render(1.019);
                    blades[i].localPosition = (start + end) / 2;
                    blades[i].localRotation = Quaternion.LookRotation(end - start);
                    blades[i].localScale = new Vector3(0.0014f, 0.002f, Vector3.Distance(start, end));
                }
            }
        }
    }
}
