using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace ModelRailway
{
    /// <summary>Separates a model scale ratio from its physical track gauge.</summary>
    [Serializable]
    public sealed class ScaleDefinition
    {
        /// <summary>Stable scale identifier and user-facing display name.</summary>
        public string id,
            displayName;

        /// <summary>Prototype-to-model ratio and rail gauge in millimetres.</summary>
        public double ratio,
            gaugeMm;

        /// <summary>Creates a scale definition with an independent ratio and physical gauge.</summary>
        /// <param name="id">Stable identifier used by saved track definitions.</param>
        /// <param name="name">Display name shown to the user.</param>
        /// <param name="ratio">Number of prototype units represented by one model unit.</param>
        /// <param name="gaugeMm">Distance between the two rail centrelines, in millimetres.</param>
        public ScaleDefinition(string id, string name, double ratio, double gaugeMm)
        {
            this.id = id;
            displayName = name;
            this.ratio = ratio;
            this.gaugeMm = gaugeMm;
        }
    }

    /// <summary>Defines double-precision route length, point, and tangent evaluation.</summary>
    public interface ITrackPath3D
    {
        /// <summary>Gets the number of analytic paths exposed by this geometry.</summary>
        /// <value>One for ordinary track, or the number of distinct analytic routes for a multi-route piece.</value>
        int RouteCount { get; }

        /// <summary>Returns the developed length of one local analytic route.</summary>
        /// <param name="route">Analytic route index.</param>
        /// <returns>The calculated route Length, in millimetres.</returns>
        double RouteLength(int route);

        /// <summary>Evaluates a local 3D position on the selected route.</summary>
        /// <param name="distanceMm">Developed distance from the route start, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>Local X/Y/Z position in millimetres.</returns>
        TrackPoint3 PointAt(double distanceMm, int route);

        /// <summary>Evaluates the local 3D unit tangent on the selected route.</summary>
        /// <param name="distanceMm">Developed distance from the route start, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>Local X/Y/Z unit tangent.</returns>
        TrackVector3 TangentAt(double distanceMm, int route);
    }

    /// <summary>Defines a track piece&apos;s analytic routes and physical endpoints.</summary>
    [Serializable]
    public sealed class TrackDefinition : ITrackPath3D
    {
        /// <summary>Stable track and scale IDs plus the catalogue display label.</summary>
        public string id,
            label,
            scaleId;

        /// <summary>Stable track system and catalogue identifiers.</summary>
        public string trackSystemId = "standard",
            catalogueId = "standard";

        /// <summary>Authored length, curve radius, and angle, in millimetres and degrees.</summary>
        public double straightMm,
            radiusMm,
            angleDegrees;

        /// <summary>Turnout branch hand: +1 for right, -1 for left, and zero for non-turnouts.</summary>
        public int handedness;

        /// <summary>Turnout branch start lead and branch-heel lateral offset, in millimetres.</summary>
        public double toeLeadMm,
            heelOffsetMm;

        /// <summary>Stable geometry-profile identifier used to preserve saved analytic footprints.</summary>
        public string geometryId = "circular-v1";

        /// <summary>Length of the straight extension after a turnout branch arc, in millimetres.</summary>
        public double branchTailMm;

        /// <summary>Gets the optional authored flex path used by this definition.</summary>
        /// <value>Validated flex geometry, or null for catalogue-defined track.</value>
        public FlexTrackShape Flex { get; private set; }

        /// <summary>Cached route distances to the insulated frog gap for each turnout route.</summary>
        readonly double[] frogDistances = { double.NaN, double.NaN };

        /// <summary>Gets whether this definition has three physical endpoints and two analytic routes.</summary>
        /// <value>True when this definition has three physical endpoints and two analytic routes; otherwise false.</value>
        public bool IsPoint => handedness != 0;

        /// <summary>Gets whether this definition follows a curved horizontal path.</summary>
        /// <value>True when this definition follows a curved horizontal path; otherwise false.</value>
        public bool IsCurve => Flex != null || radiusMm > 0 && !IsPoint;

        /// <summary>Gets the number of sleeper intervals derived from the authored length.</summary>
        /// <value>The number of sleeper intervals derived from the authored length.</value>
        public int SleeperIntervals => Math.Max(2, (int)(LengthMm / 7));

        /// <summary>Gets the generic Straight, Curve, Point, or Flex catalogue category.</summary>
        /// <value>The generic Straight, Curve, Point, or Flex catalogue category.</value>
        public string Category =>
            Flex != null ? "Flex"
            : IsPoint ? "Point"
            : IsCurve ? "Curve"
            : "Straight";

        /// <summary>Gets the number of analytic routes.</summary>
        /// <value>The number of analytic routes.</value>
        public int RouteCount => IsPoint ? 2 : 1;

        /// <summary>Gets the number of physical endpoints.</summary>
        /// <value>The number of physical endpoints.</value>
        public int EndCount => IsPoint ? 3 : 2;

        /// <summary>Gets the authored route length, in millimetres.</summary>
        /// <value>The authored route length, in millimetres.</value>
        public double LengthMm => Flex?.LengthMm ?? (IsCurve ? radiusMm * angleDegrees * Math.PI / 180.0 : straightMm);

        /// <summary>Creates a generic straight or circular track definition.</summary>
        /// <param name="id">Stable identifier used by layouts and catalogue lookups.</param>
        /// <param name="label">Generic display label for the piece.</param>
        /// <param name="straightMm">Straight length, or the through-route length for a turnout, in millimetres.</param>
        /// <param name="radiusMm">Curve radius, in millimetres; zero selects a straight.</param>
        /// <param name="angleDegrees">Curve angle, in degrees.</param>
        /// <param name="scaleId">Stable scale identifier for the piece.</param>
        public TrackDefinition(
            string id,
            string label,
            double straightMm,
            double radiusMm = 0,
            double angleDegrees = 0,
            string scaleId = "oo"
        )
        {
            this.id = id;
            this.label = label;
            this.straightMm = straightMm;
            this.radiusMm = radiusMm;
            this.angleDegrees = angleDegrees;
            this.scaleId = scaleId;
        }

        /// <summary>Evaluates the authored horizontal route position at a distance from its start.</summary>
        /// <param name="s">Distance from the authored route start, in millimetres.</param>
        /// <returns>The authored horizontal point at the supplied route distance, in millimetres.</returns>
        public MmPoint Point(double s)
        {
            if (Flex != null)
                return Flex.Point(s);
            if (!IsCurve)
                return new MmPoint(0, s);
            double a = s / radiusMm;
            return new MmPoint(radiusMm * (1 - Math.Cos(a)), radiusMm * Math.Sin(a));
        }

        /// <summary>Evaluates the authored horizontal unit tangent at a route distance.</summary>
        /// <param name="s">Distance from the authored route start, in millimetres.</param>
        /// <returns>The horizontal unit tangent at the supplied route distance.</returns>
        public MmPoint Tangent(double s) =>
            Flex?.Tangent(s)
            ?? (IsCurve ? new MmPoint(Math.Sin(s / radiusMm), Math.Cos(s / radiusMm)) : new MmPoint(0, 1));

        // Versioned geometry keeps earlier saved footprints intact without changing catalogue parts.
        /// <summary>Gets the analytic branch radius, in millimetres.</summary>
        /// <value>The analytic branch radius, in millimetres.</value>
        public double BranchRadiusMm
        {
            get
            {
                if (geometryId != "fitted-turnout-v1")
                    return radiusMm;
                double a = angleDegrees * Math.PI / 180;
                return ((straightMm - toeLeadMm) * Math.Sin(a) - heelOffsetMm * Math.Cos(a)) / (1 - Math.Cos(a));
            }
        }

        /// <summary>Gets the branch tangent extension beyond its curve, in millimetres.</summary>
        /// <value>The branch tangent extension beyond its curve, in millimetres.</value>
        public double BranchTailMm =>
            geometryId == "fitted-turnout-v1"
                ? (heelOffsetMm - BranchRadiusMm * (1 - Math.Cos(angleDegrees * Math.PI / 180)))
                    / Math.Sin(angleDegrees * Math.PI / 180)
                : branchTailMm;

        /// <summary>Returns the authored length of the selected analytic route, in millimetres.</summary>
        /// <param name="route">Analytic route index.</param>
        /// <returns>The selected analytic route length, in millimetres.</returns>
        public double RouteLength(int route) =>
            IsPoint && route == 1 ? toeLeadMm + BranchRadiusMm * angleDegrees * Math.PI / 180 + BranchTailMm : LengthMm;

        /// <summary>Returns the physical endpoint reached by the selected analytic route.</summary>
        /// <param name="route">Analytic route index.</param>
        /// <returns>Physical endpoint reached by the route: endpoint 2 for the turnout branch, otherwise endpoint 1.</returns>
        public int RouteEnd(int route) => IsPoint && route == 1 ? 2 : 1;

        /// <summary>Returns the smallest horizontal radius on the selected route, in millimetres.</summary>
        /// <param name="route">Analytic route index.</param>
        /// <returns>The selected route&apos;s minimum radius, in millimetres.</returns>
        public double MinimumRadius(int route) =>
            Flex?.TightestRadiusMm
            ?? (
                IsPoint
                    ? route == 1
                        ? BranchRadiusMm
                        : double.PositiveInfinity
                    : IsCurve
                        ? radiusMm
                        : double.PositiveInfinity
            );

        /// <summary>Evaluates the selected analytic route position at a distance from its start.</summary>
        /// <param name="s">Distance from the selected route start, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>The selected route point in local X/Z millimetres.</returns>
        public MmPoint RoutePoint(double s, int route)
        {
            if (!IsPoint || route == 0)
                return Point(s);
            if (s <= toeLeadMm)
                return new MmPoint(0, s);
            double radius = BranchRadiusMm,
                angle = angleDegrees * Math.PI / 180,
                arc = radius * angle,
                after = s - toeLeadMm;
            if (after <= arc)
            {
                double a = after / radius;
                return new MmPoint(handedness * radius * (1 - Math.Cos(a)), toeLeadMm + radius * Math.Sin(a));
            }
            return new MmPoint(
                handedness * (radius * (1 - Math.Cos(angle)) + (after - arc) * Math.Sin(angle)),
                toeLeadMm + radius * Math.Sin(angle) + (after - arc) * Math.Cos(angle)
            );
        }

        /// <summary>Evaluates the selected route&apos;s horizontal unit tangent.</summary>
        /// <param name="s">Distance from the selected route start, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>The selected route&apos;s horizontal unit tangent.</returns>
        public MmPoint RouteTangent(double s, int route)
        {
            if (!IsPoint || route == 0)
                return Tangent(s);
            double a = Math.Clamp((s - toeLeadMm) / BranchRadiusMm, 0, angleDegrees * Math.PI / 180);
            return new MmPoint(handedness * Math.Sin(a), Math.Cos(a));
        }

        /// <summary>Evaluates a horizontal position on the selected route in the local frame.</summary>
        /// <param name="distanceMm">Developed distance from the route start, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>Local X/Y/Z position in millimetres; catalogue track has zero local elevation.</returns>
        public TrackPoint3 PointAt(double distanceMm, int route) =>
            new TrackPoint3(RoutePoint(distanceMm, route).x, 0, RoutePoint(distanceMm, route).z);

        /// <summary>Evaluates a horizontal unit tangent on the selected route in the local frame.</summary>
        /// <param name="distanceMm">Developed distance from the route start, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>Local X/Y/Z unit tangent with zero vertical component.</returns>
        public TrackVector3 TangentAt(double distanceMm, int route) =>
            new TrackVector3(RouteTangent(distanceMm, route).x, 0, RouteTangent(distanceMm, route).z);

        /// <summary>Returns the authored local position of a physical endpoint.</summary>
        /// <param name="end">Physical endpoint index.</param>
        /// <returns>Authored endpoint position in local X/Z millimetres.</returns>
        public MmPoint EndPoint(int end) =>
            end == 0 ? new MmPoint(0, 0)
            : end == 2
                ? (
                    geometryId == "fitted-turnout-v1"
                        ? new MmPoint(handedness * heelOffsetMm, straightMm)
                        : RoutePoint(RouteLength(1), 1)
                )
            : Point(LengthMm);

        /// <summary>Returns the authored local direction pointing outward from a physical endpoint.</summary>
        /// <param name="end">Physical endpoint index.</param>
        /// <returns>Horizontal unit tangent pointing away from the body at the endpoint.</returns>
        public MmPoint EndOutward(int end) =>
            end == 0 ? new MmPoint(0, -1)
            : end == 2 ? RouteTangent(RouteLength(1), 1)
            : Tangent(LengthMm);

        /// <summary>Finds the route distance at which the selected point route crosses the insulated frog gap.</summary>
        /// <param name="route">Analytic route index.</param>
        /// <returns>Distance from the route start to the insulated frog gap, in millimetres.</returns>
        public double FrogDistance(int route)
        {
            if (!double.IsNaN(frogDistances[route]))
                return frogDistances[route];
            double half = RailwayCatalogue.Scale(scaleId).gaugeMm / 2 + 0.6,
                lo = toeLeadMm,
                hi = RouteLength(1);
            for (int i = 0; i < 50; i++)
            {
                double mid = (lo + hi) / 2;
                var p = RoutePoint(mid, 1);
                var t = RouteTangent(mid, 1);
                if (Math.Abs(p.x) < half * (1 + t.z))
                    lo = mid;
                else
                    hi = mid;
            }
            double branch = (lo + hi) / 2;
            frogDistances[1] = branch;
            frogDistances[0] = RoutePoint(branch, 1).z;
            return frogDistances[route];
        }

        /// <summary>Gets a compact display string for the authored dimensions.</summary>
        /// <value>Rounded user-facing length, radius, angle, or flex-cut description.</value>
        public string Dimensions =>
            Flex != null ? $"{LengthMm:0.###} mm cut"
            : IsPoint ? $"{straightMm:0.###} mm / R{radiusMm:0.###} / {angleDegrees:0.###}° exit"
            : IsCurve ? $"R{radiusMm:0.###} mm / {angleDegrees:0.###}°"
            : $"{straightMm:0.###} mm";

        /// <summary>Creates a track definition around the supplied validated flex path.</summary>
        /// <param name="shape">Validated analytic flex path to wrap in a track definition.</param>
        /// <param name="scaleId">Stable scale identifier assigned to the path.</param>
        /// <param name="systemId">Stable track-system identifier assigned to the path.</param>
        /// <param name="catalogueId">Stable catalogue identifier assigned to the path.</param>
        /// <returns>A generic flex definition whose path geometry comes from <paramref name="shape"/>.</returns>
        internal static TrackDefinition FlexPart(
            FlexTrackShape shape,
            string scaleId,
            string systemId,
            string catalogueId
        ) =>
            new TrackDefinition(FlexTrackShape.PartId, "Flex Track", 0, scaleId: scaleId)
            {
                Flex = shape,
                geometryId = FlexTrackShape.GeometryId,
                trackSystemId = systemId,
                catalogueId = catalogueId,
            };

        /// <summary>Creates a generic turnout definition with the supplied through and branch geometry.</summary>
        /// <param name="id">Stable turnout identifier used by layouts and catalogue lookups.</param>
        /// <param name="label">Generic display label for the turnout.</param>
        /// <param name="length">Through-route length, in millimetres.</param>
        /// <param name="radius">Branch-arc radius, in millimetres.</param>
        /// <param name="angle">Branch-arc angle, in degrees.</param>
        /// <param name="hand">Branch hand: +1 for right or -1 for left.</param>
        /// <param name="tail">Straight branch extension after the arc, in millimetres.</param>
        /// <returns>A three-endpoint definition with a through route and a curved branch route.</returns>
        public static TrackDefinition Turnout(
            string id,
            string label,
            double length,
            double radius,
            double angle,
            int hand,
            double tail = 0
        )
        {
            double radians = angle * Math.PI / 180;
            return new TrackDefinition(id, label, length, radius, angle)
            {
                handedness = hand,
                branchTailMm = tail,
                heelOffsetMm = radius * (1 - Math.Cos(radians)) + tail * Math.Sin(radians),
            };
        }
    }

    /// <summary>Provides the supported track and scale definitions.</summary>
    public static class RailwayCatalogue
    {
        /// <summary>Supported OO scale definition: 1:76.2 ratio with 16.5 mm gauge.</summary>
        public static readonly ScaleDefinition OO = new ScaleDefinition("oo", "OO", 76.2, 16.5);

        /// <summary>Scale definitions available to track pieces and layout settings.</summary>
        public static readonly List<ScaleDefinition> Scales = new List<ScaleDefinition> { OO };

        /// <summary>Current generic straight, curve, and turnout track definitions.</summary>
        public static readonly List<TrackDefinition> Tracks = new List<TrackDefinition>
        {
            new TrackDefinition("s38", "Short Straight", 38),
            new TrackDefinition("s670", "Long Straight", 670),
            new TrackDefinition("r4-22", "Radius 4 Single Curve", 0, 572, 22.5),
            new TrackDefinition("r4-45", "Radius 4 Double Curve", 0, 572, 45),
            new TrackDefinition("s168", "Single Straight", 168),
            new TrackDefinition("s335", "Double Straight", 335),
            new TrackDefinition("r1-22", "Radius 1 Single Curve", 0, 371, 22.5),
            new TrackDefinition("r1-45", "Radius 1 Double Curve", 0, 371, 45),
            new TrackDefinition("r2-22", "Radius 2 Single Curve", 0, 438, 22.5),
            new TrackDefinition("r2-45", "Radius 2 Double Curve", 0, 438, 45),
            new TrackDefinition("r3-22", "Radius 3 Single Curve", 0, 505, 22.5),
            new TrackDefinition("r3-45", "Radius 3 Double Curve", 0, 505, 45),
            TrackDefinition.Turnout("p-small-v2-r", "Small RH Turnout", 168, 438, 22.5, 1),
            TrackDefinition.Turnout("p-small-v2-l", "Small LH Turnout", 168, 438, 22.5, -1),
            TrackDefinition.Turnout(
                "p-large-v2-r",
                "Large RH Turnout",
                245,
                852,
                11.25,
                1,
                (245 - 852 * Math.Sin(Math.PI / 16)) / Math.Cos(Math.PI / 16)
            ),
            TrackDefinition.Turnout(
                "p-large-v2-l",
                "Large LH Turnout",
                245,
                852,
                11.25,
                -1,
                (245 - 852 * Math.Sin(Math.PI / 16)) / Math.Cos(Math.PI / 16)
            ),
        };

        /// <summary>Finds a current generic track definition by its stable identifier.</summary>
        /// <param name="id">Stable identifier of the current generic track definition.</param>
        /// <returns>The matching definition, or null when the identifier is not in the current catalogue.</returns>
        public static TrackDefinition Track(string id) => Tracks.Find(t => t.id == id);

        // Load-only profiles: never silently reinterpret an earlier layout as a current catalogue part.
        /// <summary>Finds a load-only legacy turnout definition by its saved identifier.</summary>
        /// <param name="id">Saved identifier of a supported legacy turnout.</param>
        /// <returns>A load-only legacy definition, or null when the identifier is not a supported legacy profile.</returns>
        public static TrackDefinition LegacyTrack(string id)
        {
            double length,
                radius,
                lead;
            switch (id)
            {
                case "p-small-r":
                case "p-small-l":
                    length = 185;
                    radius = 610;
                    lead = 16.47444;
                    break;
                case "p-medium-r":
                case "p-medium-l":
                    length = 219;
                    radius = 914;
                    lead = 16.47444;
                    break;
                case "p-large-r":
                case "p-large-l":
                    length = 259;
                    radius = 1524;
                    lead = 32.8126598;
                    break;
                default:
                    return null;
            }
            return new TrackDefinition(id, "Legacy Turnout", length, radius, 12)
            {
                geometryId = "fitted-turnout-v1",
                handedness = id.EndsWith("-l", StringComparison.Ordinal) ? -1 : 1,
                toeLeadMm = lead,
                heelOffsetMm = 25.4,
            };
        }

        /// <summary>Finds a supported scale definition by its stable identifier.</summary>
        /// <param name="id">Stable identifier of the scale to find.</param>
        /// <returns>The matching scale definition, or null when the identifier is unknown.</returns>
        public static ScaleDefinition Scale(string id) => Scales.Find(s => s.id == id);
    }
}
