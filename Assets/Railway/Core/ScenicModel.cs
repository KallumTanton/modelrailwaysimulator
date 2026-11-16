using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    public sealed class ScenicSocket
    {
        public readonly string id, type, accepts;
        public readonly MmPoint position;
        public readonly double outwardRadians;
        public ScenicSocket(string id, string type, MmPoint position, double outwardRadians, string accepts = null)
        { this.id=id; this.type = type; this.accepts=accepts??type; this.position = position; this.outwardRadians = outwardRadians; }
        public bool Compatible(ScenicSocket other)=>accepts==other.type&&other.accepts==type;
    }

    public sealed class ScenicDefinition
    {
        public readonly string id, label, category, socketType;
        public readonly double widthMm, heightMm, lengthMm;
        public readonly string visualKind;
        public readonly string geometryId;
        public readonly int crossingTracks;
        readonly ScenicSocket[] sockets;
        public ScenicDefinition(string id, string label, string category, double widthMm, double heightMm, double lengthMm, string visualKind, string socketType = null, string geometryId="primitive-v1", ScenicSocket[] sockets=null, int crossingTracks=0)
        { this.id=id; this.label=label; this.category=category; this.widthMm=widthMm; this.heightMm=heightMm; this.lengthMm=lengthMm; this.visualKind=visualKind; this.socketType=socketType; this.geometryId=geometryId;
          this.crossingTracks=crossingTracks;this.sockets=sockets?.ToArray()??(socketType==null?Array.Empty<ScenicSocket>():new[]{new ScenicSocket("rear",socketType,new MmPoint(0,-lengthMm/2),Math.PI),new ScenicSocket("front",socketType,new MmPoint(0,lengthMm/2),0)}); }
        public IEnumerable<ScenicSocket> Sockets=>sockets;
    }

    public static class ScenicCatalogue
    {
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
            new ScenicDefinition("platform-straight", "Straight platform", "Platforms", 80, 45, 300, "platform", "platform-edge"),
            new ScenicDefinition("platform-ramp", "Platform end slope", "Platforms", 80, 45, 150, "platform-ramp", "platform-edge"),
            new ScenicDefinition("platform-shelter", "Waiting shelter", "Platforms", 90, 130, 100, "shelter"),
            new ScenicDefinition("platform-ticket-office", "Ticket office", "Platforms", 120, 170, 120, "building"),
            new ScenicDefinition("house", "House", "Buildings", 180, 220, 160, "building"),
            new ScenicDefinition("shop", "Shop", "Buildings", 180, 180, 140, "building"),
            new ScenicDefinition("water-tower", "Water tower", "Trackside", 100, 240, 100, "tower"),
            new ScenicDefinition("coal-box", "Coal box", "Trackside", 110, 80, 90, "box"),
            new ScenicDefinition("diesel-pump", "Diesel pump", "Trackside", 65, 125, 65, "pump")
        };
        // Version-one dimensions remain frozen for version-seven saves.
        public static readonly ScenicDefinition[] Objects=LegacyObjects.Select(Modern).ToArray();
        public static readonly ScenicDefinition BufferStop = new ScenicDefinition(
            "buffer-stop", "Buffer stop", "Track accessories", 31, 23, 22, "buffer-stop", geometryId: "buffer-stop-v1");
        public static readonly ScenicDefinition[] Signals =
        {
            new ScenicDefinition("signal-semaphore", "Semaphore signal", "Signals", 20, 57, 14, "signal-semaphore", geometryId: "signal-semaphore-v1"),
            new ScenicDefinition("signal-light", "Three-aspect light signal", "Signals", 14, 52, 14, "signal-light", geometryId: "signal-light-v1")
        };
        public static readonly ScenicDefinition[] Crossings =
        {
            Crossing("crossing-single-gates", "Single track crossing · gates", 1, 95, "crossing-gates"),
            Crossing("crossing-single-barriers", "Single track crossing · barriers", 1, 95, "crossing-barriers"),
            Crossing("crossing-double-gates", "Double track crossing · gates", 2, 134, "crossing-gates"),
            Crossing("crossing-double-barriers", "Double track crossing · barriers", 2, 134, "crossing-barriers")
        };
        static ScenicDefinition Crossing(string id,string label,int tracks,double width,string visual) =>
            new ScenicDefinition(id,label,"Track accessories",width,28,168,visual,geometryId:id+"-v1",crossingTracks:tracks);
        static ScenicDefinition Modern(ScenicDefinition d)
        {
            double w=d.widthMm,h=d.heightMm,l=d.lengthMm;
            switch(d.id) {
                case "person-standing":w=6;h=23;l=6;break;
                case "person-seated":w=7;h=16;l=8;break;
                case "bush":w=30;h=20;l=25;break;
                case "hedge":w=15;h=25;l=100;break;
                case "platform-straight":case "platform-ramp":h=14;break;
                case "platform-shelter":w=45;h=35;l=65;break;
                case "platform-ticket-office":w=60;h=45;l=70;break;
                case "house":w=100;h=110;l=90;break;
                case "shop":w=100;h=80;l=90;break;
                case "water-tower":w=60;h=100;l=60;break;
                case "coal-box":w=45;h=18;l=35;break;
                case "diesel-pump":w=10;h=25;l=10;break;
            }
            var sockets=d.socketType==null?Array.Empty<ScenicSocket>():d.visualKind=="platform-ramp"?new[]{new ScenicSocket("high-end","platform-80x14",new MmPoint(0,l/2),0)}:new[]{new ScenicSocket("rear","platform-80x14",new MmPoint(0,-l/2),Math.PI),new ScenicSocket("front","platform-80x14",new MmPoint(0,l/2),0)};
            return new ScenicDefinition(d.id,d.label,d.category,w,h,l,d.visualKind,d.socketType,"primitive-v2",sockets);
        }
        public static IEnumerable<string> Categories => Objects.Select(o => o.category).Distinct();
        public static ScenicDefinition Find(string id) => id == BufferStop.id ? BufferStop :
            Signals.FirstOrDefault(o => o.id == id) ?? Crossings.FirstOrDefault(o => o.id == id) ?? Objects.FirstOrDefault(o => o.id == id);
    }

    public sealed class ScenicModel
    {
        public string id = Guid.NewGuid().ToString("N");
        public string definitionId;
        public double xMm, zMm, yawRadians, baseMm;
        public ScenicDefinition geometry;
        public TrackCursor? RailMount { get; internal set; }
        public TrackModel CrossingCompanion { get; internal set; }
        public bool CrossingOwnsTracks { get; internal set; }
        public bool CrossingClosed { get; internal set; }
        public bool IsCrossing => Definition?.crossingTracks > 0;
        public void ToggleCrossing() { if (IsCrossing) CrossingClosed = !CrossingClosed; }
        public int SignalSide { get; internal set; } = 1;
        public bool ReverseFacing { get; internal set; }
        public bool IsBufferStop => Definition?.visualKind == "buffer-stop";
        public int AspectCount => Definition?.visualKind switch { "signal-semaphore" => 2, "signal-light" => 3, _ => 0 };
        public bool IsSignal => AspectCount != 0;
        public int SignalAspect { get; internal set; }
        public string AspectLabel => SignalAspect == 0 ? "Stop" : SignalAspect == 1 && AspectCount == 3 ? "Caution" : "Clear";
        public void CycleSignal() { if (IsSignal) SignalAspect = (SignalAspect + 1) % AspectCount; }
        public ScenicDefinition Definition => geometry;
        public ScenicModel(string definitionId, MmPoint position = default, double yawRadians = 0)
        { this.definitionId=definitionId; geometry=ScenicCatalogue.Find(definitionId); xMm=position.x; zMm=position.z; this.yawRadians=yawRadians; }
        public ScenicModel Copy()=>new ScenicModel(definitionId,new MmPoint(xMm,zMm),yawRadians)
        {id=id,geometry=geometry,baseMm=baseMm,RailMount=RailMount,SignalSide=SignalSide,ReverseFacing=ReverseFacing,SignalAspect=SignalAspect,
            CrossingCompanion=CrossingCompanion,CrossingClosed=CrossingClosed,CrossingOwnsTracks=CrossingOwnsTracks};
        public MmPoint Position
        {
            get
            {
                if (!(RailMount is TrackCursor at)) return new MmPoint(xMm,zMm);
                var tangent = at.Tangent;
                var right = new MmPoint(tangent.z,-tangent.x);
                if (IsCrossing && CrossingCompanion != null)
                    return at.Position + right * ((MmPoint.Dot(CrossingCompanion.origin-at.Position,right)<0?-1:1)*LevelCrossing.TrackSpacingMm/2);
                return IsSignal ? at.Position + right *
                    (SignalSide * (ScenicSnapService.RunningClearance(at.track,at.route) + Definition.widthMm / 2 + 2)) : at.Position;
            }
        }
        public double BaseMm => RailMount?.Position3D.yMm ?? baseMm;
        public double YawRadians => RailMount is TrackCursor at
            ? Math.Atan2(at.Tangent.x,at.Tangent.z) + (ReverseFacing ? Math.PI : 0) : yawRadians;
    }
}
