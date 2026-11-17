using System;
using UnityEngine;

namespace ModelRailway
{
    /// <summary>Renders the Controller model in Unity.</summary>
    public sealed class ControllerView : MonoBehaviour
    {
        /// <summary>Gets or sets model for controller View.</summary>
        /// <value>Model for controller View.</value>
        public ControllerModel Model { get; private set; }

        /// <summary>Stores knob and lever for controller View.</summary>
        Transform knob,
            lever;

        /// <summary>Stores highlight and selection for controller View.</summary>
        GameObject highlight,
            selection;

        /// <summary>Indicator for this controller View.</summary>
        Renderer indicator;

        /// <summary>Updates rebind for controller View.</summary>
        /// <param name="model">Controller Model value supplied as model.</param>
        public void Rebind(ControllerModel model)
        {
            Model = model;
            Present(false);
        }

        /// <summary>Updates build for controller View.</summary>
        /// <param name="model">Controller Model value supplied as model.</param>
        public void Build(ControllerModel model)
        {
            Model = model;
            RailVisual.Shape(
                "Analogue controller",
                transform,
                new Vector3(0, 0.023f, 0),
                new Vector3(0.13f, 0.046f, 0.09f),
                Palette.Ink,
                collider: true
            );
            var dial = RailVisual.Shape(
                "270 degree throttle",
                transform,
                new Vector3(0.02f, 0.052f, 0),
                new Vector3(0.045f, 0.008f, 0.045f),
                Palette.Accent,
                PrimitiveType.Cylinder
            );
            knob = dial.transform;
            RailVisual.Shape(
                "Dial pointer",
                knob,
                new Vector3(0, 1.1f, 0.35f),
                new Vector3(0.08f, 0.1f, 0.5f),
                Palette.Ink
            );
            var sw = RailVisual.Shape(
                "Left off right switch",
                transform,
                new Vector3(-0.038f, 0.048f, 0),
                new Vector3(0.006f, 0.02f, 0.006f),
                Palette.Paper
            );
            lever = sw.transform;
            indicator = RailVisual
                .Shape(
                    "Power indicator",
                    transform,
                    new Vector3(-0.04f, 0.048f, 0.028f),
                    new Vector3(0.008f, 0.004f, 0.008f),
                    Palette.Off,
                    PrimitiveType.Sphere
                )
                .GetComponent<Renderer>();
            highlight = new GameObject("Active controller highlight");
            highlight.transform.SetParent(transform, false);
            for (int i = -1; i <= 1; i += 2)
            {
                RailVisual.Shape(
                    "Active edge",
                    highlight.transform,
                    new Vector3(i * 0.072f, 0.002f, 0),
                    new Vector3(0.004f, 0.004f, 0.108f),
                    Palette.Accent
                );
                RailVisual.Shape(
                    "Active edge",
                    highlight.transform,
                    new Vector3(0, 0.002f, i * 0.052f),
                    new Vector3(0.148f, 0.004f, 0.004f),
                    Palette.Accent
                );
            }
            selection = RailVisual.Shape(
                "Selected controller",
                transform,
                new Vector3(0, 0.001f, 0),
                new Vector3(0.16f, 0.001f, 0.12f),
                Palette.Negative
            );
            Present(false);
        }

        /// <summary>Updates present for controller View.</summary>
        /// <param name="active">Whether active is enabled.</param>
        /// <param name="selected">Whether selected is enabled.</param>
        public void Present(bool active, bool selected = false)
        {
            transform.position = Model.position.Render(RailVisual.BoardTop);
            selection.SetActive(selected);
            highlight.SetActive(active);
            knob.localRotation = Quaternion.Euler(0, (float)(-135 + 270 * Model.throttle), 0);
            lever.localRotation = Quaternion.Euler(0, 0, -(int)Model.direction * 30);
            indicator.sharedMaterial = RailVisual.Material(
                Model.fault ? Palette.Fault
                : Model.Output != 0 && Model.feeder != null ? Palette.Green
                : Palette.Off
            );
        }
    }
}
