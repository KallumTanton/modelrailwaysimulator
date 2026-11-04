using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ModelRailway
{
    // Authoritative coordinates are DOUBLE MILLIMETRES. Unity vectors are presentation only.
    [Serializable]
    public struct MmPoint
    {
        public double x, z;
        public MmPoint(double x, double z) { this.x = x; this.z = z; }
        public static MmPoint operator +(MmPoint a, MmPoint b) => new MmPoint(a.x + b.x, a.z + b.z);
        public static MmPoint operator -(MmPoint a, MmPoint b) => new MmPoint(a.x - b.x, a.z - b.z);
        public static MmPoint operator *(MmPoint a, double b) => new MmPoint(a.x * b, a.z * b);
        public double Length => Math.Sqrt(x * x + z * z);
        public MmPoint Rotate(double a) => new MmPoint(x * Math.Cos(a) + z * Math.Sin(a), -x * Math.Sin(a) + z * Math.Cos(a));
        public static double Dot(MmPoint a, MmPoint b) => a.x * b.x + a.z * b.z;
        public Vector3 Render(double yMetres) => new Vector3((float)(x / 1000.0), (float)yMetres, (float)(z / 1000.0));
        public override string ToString() => x.ToString("R", CultureInfo.InvariantCulture) + ", " + z.ToString("R", CultureInfo.InvariantCulture) + " mm";
    }

    [Serializable]
    public sealed class ScaleDefinition
    {
        public string id, displayName;
        public double ratio, gaugeMm;
        public ScaleDefinition(string id, string name, double ratio, double gaugeMm)
        { this.id = id; displayName = name; this.ratio = ratio; this.gaugeMm = gaugeMm; }
    }

    public interface ITrackGeometry
    {
        double LengthMm { get; }
        MmPoint Point(double distanceMm);
        MmPoint Tangent(double distanceMm);
    }

    [Serializable]
    public sealed class TrackDefinition : ITrackGeometry
    {
        public string id, label, scaleId;
        public double straightMm, radiusMm, angleDegrees;
        public bool IsCurve => radiusMm > 0;
        public double LengthMm => IsCurve ? radiusMm * angleDegrees * Math.PI / 180.0 : straightMm;
        public TrackDefinition(string id, string label, double straightMm, double radiusMm = 0, double angleDegrees = 0, string scaleId = "oo")
        { this.id = id; this.label = label; this.straightMm = straightMm; this.radiusMm = radiusMm; this.angleDegrees = angleDegrees; this.scaleId = scaleId; }
        public MmPoint Point(double s)
        {
            if (!IsCurve) return new MmPoint(0, s);
            double a = s / radiusMm;
            return new MmPoint(radiusMm * (1 - Math.Cos(a)), radiusMm * Math.Sin(a));
        }
        public MmPoint Tangent(double s) => IsCurve ? new MmPoint(Math.Sin(s / radiusMm), Math.Cos(s / radiusMm)) : new MmPoint(0, 1);
        public string Dimensions => IsCurve ? $"R{radiusMm:0.###} mm / {angleDegrees:0.###}°" : $"{straightMm:0.###} mm";
    }

    public static class RailwayCatalogue
    {
        public static readonly ScaleDefinition OO = new ScaleDefinition("oo", "OO", 76.2, 16.5);
        public static readonly List<ScaleDefinition> Scales = new List<ScaleDefinition> { OO };
        public static readonly List<TrackDefinition> Tracks = new List<TrackDefinition>
        {
            new TrackDefinition("s168", "Straight", 168),
            new TrackDefinition("s335", "Double straight", 335),
            new TrackDefinition("r1-22", "Radius 1 curve", 0, 371, 22.5),
            new TrackDefinition("r1-45", "Radius 1 double curve", 0, 371, 45),
            new TrackDefinition("r2-22", "Radius 2 curve", 0, 438, 22.5),
            new TrackDefinition("r2-45", "Radius 2 double curve", 0, 438, 45),
            new TrackDefinition("r3-22", "Radius 3 curve", 0, 505, 22.5),
            new TrackDefinition("r3-45", "Radius 3 double curve", 0, 505, 45)
        };
        public static TrackDefinition Track(string id) => Tracks.Find(t => t.id == id);
        public static ScaleDefinition Scale(string id) => Scales.Find(s => s.id == id);
    }

    public readonly struct TrackEnd
    {
        public readonly TrackModel track;
        public readonly int end;
        public TrackEnd(TrackModel track, int end) { this.track = track; this.end = end; }
        public MmPoint Position => track.Point(end == 0 ? 0 : track.spec.LengthMm);
        public MmPoint Outward => track.Tangent(end == 0 ? 0 : track.spec.LengthMm) * (end == 0 ? -1 : 1);
    }

    public sealed class TrackModel
    {
        public string id = Guid.NewGuid().ToString("N");
        public TrackDefinition spec;
        public MmPoint origin;
        public double yawRadians;
        public readonly TrackEnd?[] links = new TrackEnd?[2];
        public double drive; // normalized signed rail voltage relative to increasing spline distance
        public bool fault, loaded;
        public TrackModel(TrackDefinition spec, MmPoint origin, double yawRadians = 0)
        { this.spec = spec; this.origin = origin; this.yawRadians = yawRadians; }
        public MmPoint Point(double s) => origin + spec.Point(s).Rotate(yawRadians);
        public MmPoint Tangent(double s) => spec.Tangent(s).Rotate(yawRadians);
        public TrackEnd End(int end) => new TrackEnd(this, end);
    }

    public sealed class LayoutModel
    {
        public double widthMm = 1800, depthMm = 1200;
        public const double BoardThicknessMm = 12, LegHeightMm = 1000;
        public readonly List<TrackModel> tracks = new List<TrackModel>();
        public bool Fits(TrackModel t, double marginMm = 16)
        {
            int n = Math.Max(1, (int)Math.Ceiling(t.spec.LengthMm / 5));
            for (int i = 0; i <= n; i++)
            {
                MmPoint p = t.Point(t.spec.LengthMm * i / n);
                if (Math.Abs(p.x) + marginMm > widthMm / 2 || Math.Abs(p.z) + marginMm > depthMm / 2) return false;
            }
            return true;
        }
        public void Disconnect(TrackModel t)
        {
            for (int i = 0; i < 2; i++)
            {
                if (t.links[i].HasValue) { TrackEnd e = t.links[i].Value; e.track.links[e.end] = null; }
                t.links[i] = null;
            }
        }
        public static bool Compatible(TrackModel a, TrackModel b)
        {
            var sa = RailwayCatalogue.Scale(a.spec.scaleId); var sb = RailwayCatalogue.Scale(b.spec.scaleId);
            return sa != null && sb != null && sa.id == sb.id && Math.Abs(sa.gaugeMm - sb.gaugeMm) < 1e-9;
        }
        // Preview/commit use the same double-precision pose, never a Unity Transform.
        public bool SnapPose(TrackModel moving, double captureMm = 25)
        {
            TrackEnd? source = null, target = null; double best = captureMm;
            foreach (var t in tracks)
            {
                if (t == moving || !Compatible(t, moving)) continue;
                for (int a = 0; a < 2; a++) for (int b = 0; b < 2; b++)
                {
                    if (moving.links[a].HasValue || t.links[b].HasValue) continue;
                    double d = (moving.End(a).Position - t.End(b).Position).Length;
                    if (d < best) { best = d; source = moving.End(a); target = t.End(b); }
                }
            }
            if (!source.HasValue) return false;
            TrackEnd src = source.Value, dst = target.Value;
            MmPoint localOut = moving.spec.Tangent(src.end == 0 ? 0 : moving.spec.LengthMm) * (src.end == 0 ? -1 : 1);
            MmPoint desired = dst.Outward * -1;
            moving.yawRadians = Math.Atan2(desired.x, desired.z) - Math.Atan2(localOut.x, localOut.z);
            moving.origin = dst.Position - moving.spec.Point(src.end == 0 ? 0 : moving.spec.LengthMm).Rotate(moving.yawRadians);
            return true;
        }
        // Independently inspect BOTH ends after final pose, including loop closure.
        public int ConnectTouching(TrackModel moving)
        {
            int count = 0;
            for (int a = 0; a < 2; a++)
            {
                if (moving.links[a].HasValue) continue;
                foreach (var t in tracks)
                {
                    if (moving == t || !Compatible(moving, t)) continue;
                    for (int b = 0; b < 2; b++)
                    {
                        if (moving.links[a].HasValue || t.links[b].HasValue) continue;
                        if ((moving.End(a).Position - t.End(b).Position).Length > 0.01) continue;
                        if (MmPoint.Dot(moving.End(a).Outward, t.End(b).Outward) > -0.99999999) continue;
                        moving.links[a] = t.End(b); t.links[b] = moving.End(a); count++;
                    }
                    if (moving.links[a].HasValue) break;
                }
            }
            return count;
        }
        public bool Nearest(MmPoint point, out TrackCursor cursor, double maxMm = 35)
        {
            cursor = default; double best = maxMm;
            foreach (var t in tracks)
            {
                // Bracket the closest point, then minimize analytically smooth geometry in doubles.
                int n = Math.Max(8, (int)(t.spec.LengthMm / 8)); int index = 0; double localBest = double.MaxValue;
                for (int i = 0; i <= n; i++)
                {
                    double d = (point - t.Point(t.spec.LengthMm * i / n)).Length;
                    if (d < localBest) { localBest = d; index = i; }
                }
                double lo = Math.Max(0, (index - 1) * t.spec.LengthMm / n), hi = Math.Min(t.spec.LengthMm, (index + 1) * t.spec.LengthMm / n);
                for (int i = 0; i < 40; i++)
                {
                    double a = lo + (hi - lo) / 3, b = hi - (hi - lo) / 3;
                    if ((point - t.Point(a)).Length < (point - t.Point(b)).Length) hi = b; else lo = a;
                }
                double s = (lo + hi) / 2, dist = (point - t.Point(s)).Length;
                if (dist < best) { best = dist; cursor = new TrackCursor(t, s, 1); }
            }
            return cursor.track != null;
        }
        public HashSet<TrackModel> Component(TrackModel root)
        {
            var seen = new HashSet<TrackModel>(); if (root == null) return seen;
            var queue = new Queue<TrackModel>(); queue.Enqueue(root); seen.Add(root);
            while (queue.Count > 0)
            {
                var t = queue.Dequeue();
                foreach (var link in t.links) if (link.HasValue && seen.Add(link.Value.track)) queue.Enqueue(link.Value.track);
            }
            return seen;
        }
    }

    public struct TrackCursor
    {
        public TrackModel track;
        public double distanceMm;
        public int forward;
        public TrackCursor(TrackModel track, double distanceMm, int forward) { this.track = track; this.distanceMm = distanceMm; this.forward = forward; }
        public MmPoint Position => track.Point(distanceMm);
        public MmPoint Tangent => track.Tangent(distanceMm) * forward;
        public bool Offset(double mm, out TrackCursor result)
        {
            result = this;
            double remaining = Math.Abs(mm); int travel = mm < 0 ? -1 : 1;
            for (int guard = 0; guard < 10000; guard++)
            {
                int sign = result.forward * travel;
                double available = sign > 0 ? result.track.spec.LengthMm - result.distanceMm : result.distanceMm;
                if (remaining <= available + 1e-10)
                {
                    result.distanceMm = Math.Max(0, Math.Min(result.track.spec.LengthMm, result.distanceMm + sign * remaining)); return true;
                }
                remaining -= available;
                int end = sign > 0 ? 1 : 0; var link = result.track.links[end];
                if (!link.HasValue) return false;
                TrackEnd next = link.Value;
                result.track = next.track;
                result.distanceMm = next.end == 0 ? 0 : next.track.spec.LengthMm;
                result.forward = (next.end == 0 ? 1 : -1) * travel;
            }
            throw new InvalidOperationException("Traversal exceeded safety bound; check zero-length geometry.");
        }
    }
}

