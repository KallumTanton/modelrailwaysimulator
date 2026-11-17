using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    /// <summary>Defines a room footprint and the baseboard size allowed inside it.</summary>
    public sealed class RoomDefinition
    {
        /// <summary>Smallest supported baseboard width or depth, in millimetres.</summary>
        public const double MinimumBoardMm = 300;

        /// <summary>Yaw change for one clockwise or counter-clockwise room quarter-turn, in radians.</summary>
        public const double QuarterTurnRadians = Math.PI / 2;

        /// <summary>The exact yaw values accepted for room orientation.</summary>
        static readonly double[] Orientations =
        {
            0,
            QuarterTurnRadians,
            2 * QuarterTurnRadians,
            3 * QuarterTurnRadians,
        };

        /// <summary>Garage workshop dimensions, in millimetres.</summary>
        public static readonly RoomDefinition Garage = new RoomDefinition("garage", "Garage", 5000, 6000);

        /// <summary>Attic workshop dimensions, in millimetres.</summary>
        public static readonly RoomDefinition Attic = new RoomDefinition("attic", "Attic", 3000, 6000);

        /// <summary>Garden workshop dimensions, in millimetres.</summary>
        public static readonly RoomDefinition Garden = new RoomDefinition("garden", "Garden", 8000, 8000);

        /// <summary>All supported room definitions in display order.</summary>
        public static readonly IReadOnlyList<RoomDefinition> All = Array.AsReadOnly(new[] { Garage, Attic, Garden });

        /// <summary>Gets the stable room identifier and display name.</summary>
        public readonly string Id,
            Name;

        /// <summary>Gets the unrotated room width and depth, in millimetres.</summary>
        public readonly double WidthMm,
            DepthMm;

        /// <summary>Gets the greatest baseboard width allowed before rotation, in millimetres.</summary>
        /// <value>The room width less the 500 mm perimeter margin.</value>
        public double MaximumBoardWidthMm => WidthMm - 500;

        /// <summary>Gets the greatest baseboard depth allowed before rotation, in millimetres.</summary>
        /// <value>The room depth less the 500 mm perimeter margin.</value>
        public double MaximumBoardDepthMm => DepthMm - 500;

        /// <summary>Gets the unrotated baseboard size limits as display text.</summary>
        /// <value>A width and depth range in millimetres.</value>
        public string BoardLimits => BoardLimitsAt(0);

        /// <summary>Gets the room width and depth formatted in metres.</summary>
        /// <value>The dimensions separated by a multiplication sign.</value>
        public string SizeLabel => FormattableString.Invariant($"{WidthMm / 1000} × {DepthMm / 1000} m");

        /// <summary>Creates a room definition with the supplied stable identity and dimensions.</summary>
        /// <param name="id">Stable room identifier used by layout saves.</param>
        /// <param name="name">Name shown in the workshop.</param>
        /// <param name="widthMm">Unrotated room width, in millimetres.</param>
        /// <param name="depthMm">Unrotated room depth, in millimetres.</param>
        RoomDefinition(string id, string name, double widthMm, double depthMm)
        {
            Id = id;
            Name = name;
            WidthMm = widthMm;
            DepthMm = depthMm;
        }

        /// <summary>Finds a supported room by its stable identifier.</summary>
        /// <param name="id">Identifier to search for.</param>
        /// <returns>The matching definition, or <see langword="null"/> when no room matches.</returns>
        public static RoomDefinition Find(string id) => All.FirstOrDefault(room => room.Id == id);

        /// <summary>Maps an exact supported yaw to its clockwise quarter-turn count.</summary>
        /// <param name="yawRadians">Room yaw in radians.</param>
        /// <returns>A value from zero through three, or -1 when the yaw is not supported.</returns>
        public static int QuarterTurns(double yawRadians) => Array.IndexOf(Orientations, yawRadians);

        /// <summary>Rotates a room by one quarter-turn in the requested direction.</summary>
        /// <param name="yawRadians">Current exact supported yaw in radians.</param>
        /// <param name="clockwise">True to rotate clockwise; false to rotate counter-clockwise.</param>
        /// <returns>The resulting exact supported yaw in radians.</returns>
        public static double Rotate(double yawRadians, bool clockwise) =>
            Orientations[(QuarterTurns(yawRadians) + (clockwise ? 1 : 3)) % 4];

        /// <summary>Formats the maximum board dimensions for a room orientation.</summary>
        /// <param name="yawRadians">Room yaw in radians.</param>
        /// <returns>Display text containing the allowed width and depth ranges in millimetres.</returns>
        public string BoardLimitsAt(double yawRadians)
        {
            bool swapped = (QuarterTurns(yawRadians) & 1) != 0;
            double width = swapped ? MaximumBoardDepthMm : MaximumBoardWidthMm;
            double depth = swapped ? MaximumBoardWidthMm : MaximumBoardDepthMm;
            return FormattableString.Invariant($"Width 300–{width} mm · Depth 300–{depth} mm");
        }

        /// <summary>Checks whether a baseboard fits within the room at the requested orientation.</summary>
        /// <param name="widthMm">Baseboard width before room rotation, in millimetres.</param>
        /// <param name="depthMm">Baseboard depth before room rotation, in millimetres.</param>
        /// <param name="yawRadians">Room yaw in radians; must be one of the four supported quarter-turns.</param>
        /// <returns>True when the dimensions are finite and fit with the room perimeter margin.</returns>
        public bool FitsBoard(double widthMm, double depthMm, double yawRadians = 0)
        {
            int turns = QuarterTurns(yawRadians);
            if (turns < 0)
                return false;
            if ((turns & 1) != 0)
                (widthMm, depthMm) = (depthMm, widthMm);
            return double.IsFinite(widthMm)
                && widthMm >= MinimumBoardMm
                && widthMm <= MaximumBoardWidthMm
                && double.IsFinite(depthMm)
                && depthMm >= MinimumBoardMm
                && depthMm <= MaximumBoardDepthMm;
        }
    }
}
