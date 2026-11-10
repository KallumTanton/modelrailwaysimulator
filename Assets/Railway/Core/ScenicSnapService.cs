using System;
using System.Collections.Generic;

namespace ModelRailway
{
    public static class ScenicSnapService
    {
        public static bool Snap(ScenicModel moving, IEnumerable<ScenicModel> placed, double toleranceMm = 80)
        {
            var definition = moving.Definition;
            if (definition == null) return false;
            double best = toleranceMm;
            double preferredYaw = moving.yawRadians;
            double bestYawDelta = double.PositiveInfinity;
            MmPoint bestOrigin = moving.Position;
            double bestYaw = moving.yawRadians;
            bool found = false;
            foreach (var other in placed)
            {
                if (other == moving || other.Definition == null) continue;
                foreach (var source in definition.Sockets)
                foreach (var target in other.Definition.Sockets)
                {
                    if (source.type != target.type) continue;
                    double yaw = other.yawRadians + target.outwardRadians + Math.PI - source.outwardRadians;
                    MmPoint targetPoint = other.Position + target.position.Rotate(other.yawRadians);
                    MmPoint origin = targetPoint - source.position.Rotate(yaw);
                    double distance = (origin - moving.Position).Length;
                    double yawDelta = Math.Abs(Math.Atan2(Math.Sin(yaw-preferredYaw),Math.Cos(yaw-preferredYaw)));
                    if (distance > best || Math.Abs(distance-best) <= 1e-9 && yawDelta >= bestYawDelta) continue;
                    best = distance; bestYawDelta=yawDelta; bestOrigin = origin; bestYaw = yaw; found = true;
                }
            }
            if (found) { moving.xMm=bestOrigin.x; moving.zMm=bestOrigin.z; moving.yawRadians=bestYaw; }
            return found;
        }
        public static bool FitsBoard(ScenicModel model, LayoutModel layout)
        {
            var d=model.Definition;
            if(d==null||double.IsNaN(model.xMm)||double.IsInfinity(model.xMm)||double.IsNaN(model.zMm)||double.IsInfinity(model.zMm)||double.IsNaN(model.yawRadians)||double.IsInfinity(model.yawRadians))return false;
            double radius=Math.Sqrt(d.widthMm*d.widthMm+d.lengthMm*d.lengthMm)/2;
            return Math.Abs(model.xMm)+radius<=layout.widthMm/2 && Math.Abs(model.zMm)+radius<=layout.depthMm/2;
        }
    }
}
