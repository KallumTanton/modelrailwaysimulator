using UnityEngine;

namespace ModelRailway
{
    /// <summary>Represents Stock Body Visual data and behavior.</summary>
    static class StockBodyVisual
    {
        /// <summary>Updates build for stock Body Visual.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        /// <param name="stock">Rolling stock whose complete footprint is checked.</param>
        internal static void Build(Transform parent, StockDefinition stock)
        {
            float length = (float)(stock.LengthMm / 1000);
            float width = (float)(stock.ClearanceWidthMm / 1000);
            float height = (float)(stock.ClearanceHeightMm / 1000);
            void Box(
                string label,
                float x,
                float y,
                float z,
                float w,
                float h,
                float l,
                Color colour,
                bool pick = false
            ) => RailVisual.Shape(label, parent, new Vector3(x, y, z), new Vector3(w, h, l), colour, collider: pick);

            Box("Chassis", 0, height * .28f, 0, width * .9f, .005f, length, Palette.Ink, true);
            for (int end = -1; end <= 1; end += 2)
            {
                Box("Buffer beam", 0, .013f, end * length * .48f, width * .86f, .005f, .004f, Palette.Fault);
                for (int side = -1; side <= 1; side += 2)
                    Box("Buffer", side * width * .30f, .014f, end * length * .50f, .005f, .005f, .005f, Palette.Ink);
            }

            switch (stock.Style)
            {
                case StockBodyStyle.TankSteam:
                case StockBodyStyle.TenderSteam:
                    float cabCentre = -length * .31f;
                    float cabLength = length * .25f;
                    float boilerRear = cabCentre + cabLength / 2;
                    float boilerFront = (float)(stock.CouplingSpanMm / 2000);
                    // Unity cylinders are two units tall before scaling.
                    var boiler = RailVisual.Shape(
                        "Boiler",
                        parent,
                        new Vector3(0, height * .57f, (boilerRear + boilerFront) / 2),
                        new Vector3(width * .61f, (boilerFront - boilerRear) / 2, width * .61f),
                        Palette.Green,
                        PrimitiveType.Cylinder
                    );
                    boiler.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    Box(
                        "Cab",
                        0,
                        height * .58f,
                        cabCentre,
                        width * .80f,
                        height * .52f,
                        cabLength,
                        Palette.Green,
                        true
                    );
                    Box("Cab roof", 0, height * .85f, -length * .31f, width * .94f, .004f, length * .27f, Palette.Ink);
                    Box(
                        "Cab windows",
                        0,
                        height * .72f,
                        -length * .30f,
                        width * .83f,
                        .010f,
                        length * .10f,
                        Palette.Negative
                    );
                    Box("Chimney", 0, height * .85f, length * .30f, .008f, height * .23f, .008f, Palette.Ink);
                    Box("Dome", 0, height * .77f, length * .06f, .010f, .007f, .010f, Palette.Accent);
                    if (stock.Style == StockBodyStyle.TankSteam)
                        for (int side = -1; side <= 1; side += 2)
                            Box(
                                "Side tank",
                                side * width * .29f,
                                height * .48f,
                                0,
                                width * .31f,
                                height * .34f,
                                length * .47f,
                                Palette.Green
                            );
                    break;
                case StockBodyStyle.Diesel:
                case StockBodyStyle.Electric:
                    bool electric = stock.Style == StockBodyStyle.Electric;
                    Box(
                        "Locomotive shell",
                        0,
                        height * .58f,
                        0,
                        width * .93f,
                        height * .53f,
                        length * .98f,
                        electric ? Palette.Off : Palette.Green,
                        true
                    );
                    Box("Roof", 0, height * .86f, 0, width * .88f, height * .08f, length * .94f, Palette.Ink);
                    Box("Waist stripe", 0, height * .49f, 0, width * .95f, .003f, length * .94f, Palette.Accent);
                    for (int end = -1; end <= 1; end += 2)
                    {
                        Box(
                            "Cab windscreens",
                            0,
                            height * .72f,
                            end * length * .492f,
                            width * .77f,
                            .010f,
                            .002f,
                            Palette.Negative
                        );
                        Box(
                            "Cab side windows",
                            0,
                            height * .72f,
                            end * length * .39f,
                            width * .95f,
                            .010f,
                            length * .11f,
                            Palette.Ink
                        );
                    }
                    if (electric)
                        Box(
                            "Folded pantograph",
                            0,
                            height * .95f,
                            -length * .19f,
                            width * .65f,
                            .004f,
                            .036f,
                            Palette.Accent
                        );
                    else
                        for (int i = -2; i <= 2; i++)
                            Box(
                                "Radiator grille",
                                0,
                                height * .68f,
                                i * length * .045f,
                                width * .95f,
                                .010f,
                                .004f,
                                Palette.Ink
                            );
                    break;
                case StockBodyStyle.Coach:
                    Box(
                        "Coach body",
                        0,
                        height * .58f,
                        0,
                        width * .91f,
                        height * .57f,
                        length * .97f,
                        Palette.Wood,
                        true
                    );
                    Box("Window band", 0, height * .67f, 0, width * .93f, height * .22f, length * .94f, Palette.Paper);
                    Box("Coach roof", 0, height * .89f, 0, width * .98f, height * .09f, length, Palette.Ink);
                    int windows = length > .17f ? 9 : 5;
                    for (int i = 0; i < windows; i++)
                        Box(
                            "Passenger windows",
                            0,
                            height * .67f,
                            length * (.72f * i / (windows - 1) - .36f),
                            width * .95f,
                            height * .15f,
                            length * .58f / windows,
                            Palette.Negative
                        );
                    break;
                case StockBodyStyle.OpenWagon:
                    Box("Wagon floor", 0, height * .43f, 0, width * .92f, .004f, length, Palette.Wood, true);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Box(
                            "Planked side",
                            side * width * .46f,
                            height * .63f,
                            0,
                            .002f,
                            height * .38f,
                            length,
                            Palette.Wood
                        );
                        Box(
                            "Planked end",
                            0,
                            height * .63f,
                            side * length * .49f,
                            width * .94f,
                            height * .38f,
                            .002f,
                            Palette.Wood
                        );
                    }
                    break;
                case StockBodyStyle.Tender:
                    Box(
                        "Tender water tank",
                        0,
                        height * .54f,
                        0,
                        width * .94f,
                        height * .47f,
                        length * .94f,
                        Palette.Green,
                        true
                    );
                    Box("Tender deck", 0, height * .78f, 0, width * .98f, .002f, length * .95f, Palette.Ink);
                    Box(
                        "Coal bunker",
                        0,
                        height * .87f,
                        length * .13f,
                        width * .79f,
                        height * .20f,
                        length * .57f,
                        Palette.Ink
                    );
                    Box("Water filler", 0, height * .82f, -length * .30f, .010f, .003f, .010f, Palette.Muted);
                    break;
            }
        }
    }
}
