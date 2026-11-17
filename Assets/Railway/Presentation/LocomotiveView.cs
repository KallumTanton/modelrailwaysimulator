using UnityEngine;

namespace ModelRailway
{
    /// <summary>Renders the Locomotive model in Unity.</summary>
    public sealed class LocomotiveView : RollingStockView
    {
        /// <summary>Builds body.</summary>
        /// <param name="body">Transform value supplied as body.</param>
        protected override void BuildBody(Transform body)
        {
            if (Model.Kind != "locomotive")
            {
                StockBodyVisual.Build(body, Model.Definition);
                return;
            }
            RailVisual.Shape(
                "Running plate",
                body,
                new Vector3(0, 0.014f, 0),
                new Vector3(0.028f, 0.005f, 0.082f),
                Palette.Ink,
                collider: true
            );
            var boiler = RailVisual.Shape(
                "Boiler",
                body,
                new Vector3(0, 0.026f, 0.01f),
                new Vector3(0.021f, 0.025f, 0.021f),
                Palette.Green,
                PrimitiveType.Cylinder
            );
            boiler.transform.localRotation = Quaternion.Euler(90, 0, 0);
            RailVisual.Shape(
                "Cab",
                body,
                new Vector3(0, 0.03f, -0.025f),
                new Vector3(0.027f, 0.027f, 0.024f),
                Palette.Green
            );
            RailVisual.Shape(
                "Cab window",
                body,
                new Vector3(0, 0.036f, -0.025f),
                new Vector3(0.028f, 0.009f, 0.012f),
                Palette.Negative
            );
            RailVisual.Shape(
                "Cab roof",
                body,
                new Vector3(0, 0.045f, -0.025f),
                new Vector3(0.032f, 0.003f, 0.03f),
                Palette.Ink
            );
            RailVisual.Shape(
                "Chimney",
                body,
                new Vector3(0, 0.042f, 0.027f),
                new Vector3(0.008f, 0.013f, 0.008f),
                Palette.Ink,
                PrimitiveType.Cylinder
            );
            RailVisual.Shape(
                "Steam dome",
                body,
                new Vector3(0, 0.039f, 0.005f),
                new Vector3(0.009f, 0.006f, 0.009f),
                Palette.Accent,
                PrimitiveType.Sphere
            );
            for (int s = -1; s <= 1; s += 2)
                RailVisual.Shape(
                    "Buffer beam",
                    body,
                    new Vector3(0, 0.012f, s * 0.043f),
                    new Vector3(0.03f, 0.006f, 0.004f),
                    Palette.Fault
                );
        }
    }
}
