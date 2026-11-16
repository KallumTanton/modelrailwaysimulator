using System;
using System.Linq;
using System.Text;
namespace ModelRailway
{
    public static partial class LayoutPersistence
    {
        public class ScenicGeometryRecord { public string geometryId,label,category,visualKind,socketType;public double widthMm,heightMm,lengthMm;public SocketRecord[] sockets; }
        public class SocketRecord { public string id,type,accepts;public double xMm,zMm,outwardRadians; }
        static void WriteScenicGeometry(StringBuilder b,ScenicModel model)
        {
            var g=model.Definition;
            b.Append(",\"baseMm\":").Append(N(model.BaseMm)).Append(",\"geometry\":{\"geometryId\":").Append(Q(g.geometryId)).Append(",\"label\":").Append(Q(g.label)).Append(",\"category\":").Append(Q(g.category)).Append(",\"visualKind\":").Append(Q(g.visualKind)).Append(",\"socketType\":").Append(Q(g.socketType??""))
             .Append(",\"widthMm\":").Append(N(g.widthMm)).Append(",\"heightMm\":").Append(N(g.heightMm)).Append(",\"lengthMm\":").Append(N(g.lengthMm)).Append(",\"sockets\":[");
            bool comma=false;foreach(var s in g.Sockets){if(comma)b.Append(',');comma=true;b.Append("{\"id\":").Append(Q(s.id)).Append(",\"type\":").Append(Q(s.type)).Append(",\"accepts\":").Append(Q(s.accepts)).Append(",\"xMm\":").Append(N(s.position.x)).Append(",\"zMm\":").Append(N(s.position.z)).Append(",\"outwardRadians\":").Append(N(s.outwardRadians)).Append('}');}b.Append("]}");
        }
        static ScenicDefinition ReadScenicGeometry(ScenicRecord r,int version)
        {
            if(version<8)return ScenicCatalogue.LegacyObjects.FirstOrDefault(x=>x.id==r.definitionId);
            var g=r.geometry;Require(g!=null&&!string.IsNullOrWhiteSpace(g.geometryId)&&!string.IsNullOrWhiteSpace(g.label)&&!string.IsNullOrWhiteSpace(g.category),"Missing scenic geometry metadata.");
            var catalogue=ScenicCatalogue.Find(r.definitionId);
            if(version>=17&&catalogue?.crossingTracks>0)
            {
                Require(g.geometryId==catalogue.geometryId&&g.visualKind==catalogue.visualKind&&
                    g.widthMm==catalogue.widthMm&&g.lengthMm==catalogue.lengthMm&&g.heightMm==catalogue.heightMm,
                    "Unsupported level crossing geometry.");
                return catalogue;
            }
            Require(Finite(g.widthMm)&&g.widthMm>0&&g.widthMm<=5500&&Finite(g.lengthMm)&&g.lengthMm>0&&g.lengthMm<=5500&&Finite(g.heightMm)&&g.heightMm>0&&g.heightMm<=3000,"Invalid scenic dimensions.");
            bool accessory = version >= 13 && (ScenicCatalogue.BufferStop.id == r.definitionId ||
                ScenicCatalogue.Signals.Any(signal => signal.id == r.definitionId)) &&
                ScenicCatalogue.Find(r.definitionId)?.visualKind == g.visualKind;
            Require(accessory || ScenicCatalogue.LegacyObjects.Any(x=>x.visualKind==g.visualKind),"Unsupported scenic primitive.");
            Require(g.sockets!=null&&g.sockets.Length<=32&&g.sockets.Select(x=>x.id).Distinct().Count()==g.sockets.Length,"Invalid scenic sockets.");
            foreach(var s in g.sockets)Require(!string.IsNullOrWhiteSpace(s.id)&&!string.IsNullOrWhiteSpace(s.type)&&!string.IsNullOrWhiteSpace(s.accepts)&&Finite(s.xMm)&&Finite(s.zMm)&&Finite(s.outwardRadians)&&Math.Abs(s.xMm)<=g.widthMm/2&&Math.Abs(s.zMm)<=g.lengthMm/2,"Invalid socket geometry.");
            return new ScenicDefinition(r.definitionId,g.label,g.category,g.widthMm,g.heightMm,g.lengthMm,g.visualKind,string.IsNullOrEmpty(g.socketType)?null:g.socketType,g.geometryId,g.sockets.Select(s=>new ScenicSocket(s.id,s.type,new MmPoint(s.xMm,s.zMm),s.outwardRadians,s.accepts)).ToArray());
        }
    }
}
