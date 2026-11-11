using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    public enum StockBodyStyle { TankSteam, TenderSteam, Diesel, Electric, OpenWagon, Van, Coach, Tender }

    public sealed class StockDefinition
    {
        public string Id { get; }
        public string Label { get; }
        public StockBodyStyle Style { get; }
        public bool Powered { get; }
        public double LengthMm { get; }
        public double CouplingSpanMm { get; }
        public double ClearanceWidthMm { get; }
        public double ClearanceHeightMm { get; }
        public double MinimumRadiusMm { get; }
        public double WeightGrams { get; }
        public int AxleCount => groups.Sum(g => g.wheels / 2);
        readonly BogieDefinition[] groups;

        internal StockDefinition(string id, string label, StockBodyStyle style, bool powered,
            double length, double couplingSpan, double width, double height, double radius, double weight,
            params BogieDefinition[] groups)
        {
            Id = id; Label = label; Style = style; Powered = powered;
            LengthMm = length; CouplingSpanMm = couplingSpan; ClearanceWidthMm = width;
            ClearanceHeightMm = height; MinimumRadiusMm = radius; WeightGrams = weight;
            this.groups = groups;
        }
        internal IEnumerable<BogieDefinition> RunningGear() =>
            groups.Select(g => new BogieDefinition(g.wheels, g.offsetMm, g.axleSpacingMm, g.Pivoting, g.WheelRadiusMm));
    }

    public static class RollingStockCatalogue
    {
        static BogieDefinition Axles(int count, double offset, double spacing = 0, double radius = 6.5)
            => new BogieDefinition(count * 2, offset, spacing, false, radius);
        static BogieDefinition Bogie(int count, double offset, double spacing = 0, double radius = 5.5)
            => new BogieDefinition(count * 2, offset, spacing, true, radius);

        public static IReadOnlyList<StockDefinition> Parts { get; } = Array.AsReadOnly(new[]
        {
            new StockDefinition("locomotive", "0-4-0 tank locomotive", StockBodyStyle.TankSteam, true, 90, 100, 32, 49, 371, 135, Axles(2,0,32)),
            new StockDefinition("steam-0-6-0", "0-6-0 tank locomotive", StockBodyStyle.TankSteam, true, 108, 122, 34, 51, 371, 190, Axles(3,0,19,9)),
            new StockDefinition("steam-2-6-0", "2-6-0 steam locomotive", StockBodyStyle.TenderSteam, true, 138, 152, 36, 52, 438, 230, Axles(3,0,21,10), Bogie(1,48)),
            new StockDefinition("steam-4-6-0", "4-6-0 steam locomotive", StockBodyStyle.TenderSteam, true, 154, 168, 36, 52, 438, 255, Axles(3,0,22,10.5), Bogie(2,53,16)),
            new StockDefinition("steam-4-8-2", "4-8-2 steam locomotive", StockBodyStyle.TenderSteam, true, 178, 192, 38, 53, 505, 305, Axles(1,-61,0,6), Axles(4,0,20,10), Bogie(2,61,17)),
            new StockDefinition("tender-3-axle", "Three-axle tender", StockBodyStyle.Tender, false, 95, 109, 34, 42, 438, 92, Axles(3,0,22,6)),
            new StockDefinition("tender-4-axle", "Four-axle tender", StockBodyStyle.Tender, false, 122, 136, 36, 45, 505, 122, Axles(4,0,22,6)),
            new StockDefinition("diesel-bo-bo", "Bo-Bo diesel locomotive", StockBodyStyle.Diesel, true, 178, 194, 36, 51, 438, 290, Bogie(2,-54,24), Bogie(2,54,24)),
            new StockDefinition("diesel-co-co", "Co-Co diesel locomotive", StockBodyStyle.Diesel, true, 215, 231, 38, 52, 505, 365, Bogie(3,-64,17), Bogie(3,64,17)),
            new StockDefinition("electric-bo-bo", "Bo-Bo electric locomotive", StockBodyStyle.Electric, true, 188, 204, 36, 53, 438, 310, Bogie(2,-58,25), Bogie(2,58,25)),
            new StockDefinition("electric-co-co", "Co-Co electric locomotive", StockBodyStyle.Electric, true, 224, 240, 38, 53, 505, 380, Bogie(3,-67,18), Bogie(3,67,18)),
            new StockDefinition("open-wagon", "Open mineral wagon", StockBodyStyle.OpenWagon, false, 74, 90, 34, 39, 371, 42, Axles(2,0,36)),
            new StockDefinition("goods-van", "Covered goods van", StockBodyStyle.Van, false, 84, 100, 36, 49, 371, 54, Axles(2,0,42)),
            new StockDefinition("long-wagon", "Long four-wheel wagon", StockBodyStyle.OpenWagon, false, 122, 138, 35, 42, 438, 72, Axles(2,0,70)),
            new StockDefinition("short-coach", "Four-wheel coach", StockBodyStyle.Coach, false, 116, 132, 37, 51, 438, 83, Axles(2,0,68)),
            new StockDefinition("bogie-coach", "Long bogie coach", StockBodyStyle.Coach, false, 235, 251, 38, 53, 438, 135, Bogie(2,-76,24), Bogie(2,76,24))
        });

        public static StockDefinition Find(string id) => Parts.FirstOrDefault(part => part.Id == id);
    }
}
