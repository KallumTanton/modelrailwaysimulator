using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    public sealed class ScenicSocket
    {
        public readonly string type;
        public readonly MmPoint position;
        public readonly double outwardRadians;
        public ScenicSocket(string type, MmPoint position, double outwardRadians)
        { this.type = type; this.position = position; this.outwardRadians = outwardRadians; }
    }

    public sealed class ScenicDefinition
    {
        public readonly string id, label, category, socketType;
        public readonly double widthMm, heightMm, lengthMm;
        public readonly string visualKind;
        public ScenicDefinition(string id, string label, string category, double widthMm, double heightMm, double lengthMm, string visualKind, string socketType = null)
        { this.id=id; this.label=label; this.category=category; this.widthMm=widthMm; this.heightMm=heightMm; this.lengthMm=lengthMm; this.visualKind=visualKind; this.socketType=socketType; }
        public IEnumerable<ScenicSocket> Sockets
        {
            get
            {
                if (string.IsNullOrEmpty(socketType)) yield break;
                yield return new ScenicSocket(socketType, new MmPoint(0, -lengthMm / 2), Math.PI);
                yield return new ScenicSocket(socketType, new MmPoint(0, lengthMm / 2), 0);
            }
        }
    }

    public static class ScenicCatalogue
    {
        public static readonly ScenicDefinition[] Objects =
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
        public static IEnumerable<string> Categories => Objects.Select(o => o.category).Distinct();
        public static ScenicDefinition Find(string id) => Objects.FirstOrDefault(o => o.id == id);
    }

    public sealed class ScenicModel
    {
        public string id = Guid.NewGuid().ToString("N");
        public string definitionId;
        public double xMm, zMm, yawRadians;
        public ScenicDefinition Definition => ScenicCatalogue.Find(definitionId);
        public ScenicModel(string definitionId, MmPoint position = default, double yawRadians = 0)
        { this.definitionId=definitionId; xMm=position.x; zMm=position.z; this.yawRadians=yawRadians; }
        public MmPoint Position => new MmPoint(xMm, zMm);
    }
}
