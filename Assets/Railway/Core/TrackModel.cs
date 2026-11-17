using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace ModelRailway
{
    /// <summary>Identifies one physical endpoint and exposes its world position and outward tangent.</summary>
    public readonly struct TrackEnd
    {
        /// <summary>Track piece that owns this physical endpoint.</summary>
        public readonly TrackModel track;

        /// <summary>Physical endpoint index on <see cref="track"/>.</summary>
        public readonly int end;

        /// <summary>Creates a reference to a physical endpoint on a track piece.</summary>
        /// <param name="track">Track piece that owns the endpoint.</param>
        /// <param name="end">Physical endpoint index.</param>
        public TrackEnd(TrackModel track, int end)
        {
            this.track = track;
            this.end = end;
        }

        /// <summary>Gets the endpoint position in world X/Y/Z axes.</summary>
        /// <value>Endpoint position in millimetres, including elevation and fitting adjustment.</value>
        public TrackPoint3 Position3D => track.WorldEndPoint(end);

        /// <summary>Gets the unit tangent pointing away from the track body at this endpoint.</summary>
        /// <value>World X/Y/Z outward tangent.</value>
        public TrackVector3 Outward3D
        {
            get { return track.LocalEndOutward3D(end).RotateYaw(track.yawRadians); }
        }

        /// <summary>Gets the horizontal endpoint position.</summary>
        /// <value>World X/Z position in millimetres.</value>
        public MmPoint Position => Position3D.Ground;

        /// <summary>Gets the horizontal outward unit tangent.</summary>
        /// <value>World X/Z tangent pointing away from the track body.</value>
        public MmPoint Outward => track.spec.EndOutward(end).Rotate(track.yawRadians);
    }

    /// <summary>Stores one track piece&apos;s authored pose, links, elevation, and route state.</summary>
    public sealed class TrackModel
    {
        /// <summary>Stable identifier used for persistence and endpoint references.</summary>
        public string id = Guid.NewGuid().ToString("N");

        /// <summary>Authored track definition that supplies this piece's analytic geometry and physical endpoints.</summary>
        public TrackDefinition spec;

        /// <summary>Authored start position in the layout plane, in millimetres.</summary>
        public MmPoint origin;

        /// <summary>Height of the authored route start above the board, in millimetres.</summary>
        public double elevationMm;

        /// <summary>Gets or sets the sleeper interval used for derived elevation supports.</summary>
        /// <value>The sleeper interval used for derived elevation supports.</value>
        public int SupportSleeperInterval { get; internal set; } = TrackElevation.NormalSleeperInterval;

        /// <summary>Gets or sets the optional cubic height profile for this piece.</summary>
        /// <value>The optional cubic height profile for this piece.</value>
        public TrackGradeProfile GradeProfile { get; internal set; }

        /// <summary>Gets whether this piece supports an optional grade profile.</summary>
        /// <value>True when this piece supports an optional grade profile; otherwise false.</value>
        public bool CanGrade => !spec.IsPoint && spec.geometryId == "circular-v1";

        /// <summary>Gets the authored start position in world X, Y, Z millimetres.</summary>
        /// <value>The authored start position in world X, Y, Z millimetres.</value>
        public TrackPoint3 Origin3D => new TrackPoint3(origin.x, elevationMm, origin.z);

        /// <summary>Authored rotation about the world Y axis, in radians.</summary>
        public double yawRadians;

        /// <summary>Reciprocal physical endpoint connections.</summary>
        public readonly TrackEnd?[] links;

        /// <summary>Per-end longitudinal fitting adjustments, in millimetres; each connected joint is stored at both ends.</summary>
        public readonly double[] jointAdjustmentsMm;

        /// <summary>Optional fitting limits that override the layout's scoped profiles for this piece.</summary>
        public TrackFittingProfile fittingOverride;

        /// <summary>Currently selected analytic route index.</summary>
        public int selectedRoute;

        /// <summary>Normalized signed rail voltage on the through route.</summary>
        public double drive; // normalized signed rail voltage relative to increasing spline distance

        /// <summary>Whether the through route is faulted or currently loaded by a locomotive pickup.</summary>
        public bool fault,
            loaded;

        /// <summary>Normalized signed rail voltage on the branch route.</summary>
        public double branchDrive;

        /// <summary>Whether the branch route is faulted or currently loaded by a locomotive pickup.</summary>
        public bool branchFault,
            branchLoaded;

        /// <summary>Creates a track piece with the authored route start and yaw.</summary>
        /// <param name="spec">Track definition that provides geometry and endpoint count.</param>
        /// <param name="origin">Route start position in world X/Z millimetres.</param>
        /// <param name="yawRadians">Rotation about the world Y axis, in radians.</param>
        public TrackModel(TrackDefinition spec, MmPoint origin, double yawRadians = 0)
        {
            this.spec = spec;
            this.origin = origin;
            this.yawRadians = yawRadians;
            links = new TrackEnd?[spec.EndCount];
            jointAdjustmentsMm = new double[spec.EndCount];
        }

        /// <summary>Creates a cubic grade profile when the authored route supports grading and the values are valid.</summary>
        /// <param name="riseMm">Height change from the route start to the route end, in millimetres.</param>
        /// <param name="startGrade">Signed rise-over-run ratio at the start; 0.03 represents a 3% grade.</param>
        /// <param name="endGrade">Signed rise-over-run ratio at the end; 0.03 represents a 3% grade.</param>
        /// <returns>True when a valid profile is assigned or the profile is cleared; otherwise false.</returns>
        public bool TrySetGrade(double riseMm, double startGrade, double endGrade)
        {
            if (riseMm == 0 && startGrade == 0 && endGrade == 0)
            {
                GradeProfile = null;
                return true;
            }
            if (
                !CanGrade
                || !double.IsFinite(spec.LengthMm)
                || spec.LengthMm <= 0
                || !double.IsFinite(riseMm)
                || !double.IsFinite(startGrade)
                || !double.IsFinite(endGrade)
            )
                return false;
            var profile = new TrackGradeProfile(spec.LengthMm, riseMm, startGrade, endGrade);
            if (!double.IsFinite(profile.LengthMm))
                return false;
            GradeProfile = profile;
            return true;
        }

        /// <summary>Returns the fitted developed length of the selected physical route, in millimetres.</summary>
        /// <param name="route">Analytic route index.</param>
        /// <returns>The fitted developed route length, in millimetres.</returns>
        public double RouteLength(int route)
        {
            if (GradeProfile == null)
                return spec.RouteLength(route) + (jointAdjustmentsMm[0] + jointAdjustmentsMm[spec.RouteEnd(route)]) / 2;
            return GradeProfile.LengthMm + JointExtensionLength(0) + JointExtensionLength(1);
        }

        /// <summary>Returns the half-joiner extension contributed by an endpoint, in millimetres.</summary>
        /// <param name="end">Physical endpoint index.</param>
        /// <returns>Developed distance added beyond the authored route body at this endpoint, in millimetres.</returns>
        internal double JointExtensionLength(int end) =>
            jointAdjustmentsMm[end] / 2 * TrackGradeProfile.LengthFactor(EndGrade(end));

        /// <summary>Returns the authored signed grade at a physical endpoint.</summary>
        /// <param name="end">Physical endpoint index.</param>
        /// <returns>The signed rise-over-run ratio; 0.03 represents a 3% grade.</returns>
        double EndGrade(int end) =>
            GradeProfile == null ? 0
            : end == 0 ? GradeProfile.StartGrade
            : GradeProfile.EndGrade;

        /// <summary>Returns local End Point from track Model.</summary>
        /// <param name="end">Physical endpoint index.</param>
        /// <returns>Endpoint position in the track's local X/Z plane, including half of its fitting adjustment.</returns>
        public MmPoint LocalEndPoint(int end) =>
            spec.EndPoint(end) + spec.EndOutward(end) * (jointAdjustmentsMm[end] / 2);

        /// <summary>Returns local Body Point3 from track Model.</summary>
        /// <param name="stationMm">station in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>Position on the authored route body in local X/Y/Z millimetres, before joiner extensions.</returns>
        public TrackPoint3 LocalBodyPoint3(double stationMm, int route = 0)
        {
            var point = spec.RoutePoint(stationMm, route);
            return new TrackPoint3(point.x, GradeProfile?.HeightAt(stationMm) ?? 0, point.z);
        }

        /// <summary>Returns local Body Tangent3 from track Model.</summary>
        /// <param name="stationMm">station in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>Unit tangent to the authored route body in local X/Y/Z axes.</returns>
        public TrackVector3 LocalBodyTangent3(double stationMm, int route = 0)
        {
            var tangent = spec.RouteTangent(stationMm, route);
            if (GradeProfile == null)
                return new TrackVector3(tangent.x, 0, tangent.z);
            return new TrackVector3(tangent.x, GradeProfile.GradeAt(stationMm), tangent.z).Normalized;
        }

        /// <summary>Returns the outward unit tangent at an endpoint in the local 3D frame.</summary>
        /// <param name="end">Physical endpoint index.</param>
        /// <returns>Unit tangent pointing away from the body at the physical endpoint.</returns>
        public TrackVector3 LocalEndOutward3D(int end)
        {
            var outward = spec.EndOutward(end);
            if (GradeProfile == null)
                return new TrackVector3(outward.x, 0, outward.z);
            return new TrackVector3(outward.x, EndGrade(end) * (end == 0 ? -1 : 1), outward.z).Normalized;
        }

        /// <summary>Returns an endpoint position in the track&apos;s local 3D frame.</summary>
        /// <param name="end">Physical endpoint index.</param>
        /// <returns>Physical endpoint position in local X/Y/Z millimetres, including grade and fitting adjustment.</returns>
        public TrackPoint3 LocalEndPoint3(int end)
        {
            var point = LocalEndPoint(end);
            double height = end == 0 ? 0 : GradeProfile?.RiseMm ?? 0;
            double extension = jointAdjustmentsMm[end] / 2 * EndGrade(end) * (end == 0 ? -1 : 1);
            return new TrackPoint3(point.x, height + extension, point.z);
        }

        /// <summary>Evaluates a horizontal position on the fitted route in the local frame.</summary>
        /// <param name="s">Distance from the authored route start, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>Local X/Z position in millimetres, including any endpoint joiner extensions.</returns>
        public MmPoint LocalPoint(double s, int route = 0) => LocalPoint3(s, route).Ground;

        /// <summary>Evaluates a 3D track position in the local frame, including elevation.</summary>
        /// <param name="s">Distance from the authored route start, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>Local X/Y/Z position in millimetres, including elevation and endpoint joiner extensions.</returns>
        public TrackPoint3 LocalPoint3(double s, int route = 0)
        {
            double body = s - JointExtensionLength(0),
                station = spec.RouteLength(route);
            double length = GradeProfile?.LengthMm ?? station;
            if (body < 0)
                return LocalBodyPoint3(0, route) + Extension(0, route, body);
            if (body > length)
                return LocalBodyPoint3(station, route) + Extension(station, route, body - length);
            return LocalBodyPoint3(GradeProfile?.StationAtDistance(body) ?? body, route);
        }

        /// <summary>Extends the route from a body station along its local tangent.</summary>
        /// <param name="station">Distance along the authored body at which the extension starts, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <param name="distance">Signed extension distance from the body station, in millimetres.</param>
        /// <returns>Local X/Y/Z displacement along the route tangent.</returns>
        TrackVector3 Extension(double station, int route, double distance) =>
            (GradeProfile == null ? spec.TangentAt(station, route) : LocalBodyTangent3(station, route)) * distance;

        /// <summary>Maps a developed route distance to the authored body station.</summary>
        /// <param name="distance">Developed distance from the fitted route start, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>Distance along the authored route body, clamped to its endpoints, in millimetres.</returns>
        double BodyStation(double distance, int route)
        {
            double body = distance - JointExtensionLength(0);
            return GradeProfile?.StationAtDistance(body) ?? Math.Clamp(body, 0, spec.RouteLength(route));
        }

        /// <summary>Evaluates the horizontal unit tangent on the fitted route in the local frame.</summary>
        /// <param name="s">Distance from the authored route start, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>Local X/Z unit tangent.</returns>
        public MmPoint LocalTangent(double s, int route = 0) => spec.RouteTangent(BodyStation(s, route), route);

        /// <summary>Evaluates a 3D route tangent in the local frame.</summary>
        /// <param name="s">Distance from the authored route start, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>Local X/Y/Z unit tangent, including grade.</returns>
        public TrackVector3 LocalTangent3(double s, int route = 0) => LocalBodyTangent3(BodyStation(s, route), route);

        /// <summary>Evaluates the fitted route position in world X/Z coordinates.</summary>
        /// <param name="s">Distance from the authored route start, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>World X/Z position in millimetres.</returns>
        public MmPoint Point(double s, int route = 0) => origin + LocalPoint(s, route).Rotate(yawRadians);

        /// <summary>Evaluates the horizontal unit tangent in world axes.</summary>
        /// <param name="s">Distance from the authored route start, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>World X/Z unit tangent; it does not include cursor travel direction.</returns>
        public MmPoint Tangent(double s, int route = 0) => LocalTangent(s, route).Rotate(yawRadians);

        /// <summary>Evaluates a 3D position on the selected route in world millimetres.</summary>
        /// <param name="s">Distance from the authored route start, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>The evaluated world position in X/Y/Z millimetres.</returns>
        public TrackPoint3 WorldPoint3(double s, int route = 0)
        {
            var local = LocalPoint3(s, route).RotateYaw(yawRadians);
            return new TrackPoint3(origin.x + local.xMm, elevationMm + local.yMm, origin.z + local.zMm);
        }

        /// <summary>Evaluates a 3D unit tangent on the selected route in world axes.</summary>
        /// <param name="s">Distance from the authored route start, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>The evaluated unit tangent in world axes.</returns>
        public TrackVector3 WorldTangent3(double s, int route = 0) => LocalTangent3(s, route).RotateYaw(yawRadians);

        /// <summary>Returns a physical endpoint position in world millimetres.</summary>
        /// <param name="end">Physical endpoint index.</param>
        /// <returns>World X/Y/Z position in millimetres, including elevation and fitting adjustment.</returns>
        public TrackPoint3 WorldEndPoint(int end)
        {
            var local = LocalEndPoint3(end).RotateYaw(yawRadians);
            return new TrackPoint3(origin.x + local.xMm, elevationMm + local.yMm, origin.z + local.zMm);
        }

        /// <summary>Checks whether the selected route has an unconnected physical endpoint.</summary>
        /// <param name="route">Analytic route index.</param>
        /// <returns>True when the route index is valid and, for a turnout, names its selected route.</returns>
        public bool RouteOpen(int route) =>
            route >= 0 && route < spec.RouteCount && (!spec.IsPoint || route == selectedRoute);

        /// <summary>Returns normalized signed voltage on the selected route.</summary>
        /// <param name="route">Analytic route index.</param>
        /// <returns>Normalized signed voltage on the requested route; route 1 selects the turnout branch.</returns>
        public double Drive(int route) => route == 1 ? branchDrive : drive;

        /// <summary>Returns whether the selected route is electrically faulted.</summary>
        /// <param name="route">Analytic route index.</param>
        /// <returns>True when the requested route is de-energized by an electrical conflict.</returns>
        public bool Fault(int route) => route == 1 ? branchFault : fault;

        /// <summary>Returns whether the selected route has a locomotive load.</summary>
        /// <param name="route">Analytic route index.</param>
        /// <returns>True when a locomotive pickup currently loads the requested route.</returns>
        public bool Loaded(int route) => route == 1 ? branchLoaded : loaded;

        /// <summary>Checks whether a route position lies within the insulated frog gap.</summary>
        /// <param name="s">Distance from the authored route start, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>True when the distance is within 3 mm of the selected route's insulated frog gap.</returns>
        public bool DeadFrog(double s, int route) =>
            spec.IsPoint && Math.Abs(s - jointAdjustmentsMm[0] / 2 - spec.FrogDistance(route)) <= 3;

        /// <summary>Returns route voltage unless this position lies within the insulated frog gap.</summary>
        /// <param name="s">Distance from the authored route start, in millimetres.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>Normalized signed voltage available to an axle at this route position.</returns>
        public double PickupDrive(double s, int route) => DeadFrog(s, route) ? 0 : Drive(route);

        /// <summary>Finds the analytic route and travel direction used to enter through a physical endpoint.</summary>
        /// <param name="end">Physical endpoint index.</param>
        /// <param name="route">Output analytic route index selected at the endpoint.</param>
        /// <param name="distance">Output signed distance along the analytic route, in millimetres.</param>
        /// <returns>True when the endpoint exists and its route is traversable; otherwise false.</returns>
        public bool TryEnter(int end, out int route, out double distance)
        {
            route =
                end == 0 ? selectedRoute
                : end == 2 ? 1
                : 0;
            distance = end == 0 ? 0 : RouteLength(route);
            return end >= 0 && end < links.Length && RouteOpen(route);
        }

        /// <summary>Returns a reference to one physical endpoint of this track.</summary>
        /// <param name="end">Physical endpoint index.</param>
        /// <returns>A reference to this piece and the requested physical endpoint.</returns>
        public TrackEnd End(int end) => new TrackEnd(this, end);
    }
}
