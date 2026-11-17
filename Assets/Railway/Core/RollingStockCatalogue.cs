using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    /// <summary>Defines the supported Stock Body Style values.</summary>
    public enum StockBodyStyle
    {
        /// <summary>Represents the Tank Steam option in the containing type.</summary>
        TankSteam,

        /// <summary>Represents the Tender Steam option in the containing type.</summary>
        TenderSteam,

        /// <summary>Represents the Diesel option in the containing type.</summary>
        Diesel,

        /// <summary>Represents the Electric option in the containing type.</summary>
        Electric,

        /// <summary>Represents the Open Wagon option in the containing type.</summary>
        OpenWagon,

        /// <summary>Represents the Van option in the containing type.</summary>
        Van,

        /// <summary>Represents the Coach option in the containing type.</summary>
        Coach,

        /// <summary>Represents the Tender option in the containing type.</summary>
        Tender,
    }

    /// <summary>Describes a stock type&apos;s body, clearances, weight, and bogie groups.</summary>
    public sealed class StockDefinition
    {
        /// <summary>Gets stable iD.</summary>
        /// <value>Stable iD.</value>
        public string Id { get; }

        /// <summary>Gets label for stock Definition.</summary>
        /// <value>Label for stock Definition.</value>
        public string Label { get; }

        /// <summary>Gets style for stock Definition.</summary>
        /// <value>Style for stock Definition.</value>
        public StockBodyStyle Style { get; }

        /// <summary>Gets powered for stock Definition.</summary>
        /// <value>Powered for stock Definition.</value>
        public bool Powered { get; }

        /// <summary>Gets length in millimetres.</summary>
        /// <value>Length in millimetres.</value>
        public double LengthMm { get; }

        /// <summary>Gets coupling Span in millimetres.</summary>
        /// <value>Coupling Span in millimetres.</value>
        public double CouplingSpanMm { get; }

        /// <summary>Gets clearance Width in millimetres.</summary>
        /// <value>Clearance Width in millimetres.</value>
        public double ClearanceWidthMm { get; }

        /// <summary>Gets clearance Height in millimetres.</summary>
        /// <value>Clearance Height in millimetres.</value>
        public double ClearanceHeightMm { get; }

        /// <summary>Gets minimum Radius in millimetres.</summary>
        /// <value>Minimum Radius in millimetres.</value>
        public double MinimumRadiusMm { get; }

        /// <summary>Gets weight Grams for stock Definition.</summary>
        /// <value>Weight Grams for stock Definition.</value>
        public double WeightGrams { get; }

        /// <summary>Gets axle Count for stock Definition.</summary>
        /// <value>Axle Count for stock Definition.</value>
        public int AxleCount => groups.Sum(g => g.wheels / 2);

        /// <summary>Groups for this stock Definition.</summary>
        readonly BogieDefinition[] groups;

        /// <summary>Creates a Stock Definition from the supplied values.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <param name="label">Text used as the label for this operation.</param>
        /// <param name="style">Stock Body Style value supplied as style.</param>
        /// <param name="powered">Whether powered is enabled.</param>
        /// <param name="length">Numeric length supplied to this operation.</param>
        /// <param name="couplingSpan">Numeric coupling Span supplied to this operation.</param>
        /// <param name="width">Numeric width supplied to this operation.</param>
        /// <param name="height">Output height of the terrain or rail surface, in millimetres.</param>
        /// <param name="radius">Numeric radius supplied to this operation.</param>
        /// <param name="weight">Numeric weight supplied to this operation.</param>
        /// <param name="groups">Bogie Definition[] value supplied as groups.</param>
        internal StockDefinition(
            string id,
            string label,
            StockBodyStyle style,
            bool powered,
            double length,
            double couplingSpan,
            double width,
            double height,
            double radius,
            double weight,
            params BogieDefinition[] groups
        )
        {
            Id = id;
            Label = label;
            Style = style;
            Powered = powered;
            LengthMm = length;
            CouplingSpanMm = couplingSpan;
            ClearanceWidthMm = width;
            ClearanceHeightMm = height;
            MinimumRadiusMm = radius;
            WeightGrams = weight;
            this.groups = groups;
        }

        /// <summary>Runs ning Gear.</summary>
        /// <returns>The collection of Bogie Definition values produced by this operation.</returns>
        internal IEnumerable<BogieDefinition> RunningGear() =>
            groups.Select(g => new BogieDefinition(g.wheels, g.offsetMm, g.axleSpacingMm, g.Pivoting, g.WheelRadiusMm));
    }

    /// <summary>Provides generic rolling-stock definitions with dimensions and running gear.</summary>
    public static class RollingStockCatalogue
    {
        /// <summary>Returns axles from rolling Stock Catalogue.</summary>
        /// <param name="count">Count index, count, or option used by this operation.</param>
        /// <param name="offset">Numeric offset supplied to this operation.</param>
        /// <param name="spacing">Numeric spacing supplied to this operation.</param>
        /// <param name="radius">Numeric radius supplied to this operation.</param>
        /// <returns>The Axles Bogie Definition returned by this operation.</returns>
        static BogieDefinition Axles(int count, double offset, double spacing = 0, double radius = 6.5) =>
            new BogieDefinition(count * 2, offset, spacing, false, radius);

        /// <summary>Returns bogie from rolling Stock Catalogue.</summary>
        /// <param name="count">Count index, count, or option used by this operation.</param>
        /// <param name="offset">Numeric offset supplied to this operation.</param>
        /// <param name="spacing">Numeric spacing supplied to this operation.</param>
        /// <param name="radius">Numeric radius supplied to this operation.</param>
        /// <returns>The Bogie Bogie Definition returned by this operation.</returns>
        static BogieDefinition Bogie(int count, double offset, double spacing = 0, double radius = 5.5) =>
            new BogieDefinition(count * 2, offset, spacing, true, radius);

        /// <summary>Gets parts for rolling Stock Catalogue.</summary>
        /// <value>Parts for rolling Stock Catalogue.</value>
        public static IReadOnlyList<StockDefinition> Parts { get; } =
            Array.AsReadOnly(
                new[]
                {
                    new StockDefinition(
                        "locomotive",
                        "0-4-0 tank locomotive",
                        StockBodyStyle.TankSteam,
                        true,
                        90,
                        100,
                        32,
                        49,
                        371,
                        135,
                        Axles(2, 0, 32)
                    ),
                    new StockDefinition(
                        "steam-0-6-0",
                        "0-6-0 tank locomotive",
                        StockBodyStyle.TankSteam,
                        true,
                        108,
                        122,
                        34,
                        51,
                        371,
                        190,
                        Axles(3, 0, 19, 9)
                    ),
                    new StockDefinition(
                        "steam-2-6-0",
                        "2-6-0 steam locomotive",
                        StockBodyStyle.TenderSteam,
                        true,
                        138,
                        152,
                        36,
                        52,
                        438,
                        230,
                        Axles(3, 0, 21, 10),
                        Bogie(1, 48)
                    ),
                    new StockDefinition(
                        "steam-4-6-0",
                        "4-6-0 steam locomotive",
                        StockBodyStyle.TenderSteam,
                        true,
                        154,
                        168,
                        36,
                        52,
                        438,
                        255,
                        Axles(3, 0, 22, 10.5),
                        Bogie(2, 53, 16)
                    ),
                    new StockDefinition(
                        "steam-4-8-2",
                        "4-8-2 steam locomotive",
                        StockBodyStyle.TenderSteam,
                        true,
                        178,
                        192,
                        38,
                        53,
                        505,
                        305,
                        Axles(1, -61, 0, 6),
                        Axles(4, 0, 20, 10),
                        Bogie(2, 61, 17)
                    ),
                    new StockDefinition(
                        "tender-3-axle",
                        "Three-axle tender",
                        StockBodyStyle.Tender,
                        false,
                        95,
                        109,
                        34,
                        42,
                        438,
                        92,
                        Axles(3, 0, 22, 6)
                    ),
                    new StockDefinition(
                        "tender-4-axle",
                        "Four-axle tender",
                        StockBodyStyle.Tender,
                        false,
                        122,
                        136,
                        36,
                        45,
                        505,
                        122,
                        Axles(4, 0, 22, 6)
                    ),
                    new StockDefinition(
                        "diesel-bo-bo",
                        "Bo-Bo diesel locomotive",
                        StockBodyStyle.Diesel,
                        true,
                        178,
                        194,
                        36,
                        51,
                        438,
                        290,
                        Bogie(2, -54, 24),
                        Bogie(2, 54, 24)
                    ),
                    new StockDefinition(
                        "diesel-co-co",
                        "Co-Co diesel locomotive",
                        StockBodyStyle.Diesel,
                        true,
                        215,
                        231,
                        38,
                        52,
                        505,
                        365,
                        Bogie(3, -64, 17),
                        Bogie(3, 64, 17)
                    ),
                    new StockDefinition(
                        "electric-bo-bo",
                        "Bo-Bo electric locomotive",
                        StockBodyStyle.Electric,
                        true,
                        188,
                        204,
                        36,
                        53,
                        438,
                        310,
                        Bogie(2, -58, 25),
                        Bogie(2, 58, 25)
                    ),
                    new StockDefinition(
                        "electric-co-co",
                        "Co-Co electric locomotive",
                        StockBodyStyle.Electric,
                        true,
                        224,
                        240,
                        38,
                        53,
                        505,
                        380,
                        Bogie(3, -67, 18),
                        Bogie(3, 67, 18)
                    ),
                    new StockDefinition(
                        "open-wagon",
                        "Open mineral wagon",
                        StockBodyStyle.OpenWagon,
                        false,
                        74,
                        90,
                        34,
                        39,
                        371,
                        42,
                        Axles(2, 0, 36)
                    ),
                    new StockDefinition(
                        "goods-van",
                        "Covered goods van",
                        StockBodyStyle.Van,
                        false,
                        84,
                        100,
                        36,
                        49,
                        371,
                        54,
                        Axles(2, 0, 42)
                    ),
                    new StockDefinition(
                        "long-wagon",
                        "Long four-wheel wagon",
                        StockBodyStyle.OpenWagon,
                        false,
                        122,
                        138,
                        35,
                        42,
                        438,
                        72,
                        Axles(2, 0, 70)
                    ),
                    new StockDefinition(
                        "short-coach",
                        "Four-wheel coach",
                        StockBodyStyle.Coach,
                        false,
                        116,
                        132,
                        37,
                        51,
                        438,
                        83,
                        Axles(2, 0, 68)
                    ),
                    new StockDefinition(
                        "bogie-coach",
                        "Long bogie coach",
                        StockBodyStyle.Coach,
                        false,
                        235,
                        251,
                        38,
                        53,
                        438,
                        135,
                        Bogie(2, -76, 24),
                        Bogie(2, 76, 24)
                    ),
                }
            );

        /// <summary>Finds a stock definition by its stable generic identifier.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <returns>The Find Stock Definition returned by this operation.</returns>
        public static StockDefinition Find(string id) => Parts.FirstOrDefault(part => part.Id == id);
    }
}
