using UnityEngine;

namespace ModelRailway
{
    /// <summary>Renders the Wagon model in Unity.</summary>
    public sealed class WagonView : RollingStockView
    {
        /// <summary>Builds body.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        protected override void BuildBody(Transform parent)
        {
            if (Model.Kind != "open-wagon" && Model.Kind != "goods-van")
            {
                StockBodyVisual.Build(parent, Model.Definition);
                return;
            }
            bool open = Model.Kind == "open-wagon";
            float half = open ? 0.034f : 0.039f;
            RailVisual.Shape(
                "Wagon chassis",
                parent,
                new Vector3(0, 0.012f, 0),
                new Vector3(0.028f, 0.006f, half * 2),
                Palette.Ink,
                collider: true
            );
            if (open)
            {
                RailVisual.Shape(
                    "Wagon floor",
                    parent,
                    new Vector3(0, 0.017f, 0),
                    new Vector3(0.031f, 0.003f, half * 2),
                    Palette.Wood
                );
                for (int s = -1; s <= 1; s += 2)
                {
                    RailVisual.Shape(
                        "Planked side",
                        parent,
                        new Vector3(s * 0.016f, 0.027f, 0),
                        new Vector3(0.002f, 0.021f, half * 2),
                        Palette.Wood
                    );
                    RailVisual.Shape(
                        "Planked end",
                        parent,
                        new Vector3(0, 0.027f, s * half),
                        new Vector3(0.033f, 0.021f, 0.002f),
                        Palette.Wood
                    );
                    for (int b = -1; b <= 1; b++)
                        RailVisual.Shape(
                            "Side ironwork",
                            parent,
                            new Vector3(s * 0.0173f, 0.027f, b * 0.023f),
                            new Vector3(0.001f, 0.022f, 0.002f),
                            Palette.Ink
                        );
                }
            }
            else
            {
                RailVisual.Shape(
                    "Covered van body",
                    parent,
                    new Vector3(0, 0.03f, 0),
                    new Vector3(0.032f, 0.028f, half * 2),
                    Palette.Fault
                );
                RailVisual.Shape(
                    "Van roof",
                    parent,
                    new Vector3(0, 0.046f, 0),
                    new Vector3(0.036f, 0.005f, half * 2 + 0.004f),
                    Palette.Off
                );
                for (int s = -1; s <= 1; s += 2)
                {
                    RailVisual.Shape(
                        "Sliding door",
                        parent,
                        new Vector3(s * 0.0165f, 0.03f, 0),
                        new Vector3(0.001f, 0.024f, 0.024f),
                        Palette.Sleeper
                    );
                    RailVisual.Shape(
                        "Door handle",
                        parent,
                        new Vector3(s * 0.0175f, 0.029f, 0.007f),
                        new Vector3(0.001f, 0.006f, 0.0015f),
                        Palette.Accent
                    );
                }
            }
            for (int s = -1; s <= 1; s += 2)
            {
                RailVisual.Shape(
                    "Buffer beam",
                    parent,
                    new Vector3(0, 0.012f, s * (half + 0.002f)),
                    new Vector3(0.033f, 0.006f, 0.004f),
                    Palette.Ink
                );
                for (int side = -1; side <= 1; side += 2)
                    RailVisual.Shape(
                        "Buffer",
                        parent,
                        new Vector3(side * 0.011f, 0.014f, s * (half + 0.005f)),
                        new Vector3(0.006f, 0.006f, 0.004f),
                        Palette.Rail
                    );
            }
        }
    }
}
