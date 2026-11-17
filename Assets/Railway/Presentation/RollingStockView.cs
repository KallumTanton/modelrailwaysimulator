using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ModelRailway
{
    /// <summary>Renders the Rolling Stock model in Unity.</summary>
    public abstract class RollingStockView : MonoBehaviour
    {
        /// <summary>Gets or sets model for rolling Stock View.</summary>
        /// <value>Model for rolling Stock View.</value>
        public RollingStockModel Model { get; private set; }

        /// <summary>Body for this rolling Stock View.</summary>
        protected Transform body;

        /// <summary>Axles for this rolling Stock View.</summary>
        readonly List<(Transform transform, double radius)> axles = new();

        /// <summary>Wheels for this rolling Stock View.</summary>
        readonly List<(Transform transform, double radius)> wheels = new();

        /// <summary>Frames for this rolling Stock View.</summary>
        readonly List<(Transform frame, BogieDefinition group)> frames = new();

        /// <summary>Rendered couplers, hooks, and drawbars for the vehicle body.</summary>
        readonly Transform[] couplers = new Transform[2],
            hooks = new Transform[2],
            drawbars = new Transform[2];

        /// <summary>Originals for this rolling Stock View.</summary>
        readonly Dictionary<Renderer, Material> originals = new Dictionary<Renderer, Material>();

        /// <summary>Highlight for this rolling Stock View.</summary>
        GameObject highlight;

        /// <summary>Travel for this rolling Stock View.</summary>
        double travel;

        /// <summary>Tinted for this rolling Stock View.</summary>
        bool tinted;

        /// <summary>Builds body.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        protected abstract void BuildBody(Transform parent);

        /// <summary>Updates rebind for rolling Stock View.</summary>
        /// <param name="model">Rolling Stock Model value supplied as model.</param>
        public void Rebind(RollingStockModel model)
        {
            Model = model;
            Present(0);
        }

        /// <summary>Updates build for rolling Stock View.</summary>
        /// <param name="model">Rolling Stock Model value supplied as model.</param>
        public void Build(RollingStockModel model)
        {
            Model = model;
            body = new GameObject(model.Label).transform;
            body.SetParent(transform, false);
            BuildBody(body);
            foreach (var r in body.GetComponentsInChildren<Renderer>())
                originals[r] = r.sharedMaterial;
            highlight = new GameObject("Selected stock");
            highlight.transform.SetParent(body, false);
            float length = (float)(model.CouplingSpanMm / 1000);
            for (int s = -1; s <= 1; s += 2)
            {
                RailVisual.Shape(
                    "Selection edge",
                    highlight.transform,
                    new Vector3(s * 0.019f, 0.009f, 0),
                    new Vector3(0.002f, 0.002f, length),
                    Palette.Accent
                );
                RailVisual.Shape(
                    "Selection edge",
                    highlight.transform,
                    new Vector3(0, 0.009f, s * length / 2),
                    new Vector3(0.04f, 0.002f, 0.002f),
                    Palette.Accent
                );
            }
            highlight.SetActive(false);
            foreach (var bogie in model.bogies)
            {
                float half = (float)((RailwayCatalogue.Scale(model.scaleId).gaugeMm / 2 + 0.6) / 1000);
                float radius = (float)(bogie.WheelRadiusMm / 1000);
                if (bogie.Pivoting)
                {
                    var frame = new GameObject("Pivoting bogie").transform;
                    frame.SetParent(transform, false);
                    float frameLength = (float)((bogie.wheels / 2 - 1) * bogie.axleSpacingMm / 1000) + 2 * radius;
                    for (int side = -1; side <= 1; side += 2)
                        RailVisual.Shape(
                            "Bogie side frame",
                            frame,
                            new Vector3(side * (half + 0.0025f), radius + 0.001f, 0),
                            new Vector3(0.002f, 0.004f, frameLength),
                            Palette.Off
                        );
                    RailVisual.Shape(
                        "Bogie pivot",
                        frame,
                        new Vector3(0, radius + 0.004f, 0),
                        new Vector3(0.019f, 0.004f, 0.010f),
                        Palette.Ink
                    );
                    frames.Add((frame, bogie));
                }
                foreach (double _ in bogie.AxleOffsets())
                {
                    var axle = new GameObject("Spline-following wheelset").transform;
                    axle.SetParent(transform, false);
                    axles.Add((axle, bogie.WheelRadiusMm));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var wheel = RailVisual.Shape(
                            "Wheel",
                            axle,
                            new Vector3(side * half, 0, 0),
                            new Vector3(2 * radius, 0.0015f, 2 * radius),
                            Palette.Ink,
                            PrimitiveType.Cylinder
                        );
                        wheel.transform.localRotation = Quaternion.Euler(0, 0, 90);
                        wheels.Add((wheel.transform, bogie.WheelRadiusMm));
                        RailVisual
                            .Shape(
                                "Hub",
                                axle,
                                new Vector3(side * (half + 0.0016f), 0, 0),
                                new Vector3(0.003f, 0.001f, 0.003f),
                                Palette.Accent,
                                PrimitiveType.Cylinder
                            )
                            .transform.localRotation = Quaternion.Euler(0, 0, 90);
                    }
                }
            }
            for (int e = 0; e < 2; e++)
            {
                var root = new GameObject("Tension lock " + e).transform;
                root.SetParent(transform, false);
                couplers[e] = root;
                drawbars[e] = RailVisual
                    .Shape(
                        "Drawbar",
                        root,
                        new Vector3(0, 0, -0.006f),
                        new Vector3(0.003f, 0.0015f, 0.014f),
                        Palette.Rail
                    )
                    .transform;
                for (int s = -1; s <= 1; s += 2)
                    RailVisual.Shape(
                        "Tension loop side",
                        root,
                        new Vector3(s * 0.006f, 0, 0),
                        new Vector3(0.0012f, 0.0015f, 0.008f),
                        Palette.Rail
                    );
                RailVisual.Shape(
                    "Tension loop bar",
                    root,
                    new Vector3(0, 0, 0.004f),
                    new Vector3(0.013f, 0.0015f, 0.0012f),
                    Palette.Rail
                );
                var hook = new GameObject("Lifting hook").transform;
                hook.SetParent(root, false);
                hooks[e] = hook;
                RailVisual.Shape(
                    "Hook arm",
                    hook,
                    new Vector3(0.002f, 0.002f, 0),
                    new Vector3(0.0014f, 0.0014f, 0.009f),
                    Palette.Accent
                );
                RailVisual.Shape(
                    "Hook catch",
                    hook,
                    new Vector3(0.002f, 0.0005f, 0.004f),
                    new Vector3(0.0014f, 0.004f, 0.0014f),
                    Palette.Accent
                );
                RailVisual.Shape(
                    "Ramp pin",
                    hook,
                    new Vector3(0.002f, -0.004f, -0.002f),
                    new Vector3(0.0014f, 0.009f, 0.0014f),
                    Palette.Rail
                );
            }
        }

        /// <summary>Updates preview for rolling Stock View.</summary>
        /// <param name="point">Point position in board X/Z millimetres.</param>
        /// <param name="valid">Whether valid is enabled.</param>
        public void Preview(MmPoint point, bool valid)
        {
            body.position = point.Render(RailVisual.RailTop);
            body.rotation = Quaternion.identity;
            RailVisual.Tint(body.gameObject, valid ? Palette.Green : Palette.Fault);
            tinted = true;
            foreach (var a in axles)
                a.transform.gameObject.SetActive(false);
            foreach (var frame in frames)
                frame.frame.gameObject.SetActive(false);
            foreach (var c in couplers)
                c.gameObject.SetActive(false);
        }

        /// <summary>Updates present for rolling Stock View.</summary>
        /// <param name="dt">Elapsed time for the update, in seconds.</param>
        /// <param name="session">Layout session to use.</param>
        /// <param name="selected">Whether selected is enabled.</param>
        public void Present(double dt, LayoutSession session = null, bool selected = false)
        {
            if (!Model.placed || Model.dragging)
                return;
            if (tinted)
            {
                foreach (var p in originals)
                    p.Key.sharedMaterial = p.Value;
                tinted = false;
            }
            if (!Model.CanOccupy(Model.cursor, Model.axles))
                return;
            Model.BodyPose(out var position, out var direction);
            body.position = position.Render(RailVisual.RailTop);
            body.rotation = Quaternion.LookRotation(direction.Render());
            highlight.SetActive(selected);
            travel += Model.speedMmPerSecond * dt;
            foreach (var (frame, group) in frames)
            {
                bool valid = Model.TryRunningGearPose(group, out var pivot, out var heading);
                frame.gameObject.SetActive(valid);
                if (valid)
                    frame.SetPositionAndRotation(
                        pivot.Render(RailVisual.RailTop),
                        Quaternion.LookRotation(heading.Render())
                    );
            }
            for (int i = 0; i < axles.Count && i < Model.axles.Count; i++)
            {
                var (axle, radius) = axles[i];
                axle.gameObject.SetActive(true);
                axle.position = Model.axles[i].Position3D.Render(RailVisual.RailTop + radius / 1000);
                axle.rotation = Quaternion.LookRotation(Model.axles[i].Tangent3D.Render());
            }
            foreach (var (wheel, radius) in wheels)
                wheel.localRotation = Quaternion.Euler((float)(travel / radius * 180 / Math.PI % 360), 0, 90);
            for (int e = 0; e < 2; e++)
            {
                couplers[e].gameObject.SetActive(true);
                int sign = CouplingSystem.Sign(e);
                if (Model.Coupler(e, out var at))
                {
                    couplers[e].position = at.Position3D.Render(RailVisual.RailTop + 0.014);
                    couplers[e].rotation = Quaternion.LookRotation((at.Tangent3D * sign).Render());
                    var link = session?.couplings.FirstOrDefault(c =>
                        c.a == Model && c.endA == e || c.b == Model && c.endB == e
                    );
                    bool lifted =
                        session != null && session.ramps.Any(r => r.Covers(at)) && (link == null || !link.tension);
                    hooks[e].localRotation = Quaternion.Euler(lifted ? -35 : 0, 0, 0);
                }
                else
                {
                    couplers[e].position = (
                        Model.cursor.Position3D + Model.cursor.Tangent3D * (sign * Model.CouplingSpanMm / 2)
                    ).Render(RailVisual.RailTop + 0.014);
                    couplers[e].rotation = Quaternion.LookRotation((Model.cursor.Tangent3D * sign).Render());
                }
                if (Model.Kind != "locomotive" && Model.Kind != "open-wagon" && Model.Kind != "goods-van")
                {
                    var mount = body.TransformPoint(
                        new Vector3(0, .014f, (float)(sign * Model.Definition.LengthMm / 2000))
                    );
                    var delta = couplers[e].position - mount;
                    if (delta.sqrMagnitude > 1e-10f)
                    {
                        drawbars[e].SetPositionAndRotation(mount + delta / 2, Quaternion.LookRotation(delta));
                        drawbars[e].localScale = new Vector3(.003f, .0015f, delta.magnitude);
                    }
                }
            }
        }
    }
}
