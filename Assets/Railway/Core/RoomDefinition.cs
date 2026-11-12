using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    public sealed class RoomDefinition
    {
        public const double MinimumBoardMm = 300;
        public const double QuarterTurnRadians = Math.PI / 2;
        static readonly double[] Orientations = { 0, QuarterTurnRadians, 2 * QuarterTurnRadians, 3 * QuarterTurnRadians };
        public static readonly RoomDefinition Garage = new RoomDefinition("garage", "Garage", 5000, 6000);
        public static readonly RoomDefinition Attic = new RoomDefinition("attic", "Attic", 3000, 6000);
        public static readonly RoomDefinition Garden = new RoomDefinition("garden", "Garden", 8000, 8000);
        public static readonly IReadOnlyList<RoomDefinition> All = Array.AsReadOnly(new[] { Garage, Attic, Garden });

        public readonly string Id, Name;
        public readonly double WidthMm, DepthMm;
        public double MaximumBoardWidthMm => WidthMm - 500;
        public double MaximumBoardDepthMm => DepthMm - 500;
        public string BoardLimits => BoardLimitsAt(0);
        public string SizeLabel => FormattableString.Invariant($"{WidthMm / 1000} × {DepthMm / 1000} m");

        RoomDefinition(string id, string name, double widthMm, double depthMm)
        {
            Id = id;
            Name = name;
            WidthMm = widthMm;
            DepthMm = depthMm;
        }

        public static RoomDefinition Find(string id) => All.FirstOrDefault(room => room.Id == id);
        public static int QuarterTurns(double yawRadians) => Array.IndexOf(Orientations, yawRadians);
        public static double Rotate(double yawRadians, bool clockwise) =>
            Orientations[(QuarterTurns(yawRadians) + (clockwise ? 1 : 3)) % 4];

        public string BoardLimitsAt(double yawRadians)
        {
            bool swapped = (QuarterTurns(yawRadians) & 1) != 0;
            double width = swapped ? MaximumBoardDepthMm : MaximumBoardWidthMm;
            double depth = swapped ? MaximumBoardWidthMm : MaximumBoardDepthMm;
            return FormattableString.Invariant($"Width 300–{width} mm · Depth 300–{depth} mm");
        }

        public bool FitsBoard(double widthMm, double depthMm, double yawRadians = 0)
        {
            int turns = QuarterTurns(yawRadians);
            if (turns < 0) return false;
            if ((turns & 1) != 0) (widthMm, depthMm) = (depthMm, widthMm);
            return double.IsFinite(widthMm) && widthMm >= MinimumBoardMm && widthMm <= MaximumBoardWidthMm &&
                double.IsFinite(depthMm) && depthMm >= MinimumBoardMm && depthMm <= MaximumBoardDepthMm;
        }
    }
}
