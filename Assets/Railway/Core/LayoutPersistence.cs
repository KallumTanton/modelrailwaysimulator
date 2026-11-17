using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using UnityEngine;

namespace ModelRailway
{
    /// <summary>Groups a layout with its controllers, stock, couplings, and scenery.</summary>
    public sealed class LayoutSession
    {
        /// <summary>Current Layout for this layout Session.</summary>
        LayoutModel currentLayout;

        /// <summary>Gets or sets layout for layout Session.</summary>
        /// <value>Layout for layout Session.</value>
        public LayoutModel layout
        {
            get => currentLayout;
            set
            {
                currentLayout = value;
                currentLayout.session = this;
            }
        }

        /// <summary>Creates a Layout Session from the supplied values.</summary>
        public LayoutSession()
        {
            layout = new LayoutModel();
        }

        /// <summary>Controllers for this layout Session.</summary>
        public List<ControllerModel> controllers = new List<ControllerModel>();

        /// <summary>Locomotives for this layout Session.</summary>
        public List<LocomotiveModel> locomotives = new List<LocomotiveModel>();

        /// <summary>Wagons for this layout Session.</summary>
        public List<WagonModel> wagons = new List<WagonModel>();

        /// <summary>Ramps for this layout Session.</summary>
        public List<UncouplingRampModel> ramps = new List<UncouplingRampModel>();

        /// <summary>Scenics for this layout Session.</summary>
        public List<ScenicModel> scenics = new List<ScenicModel>();

        /// <summary>Landscapes for this layout Session.</summary>
        public readonly List<LandscapeCanvas> landscapes = new List<LandscapeCanvas>();

        /// <summary>Couplings for this layout Session.</summary>
        public List<CouplerLink> couplings = new List<CouplerLink>();

        /// <summary>Gets stock for layout Session.</summary>
        /// <value>Stock for layout Session.</value>
        public IEnumerable<RollingStockModel> Stock => locomotives.Cast<RollingStockModel>().Concat(wagons);
    }

    /// <summary>Serializes, validates, restores, and exports layout data.</summary>
    public static partial class LayoutPersistence
    {
        /// <summary>Version for this layout Persistence.</summary>
        const int Version = 20;

        /// <summary>Version With Landscape for this layout Persistence.</summary>
        const int VersionWithLandscape = 19;

        /// <summary>Version Without Landscape for this layout Persistence.</summary>
        const int VersionWithoutLandscape = 18;

        /// <summary>Invariant for this layout Persistence.</summary>
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>Formats a finite double using invariant round-trip formatting.</summary>
        /// <param name="value">Numeric value supplied to this operation.</param>
        /// <returns>Invariant round-trip text for a finite double.</returns>
        static string N(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new InvalidDataException("Non-finite layout measurement.");
            return value.ToString("R", Invariant);
        }

        /// <summary>Escapes text and wraps it as a JSON string literal.</summary>
        /// <param name="value">Text used as the value for this operation.</param>
        /// <returns>JSON string literal with quotes and control characters escaped.</returns>
        static string Q(string value)
        {
            var b = new StringBuilder("\"");
            foreach (char c in value ?? "")
            {
                if (c == '"' || c == '\\')
                    b.Append('\\').Append(c);
                else if (c < 32)
                    b.Append("\\u").Append(((int)c).ToString("x4", Invariant));
                else
                    b.Append(c);
            }
            return b.Append('"').ToString();
        }

        // Do not use JsonUtility.ToJson for authoritative double output: emit round-trip numeric text explicitly.
        /// <summary>Serializes a validated layout session using invariant round-trip double values.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <returns>Versioned JSON text for the layout session, with doubles in invariant round-trip format.</returns>
        public static string Serialize(LayoutSession session) => Serialize(session, true);

        /// <summary>Returns copy For Geometry from layout Persistence.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <returns>The Copy For Geometry Layout Session returned by this operation.</returns>
        internal static LayoutSession CopyForGeometry(LayoutSession session)
        {
            var copy = Deserialize(Serialize(session, false));
            copy.landscapes.AddRange(session.landscapes);
            return copy;
        }

        /// <summary>Serializes a validated layout session using invariant round-trip double values.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <param name="includeLandscape">Whether include Landscape is enabled.</param>
        /// <returns>Versioned JSON text for the layout session, with doubles in invariant round-trip format.</returns>
        static string Serialize(LayoutSession session, bool includeLandscape)
        {
            bool writeTerrain = includeLandscape && session.landscapes.Count > 0;
            int version = writeTerrain
                ? session.landscapes.Any(c => !c.Center.Equals(c.GridCenter))
                    ? Version
                    : VersionWithLandscape
                : VersionWithoutLandscape;
            var b = new StringBuilder();
            b.Append("{\"version\":")
                .Append(version)
                .Append(",\"units\":\"mm\",\"room\":")
                .Append(Q(session.layout.Room.Id))
                .Append(",\"roomYawRadians\":")
                .Append(N(session.layout.RoomYawRadians))
                .Append(",\"widthMm\":")
                .Append(N(session.layout.widthMm))
                .Append(",\"depthMm\":")
                .Append(N(session.layout.depthMm))
                .Append(",\"boardThicknessMm\":12,\"legHeightMm\":1000,\"tracks\":[");
            bool comma = false;
            foreach (var t in session.layout.tracks)
            {
                if (comma)
                    b.Append(',');
                comma = true;
                b.Append("{\"id\":")
                    .Append(Q(t.id))
                    .Append(",\"specId\":")
                    .Append(Q(t.spec.id))
                    .Append(",\"scaleId\":")
                    .Append(Q(t.spec.scaleId))
                    .Append(",\"gaugeMm\":")
                    .Append(N(RailwayCatalogue.Scale(t.spec.scaleId).gaugeMm))
                    .Append(",\"straightMm\":")
                    .Append(N(t.spec.straightMm))
                    .Append(",\"radiusMm\":")
                    .Append(N(t.spec.radiusMm))
                    .Append(",\"angleDegrees\":")
                    .Append(N(t.spec.angleDegrees))
                    .Append(",\"xMm\":")
                    .Append(N(t.origin.x))
                    .Append(",\"yMm\":")
                    .Append(N(t.elevationMm))
                    .Append(",\"zMm\":")
                    .Append(N(t.origin.z))
                    .Append(",\"yawRadians\":")
                    .Append(N(t.yawRadians));
                if (t.spec.Flex is FlexTrackShape flex)
                    b.Append(",\"flex\":{\"startHandleMm\":")
                        .Append(N(flex.StartHandleMm))
                        .Append(",\"exitControlXMm\":")
                        .Append(N(flex.ExitControl.x))
                        .Append(",\"exitControlZMm\":")
                        .Append(N(flex.ExitControl.z))
                        .Append(",\"endXMm\":")
                        .Append(N(flex.End.x))
                        .Append(",\"endZMm\":")
                        .Append(N(flex.End.z))
                        .Append('}');
                if (t.GradeProfile is TrackGradeProfile grade)
                    b.Append(",\"grade\":{\"riseMm\":")
                        .Append(N(grade.RiseMm))
                        .Append(",\"startGrade\":")
                        .Append(N(grade.StartGrade))
                        .Append(",\"endGrade\":")
                        .Append(N(grade.EndGrade))
                        .Append('}');
                if (t.SupportSleeperInterval != TrackElevation.NormalSleeperInterval)
                    b.Append(",\"supportSleeperInterval\":").Append(t.SupportSleeperInterval);
                b.Append(",\"hand\":")
                    .Append(t.spec.handedness)
                    .Append(",\"toeLeadMm\":")
                    .Append(N(t.spec.toeLeadMm))
                    .Append(",\"heelOffsetMm\":")
                    .Append(N(t.spec.heelOffsetMm))
                    .Append(",\"selectedRoute\":")
                    .Append(t.selectedRoute)
                    .Append(",\"frogType\":")
                    .Append(Q(t.spec.IsPoint ? "insulated" : "none"))
                    .Append(",\"geometryId\":")
                    .Append(Q(t.spec.geometryId))
                    .Append(",\"branchTailMm\":")
                    .Append(N(t.spec.branchTailMm));
                for (int i = 0; i < t.links.Length; i++)
                {
                    b.Append(",\"link").Append(i).Append("\":").Append(Q(t.links[i]?.track.id ?? ""));
                    b.Append(",\"end").Append(i).Append("\":").Append(t.links[i]?.end ?? -1);
                }
                WriteTrackFitting(b, t);
                b.Append('}');
            }
            b.Append(']');
            WriteFittingSettings(b, session.layout.fitting);
            b.Append(",\"controllers\":[");
            comma = false;
            foreach (var c in session.controllers)
            {
                if (comma)
                    b.Append(',');
                comma = true;
                b.Append("{\"id\":")
                    .Append(Q(c.id))
                    .Append(",\"xMm\":")
                    .Append(N(c.position.x))
                    .Append(",\"zMm\":")
                    .Append(N(c.position.z))
                    .Append(",\"feeder\":")
                    .Append(Q(c.feeder?.id ?? ""))
                    .Append(",\"polarity\":")
                    .Append(c.feederPolarity)
                    .Append(",\"direction\":")
                    .Append((int)c.direction)
                    .Append(",\"throttle\":")
                    .Append(N(c.throttle))
                    .Append('}');
            }
            b.Append("],\"locomotives\":[");
            comma = false;
            foreach (var l in session.locomotives)
            {
                if (!l.placed)
                    continue;
                if (comma)
                    b.Append(',');
                comma = true;
                WriteStock(b, l);
            }
            b.Append("],\"wagons\":[");
            comma = false;
            foreach (var wagon in session.wagons)
            {
                if (!wagon.placed)
                    continue;
                if (comma)
                    b.Append(',');
                comma = true;
                WriteStock(b, wagon);
            }
            b.Append("],\"ramps\":[");
            comma = false;
            foreach (var ramp in session.ramps)
            {
                if (comma)
                    b.Append(',');
                comma = true;
                b.Append("{\"id\":")
                    .Append(Q(ramp.id))
                    .Append(",\"track\":")
                    .Append(Q(ramp.cursor.track.id))
                    .Append(",\"distanceMm\":")
                    .Append(N(ramp.cursor.distanceMm))
                    .Append(",\"lengthMm\":")
                    .Append(N(ramp.lengthMm))
                    .Append(",\"raised\":")
                    .Append(ramp.raised ? "true" : "false")
                    .Append('}');
            }
            b.Append("],\"scenics\":[");
            comma = false;
            foreach (var scenic in session.scenics)
            {
                if (comma)
                    b.Append(',');
                comma = true;
                b.Append("{\"id\":")
                    .Append(Q(scenic.id))
                    .Append(",\"definitionId\":")
                    .Append(Q(scenic.definitionId))
                    .Append(",\"xMm\":")
                    .Append(N(scenic.Position.x))
                    .Append(",\"zMm\":")
                    .Append(N(scenic.Position.z))
                    .Append(",\"yawRadians\":")
                    .Append(N(scenic.YawRadians));
                if (scenic.IsSignal)
                    b.Append(",\"signalAspect\":").Append(scenic.SignalAspect);
                if (scenic.IsCrossing)
                {
                    b.Append(",\"crossingClosed\":").Append(scenic.CrossingClosed ? "true" : "false");
                    if (scenic.CrossingOwnsTracks)
                        b.Append(",\"crossingOwnsTracks\":true");
                    if (scenic.CrossingCompanion != null)
                        b.Append(",\"crossingCompanion\":").Append(Q(scenic.CrossingCompanion.id));
                }
                if (scenic.RailMount is TrackCursor mount)
                    b.Append(",\"railTrack\":")
                        .Append(Q(mount.track.id))
                        .Append(",\"railRoute\":")
                        .Append(mount.route)
                        .Append(",\"railDistanceMm\":")
                        .Append(N(mount.distanceMm))
                        .Append(",\"railForward\":")
                        .Append(mount.forward)
                        .Append(",\"signalSide\":")
                        .Append(scenic.SignalSide)
                        .Append(",\"reverseFacing\":")
                        .Append(scenic.ReverseFacing ? "true" : "false");
                WriteScenicGeometry(b, scenic);
                b.Append('}');
            }
            b.Append("],\"couplings\":[");
            comma = false;
            foreach (var link in session.couplings)
            {
                if (comma)
                    b.Append(',');
                comma = true;
                b.Append("{\"a\":")
                    .Append(Q(link.a.id))
                    .Append(",\"endA\":")
                    .Append(link.endA)
                    .Append(",\"b\":")
                    .Append(Q(link.b.id))
                    .Append(",\"endB\":")
                    .Append(link.endB)
                    .Append(",\"tension\":")
                    .Append(link.tension ? "true" : "false")
                    .Append('}');
            }
            b.Append("],\"diagnostics\":{\"trackThresholdMm\":")
                .Append(N(session.layout.trackClearanceThresholdMm))
                .Append(",\"edgeThresholdMm\":")
                .Append(N(session.layout.edgeClearanceThresholdMm))
                .Append("},\"measurements\":[");
            comma = false;
            foreach (var m in session.layout.measurements)
            {
                if (comma)
                    b.Append(',');
                comma = true;
                b.Append("{\"id\":").Append(Q(m.id)).Append(",\"label\":").Append(Q(m.label));
                WriteAnchorFields(b, m.a, "a", session.layout);
                WriteAnchorFields(b, m.b, "b", session.layout);
                b.Append('}');
            }
            b.Append(']');
            if (writeTerrain)
                WriteLandscapes(b, session.landscapes);
            return b.Append('}').ToString();
        }

        /// <summary>Writes stock.</summary>
        /// <param name="b">String Builder value supplied as b.</param>
        /// <param name="stock">Rolling stock whose complete footprint is checked.</param>
        static void WriteStock(StringBuilder b, RollingStockModel stock)
        {
            b.Append("{\"id\":")
                .Append(Q(stock.id))
                .Append(",\"kind\":")
                .Append(Q(stock.Kind))
                .Append(",\"scaleId\":")
                .Append(Q(stock.scaleId))
                .Append(",\"track\":")
                .Append(Q(stock.cursor.track.id))
                .Append(",\"distanceMm\":")
                .Append(N(stock.cursor.distanceMm))
                .Append(",\"forward\":")
                .Append(stock.cursor.forward)
                .Append(",\"route\":")
                .Append(stock.cursor.route)
                .Append(",\"speedMmPerSecond\":")
                .Append(N(stock.speedMmPerSecond))
                .Append(",\"bogies\":[");
            bool comma = false;
            foreach (var bogie in stock.bogies)
            {
                if (comma)
                    b.Append(',');
                comma = true;
                b.Append("{\"wheels\":")
                    .Append(bogie.wheels)
                    .Append(",\"offsetMm\":")
                    .Append(N(bogie.offsetMm))
                    .Append(",\"axleSpacingMm\":")
                    .Append(N(bogie.axleSpacingMm))
                    .Append(",\"pivoting\":")
                    .Append(bogie.Pivoting ? "true" : "false")
                    .Append(",\"wheelRadiusMm\":")
                    .Append(N(bogie.WheelRadiusMm))
                    .Append('}');
            }
            b.Append("]}");
        }

        /// <summary>Represents Document data and behavior.</summary>
        public class Document
        {
            /// <summary>Fitting for this document.</summary>
            public FittingSettingsRecord fitting;

            /// <summary>Version for this document.</summary>
            public int version;

            /// <summary>Layout schema version, room dimensions, model collections, and settings.</summary>
            public string units,
                room;

            /// <summary>Layout schema version, room dimensions, model collections, and settings.</summary>
            public double roomYawRadians,
                widthMm,
                depthMm,
                boardThicknessMm,
                legHeightMm;

            /// <summary>Tracks for this document.</summary>
            public TrackRecord[] tracks;

            /// <summary>Controllers for this document.</summary>
            public ControllerRecord[] controllers;

            /// <summary>Layout schema version, room dimensions, model collections, and settings.</summary>
            public LocoRecord[] locomotives,
                wagons;

            /// <summary>Ramps for this document.</summary>
            public RampRecord[] ramps;

            /// <summary>Scenics for this document.</summary>
            public ScenicRecord[] scenics;

            /// <summary>Couplings for this document.</summary>
            public CouplingRecord[] couplings;

            /// <summary>Measurements for this document.</summary>
            public MeasurementRecord[] measurements;

            /// <summary>Diagnostics for this document.</summary>
            public DiagnosticRecord diagnostics;

            /// <summary>Landscapes for this document.</summary>
            public LandscapeRecord[] landscapes;
        }

        /// <summary>Represents Measurement Record data and behavior.</summary>
        public class MeasurementRecord
        {
            /// <summary>Persisted annotation anchors, routes, distances, and fallback positions.</summary>
            public string id,
                label,
                aTrack,
                bTrack,
                aKind,
                bKind;

            /// <summary>Persisted annotation anchors, routes, distances, and fallback positions.</summary>
            public int aRoute,
                bRoute,
                aEndpoint,
                bEndpoint;

            /// <summary>Persisted annotation anchors, routes, distances, and fallback positions.</summary>
            public double aDistanceMm,
                bDistanceMm,
                aXmm,
                aZmm,
                bXmm,
                bZmm;
        }

        /// <summary>Represents Diagnostic Record data and behavior.</summary>
        public class DiagnosticRecord
        {
            /// <summary>Stores track Threshold millimetre and edge Threshold millimetre for diagnostic Record.</summary>
            public double trackThresholdMm,
                edgeThresholdMm;
        }

        /// <summary>Represents Track Record data and behavior.</summary>
        public class TrackRecord
        {
            /// <summary>Flex for this track Record.</summary>
            public FlexRecord flex;

            /// <summary>Grade for this track Record.</summary>
            public GradeRecord grade;

            /// <summary>Fitting Override for this track Record.</summary>
            public TrackFittingProfile fittingOverride;

            /// <summary>joint Adjustments in millimetres.</summary>
            public double[] jointAdjustmentsMm;

            /// <summary>Authored track dimensions, pose, connections, and geometry metadata.</summary>
            public string trackSystemId,
                catalogueId;

            /// <summary>Authored track dimensions, pose, connections, and geometry metadata.</summary>
            public string id,
                specId,
                scaleId,
                link0,
                link1,
                link2,
                frogType,
                geometryId;

            /// <summary>Authored track dimensions, pose, connections, and geometry metadata.</summary>
            public double gaugeMm,
                straightMm,
                radiusMm,
                angleDegrees,
                xMm,
                yMm,
                zMm,
                yawRadians,
                toeLeadMm,
                heelOffsetMm,
                branchTailMm;

            /// <summary>Authored track dimensions, pose, connections, and geometry metadata.</summary>
            public int end0,
                end1,
                end2,
                hand,
                selectedRoute,
                supportSleeperInterval;
        }

        /// <summary>Represents Flex Record data and behavior.</summary>
        public class FlexRecord
        {
            /// <summary>Persisted cubic flex control points and start handle length, in millimetres.</summary>
            public double startHandleMm,
                exitControlXMm,
                exitControlZMm,
                endXMm,
                endZMm;
        }

        /// <summary>Represents Grade Record data and behavior.</summary>
        public class GradeRecord
        {
            /// <summary>Stores rise millimetre and start Grade and end Grade for grade Record.</summary>
            public double riseMm,
                startGrade,
                endGrade;
        }

        /// <summary>Represents Controller Record data and behavior.</summary>
        public class ControllerRecord
        {
            /// <summary>Stores id and feeder for controller Record.</summary>
            public string id,
                feeder;

            /// <summary>Stores x millimetre and z millimetre and throttle for controller Record.</summary>
            public double xMm,
                zMm,
                throttle;

            /// <summary>Stores polarity and direction for controller Record.</summary>
            public int polarity,
                direction;
        }

        /// <summary>Represents Loco Record data and behavior.</summary>
        public class LocoRecord
        {
            /// <summary>Persisted stock identity, geometry, wheel groups, and route position.</summary>
            public string id,
                kind,
                scaleId,
                track;

            /// <summary>Persisted stock identity, geometry, wheel groups, and route position.</summary>
            public double distanceMm,
                speedMmPerSecond;

            /// <summary>Persisted stock identity, geometry, wheel groups, and route position.</summary>
            public int forward,
                route;

            /// <summary>Bogies for this loco Record.</summary>
            public BogieRecord[] bogies;
        }

        /// <summary>Represents Ramp Record data and behavior.</summary>
        public class RampRecord
        {
            /// <summary>Stores id and track for ramp Record.</summary>
            public string id,
                track;

            /// <summary>Stores distance millimetre and length millimetre for ramp Record.</summary>
            public double distanceMm,
                lengthMm;

            /// <summary>Raised for this ramp Record.</summary>
            public bool raised;
        }

        /// <summary>Represents Scenic Record data and behavior.</summary>
        public class ScenicRecord
        {
            /// <summary>Persisted scenery identity, pose, geometry snapshot, and attachments.</summary>
            public string id,
                definitionId,
                bufferTrack,
                railTrack,
                crossingCompanion;

            /// <summary>Persisted scenery identity, pose, geometry snapshot, and attachments.</summary>
            public int bufferPort,
                signalAspect,
                railRoute,
                railForward,
                signalSide;

            /// <summary>Persisted scenery identity, pose, geometry snapshot, and attachments.</summary>
            public bool reverseFacing,
                crossingClosed,
                crossingOwnsTracks;

            /// <summary>Persisted scenery identity, pose, geometry snapshot, and attachments.</summary>
            public double xMm,
                zMm,
                yawRadians,
                baseMm,
                railDistanceMm;

            /// <summary>Geometry for this scenic Record.</summary>
            public ScenicGeometryRecord geometry;
        }

        /// <summary>Represents Coupling Record data and behavior.</summary>
        public class CouplingRecord
        {
            /// <summary>Stores a and b for coupling Record.</summary>
            public string a,
                b;

            /// <summary>Stores end A and end B for coupling Record.</summary>
            public int endA,
                endB;

            /// <summary>Tension for this coupling Record.</summary>
            public bool tension;
        }

        /// <summary>Represents Bogie Record data and behavior.</summary>
        public class BogieRecord
        {
            /// <summary>Wheels for this bogie Record.</summary>
            public int wheels;

            /// <summary>Pivoting for this bogie Record.</summary>
            public bool pivoting;

            /// <summary>Stores offset millimetre and axle Spacing millimetre and wheel Radius millimetre for bogie Record.</summary>
            public double offsetMm,
                axleSpacingMm,
                wheelRadiusMm;
        }

        /// <summary>Reads running Gear.</summary>
        /// <param name="stock">Rolling stock whose complete footprint is checked.</param>
        /// <param name="records">Bogie Record[] value supplied as records.</param>
        /// <param name="version">Layout schema version.</param>
        static void ReadRunningGear(RollingStockModel stock, BogieRecord[] records, int version)
        {
            Require(records != null && records.Length > 0 && records.Length <= 16, "Invalid axle group collection.");
            stock.bogies.Clear();
            foreach (var record in records)
            {
                Require(record != null, "Invalid axle group.");
                bool pivot = version >= 12 && record.pivoting;
                double radius = version >= 12 ? record.wheelRadiusMm : 6.5;
                Require(
                    record.wheels >= 2
                        && record.wheels
                            <= (
                                version < 12 ? 4
                                : pivot ? 6
                                : 8
                            )
                        && record.wheels % 2 == 0
                        && Finite(record.offsetMm)
                        && Finite(record.axleSpacingMm)
                        && (record.wheels == 2 || record.axleSpacingMm > 0)
                        && Finite(radius)
                        && radius > 0,
                    "Invalid axle group dimensions."
                );
                stock.bogies.Add(
                    new BogieDefinition(record.wheels, record.offsetMm, record.axleSpacingMm, pivot, radius)
                );
            }
        }

        /// <summary>Updates require for layout Persistence.</summary>
        /// <param name="condition">Whether condition is enabled.</param>
        /// <param name="message">Text used as the message for this operation.</param>
        static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidDataException(message);
        }

        /// <summary>Checks whether finite is allowed by the current model state.</summary>
        /// <param name="v">Numeric v supplied to this operation.</param>
        /// <returns>True when finite holds; otherwise false.</returns>
        static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        /// <summary>Validates and restores a layout session from its versioned JSON document.</summary>
        /// <param name="json">Text used as the json for this operation.</param>
        /// <returns>Restored layout session from the versioned JSON document.</returns>
        public static LayoutSession Deserialize(string json)
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
            var d = (Document)new DataContractJsonSerializer(typeof(Document)).ReadObject(stream);
            Require(
                d != null && d.version >= 1 && d.version <= Version && d.units == "mm",
                "Unsupported layout format or units."
            );
            var room = RoomDefinition.Find(d.room);
            Require(room != null && (d.version >= 15 || room == RoomDefinition.Garage), "Unsupported room.");
            double roomYaw = d.version >= 16 ? d.roomYawRadians : 0;
            Require(RoomDefinition.QuarterTurns(roomYaw) >= 0, "Invalid room orientation.");
            Require(room.FitsBoard(d.widthMm, d.depthMm, roomYaw), "Board dimensions exceed " + room.Name + ".");
            Require(d.boardThicknessMm == 12 && d.legHeightMm == 1000, "Unsupported board construction.");
            Require(d.tracks != null && d.tracks.Length <= 5000, "Invalid track collection.");
            var session = new LayoutSession();
            session.layout.Room = room;
            session.layout.RoomYawRadians = roomYaw;
            session.layout.widthMm = d.widthMm;
            session.layout.depthMm = d.depthMm;
            if (d.version >= 6)
            {
                if (d.diagnostics != null)
                {
                    Require(
                        Finite(d.diagnostics.trackThresholdMm)
                            && d.diagnostics.trackThresholdMm >= 0
                            && Finite(d.diagnostics.edgeThresholdMm)
                            && d.diagnostics.edgeThresholdMm >= 0,
                        "Invalid planning thresholds."
                    );
                    session.layout.trackClearanceThresholdMm = d.diagnostics.trackThresholdMm;
                    session.layout.edgeClearanceThresholdMm = d.diagnostics.edgeThresholdMm;
                }
            }
            if (d.version >= 5)
                session.layout.fitting = ReadFittingSettings(d.fitting);
            var map = new Dictionary<string, TrackModel>();
            foreach (var r in d.tracks)
            {
                var spec = RailwayCatalogue.Track(r.specId) ?? RailwayCatalogue.LegacyTrack(r.specId);
                if (r.specId == FlexTrackShape.PartId)
                {
                    Require(
                        d.version >= 11
                            && r.flex != null
                            && RailwayCatalogue.Scale(r.scaleId) != null
                            && r.yMm >= -TrackFitting.GeometryToleranceMm
                            && r.yMm <= TrackElevation.MaximumSupportHeightMm
                            && !string.IsNullOrWhiteSpace(r.trackSystemId)
                            && !string.IsNullOrWhiteSpace(r.catalogueId),
                        "Invalid flex track metadata."
                    );
                    var f = r.flex;
                    var shape = FlexTrackShape.Create(
                        f.startHandleMm,
                        new MmPoint(f.exitControlXMm, f.exitControlZMm),
                        new MmPoint(f.endXMm, f.endZMm)
                    );
                    Require(shape != null && shape.PlacementError == null, "Invalid flex track shape.");
                    spec = TrackDefinition.FlexPart(shape, r.scaleId, r.trackSystemId, r.catalogueId);
                }
                else
                    Require(r.flex == null, "Catalogue track cannot contain flex geometry.");
                Require(
                    spec != null && r.scaleId == spec.scaleId && r.gaugeMm == RailwayCatalogue.Scale(r.scaleId).gaugeMm,
                    "Unknown or incompatible track definition."
                );
                Require(
                    r.straightMm == spec.straightMm
                        && r.radiusMm == spec.radiusMm
                        && r.angleDegrees == spec.angleDegrees,
                    "Authored geometry does not match catalogue."
                );
                Require(!spec.IsPoint || d.version >= 3, "Turnouts require version-three layout metadata.");
                if (d.version >= 3)
                    Require(
                        r.hand == spec.handedness
                            && r.toeLeadMm == spec.toeLeadMm
                            && r.heelOffsetMm == spec.heelOffsetMm,
                        "Authored turnout geometry differs from catalogue."
                    );
                if (d.version >= 4)
                    Require(
                        r.geometryId == spec.geometryId
                            && r.branchTailMm == spec.branchTailMm
                            && r.frogType == (spec.IsPoint ? "insulated" : "none"),
                        "Authored geometry profile or frog type differs from catalogue."
                    );
                else
                    Require(
                        !spec.IsPoint || spec.geometryId == "fitted-turnout-v1",
                        "Current turnout profiles require version-four metadata."
                    );
                Require(r.selectedRoute >= 0 && r.selectedRoute < spec.RouteCount, "Invalid selected turnout route.");
                Require(
                    !string.IsNullOrEmpty(r.id)
                        && !map.ContainsKey(r.id)
                        && Finite(r.xMm)
                        && Finite(d.version >= 9 ? r.yMm : 0)
                        && Finite(r.zMm)
                        && Finite(r.yawRadians),
                    "Invalid track identity or pose."
                );
                var t = new TrackModel(spec, new MmPoint(r.xMm, r.zMm), r.yawRadians)
                {
                    id = r.id,
                    elevationMm = d.version >= 9 ? r.yMm : 0,
                    selectedRoute = r.selectedRoute,
                };
                if (d.version >= 10 && r.grade != null)
                    Require(
                        t.CanGrade && t.TrySetGrade(r.grade.riseMm, r.grade.startGrade, r.grade.endGrade),
                        "Invalid track grade."
                    );
                if (d.version >= 10 && r.supportSleeperInterval != 0)
                {
                    Require(
                        (t.CanGrade || spec.Flex != null)
                            && (
                                r.supportSleeperInterval == TrackElevation.NormalSleeperInterval
                                || r.supportSleeperInterval == TrackElevation.ShallowSleeperInterval
                            ),
                        "Invalid support spacing."
                    );
                    t.SupportSleeperInterval = r.supportSleeperInterval;
                }
                ReadTrackFitting(t, r, d.version);
                Require(session.layout.Fits(t), "A track extends beyond the board.");
                session.layout.tracks.Add(t);
                map.Add(t.id, t);
            }
            foreach (var r in d.tracks)
            {
                var t = map[r.id];
                for (int e = 0; e < t.links.Length; e++)
                {
                    string id =
                        e == 0 ? r.link0
                        : e == 1 ? r.link1
                        : r.link2;
                    int end =
                        e == 0 ? r.end0
                        : e == 1 ? r.end1
                        : r.end2;
                    if (string.IsNullOrEmpty(id))
                    {
                        Require(end == -1, "Invalid free endpoint.");
                        continue;
                    }
                    Require(
                        map.ContainsKey(id) && id != r.id && end >= 0 && end < map[id].links.Length,
                        "Invalid endpoint reference."
                    );
                    var other = map[id];
                    Require(
                        LayoutModel.Compatible(t, other)
                            && (t.End(e).Position3D - other.End(end).Position3D).Length <= 0.01
                            && TrackVector3.Dot(t.End(e).Outward3D, other.End(end).Outward3D) < -0.99999999,
                        "Connected endpoints do not meet."
                    );
                    t.links[e] = other.End(end);
                }
            }
            foreach (var t in session.layout.tracks)
                for (int e = 0; e < t.links.Length; e++)
                {
                    if (!t.links[e].HasValue)
                        continue;
                    var other = t.links[e].Value;
                    var back = other.track.links[other.end];
                    Require(
                        back.HasValue && back.Value.track == t && back.Value.end == e,
                        "Non-reciprocal connection."
                    );
                }
            Require(TrackFitting.Validate(session.layout, out string fittingError), fittingError);
            foreach (var r in d.controllers ?? Array.Empty<ControllerRecord>())
            {
                Require(
                    Finite(r.xMm)
                        && Finite(r.zMm)
                        && Math.Abs(r.xMm) + 70 <= d.widthMm / 2
                        && Math.Abs(r.zMm) + 50 <= d.depthMm / 2
                        && Finite(r.throttle)
                        && r.throttle >= 0
                        && r.throttle <= 1
                        && Math.Abs(r.direction) <= 1
                        && Math.Abs(r.polarity) == 1,
                    "Invalid controller."
                );
                Require(string.IsNullOrEmpty(r.feeder) || map.ContainsKey(r.feeder), "Missing feeder track.");
                session.controllers.Add(
                    new ControllerModel
                    {
                        id = r.id,
                        position = new MmPoint(r.xMm, r.zMm),
                        feeder = string.IsNullOrEmpty(r.feeder) ? null : map[r.feeder],
                        feederPolarity = r.polarity,
                        direction = (TravelDirection)r.direction,
                        throttle = r.throttle,
                    }
                );
            }
            foreach (var r in d.locomotives ?? Array.Empty<LocoRecord>())
            {
                Require(
                    map.ContainsKey(r.track)
                        && r.route >= 0
                        && r.route < map[r.track].spec.RouteCount
                        && Finite(r.distanceMm)
                        && r.distanceMm >= 0
                        && r.distanceMm <= map[r.track].RouteLength(r.route)
                        && Math.Abs(r.forward) == 1,
                    "Invalid locomotive cursor."
                );
                Require(Finite(r.speedMmPerSecond), "Invalid locomotive speed.");
                string kind = d.version < 12 ? "locomotive" : r.kind;
                Require(RollingStockCatalogue.Find(kind)?.Powered == true, "Unknown locomotive definition.");
                var loco = new LocomotiveModel(kind)
                {
                    id = r.id,
                    scaleId = r.scaleId,
                    placed = true,
                    speedMmPerSecond = r.speedMmPerSecond,
                    cursor = new TrackCursor(map[r.track], r.distanceMm, r.forward, r.route),
                };
                ReadRunningGear(loco, r.bogies, d.version);
                Require(loco.CanOccupy(loco.cursor, loco.axles), "Locomotive wheelsets do not fit on connected rails.");
                session.locomotives.Add(loco);
            }
            foreach (var r in d.wagons ?? Array.Empty<LocoRecord>())
            {
                Require(
                    d.version < 12
                        ? r.kind == "open-wagon" || r.kind == "goods-van"
                        : RollingStockCatalogue.Find(r.kind)?.Powered == false,
                    "Unknown unpowered stock definition."
                );
                Require(
                    map.ContainsKey(r.track)
                        && r.route >= 0
                        && r.route < map[r.track].spec.RouteCount
                        && Finite(r.distanceMm)
                        && r.distanceMm >= 0
                        && r.distanceMm <= map[r.track].RouteLength(r.route)
                        && Math.Abs(r.forward) == 1,
                    "Invalid wagon cursor."
                );
                Require(Finite(r.speedMmPerSecond), "Invalid wagon speed.");
                var wagon = new WagonModel(r.kind)
                {
                    id = r.id,
                    scaleId = r.scaleId,
                    placed = true,
                    speedMmPerSecond = r.speedMmPerSecond,
                    cursor = new TrackCursor(map[r.track], r.distanceMm, r.forward, r.route),
                };
                ReadRunningGear(wagon, r.bogies, d.version);
                Require(wagon.CanOccupy(wagon.cursor, wagon.axles), "Wagon wheelsets do not fit on rails.");
                session.wagons.Add(wagon);
            }
            var ids = new HashSet<string>(map.Keys);
            foreach (var id in session.controllers.Select(c => c.id).Concat(session.Stock.Select(s => s.id)))
                Require(!string.IsNullOrEmpty(id) && ids.Add(id), "Duplicate or empty object identity.");
            foreach (var r in d.ramps ?? Array.Empty<RampRecord>())
            {
                Require(
                    !string.IsNullOrEmpty(r.id)
                        && ids.Add(r.id)
                        && map.ContainsKey(r.track)
                        && Finite(r.distanceMm)
                        && Finite(r.lengthMm)
                        && r.lengthMm >= 10
                        && r.lengthMm <= 200,
                    "Invalid uncoupling ramp."
                );
                var ramp = new UncouplingRampModel
                {
                    id = r.id,
                    cursor = new TrackCursor(map[r.track], r.distanceMm, 1),
                    lengthMm = r.lengthMm,
                    raised = r.raised,
                };
                Require(ramp.Fits(ramp.cursor), "Uncoupling ramp requires a sufficiently long straight.");
                session.ramps.Add(ramp);
            }
            foreach (var r in d.scenics ?? Array.Empty<ScenicRecord>())
            {
                var definition = ReadScenicGeometry(r, d.version);
                Require(
                    !string.IsNullOrEmpty(r.id) && ids.Add(r.id) && definition != null,
                    "Unknown scenic object or duplicate identity."
                );
                var scenic = new ScenicModel(r.definitionId, new MmPoint(r.xMm, r.zMm), r.yawRadians)
                {
                    id = r.id,
                    geometry = definition,
                    baseMm = r.baseMm,
                };
                if (scenic.IsSignal)
                {
                    Require(r.signalAspect >= 0 && r.signalAspect < scenic.AspectCount, "Invalid signal aspect.");
                    scenic.SignalAspect = r.signalAspect;
                }
                if (d.version >= 14 && r.railTrack != null)
                {
                    Require(
                        (scenic.IsBufferStop || scenic.IsSignal || scenic.IsCrossing) && map.ContainsKey(r.railTrack),
                        "Invalid scenic track reference."
                    );
                    var track = map[r.railTrack];
                    Require(
                        r.railRoute >= 0
                            && r.railRoute < track.spec.RouteCount
                            && Finite(r.railDistanceMm)
                            && r.railDistanceMm >= 0
                            && r.railDistanceMm <= track.RouteLength(r.railRoute)
                            && (r.railForward == 1 || r.railForward == -1)
                            && (r.signalSide == 1 || r.signalSide == -1),
                        "Invalid scenic track mount."
                    );
                    scenic.RailMount = new TrackCursor(track, r.railDistanceMm, r.railForward, r.railRoute);
                    scenic.SignalSide = r.signalSide;
                    scenic.ReverseFacing = r.reverseFacing;
                }
                else if (scenic.IsBufferStop)
                {
                    Require(
                        d.version == 13 && r.bufferTrack != null && map.ContainsKey(r.bufferTrack),
                        "A buffer stop needs a track mount."
                    );
                    var track = map[r.bufferTrack];
                    Require(r.bufferPort >= 0 && r.bufferPort < track.links.Length, "Invalid legacy buffer port.");
                    int route = r.bufferPort == 2 ? 1 : 0;
                    scenic.RailMount = new TrackCursor(
                        track,
                        r.bufferPort == 0 ? 0 : track.RouteLength(route),
                        r.bufferPort == 0 ? -1 : 1,
                        route
                    );
                }
                if (scenic.IsCrossing)
                {
                    if (definition.crossingTracks == 2)
                    {
                        Require(
                            r.crossingCompanion != null && map.ContainsKey(r.crossingCompanion),
                            "Invalid second crossing track."
                        );
                        scenic.CrossingCompanion = map[r.crossingCompanion];
                    }
                    scenic.CrossingClosed = r.crossingClosed;
                    scenic.CrossingOwnsTracks = d.version >= 18 && r.crossingOwnsTracks;
                    string crossingError = LevelCrossing.MountFailure(scenic, session.layout);
                    Require(crossingError == null, crossingError);
                    if (scenic.CrossingOwnsTracks)
                        Require(
                            !LevelCrossing.OwnsRail(session, scenic.RailMount.Value.track)
                                && (
                                    scenic.CrossingCompanion == null
                                    || !LevelCrossing.OwnsRail(session, scenic.CrossingCompanion)
                                ),
                            "A rail cannot belong to two crossing bases."
                        );
                }
                Require(
                    Finite(scenic.baseMm)
                        && scenic.baseMm >= (scenic.RailMount.HasValue ? -TrackFitting.GeometryToleranceMm : 0)
                        && scenic.baseMm <= 3000
                        && ScenicSnapService.FitsBoard(scenic, session.layout),
                    "A scenic object extends beyond the board or has an invalid pose."
                );
                session.scenics.Add(scenic);
            }
            var stockMap = session.Stock.ToDictionary(s => s.id);
            foreach (var r in d.couplings ?? Array.Empty<CouplingRecord>())
            {
                Require(
                    stockMap.ContainsKey(r.a)
                        && stockMap.ContainsKey(r.b)
                        && r.a != r.b
                        && (r.endA == 0 || r.endA == 1)
                        && (r.endB == 0 || r.endB == 1),
                    "Invalid coupling reference."
                );
                var a = stockMap[r.a];
                var b = stockMap[r.b];
                Require(
                    CouplingSystem.Free(session, a, r.endA)
                        && CouplingSystem.Free(session, b, r.endB)
                        && CouplingSystem.Touching(a, r.endA, b, r.endB)
                        && !CouplingSystem.Component(a, session.couplings).Contains(b),
                    "Invalid or cyclic tension-lock coupling."
                );
                session.couplings.Add(new CouplerLink(a, r.endA, b, r.endB) { tension = r.tension });
            }
            ReadMeasurements(d, session);
            if (d.version >= VersionWithLandscape)
                ReadLandscapes(d.landscapes, session, ids, d.version);
            return session;
        }

        /// <summary>Returns construction CSV from layout Persistence.</summary>
        /// <param name="layout">Layout model to use.</param>
        /// <returns>The complete CSV document, including its header.</returns>
        public static string ConstructionCsv(LayoutModel layout)
        {
            var b = new StringBuilder(
                "id,spec,scale,gauge_mm,length_mm,radius_mm,angle_deg,origin_x_mm,origin_y_mm,"
                    + "origin_z_mm,yaw_rad,end0_x_mm,end0_y_mm,end0_z_mm,end1_x_mm,end1_y_mm,"
                    + "end1_z_mm,link0,link0_end,link1,link1_end,type,hand,selected_route,toe_lead_mm,"
                    + "heel_offset_mm,branch_curve_radius_mm,branch_length_mm,end2_x_mm,end2_y_mm,"
                    + "end2_z_mm,link2,link2_end,frog_type,geometry_id,branch_tail_mm,"
                    + "joint0_adjustment_mm,joint1_adjustment_mm,joint2_adjustment_mm,"
                    + "fitted_route0_length_mm,fitted_route1_length_mm,fitting_profile,"
                    + "joint_limit_mm,circuit_limit_mm,flex_start_handle_mm,flex_exit_control_x_mm,"
                    + "flex_exit_control_z_mm,flex_end_x_mm,flex_end_z_mm,flex_minimum_radius_mm\n"
            );
            foreach (var t in layout.tracks)
            {
                var a = t.End(0).Position3D;
                var z = t.End(1).Position3D;
                b.AppendJoin(
                    ",",
                    t.id,
                    t.spec.id,
                    t.spec.scaleId,
                    N(RailwayCatalogue.Scale(t.spec.scaleId).gaugeMm),
                    N(t.spec.LengthMm),
                    N(t.spec.radiusMm),
                    N(t.spec.angleDegrees),
                    N(t.origin.x),
                    N(t.elevationMm),
                    N(t.origin.z),
                    N(t.yawRadians),
                    N(a.xMm),
                    N(a.yMm),
                    N(a.zMm),
                    N(z.xMm),
                    N(z.yMm),
                    N(z.zMm),
                    t.links[0]?.track.id ?? "",
                    t.links[0]?.end.ToString() ?? "",
                    t.links[1]?.track.id ?? "",
                    t.links[1]?.end.ToString() ?? "",
                    t.spec.Category,
                    t.spec.handedness,
                    t.selectedRoute,
                    N(t.spec.toeLeadMm),
                    N(t.spec.heelOffsetMm),
                    t.spec.IsPoint ? N(t.spec.BranchRadiusMm) : "",
                    t.spec.IsPoint ? N(t.spec.RouteLength(1)) : "",
                    t.spec.IsPoint ? N(t.End(2).Position3D.xMm) : "",
                    t.spec.IsPoint ? N(t.End(2).Position3D.yMm) : "",
                    t.spec.IsPoint ? N(t.End(2).Position3D.zMm) : "",
                    t.spec.IsPoint ? t.links[2]?.track.id ?? "" : "",
                    t.spec.IsPoint ? t.links[2]?.end.ToString() ?? "" : "",
                    t.spec.IsPoint ? "insulated" : "none",
                    t.spec.geometryId,
                    N(t.spec.branchTailMm),
                    N(t.jointAdjustmentsMm[0]),
                    N(t.jointAdjustmentsMm[1]),
                    t.spec.IsPoint ? N(t.jointAdjustmentsMm[2]) : "",
                    N(t.RouteLength(0)),
                    t.spec.IsPoint ? N(t.RouteLength(1)) : "",
                    ("\"" + layout.fitting.Resolve(t).id.Replace("\"", "\"\"") + "\""),
                    N(layout.fitting.Resolve(t).longitudinalAdjustmentPerJointMm),
                    N(layout.fitting.Resolve(t).maximumCircuitAdjustmentMm)
                );
                if (t.spec.Flex is FlexTrackShape flex)
                    b.Append(',')
                        .AppendJoin(
                            ",",
                            N(flex.StartHandleMm),
                            N(flex.ExitControl.x),
                            N(flex.ExitControl.z),
                            N(flex.End.x),
                            N(flex.End.z),
                            double.IsFinite(flex.TightestRadiusMm) ? N(flex.TightestRadiusMm) : ""
                        );
                else
                    b.Append(",,,,,,");
                b.Append('\n');
            }
            return b.ToString();
        }

        /// <summary>Saves atomic.</summary>
        /// <param name="path">Text used as the path for this operation.</param>
        /// <param name="text">Text used as the text for this operation.</param>
        public static void SaveAtomic(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            if (File.Exists(path))
                File.Replace(temp, path, null);
            else
                File.Move(temp, path);
        }
    }
}
