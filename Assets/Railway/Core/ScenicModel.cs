using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    /// <summary>Defines a scenery connection point, orientation, and accepted socket types.</summary>
    public sealed class ScenicSocket
    {
        /// <summary>Stores id and type and accepts for scenic Socket.</summary>
        public readonly string id,
            type,
            accepts;

        /// <summary>Position in the layout coordinate frame, in millimetres.</summary>
        public readonly MmPoint position;

        /// <summary>Authored outward in radians.</summary>
        public readonly double outwardRadians;

        /// <summary>Creates a Scenic Socket from the supplied values.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <param name="type">Text used as the type for this operation.</param>
        /// <param name="position">Position position in board X/Z millimetres.</param>
        /// <param name="outwardRadians">Angle outward in radians.</param>
        /// <param name="accepts">Text used as the accepts for this operation.</param>
        public ScenicSocket(string id, string type, MmPoint position, double outwardRadians, string accepts = null)
        {
            this.id = id;
            this.type = type;
            this.accepts = accepts ?? type;
            this.position = position;
            this.outwardRadians = outwardRadians;
        }

        /// <summary>Checks whether compatible is allowed by the current model state.</summary>
        /// <param name="other">Scenic Socket value supplied as other.</param>
        /// <returns>True when compatible holds; otherwise false.</returns>
        public bool Compatible(ScenicSocket other) => accepts == other.type && other.accepts == type;
    }

    /// <summary>Describes scenery geometry, footprint, mounting data, and sockets.</summary>
    public sealed class ScenicDefinition
    {
        /// <summary>Stores id and label and category and socket Type for scenic Definition.</summary>
        public readonly string id,
            label,
            category,
            socketType;

        /// <summary>Stores width millimetre and height millimetre and length millimetre for scenic Definition.</summary>
        public readonly double widthMm,
            heightMm,
            lengthMm;

        /// <summary>Visual Kind for this scenic Definition.</summary>
        public readonly string visualKind;

        /// <summary>Geometry ID for this scenic Definition.</summary>
        public readonly string geometryId;

        /// <summary>Crossing Tracks for this scenic Definition.</summary>
        public readonly int crossingTracks;

        /// <summary>Sockets for this scenic Definition.</summary>
        readonly ScenicSocket[] sockets;

        /// <summary>Creates a Scenic Definition from the supplied values.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <param name="label">Text used as the label for this operation.</param>
        /// <param name="category">Text used as the category for this operation.</param>
        /// <param name="widthMm">width in millimetres.</param>
        /// <param name="heightMm">height in millimetres.</param>
        /// <param name="lengthMm">length in millimetres.</param>
        /// <param name="visualKind">Text used as the visual Kind for this operation.</param>
        /// <param name="socketType">Text used as the socket Type for this operation.</param>
        /// <param name="geometryId">Text used as the geometry ID for this operation.</param>
        /// <param name="sockets">Scenic Socket[] value supplied as sockets.</param>
        /// <param name="crossingTracks">Crossing Tracks index, count, or option used by this operation.</param>
        public ScenicDefinition(
            string id,
            string label,
            string category,
            double widthMm,
            double heightMm,
            double lengthMm,
            string visualKind,
            string socketType = null,
            string geometryId = "primitive-v1",
            ScenicSocket[] sockets = null,
            int crossingTracks = 0
        )
        {
            this.id = id;
            this.label = label;
            this.category = category;
            this.widthMm = widthMm;
            this.heightMm = heightMm;
            this.lengthMm = lengthMm;
            this.visualKind = visualKind;
            this.socketType = socketType;
            this.geometryId = geometryId;
            this.crossingTracks = crossingTracks;
            this.sockets =
                sockets?.ToArray()
                ?? (
                    socketType == null
                        ? Array.Empty<ScenicSocket>()
                        : new[]
                        {
                            new ScenicSocket("rear", socketType, new MmPoint(0, -lengthMm / 2), Math.PI),
                            new ScenicSocket("front", socketType, new MmPoint(0, lengthMm / 2), 0),
                        }
                );
        }

        /// <summary>Gets sockets for scenic Definition.</summary>
        /// <value>Sockets for scenic Definition.</value>
        public IEnumerable<ScenicSocket> Sockets => sockets;
    }

    /// <summary>Provides primitive scenery definitions and their connection sockets.</summary>
    public static class ScenicCatalogue
    {
        /// <summary>Legacy Objects for this scenic Catalogue.</summary>
        public static readonly ScenicDefinition[] LegacyObjects =
        {
            new ScenicDefinition("tree-round", "Round tree", "Trees", 90, 260, 90, "tree"),
            new ScenicDefinition("tree-tall", "Tall tree", "Trees", 75, 340, 75, "pine"),
            new ScenicDefinition("bush", "Bush", "Foliage", 100, 70, 80, "bush"),
            new ScenicDefinition("hedge", "Hedge section", "Foliage", 120, 90, 300, "hedge"),
            new ScenicDefinition("person-standing", "Standing person", "People", 35, 170, 35, "person"),
            new ScenicDefinition("person-seated", "Seated person", "People", 45, 100, 45, "person"),
            new ScenicDefinition("shed-single", "Single road shed", "Sheds", 180, 110, 240, "shed"),
            new ScenicDefinition("shed-double", "Double road shed", "Sheds", 300, 120, 300, "shed"),
            new ScenicDefinition("shed-freight", "Freight loading shed", "Sheds", 220, 100, 280, "shed"),
            new ScenicDefinition(
                "platform-straight",
                "Straight platform",
                "Platforms",
                80,
                45,
                300,
                "platform",
                "platform-edge"
            ),
            new ScenicDefinition(
                "platform-ramp",
                "Platform end slope",
                "Platforms",
                80,
                45,
                150,
                "platform-ramp",
                "platform-edge"
            ),
            new ScenicDefinition("platform-shelter", "Waiting shelter", "Platforms", 90, 130, 100, "shelter"),
            new ScenicDefinition("platform-ticket-office", "Ticket office", "Platforms", 120, 170, 120, "building"),
            new ScenicDefinition("house", "House", "Buildings", 180, 220, 160, "building"),
            new ScenicDefinition("shop", "Shop", "Buildings", 180, 180, 140, "building"),
            new ScenicDefinition("water-tower", "Water tower", "Trackside", 100, 240, 100, "tower"),
            new ScenicDefinition("coal-box", "Coal box", "Trackside", 110, 80, 90, "box"),
            new ScenicDefinition("diesel-pump", "Diesel pump", "Trackside", 65, 125, 65, "pump"),
        };

        // Version-one dimensions remain frozen for version-seven saves.
        /// <summary>Objects for this scenic Catalogue.</summary>
        public static readonly ScenicDefinition[] Objects = LegacyObjects.Select(Modern).ToArray();

        /// <summary>Buffer Stop for this scenic Catalogue.</summary>
        public static readonly ScenicDefinition BufferStop = new ScenicDefinition(
            "buffer-stop",
            "Buffer stop",
            "Track accessories",
            31,
            23,
            22,
            "buffer-stop",
            geometryId: "buffer-stop-v1"
        );

        /// <summary>Signals for this scenic Catalogue.</summary>
        public static readonly ScenicDefinition[] Signals =
        {
            new ScenicDefinition(
                "signal-semaphore",
                "Semaphore signal",
                "Signals",
                20,
                57,
                14,
                "signal-semaphore",
                geometryId: "signal-semaphore-v1"
            ),
            new ScenicDefinition(
                "signal-light",
                "Three-aspect light signal",
                "Signals",
                14,
                52,
                14,
                "signal-light",
                geometryId: "signal-light-v1"
            ),
        };

        /// <summary>Crossings for this scenic Catalogue.</summary>
        public static readonly ScenicDefinition[] Crossings =
        {
            Crossing("crossing-single-gates", "Single track crossing · gates", 1, 95, "crossing-gates"),
            Crossing("crossing-single-barriers", "Single track crossing · barriers", 1, 95, "crossing-barriers"),
            Crossing("crossing-double-gates", "Double track crossing · gates", 2, 134, "crossing-gates"),
            Crossing("crossing-double-barriers", "Double track crossing · barriers", 2, 134, "crossing-barriers"),
        };

        /// <summary>Returns crossing from scenic Catalogue.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <param name="label">Text used as the label for this operation.</param>
        /// <param name="tracks">Tracks index, count, or option used by this operation.</param>
        /// <param name="width">Numeric width supplied to this operation.</param>
        /// <param name="visual">Text used as the visual for this operation.</param>
        /// <returns>The Crossing Scenic Definition returned by this operation.</returns>
        static ScenicDefinition Crossing(string id, string label, int tracks, double width, string visual) =>
            new ScenicDefinition(
                id,
                label,
                "Track accessories",
                width,
                28,
                168,
                visual,
                geometryId: id + "-v1",
                crossingTracks: tracks
            );

        /// <summary>Returns modern from scenic Catalogue.</summary>
        /// <param name="d">Scenic Definition value supplied as d.</param>
        /// <returns>The Modern Scenic Definition returned by this operation.</returns>
        static ScenicDefinition Modern(ScenicDefinition d)
        {
            double w = d.widthMm,
                h = d.heightMm,
                l = d.lengthMm;
            switch (d.id)
            {
                case "person-standing":
                    w = 6;
                    h = 23;
                    l = 6;
                    break;
                case "person-seated":
                    w = 7;
                    h = 16;
                    l = 8;
                    break;
                case "bush":
                    w = 30;
                    h = 20;
                    l = 25;
                    break;
                case "hedge":
                    w = 15;
                    h = 25;
                    l = 100;
                    break;
                case "platform-straight":
                case "platform-ramp":
                    h = 14;
                    break;
                case "platform-shelter":
                    w = 45;
                    h = 35;
                    l = 65;
                    break;
                case "platform-ticket-office":
                    w = 60;
                    h = 45;
                    l = 70;
                    break;
                case "house":
                    w = 100;
                    h = 110;
                    l = 90;
                    break;
                case "shop":
                    w = 100;
                    h = 80;
                    l = 90;
                    break;
                case "water-tower":
                    w = 60;
                    h = 100;
                    l = 60;
                    break;
                case "coal-box":
                    w = 45;
                    h = 18;
                    l = 35;
                    break;
                case "diesel-pump":
                    w = 10;
                    h = 25;
                    l = 10;
                    break;
            }
            var sockets =
                d.socketType == null ? Array.Empty<ScenicSocket>()
                : d.visualKind == "platform-ramp"
                    ? new[] { new ScenicSocket("high-end", "platform-80x14", new MmPoint(0, l / 2), 0) }
                : new[]
                {
                    new ScenicSocket("rear", "platform-80x14", new MmPoint(0, -l / 2), Math.PI),
                    new ScenicSocket("front", "platform-80x14", new MmPoint(0, l / 2), 0),
                };
            return new ScenicDefinition(
                d.id,
                d.label,
                d.category,
                w,
                h,
                l,
                d.visualKind,
                d.socketType,
                "primitive-v2",
                sockets
            );
        }

        /// <summary>Gets categories for scenic Catalogue.</summary>
        /// <value>Categories for scenic Catalogue.</value>
        public static IEnumerable<string> Categories => Objects.Select(o => o.category).Distinct();

        /// <summary>Finds an immutable scenery definition by its stable identifier.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <returns>The Find Scenic Definition returned by this operation.</returns>
        public static ScenicDefinition Find(string id) =>
            id == BufferStop.id
                ? BufferStop
                : Signals.FirstOrDefault(o => o.id == id)
                    ?? Crossings.FirstOrDefault(o => o.id == id)
                    ?? Objects.FirstOrDefault(o => o.id == id);
    }

    /// <summary>Stores the authoritative Scenic state.</summary>
    public sealed class ScenicModel
    {
        /// <summary>Stable identifier for this scenic Model.</summary>
        public string id = Guid.NewGuid().ToString("N");

        /// <summary>Definition ID for this scenic Model.</summary>
        public string definitionId;

        /// <summary>Stores x millimetre and z millimetre and yaw radians and base millimetre for scenic Model.</summary>
        public double xMm,
            zMm,
            yawRadians,
            baseMm;

        /// <summary>Geometry for this scenic Model.</summary>
        public ScenicDefinition geometry;

        /// <summary>Gets or sets rail Mount for scenic Model.</summary>
        /// <value>Rail Mount for scenic Model.</value>
        public TrackCursor? RailMount { get; internal set; }

        /// <summary>Gets or sets crossing Companion for scenic Model.</summary>
        /// <value>Crossing Companion for scenic Model.</value>
        public TrackModel CrossingCompanion { get; internal set; }

        /// <summary>Gets or sets crossing Owns Tracks for scenic Model.</summary>
        /// <value>Crossing Owns Tracks for scenic Model.</value>
        public bool CrossingOwnsTracks { get; internal set; }

        /// <summary>Gets or sets crossing Closed for scenic Model.</summary>
        /// <value>Crossing Closed for scenic Model.</value>
        public bool CrossingClosed { get; internal set; }

        /// <summary>Gets whether crossing is available or active.</summary>
        /// <value>True when crossing is available or active; otherwise false.</value>
        public bool IsCrossing => Definition?.crossingTracks > 0;

        /// <summary>Toggles crossing.</summary>
        public void ToggleCrossing()
        {
            if (IsCrossing)
                CrossingClosed = !CrossingClosed;
        }

        /// <summary>Gets or sets signal Side for scenic Model.</summary>
        /// <value>Signal Side for scenic Model.</value>
        public int SignalSide { get; internal set; } = 1;

        /// <summary>Gets or sets reverse Facing for scenic Model.</summary>
        /// <value>Reverse Facing for scenic Model.</value>
        public bool ReverseFacing { get; internal set; }

        /// <summary>Gets whether buffer Stop is available or active.</summary>
        /// <value>True when buffer Stop is available or active; otherwise false.</value>
        public bool IsBufferStop => Definition?.visualKind == "buffer-stop";

        /// <summary>Gets aspect Count for scenic Model.</summary>
        /// <value>Aspect Count for scenic Model.</value>
        public int AspectCount =>
            Definition?.visualKind switch
            {
                "signal-semaphore" => 2,
                "signal-light" => 3,
                _ => 0,
            };

        /// <summary>Gets whether signal is available or active.</summary>
        /// <value>True when signal is available or active; otherwise false.</value>
        public bool IsSignal => AspectCount != 0;

        /// <summary>Gets or sets signal Aspect for scenic Model.</summary>
        /// <value>Signal Aspect for scenic Model.</value>
        public int SignalAspect { get; internal set; }

        /// <summary>Gets aspect Label for scenic Model.</summary>
        /// <value>Aspect Label for scenic Model.</value>
        public string AspectLabel =>
            SignalAspect == 0 ? "Stop"
            : SignalAspect == 1 && AspectCount == 3 ? "Caution"
            : "Clear";

        /// <summary>Updates cycle Signal for scenic Model.</summary>
        public void CycleSignal()
        {
            if (IsSignal)
                SignalAspect = (SignalAspect + 1) % AspectCount;
        }

        /// <summary>Gets definition for scenic Model.</summary>
        /// <value>Definition for scenic Model.</value>
        public ScenicDefinition Definition => geometry;

        /// <summary>Creates a Scenic Model from the supplied values.</summary>
        /// <param name="definitionId">Text used as the definition ID for this operation.</param>
        /// <param name="position">Position position in board X/Z millimetres.</param>
        /// <param name="yawRadians">Angle yaw in radians.</param>
        public ScenicModel(string definitionId, MmPoint position = default, double yawRadians = 0)
        {
            this.definitionId = definitionId;
            geometry = ScenicCatalogue.Find(definitionId);
            xMm = position.x;
            zMm = position.z;
            this.yawRadians = yawRadians;
        }

        /// <summary>Returns copy from scenic Model.</summary>
        /// <returns>The Copy Scenic Model returned by this operation.</returns>
        public ScenicModel Copy() =>
            new ScenicModel(definitionId, new MmPoint(xMm, zMm), yawRadians)
            {
                id = id,
                geometry = geometry,
                baseMm = baseMm,
                RailMount = RailMount,
                SignalSide = SignalSide,
                ReverseFacing = ReverseFacing,
                SignalAspect = SignalAspect,
                CrossingCompanion = CrossingCompanion,
                CrossingClosed = CrossingClosed,
                CrossingOwnsTracks = CrossingOwnsTracks,
            };

        /// <summary>Gets position for scenic Model.</summary>
        /// <value>Position for scenic Model.</value>
        public MmPoint Position
        {
            get
            {
                if (!(RailMount is TrackCursor at))
                    return new MmPoint(xMm, zMm);
                var tangent = at.Tangent;
                var right = new MmPoint(tangent.z, -tangent.x);
                if (IsCrossing && CrossingCompanion != null)
                    return at.Position
                        + right
                            * (
                                (MmPoint.Dot(CrossingCompanion.origin - at.Position, right) < 0 ? -1 : 1)
                                * LevelCrossing.TrackSpacingMm
                                / 2
                            );
                return IsSignal
                    ? at.Position
                        + right
                            * (
                                SignalSide
                                * (ScenicSnapService.RunningClearance(at.track, at.route) + Definition.widthMm / 2 + 2)
                            )
                    : at.Position;
            }
        }

        /// <summary>Gets base in millimetres.</summary>
        /// <value>Base in millimetres.</value>
        public double BaseMm => RailMount?.Position3D.yMm ?? baseMm;

        /// <summary>Gets yaw in radians.</summary>
        /// <value>Yaw in radians.</value>
        public double YawRadians =>
            RailMount is TrackCursor at
                ? Math.Atan2(at.Tangent.x, at.Tangent.z) + (ReverseFacing ? Math.PI : 0)
                : yawRadians;
    }
}
