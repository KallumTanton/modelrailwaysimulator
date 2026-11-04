using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Runtime.Serialization.Json;
using UnityEngine;
namespace ModelRailway
{
    public sealed class LayoutSession
    {
        public LayoutModel layout = new LayoutModel();
        public List<ControllerModel> controllers = new List<ControllerModel>();
        public List<LocomotiveModel> locomotives = new List<LocomotiveModel>();
    }
    public static class LayoutPersistence
    {
        const int Version = 1;
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        static string N(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) throw new InvalidDataException("Non-finite layout measurement.");
            return value.ToString("R", Invariant);
        }
        static string Q(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        // Do not use JsonUtility.ToJson for authoritative double output: emit round-trip numeric text explicitly.
        public static string Serialize(LayoutSession session)
        {
            var b = new StringBuilder();
            b.Append("{\"version\":1,\"units\":\"mm\",\"room\":\"garage\",\"widthMm\":").Append(N(session.layout.widthMm))
             .Append(",\"depthMm\":").Append(N(session.layout.depthMm)).Append(",\"boardThicknessMm\":12,\"legHeightMm\":1000,\"tracks\":[");
            bool comma = false;
            foreach (var t in session.layout.tracks)
            {
                if (comma) b.Append(','); comma = true;
                b.Append("{\"id\":").Append(Q(t.id)).Append(",\"specId\":").Append(Q(t.spec.id)).Append(",\"scaleId\":").Append(Q(t.spec.scaleId))
                 .Append(",\"gaugeMm\":").Append(N(RailwayCatalogue.Scale(t.spec.scaleId).gaugeMm))
                 .Append(",\"straightMm\":").Append(N(t.spec.straightMm)).Append(",\"radiusMm\":").Append(N(t.spec.radiusMm))
                 .Append(",\"angleDegrees\":").Append(N(t.spec.angleDegrees)).Append(",\"xMm\":").Append(N(t.origin.x))
                 .Append(",\"zMm\":").Append(N(t.origin.z)).Append(",\"yawRadians\":").Append(N(t.yawRadians));
                for (int i = 0; i < 2; i++)
                {
                    b.Append(",\"link").Append(i).Append("\":").Append(Q(t.links[i]?.track.id ?? ""));
                    b.Append(",\"end").Append(i).Append("\":").Append(t.links[i]?.end ?? -1);
                }
                b.Append('}');
            }
            b.Append("],\"controllers\":["); comma = false;
            foreach (var c in session.controllers)
            {
                if (comma) b.Append(','); comma = true;
                b.Append("{\"id\":").Append(Q(c.id)).Append(",\"xMm\":").Append(N(c.position.x)).Append(",\"zMm\":").Append(N(c.position.z))
                 .Append(",\"feeder\":").Append(Q(c.feeder?.id ?? "")).Append(",\"polarity\":").Append(c.feederPolarity)
                 .Append(",\"direction\":").Append((int)c.direction).Append(",\"throttle\":").Append(N(c.throttle)).Append('}');
            }
            b.Append("],\"locomotives\":["); comma = false;
            foreach (var l in session.locomotives)
            {
                if (!l.placed) continue;
                if (comma) b.Append(','); comma = true;
                b.Append("{\"id\":").Append(Q(l.id)).Append(",\"scaleId\":").Append(Q(l.scaleId)).Append(",\"track\":").Append(Q(l.cursor.track.id))
                 .Append(",\"distanceMm\":").Append(N(l.cursor.distanceMm)).Append(",\"forward\":").Append(l.cursor.forward).Append(",\"bogies\":[");
                bool bc = false;
                foreach (var bogie in l.bogies)
                {
                    if (bc) b.Append(','); bc = true;
                    b.Append("{\"wheels\":").Append(bogie.wheels).Append(",\"offsetMm\":").Append(N(bogie.offsetMm))
                     .Append(",\"axleSpacingMm\":").Append(N(bogie.axleSpacingMm)).Append('}');
                }
                b.Append("]}");
            }
            return b.Append("]}").ToString();
        }

        public class Document { public int version; public string units, room; public double widthMm, depthMm, boardThicknessMm, legHeightMm; public TrackRecord[] tracks; public ControllerRecord[] controllers; public LocoRecord[] locomotives; }
        public class TrackRecord { public string id, specId, scaleId, link0, link1; public double gaugeMm, straightMm, radiusMm, angleDegrees, xMm, zMm, yawRadians; public int end0, end1; }
        public class ControllerRecord { public string id, feeder; public double xMm, zMm, throttle; public int polarity, direction; }
        public class LocoRecord { public string id, scaleId, track; public double distanceMm; public int forward; public BogieRecord[] bogies; }
        public class BogieRecord { public int wheels; public double offsetMm, axleSpacingMm; }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
        static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        public static LayoutSession Deserialize(string json)
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
            var d = (Document)new DataContractJsonSerializer(typeof(Document)).ReadObject(stream);
            Require(d != null && d.version == Version && d.units == "mm" && d.room == "garage", "Unsupported layout format, units or room.");
            Require(Finite(d.widthMm) && Finite(d.depthMm) && d.widthMm >= 300 && d.widthMm <= 4500 && d.depthMm >= 300 && d.depthMm <= 5500, "Board dimensions exceed garage.");
            Require(d.boardThicknessMm == 12 && d.legHeightMm == 1000, "Unsupported board construction.");
            Require(d.tracks != null && d.tracks.Length <= 5000, "Invalid track collection.");
            var session = new LayoutSession(); session.layout.widthMm = d.widthMm; session.layout.depthMm = d.depthMm;
            var map = new Dictionary<string, TrackModel>();
            foreach (var r in d.tracks)
            {
                var spec = RailwayCatalogue.Track(r.specId);
                Require(spec != null && r.scaleId == spec.scaleId && r.gaugeMm == RailwayCatalogue.Scale(r.scaleId).gaugeMm, "Unknown or incompatible track definition.");
                Require(r.straightMm == spec.straightMm && r.radiusMm == spec.radiusMm && r.angleDegrees == spec.angleDegrees, "Authored geometry does not match catalogue.");
                Require(!string.IsNullOrEmpty(r.id) && !map.ContainsKey(r.id) && Finite(r.xMm) && Finite(r.zMm) && Finite(r.yawRadians), "Invalid track identity or pose.");
                var t = new TrackModel(spec, new MmPoint(r.xMm, r.zMm), r.yawRadians) { id = r.id };
                Require(session.layout.Fits(t), "A track extends beyond the board.");
                session.layout.tracks.Add(t); map.Add(t.id, t);
            }
            foreach (var r in d.tracks)
            {
                var t = map[r.id];
                for (int e = 0; e < 2; e++)
                {
                    string id = e == 0 ? r.link0 : r.link1; int end = e == 0 ? r.end0 : r.end1;
                    if (string.IsNullOrEmpty(id)) { Require(end == -1, "Invalid free endpoint."); continue; }
                    Require(map.ContainsKey(id) && id != r.id && (end == 0 || end == 1), "Invalid endpoint reference.");
                    var other = map[id];
                    Require(LayoutModel.Compatible(t, other) && (t.End(e).Position - other.End(end).Position).Length <= 0.01 &&
                        MmPoint.Dot(t.End(e).Outward, other.End(end).Outward) < -0.99999999, "Connected endpoints do not meet.");
                    t.links[e] = other.End(end);
                }
            }
            foreach (var t in session.layout.tracks) for (int e = 0; e < 2; e++)
            {
                if (!t.links[e].HasValue) continue;
                var other = t.links[e].Value; var back = other.track.links[other.end];
                Require(back.HasValue && back.Value.track == t && back.Value.end == e, "Non-reciprocal connection.");
            }
            foreach (var r in d.controllers ?? Array.Empty<ControllerRecord>())
            {
                Require(Finite(r.xMm) && Finite(r.zMm) && Math.Abs(r.xMm) + 70 <= d.widthMm / 2 && Math.Abs(r.zMm) + 50 <= d.depthMm / 2 &&
                    Finite(r.throttle) && r.throttle >= 0 && r.throttle <= 1 && Math.Abs(r.direction) <= 1 && Math.Abs(r.polarity) == 1, "Invalid controller.");
                Require(string.IsNullOrEmpty(r.feeder) || map.ContainsKey(r.feeder), "Missing feeder track.");
                session.controllers.Add(new ControllerModel { id = r.id, position = new MmPoint(r.xMm, r.zMm), feeder = string.IsNullOrEmpty(r.feeder) ? null : map[r.feeder],
                    feederPolarity = r.polarity, direction = (TravelDirection)r.direction, throttle = r.throttle });
            }
            foreach (var r in d.locomotives ?? Array.Empty<LocoRecord>())
            {
                Require(map.ContainsKey(r.track) && Finite(r.distanceMm) && r.distanceMm >= 0 && r.distanceMm <= map[r.track].spec.LengthMm && Math.Abs(r.forward) == 1, "Invalid locomotive cursor.");
                var loco = new LocomotiveModel { id = r.id, scaleId = r.scaleId, placed = true, cursor = new TrackCursor(map[r.track], r.distanceMm, r.forward) };
                Require(r.bogies != null && r.bogies.Length > 0 && r.bogies.Length <= 16, "Invalid bogie collection.");
                loco.bogies.Clear();
                foreach (var b in r.bogies) { Require(Finite(b.offsetMm) && Finite(b.axleSpacingMm), "Invalid bogie dimensions."); loco.bogies.Add(new BogieDefinition(b.wheels, b.offsetMm, b.axleSpacingMm)); }
                Require(loco.CanOccupy(loco.cursor, loco.axles), "Locomotive wheelsets do not fit on connected rails."); session.locomotives.Add(loco);
            }
            return session;
        }
        public static string ConstructionCsv(LayoutModel layout)
        {
            var b = new StringBuilder("id,spec,scale,gauge_mm,length_mm,radius_mm,angle_deg,origin_x_mm,origin_z_mm,yaw_rad,end0_x_mm,end0_z_mm,end1_x_mm,end1_z_mm,link0,link0_end,link1,link1_end\n");
            foreach (var t in layout.tracks)
            {
                var a = t.End(0).Position; var z = t.End(1).Position;
                b.AppendJoin(",", t.id, t.spec.id, t.spec.scaleId, N(RailwayCatalogue.Scale(t.spec.scaleId).gaugeMm), N(t.spec.LengthMm), N(t.spec.radiusMm),
                    N(t.spec.angleDegrees), N(t.origin.x), N(t.origin.z), N(t.yawRadians), N(a.x), N(a.z), N(z.x), N(z.z),
                    t.links[0]?.track.id ?? "", t.links[0]?.end.ToString() ?? "", t.links[1]?.track.id ?? "", t.links[1]?.end.ToString() ?? "").Append('\n');
            }
            return b.ToString();
        }
        public static void SaveAtomic(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
        }
    }
}

