using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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

    // Authoritative path positions use millimetres in a right-handed layout frame: x across,
    // y elevation, z along the board. Existing planar geometry is lifted into y=0.
    [Serializable]
    public readonly struct TrackPoint3
    {
        public readonly double xMm, yMm, zMm;
        public TrackPoint3(double xMm, double yMm, double zMm) { this.xMm=xMm; this.yMm=yMm; this.zMm=zMm; }
        public MmPoint Ground => new MmPoint(xMm,zMm);
        public double Distance => Math.Sqrt(xMm*xMm+yMm*yMm+zMm*zMm);
        public TrackPoint3 RotateYaw(double radians)
        { var ground=Ground.Rotate(radians); return new TrackPoint3(ground.x,yMm,ground.z); }
        public Vector3 Render(double verticalOffsetMetres=0) => new Vector3((float)(xMm/1000),(float)(yMm/1000+verticalOffsetMetres),(float)(zMm/1000));
        public static TrackPoint3 operator +(TrackPoint3 a, TrackVector3 b)=>new TrackPoint3(a.xMm+b.x,a.yMm+b.y,a.zMm+b.z);
        public static TrackPoint3 operator -(TrackPoint3 a, TrackVector3 b)=>new TrackPoint3(a.xMm-b.x,a.yMm-b.y,a.zMm-b.z);
        public static TrackVector3 operator -(TrackPoint3 a, TrackPoint3 b)=>new TrackVector3(a.xMm-b.xMm,a.yMm-b.yMm,a.zMm-b.zMm);
        public override string ToString()=>xMm.ToString("R",CultureInfo.InvariantCulture)+", "+yMm.ToString("R",CultureInfo.InvariantCulture)+", "+zMm.ToString("R",CultureInfo.InvariantCulture)+" mm";
    }

    [Serializable]
    public readonly struct TrackVector3
    {
        public readonly double x, y, z;
        public TrackVector3(double x, double y, double z) { this.x=x; this.y=y; this.z=z; }
        public double Length=>Math.Sqrt(x*x+y*y+z*z);
        public TrackVector3 Normalized { get { double n=Length; return n>0?this*(1/n):default; } }
        public TrackVector3 RotateYaw(double radians)
        { var ground=new MmPoint(x,z).Rotate(radians); return new TrackVector3(ground.x,y,ground.z); }
        public Vector3 Render() { var n=Normalized; return new Vector3((float)n.x,(float)n.y,(float)n.z); }
        public static TrackVector3 operator +(TrackVector3 a,TrackVector3 b)=>new TrackVector3(a.x+b.x,a.y+b.y,a.z+b.z);
        public static TrackVector3 operator -(TrackVector3 a,TrackVector3 b)=>new TrackVector3(a.x-b.x,a.y-b.y,a.z-b.z);
        public static TrackVector3 operator *(TrackVector3 a,double scale)=>new TrackVector3(a.x*scale,a.y*scale,a.z*scale);
        public static TrackVector3 operator /(TrackVector3 a,double scale)=>new TrackVector3(a.x/scale,a.y/scale,a.z/scale);
        public static double Dot(TrackVector3 a,TrackVector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
    }

    [Serializable]
    public sealed class ScaleDefinition
    {
        public string id, displayName;
        public double ratio, gaugeMm;
        public ScaleDefinition(string id, string name, double ratio, double gaugeMm)
        { this.id = id; displayName = name; this.ratio = ratio; this.gaugeMm = gaugeMm; }
    }

    public interface ITrackPath3D
    {
        int RouteCount { get; }
        double RouteLength(int route);
        TrackPoint3 PointAt(double distanceMm,int route);
        TrackVector3 TangentAt(double distanceMm,int route);
    }

    [Serializable]
    public sealed class TrackDefinition : ITrackPath3D
    {
        public string id, label, scaleId;
        public string trackSystemId = "standard", catalogueId = "standard";
        public double straightMm, radiusMm, angleDegrees;
        public int handedness;
        public double toeLeadMm, heelOffsetMm;
        public string geometryId = "circular-v1";
        public double branchTailMm;
        public FlexTrackShape Flex { get; private set; }
        readonly double[] frogDistances={double.NaN,double.NaN};
        public bool IsPoint => handedness != 0;
        public bool IsCurve => Flex != null || radiusMm > 0 && !IsPoint;
        public int SleeperIntervals => Math.Max(2, (int)(LengthMm / 7));
        public string Category => Flex != null ? "Flex" : IsPoint ? "Point" : IsCurve ? "Curve" : "Straight";
        public int RouteCount => IsPoint ? 2 : 1;
        public int EndCount => IsPoint ? 3 : 2;
        public double LengthMm => Flex?.LengthMm ?? (IsCurve ? radiusMm * angleDegrees * Math.PI / 180.0 : straightMm);
        public TrackDefinition(string id, string label, double straightMm, double radiusMm = 0, double angleDegrees = 0, string scaleId = "oo")
        { this.id = id; this.label = label; this.straightMm = straightMm; this.radiusMm = radiusMm; this.angleDegrees = angleDegrees; this.scaleId = scaleId; }
        public MmPoint Point(double s)
        {
            if (Flex != null) return Flex.Point(s);
            if (!IsCurve) return new MmPoint(0, s);
            double a = s / radiusMm;
            return new MmPoint(radiusMm * (1 - Math.Cos(a)), radiusMm * Math.Sin(a));
        }
        public MmPoint Tangent(double s) => Flex?.Tangent(s) ?? (IsCurve
            ? new MmPoint(Math.Sin(s / radiusMm), Math.Cos(s / radiusMm)) : new MmPoint(0, 1));
        // Versioned geometry keeps earlier saved footprints intact without changing catalogue parts.
        public double BranchRadiusMm
        {
            get { if(geometryId!="fitted-turnout-v1")return radiusMm;double a=angleDegrees*Math.PI/180;return ((straightMm-toeLeadMm)*Math.Sin(a)-heelOffsetMm*Math.Cos(a))/(1-Math.Cos(a)); }
        }
        public double BranchTailMm => geometryId=="fitted-turnout-v1" ? (heelOffsetMm-BranchRadiusMm*(1-Math.Cos(angleDegrees*Math.PI/180)))/Math.Sin(angleDegrees*Math.PI/180) : branchTailMm;
        public double RouteLength(int route) => IsPoint&&route==1 ? toeLeadMm+BranchRadiusMm*angleDegrees*Math.PI/180+BranchTailMm : LengthMm;
        public int RouteEnd(int route) => IsPoint&&route==1 ? 2 : 1;
        public double MinimumRadius(int route) => Flex?.TightestRadiusMm ??
            (IsPoint ? route == 1 ? BranchRadiusMm : double.PositiveInfinity :
                IsCurve ? radiusMm : double.PositiveInfinity);
        public MmPoint RoutePoint(double s,int route)
        {
            if(!IsPoint||route==0)return Point(s);
            if(s<=toeLeadMm)return new MmPoint(0,s);
            double radius=BranchRadiusMm,angle=angleDegrees*Math.PI/180,arc=radius*angle,after=s-toeLeadMm;
            if(after<=arc){double a=after/radius;return new MmPoint(handedness*radius*(1-Math.Cos(a)),toeLeadMm+radius*Math.Sin(a));}
            return new MmPoint(handedness*(radius*(1-Math.Cos(angle))+(after-arc)*Math.Sin(angle)),toeLeadMm+radius*Math.Sin(angle)+(after-arc)*Math.Cos(angle));
        }
        public MmPoint RouteTangent(double s,int route)
        {
            if(!IsPoint||route==0)return Tangent(s);
            double a=Math.Clamp((s-toeLeadMm)/BranchRadiusMm,0,angleDegrees*Math.PI/180);return new MmPoint(handedness*Math.Sin(a),Math.Cos(a));
        }
        public TrackPoint3 PointAt(double distanceMm,int route)=>new TrackPoint3(RoutePoint(distanceMm,route).x,0,RoutePoint(distanceMm,route).z);
        public TrackVector3 TangentAt(double distanceMm,int route)=>new TrackVector3(RouteTangent(distanceMm,route).x,0,RouteTangent(distanceMm,route).z);
        public MmPoint EndPoint(int end) => end==0?new MmPoint(0,0):end==2?(geometryId=="fitted-turnout-v1"?new MmPoint(handedness*heelOffsetMm,straightMm):RoutePoint(RouteLength(1),1)):Point(LengthMm);
        public MmPoint EndOutward(int end) => end==0?new MmPoint(0,-1):end==2?RouteTangent(RouteLength(1),1):Tangent(LengthMm);
        public double FrogDistance(int route)
        {
            if(!double.IsNaN(frogDistances[route]))return frogDistances[route];
            double half=RailwayCatalogue.Scale(scaleId).gaugeMm/2+0.6,lo=toeLeadMm,hi=RouteLength(1);
            for(int i=0;i<50;i++){double mid=(lo+hi)/2;var p=RoutePoint(mid,1);var t=RouteTangent(mid,1);if(Math.Abs(p.x)<half*(1+t.z))lo=mid;else hi=mid;}
            double branch=(lo+hi)/2;frogDistances[1]=branch;frogDistances[0]=RoutePoint(branch,1).z;return frogDistances[route];
        }
        public string Dimensions => Flex != null ? $"{LengthMm:0.###} mm cut" : IsPoint ? $"{straightMm:0.###} mm / R{radiusMm:0.###} / {angleDegrees:0.###}° exit" : IsCurve ? $"R{radiusMm:0.###} mm / {angleDegrees:0.###}°" : $"{straightMm:0.###} mm";
        internal static TrackDefinition FlexPart(FlexTrackShape shape, string scaleId, string systemId, string catalogueId)
            => new TrackDefinition(FlexTrackShape.PartId, "Flex Track", 0, scaleId: scaleId)
            { Flex = shape, geometryId = FlexTrackShape.GeometryId, trackSystemId = systemId, catalogueId = catalogueId };
        public static TrackDefinition Turnout(string id,string label,double length,double radius,double angle,int hand,double tail=0)
        {
            double radians=angle*Math.PI/180;
            return new TrackDefinition(id,label,length,radius,angle){handedness=hand,branchTailMm=tail,heelOffsetMm=radius*(1-Math.Cos(radians))+tail*Math.Sin(radians)};
        }
    }

    public static class RailwayCatalogue
    {
        public static readonly ScaleDefinition OO = new ScaleDefinition("oo", "OO", 76.2, 16.5);
        public static readonly List<ScaleDefinition> Scales = new List<ScaleDefinition> { OO };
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
            TrackDefinition.Turnout("p-small-v2-r","Small RH Turnout",168,438,22.5,1),
            TrackDefinition.Turnout("p-small-v2-l","Small LH Turnout",168,438,22.5,-1),
            TrackDefinition.Turnout("p-large-v2-r","Large RH Turnout",245,852,11.25,1,(245-852*Math.Sin(Math.PI/16))/Math.Cos(Math.PI/16)),
            TrackDefinition.Turnout("p-large-v2-l","Large LH Turnout",245,852,11.25,-1,(245-852*Math.Sin(Math.PI/16))/Math.Cos(Math.PI/16))
        };
        public static TrackDefinition Track(string id) => Tracks.Find(t => t.id == id);
        // Load-only profiles: never silently reinterpret an earlier layout as a current catalogue part.
        public static TrackDefinition LegacyTrack(string id)
        {
            double length,radius,lead;
            switch(id)
            {
                case "p-small-r":case "p-small-l":length=185;radius=610;lead=16.47444;break;
                case "p-medium-r":case "p-medium-l":length=219;radius=914;lead=16.47444;break;
                case "p-large-r":case "p-large-l":length=259;radius=1524;lead=32.8126598;break;
                default:return null;
            }
            return new TrackDefinition(id,"Legacy Turnout",length,radius,12){geometryId="fitted-turnout-v1",handedness=id.EndsWith("-l",StringComparison.Ordinal)?-1:1,toeLeadMm=lead,heelOffsetMm=25.4};
        }
        public static ScaleDefinition Scale(string id) => Scales.Find(s => s.id == id);
    }

    public readonly struct TrackEnd
    {
        public readonly TrackModel track;
        public readonly int end;
        public TrackEnd(TrackModel track, int end) { this.track = track; this.end = end; }
        public TrackPoint3 Position3D => track.WorldEndPoint(end);
        public TrackVector3 Outward3D
        {
            get
            {
                return track.LocalEndOutward3D(end).RotateYaw(track.yawRadians);
            }
        }
        public MmPoint Position => Position3D.Ground;
        public MmPoint Outward => track.spec.EndOutward(end).Rotate(track.yawRadians);
    }

    public sealed class TrackModel
    {
        public string id = Guid.NewGuid().ToString("N");
        public TrackDefinition spec;
        public MmPoint origin;
        public double elevationMm;
        public int SupportSleeperInterval { get; internal set; } = TrackElevation.NormalSleeperInterval;
        public TrackGradeProfile GradeProfile { get; internal set; }
        public bool CanGrade => !spec.IsPoint && spec.geometryId == "circular-v1";
        public TrackPoint3 Origin3D=>new TrackPoint3(origin.x,elevationMm,origin.z);
        public double yawRadians;
        public readonly TrackEnd?[] links;
        public readonly double[] jointAdjustmentsMm;
        public TrackFittingProfile fittingOverride;
        public int selectedRoute;
        public double drive; // normalized signed rail voltage relative to increasing spline distance
        public bool fault, loaded;
        public double branchDrive;
        public bool branchFault,branchLoaded;
        public TrackModel(TrackDefinition spec, MmPoint origin, double yawRadians = 0)
        { this.spec = spec; this.origin = origin; this.yawRadians = yawRadians; links=new TrackEnd?[spec.EndCount]; jointAdjustmentsMm=new double[spec.EndCount]; }
        public bool TrySetGrade(double riseMm, double startGrade, double endGrade)
        {
            if (riseMm == 0 && startGrade == 0 && endGrade == 0)
            {
                GradeProfile = null;
                return true;
            }
            if (!CanGrade || !double.IsFinite(spec.LengthMm) || spec.LengthMm <= 0 ||
                !double.IsFinite(riseMm) || !double.IsFinite(startGrade) || !double.IsFinite(endGrade))
                return false;
            var profile = new TrackGradeProfile(spec.LengthMm, riseMm, startGrade, endGrade);
            if (!double.IsFinite(profile.LengthMm)) return false;
            GradeProfile = profile;
            return true;
        }
        public double RouteLength(int route)
        {
            if (GradeProfile == null)
                return spec.RouteLength(route) + (jointAdjustmentsMm[0] + jointAdjustmentsMm[spec.RouteEnd(route)]) / 2;
            return GradeProfile.LengthMm + JointExtensionLength(0) + JointExtensionLength(1);
        }
        internal double JointExtensionLength(int end) => jointAdjustmentsMm[end] / 2 *
            TrackGradeProfile.LengthFactor(EndGrade(end));
        double EndGrade(int end) => GradeProfile == null ? 0 : end == 0 ? GradeProfile.StartGrade : GradeProfile.EndGrade;
        public MmPoint LocalEndPoint(int end) => spec.EndPoint(end) + spec.EndOutward(end) * (jointAdjustmentsMm[end] / 2);
        public TrackPoint3 LocalBodyPoint3(double stationMm, int route = 0)
        {
            var point = spec.RoutePoint(stationMm, route);
            return new TrackPoint3(point.x, GradeProfile?.HeightAt(stationMm) ?? 0, point.z);
        }
        public TrackVector3 LocalBodyTangent3(double stationMm, int route = 0)
        {
            var tangent = spec.RouteTangent(stationMm, route);
            if (GradeProfile == null) return new TrackVector3(tangent.x, 0, tangent.z);
            return new TrackVector3(tangent.x, GradeProfile.GradeAt(stationMm), tangent.z).Normalized;
        }
        public TrackVector3 LocalEndOutward3D(int end)
        {
            var outward = spec.EndOutward(end);
            if (GradeProfile == null) return new TrackVector3(outward.x, 0, outward.z);
            return new TrackVector3(outward.x, EndGrade(end) * (end == 0 ? -1 : 1), outward.z).Normalized;
        }
        public TrackPoint3 LocalEndPoint3(int end)
        {
            var point = LocalEndPoint(end);
            double height = end == 0 ? 0 : GradeProfile?.RiseMm ?? 0;
            double extension = jointAdjustmentsMm[end] / 2 * EndGrade(end) * (end == 0 ? -1 : 1);
            return new TrackPoint3(point.x, height + extension, point.z);
        }
        public MmPoint LocalPoint(double s, int route = 0)
            => LocalPoint3(s, route).Ground;
        public TrackPoint3 LocalPoint3(double s,int route=0)
        {
            double body = s - JointExtensionLength(0), station = spec.RouteLength(route);
            double length = GradeProfile?.LengthMm ?? station;
            if (body < 0) return LocalBodyPoint3(0, route) + Extension(0, route, body);
            if (body > length) return LocalBodyPoint3(station, route) + Extension(station, route, body - length);
            return LocalBodyPoint3(GradeProfile?.StationAtDistance(body) ?? body, route);
        }
        TrackVector3 Extension(double station, int route, double distance)
            => (GradeProfile == null ? spec.TangentAt(station, route) : LocalBodyTangent3(station, route)) * distance;
        double BodyStation(double distance, int route)
        {
            double body = distance - JointExtensionLength(0);
            return GradeProfile?.StationAtDistance(body) ?? Math.Clamp(body, 0, spec.RouteLength(route));
        }
        public MmPoint LocalTangent(double s, int route = 0) => spec.RouteTangent(BodyStation(s, route), route);
        public TrackVector3 LocalTangent3(double s, int route = 0) => LocalBodyTangent3(BodyStation(s, route), route);
        public MmPoint Point(double s,int route=0) => origin + LocalPoint(s,route).Rotate(yawRadians);
        public MmPoint Tangent(double s,int route=0) => LocalTangent(s,route).Rotate(yawRadians);
        public TrackPoint3 WorldPoint3(double s,int route=0)
        {
            var local=LocalPoint3(s,route).RotateYaw(yawRadians);
            return new TrackPoint3(origin.x+local.xMm,elevationMm+local.yMm,origin.z+local.zMm);
        }
        public TrackVector3 WorldTangent3(double s,int route=0)=>LocalTangent3(s,route).RotateYaw(yawRadians);
        public TrackPoint3 WorldEndPoint(int end)
        { var local=LocalEndPoint3(end).RotateYaw(yawRadians); return new TrackPoint3(origin.x+local.xMm,elevationMm+local.yMm,origin.z+local.zMm); }
        public bool RouteOpen(int route) => route>=0&&route<spec.RouteCount&&(!spec.IsPoint||route==selectedRoute);
        public double Drive(int route) => route==1?branchDrive:drive;
        public bool Fault(int route) => route==1?branchFault:fault;
        public bool Loaded(int route) => route==1?branchLoaded:loaded;
        public bool DeadFrog(double s,int route) => spec.IsPoint&&Math.Abs(s-jointAdjustmentsMm[0]/2-spec.FrogDistance(route))<=3;
        public double PickupDrive(double s,int route) => DeadFrog(s,route)?0:Drive(route);
        public bool TryEnter(int end,out int route,out double distance)
        {
            route=end==0?selectedRoute:end==2?1:0;distance=end==0?0:RouteLength(route);
            return end>=0&&end<links.Length&&RouteOpen(route);
        }
        public TrackEnd End(int end) => new TrackEnd(this, end);
    }

    public sealed class LayoutModel
    {
        public RoomDefinition Room { get; internal set; } = RoomDefinition.Garage;
        public double RoomYawRadians { get; internal set; }
        public double widthMm = 1800, depthMm = 1200;
        public double trackClearanceThresholdMm = 40, edgeClearanceThresholdMm = 25;
        public readonly List<MeasurementAnnotation> measurements = new List<MeasurementAnnotation>();
        public TrackFittingSettings fitting = new TrackFittingSettings();
        public TrackFittingResult lastFitting;
        internal LayoutSession session;
        public const double BoardThicknessMm = 12, LegHeightMm = 1000;
        public readonly List<TrackModel> tracks = new List<TrackModel>();
        public bool CanConnectEnd(TrackModel track, int port)
            => port >= 0 && port < track.links.Length && !track.links[port].HasValue;
        public bool Fits(TrackModel t, double marginMm = 16)
        {
            if(!double.IsFinite(t.elevationMm))return false;
            if (session != null && session.scenics.Any(s => s.RailMount?.track == t && !ScenicSnapService.FitsBoard(s, this)))
                return false;
            for(int route=0;route<t.spec.RouteCount;route++)
            {
            double length=t.RouteLength(route);
            int n = Math.Max(1, (int)Math.Ceiling(length / 5));
            for (int i = 0; i <= n; i++)
            {
                MmPoint p = t.Point(length * i / n,route);
                if (Math.Abs(p.x) + marginMm > widthMm / 2 || Math.Abs(p.z) + marginMm > depthMm / 2) return false;
            }
            }
            return true;
        }
        public void Disconnect(TrackModel t)
        {
            var oldStarts = tracks.ToDictionary(rail => rail, rail => rail.JointExtensionLength(0));
            for (int i = 0; i < t.links.Length; i++)
            {
                if (t.links[i].HasValue) { TrackEnd e = t.links[i].Value; e.track.links[e.end] = null; e.track.jointAdjustmentsMm[e.end] = 0; }
                t.links[i] = null; t.jointAdjustmentsMm[i] = 0;
            }
            TrackFitting.ShiftContents(this, oldStarts);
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
                for (int a = 0; a < moving.links.Length; a++) for (int b = 0; b < t.links.Length; b++)
                {
                    if (!CanConnectEnd(moving, a) || !CanConnectEnd(t, b)) continue;
                    var from = moving.End(a); var to = t.End(b);
                    if (Math.Abs(from.Outward3D.y + to.Outward3D.y) > 1e-8) continue;
                    double d = (from.Position3D - to.Position3D).Length;
                    if (d < best) { best = d; source = moving.End(a); target = t.End(b); }
                }
            }
            if (!source.HasValue) return false;
            TrackEnd src = source.Value, dst = target.Value;
            moving.elevationMm=dst.Position3D.yMm-moving.LocalEndPoint3(src.end).yMm;
            MmPoint localOut = moving.spec.EndOutward(src.end);
            MmPoint desired = dst.Outward * -1;
            moving.yawRadians = Math.Atan2(desired.x, desired.z) - Math.Atan2(localOut.x, localOut.z);
            moving.origin = dst.Position - moving.LocalEndPoint(src.end).Rotate(moving.yawRadians);
            return true;
        }
        // Independently inspect BOTH ends after final pose, including loop closure.
        public int ConnectTouching(TrackModel moving)
        {
            int count = 0; lastFitting = null;
            for (int a = 0; a < moving.links.Length; a++)
            {
                if (!CanConnectEnd(moving, a)) continue;
                foreach (var t in tracks)
                {
                    if (moving == t || !Compatible(moving, t)) continue;
                    for (int b = 0; b < t.links.Length; b++)
                    {
                        if (!CanConnectEnd(moving, a) || !CanConnectEnd(t, b)) continue;
                        if (Math.Abs(moving.End(a).Position3D.yMm-t.End(b).Position3D.yMm)>1e-8) continue;
                        double residual = (moving.End(a).Position - t.End(b).Position).Length;
                        var movingProfile = fitting.Resolve(moving); var targetProfile = fitting.Resolve(t);
                        double capture = Math.Max(0.01, Math.Min(movingProfile.maximumCircuitAdjustmentMm, targetProfile.maximumCircuitAdjustmentMm));
                        if (residual > 25) continue;
                        if (TrackVector3.Dot(moving.End(a).Outward3D,t.End(b).Outward3D)>-0.99999999) continue;
                        if (residual > capture + TrackFitting.GeometryToleranceMm)
                        { if(lastFitting == null) lastFitting = new TrackFittingResult { message = "Track placed; nearby endpoint remains unconnected because its gap exceeds the circuit fitting limit." }; continue; }
                        if (residual <= TrackFitting.GeometryToleranceMm)
                        {
                            moving.links[a] = t.End(b); t.links[b] = moving.End(a);
                            if (TrackFitting.Validate(this, out string reason)) count++;
                            else
                            {
                                moving.links[a] = null; t.links[b] = null;
                                lastFitting = TrackFitting.TryConnect(this, moving.End(a), t.End(b));
                                if(lastFitting.success) count++;
                            }
                        }
                        else
                        {
                            var result = TrackFitting.TryConnect(this, moving.End(a), t.End(b));
                            if (lastFitting == null || result.success || !lastFitting.success) lastFitting = result;
                            if (result.success) count++;
                        }
                    }
                    if (moving.links[a].HasValue) break;
                }
            }
            return count;
        }
        public bool Nearest(MmPoint point, out TrackCursor cursor, double maxMm = 35)
            =>Nearest(new TrackPoint3(point.x,0,point.z),out cursor,maxMm);
        public bool Nearest(TrackPoint3 point,out TrackCursor cursor,double maxMm=35)
            => NearestRoute(point.Ground, point, out cursor, maxMm);

        internal bool NearestRoute(MmPoint ground, TrackPoint3? point, out TrackCursor cursor, double maxMm,
            bool physicalRoutes = false, Func<TrackModel,bool> accepts = null)
        {
            cursor = default; double best = maxMm;
            double Distance(TrackPoint3 p) => point.HasValue ? (point.Value - p).Length : (ground - p.Ground).Length;
            foreach (var t in tracks)
            {
                if (accepts != null && !accepts(t)) continue;
                for(int route=0;route<t.spec.RouteCount;route++)
                {
                if(!physicalRoutes && !t.RouteOpen(route))continue;
                double length=t.RouteLength(route);
                // Bracket the closest point, then minimize analytically smooth geometry in doubles.
                int n = Math.Max(8, (int)(length / 8)); int index = 0; double localBest = double.MaxValue;
                for (int i = 0; i <= n; i++)
                {
                    double d = Distance(t.WorldPoint3(length * i / n,route));
                    if (d < localBest) { localBest = d; index = i; }
                }
                double lo = Math.Max(0, (index - 1) * length / n), hi = Math.Min(length, (index + 1) * length / n);
                for (int i = 0; i < 40; i++)
                {
                    double a = lo + (hi - lo) / 3, b = hi - (hi - lo) / 3;
                    if (Distance(t.WorldPoint3(a,route)) < Distance(t.WorldPoint3(b,route))) hi = b; else lo = a;
                }
                double s = (lo + hi) / 2, dist = Distance(t.WorldPoint3(s,route));
                if (localBest <= dist && (index == 0 || index == n))
                {
                    s = index == 0 ? 0 : length;
                    dist = localBest;
                }
                if (dist < best) { best = dist; cursor = new TrackCursor(t, s, 1,route); }
                }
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
        public int route;
        public TrackCursor(TrackModel track, double distanceMm, int forward,int route=0) { this.track = track; this.distanceMm = distanceMm; this.forward = forward; this.route=route; }
        public double LengthMm => track.RouteLength(route);
        public MmPoint Position => track.Point(distanceMm,route);
        public MmPoint Tangent => track.Tangent(distanceMm,route) * forward;
        public TrackPoint3 Position3D => track.WorldPoint3(distanceMm,route);
        public TrackVector3 Tangent3D => track.WorldTangent3(distanceMm,route)*forward;
        public bool Offset(double mm, out TrackCursor result)
        {
            result = this;
            if(track==null||!track.RouteOpen(route))return false;
            double remaining = Math.Abs(mm); int travel = mm < 0 ? -1 : 1;
            for (int guard = 0; guard < 10000; guard++)
            {
                int sign = result.forward * travel;
                double available = sign > 0 ? result.LengthMm - result.distanceMm : result.distanceMm;
                if (remaining <= available + 1e-10)
                {
                    result.distanceMm = Math.Max(0, Math.Min(result.LengthMm, result.distanceMm + sign * remaining)); return true;
                }
                remaining -= available;
                int end = sign > 0 ? result.track.spec.RouteEnd(result.route) : 0; var link = result.track.links[end];
                if (!link.HasValue) return false;
                TrackEnd next = link.Value;
                if(!next.track.TryEnter(next.end,out int nextRoute,out double nextDistance))return false;
                result.track = next.track;
                result.route=nextRoute;result.distanceMm = nextDistance;
                result.forward = (next.end == 0 ? 1 : -1) * travel;
            }
            throw new InvalidOperationException("Traversal exceeded safety bound; check zero-length geometry.");
        }
    }
}

