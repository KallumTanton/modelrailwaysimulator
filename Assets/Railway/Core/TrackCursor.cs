using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace ModelRailway
{
    /// <summary>Tracks a direction-aware position on one analytic track route.</summary>
    public struct TrackCursor
    {
        /// <summary>Track piece that currently contains the cursor.</summary>
        public TrackModel track;

        /// <summary>Developed distance from the start of the current analytic route, in millimetres.</summary>
        public double distanceMm;

        /// <summary>Travel direction along the route: +1 toward increasing distance or -1 toward decreasing distance.</summary>
        public int forward;

        /// <summary>Analytic route index, including the selected physical path through a turnout.</summary>
        public int route;

        /// <summary>Creates a cursor at a developed distance on one analytic track route.</summary>
        /// <param name="track">Track piece containing the cursor.</param>
        /// <param name="distanceMm">Developed distance from the route start, in millimetres.</param>
        /// <param name="forward">Travel direction: +1 toward increasing distance or -1 toward decreasing distance.</param>
        /// <param name="route">Analytic route index to follow.</param>
        public TrackCursor(TrackModel track, double distanceMm, int forward, int route = 0)
        {
            this.track = track;
            this.distanceMm = distanceMm;
            this.forward = forward;
            this.route = route;
        }

        /// <summary>Gets the developed length of the current analytic route.</summary>
        /// <value>Current route length, including any endpoint joiner extensions, in millimetres.</value>
        public double LengthMm => track.RouteLength(route);

        /// <summary>Gets the cursor position in world X/Z coordinates.</summary>
        /// <value>Horizontal world position in millimetres.</value>
        public MmPoint Position => track.Point(distanceMm, route);

        /// <summary>Gets the horizontal unit tangent in the cursor travel direction.</summary>
        /// <value>World X/Z tangent multiplied by the cursor's travel direction.</value>
        public MmPoint Tangent => track.Tangent(distanceMm, route) * forward;

        /// <summary>Gets the cursor position in world X/Y/Z coordinates.</summary>
        /// <value>World position in millimetres, including track elevation.</value>
        public TrackPoint3 Position3D => track.WorldPoint3(distanceMm, route);

        /// <summary>Gets the 3D unit tangent in the cursor travel direction.</summary>
        /// <value>World X/Y/Z tangent multiplied by the cursor's travel direction.</value>
        public TrackVector3 Tangent3D => track.WorldTangent3(distanceMm, route) * forward;

        /// <summary>Moves this cursor by a developed route distance when the full offset remains on connected track.</summary>
        /// <param name="mm">Signed developed distance to travel, in millimetres.
        /// Negative values move against the cursor direction.</param>
        /// <param name="result">Receives the resulting cursor when the full distance is connected and traversable.</param>
        /// <returns>True when the full offset stays on connected, open routes; otherwise false and
        /// <paramref name="result"/> remains at the last valid state.</returns>
        public bool Offset(double mm, out TrackCursor result)
        {
            result = this;
            if (track == null || !track.RouteOpen(route))
                return false;
            double remaining = Math.Abs(mm);
            int travel = mm < 0 ? -1 : 1;
            for (int guard = 0; guard < 10000; guard++)
            {
                int sign = result.forward * travel;
                double available = sign > 0 ? result.LengthMm - result.distanceMm : result.distanceMm;
                if (remaining <= available + 1e-10)
                {
                    result.distanceMm = Math.Max(0, Math.Min(result.LengthMm, result.distanceMm + sign * remaining));
                    return true;
                }
                remaining -= available;
                int end = sign > 0 ? result.track.spec.RouteEnd(result.route) : 0;
                var link = result.track.links[end];
                if (!link.HasValue)
                    return false;
                TrackEnd next = link.Value;
                if (!next.track.TryEnter(next.end, out int nextRoute, out double nextDistance))
                    return false;
                result.track = next.track;
                result.route = nextRoute;
                result.distanceMm = nextDistance;
                result.forward = (next.end == 0 ? 1 : -1) * travel;
            }
            throw new InvalidOperationException("Traversal exceeded safety bound; check zero-length geometry.");
        }
    }
}
