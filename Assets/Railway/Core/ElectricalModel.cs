using System;
using System.Collections.Generic;
namespace ModelRailway
{
    public enum TravelDirection { Left = -1, Off = 0, Right = 1 }
    public interface IElectricalSystem { void Solve(LayoutModel layout, IReadOnlyList<ControllerModel> controllers, IReadOnlyList<LocomotiveModel> locos); }
    public sealed class ControllerModel
    {
        public string id = Guid.NewGuid().ToString("N");
        public MmPoint position;
        public TrackModel feeder;
        public int feederPolarity = 1;
        public TravelDirection direction;
        public double throttle;
        public bool fault;
        public double voltageVolts,currentAmps;
        public double Output => (int)direction * Math.Max(0, Math.Min(1, throttle));
    }
    // Ideal two-rail DC bus: voltage propagates through physical rail joiners.
    // Current is a documented simplified motor-load estimate, not a resistive circuit simulation.
    public sealed class AnalogueDcSystem : IElectricalSystem
    {
        static IEnumerable<int> Ports(TrackModel track,int route)
        {
            if(!track.spec.IsPoint||track.selectedRoute==route)yield return 0;
            yield return track.spec.RouteEnd(route);
        }
        static (TrackModel track,int route) AtEnd(TrackModel track,int end)=>(track,end==0?track.selectedRoute:end==2?1:0);
        public void Solve(LayoutModel layout,IReadOnlyList<ControllerModel> controllers,IReadOnlyList<LocomotiveModel> locos)
        {
            foreach(var t in layout.tracks){t.drive=0;t.branchDrive=0;t.fault=t.branchFault=t.loaded=t.branchLoaded=false;}
            foreach(var c in controllers){c.fault=false;c.currentAmps=c.voltageVolts=0;}
            var visited=new HashSet<(TrackModel track,int route)>();
            foreach(var track in layout.tracks)for(int route=0;route<track.spec.RouteCount;route++)
            {
                var seed=(track,route);if(visited.Contains(seed))continue;
                var orientation=new Dictionary<(TrackModel track,int route),int>{{seed,1}};
                var queue=new Queue<(TrackModel track,int route)>();queue.Enqueue(seed);bool fault=false;
                while(queue.Count>0)
                {
                    var node=queue.Dequeue();visited.Add(node);
                    foreach(int end in Ports(node.track,node.route))
                    {
                        var link=node.track.links[end];if(!link.HasValue)continue;
                        var other=link.Value;var next=AtEnd(other.track,other.end);
                        int expected=orientation[node]*((end==0)==(other.end==0)?-1:1);
                        if(orientation.TryGetValue(next,out int actual)){if(actual!=expected)fault=true;}
                        else{orientation[next]=expected;queue.Enqueue(next);}
                    }
                }
                var supplies=new List<ControllerModel>();double voltage=0;bool hasVoltage=false;int activeSupplies=0;
                foreach(var c in controllers)
                {
                    if(c.feeder==null||!orientation.TryGetValue((c.feeder,c.feeder.selectedRoute),out int polarity))continue;
                    supplies.Add(c);if(c.direction==TravelDirection.Off)continue;
                    double v=c.Output*c.feederPolarity*polarity;
                    if(hasVoltage&&Math.Abs(v-voltage)>0.0001)fault=true;
                    voltage=v;hasVoltage=true;activeSupplies++;
                }
                int loads=0;
                foreach(var loco in locos)
                {
                    if(!loco.placed||loco.dragging)continue;bool pickup=false;
                    foreach(var bogie in loco.bogies)foreach(double offset in bogie.AxleOffsets())
                        if(loco.cursor.Offset(offset,out var axle)&&orientation.ContainsKey((axle.track,axle.route))&&!axle.track.DeadFrog(axle.distanceMm,axle.route))pickup=true;
                    if(pickup)loads++;
                }
                foreach(var pair in orientation)
                {
                    var t=pair.Key.track;double drive=fault?0:voltage*pair.Value;bool loaded=!fault&&loads>0&&Math.Abs(voltage)>0;
                    if(pair.Key.route==0){t.drive=drive;t.fault=fault;t.loaded=loaded;}
                    else{t.branchDrive=drive;t.branchFault=fault;t.branchLoaded=loaded;}
                }
                foreach(var c in supplies)
                {
                    c.fault=fault;c.voltageVolts=fault?0:Math.Abs(voltage)*12;
                    c.currentAmps=fault||c.direction==TravelDirection.Off?0:Math.Abs(voltage)*0.25*loads/Math.Max(1,activeSupplies);
                }
            }
        }
    }
    [Serializable]
    public sealed class BogieDefinition
    {
        public int wheels;
        public double offsetMm, axleSpacingMm;
        public bool Pivoting { get; }
        public double WheelRadiusMm { get; }
        public BogieDefinition(int wheels, double offsetMm, double axleSpacingMm = 0, bool pivoting = false, double wheelRadiusMm = 6.5)
        {
            if (wheels < 2 || wheels > (pivoting ? 6 : 8) || wheels % 2 != 0)
                throw new ArgumentOutOfRangeException(nameof(wheels));
            if (!double.IsFinite(offsetMm)) throw new ArgumentOutOfRangeException(nameof(offsetMm));
            if (!double.IsFinite(axleSpacingMm) || (wheels > 2 && axleSpacingMm <= 0))
                throw new ArgumentOutOfRangeException(nameof(axleSpacingMm));
            if (!double.IsFinite(wheelRadiusMm) || wheelRadiusMm <= 0)
                throw new ArgumentOutOfRangeException(nameof(wheelRadiusMm));
            this.wheels = wheels; this.offsetMm = offsetMm; this.axleSpacingMm = axleSpacingMm;
            Pivoting = pivoting; WheelRadiusMm = wheelRadiusMm;
        }
        public IEnumerable<double> AxleOffsets()
        {
            int count = wheels / 2;
            for (int i = 0; i < count; i++) yield return offsetMm + (i - (count - 1) / 2.0) * axleSpacingMm;
        }
    }
    public class RollingStockModel
    {
        public string id = Guid.NewGuid().ToString("N");
        public string scaleId = "oo";
        public StockDefinition Definition { get; }
        public string Kind => Definition.Id;
        public string Label => Definition.Label;
        public bool Powered => Definition.Powered;
        public double CouplingSpanMm => Definition.CouplingSpanMm;
        public readonly List<BogieDefinition> bogies;
        protected RollingStockModel(StockDefinition definition)
        {
            Definition = definition;
            bogies = new List<BogieDefinition>(definition.RunningGear());
        }
        public TrackCursor cursor;
        public bool placed, dragging;
        public double speedMmPerSecond;
        public double maxSpeedMmPerSecond = 260, accelerationMmPerSecond2 = 180;
        public readonly List<TrackCursor> axles = new List<TrackCursor>();
        public double MotorDrive
        {
            get
            {
                double strongest=0;
                foreach(var bogie in bogies)foreach(double offset in bogie.AxleOffsets())
                    if(cursor.Offset(offset,out var axle))
                    {
                        double pickup=axle.track.PickupDrive(axle.distanceMm,axle.route)*axle.forward;
                        if(Math.Abs(pickup)>Math.Abs(strongest))strongest=pickup;
                    }
                return strongest;
            }
        }
        public bool CanOccupy(TrackCursor at, List<TrackCursor> output = null)
            => CanOccupy(at, out _, output);
        internal bool CanOccupy(TrackCursor at, out bool radiusLimited, List<TrackCursor> output = null)
        {
            radiusLimited = false;
            output?.Clear();
            if (at.track == null || at.track.spec.scaleId != scaleId) return false;
            foreach (var b in bogies) foreach (double offset in b.AxleOffsets())
            {
                if (!at.Offset(offset, out var axle) || (radiusLimited = !FitsRadius(axle)))
                {
                    output?.Clear();
                    return false;
                }
                output?.Add(axle);
            }
            return true;
        }
        bool FitsRadius(TrackCursor at)
            => at.track.spec.MinimumRadius(at.route) + 1e-8 >= Definition.MinimumRadiusMm;

        public bool TryRunningGearPose(BogieDefinition group, out TrackPoint3 pivot, out TrackVector3 direction)
        {
            pivot = default; direction = default;
            double half = (group.wheels / 2 - 1) * group.axleSpacingMm / 2;
            if (!cursor.Offset(group.offsetMm - half, out var rear) || !cursor.Offset(group.offsetMm + half, out var front))
                return false;
            var span = front.Position3D - rear.Position3D;
            pivot = rear.Position3D + span / 2;
            direction = half > 0 && span.Length > 1e-8 ? span.Normalized : rear.Tangent3D;
            return true;
        }

        public void BodyPose(out TrackPoint3 position, out TrackVector3 direction)
        {
            position = cursor.Position3D; direction = cursor.Tangent3D;
            // Keep the original chassis presentation for existing stock types.
            if (Kind == "locomotive" || Kind == "open-wagon" || Kind == "goods-van") return;
            BogieDefinition rear = null, front = null, fixedGroup = null;
            foreach (var group in bogies)
            {
                if (group.Pivoting)
                {
                    if (rear == null || group.offsetMm < rear.offsetMm) rear = group;
                    if (front == null || group.offsetMm > front.offsetMm) front = group;
                }
                else if (fixedGroup == null || group.wheels > fixedGroup.wheels) fixedGroup = group;
            }
            if (rear != null && front != rear && TryRunningGearPose(rear, out var a, out _) &&
                TryRunningGearPose(front, out var b, out _) && (b - a).Length > 1e-8)
            {
                direction = (b - a).Normalized;
                position = a + (b - a) / 2 - direction * ((rear.offsetMm + front.offsetMm) / 2);
            }
            else if (fixedGroup != null && TryRunningGearPose(fixedGroup, out var pivot, out var forward))
            {
                direction = forward;
                position = pivot - forward * fixedGroup.offsetMm;
            }
        }
        public bool Coupler(int end, out TrackCursor at) => cursor.Offset((end == 0 ? -1 : 1) * CouplingSpanMm / 2, out at);
        public void Tick(double seconds)
        {
            if (!placed || dragging || seconds <= 0) return;
            double target = Powered ? MotorDrive * maxSpeedMmPerSecond : 0;
            // Off and faults cut the motor immediately. Other speed changes have a short ramp.
            if (Math.Abs(target) < 1e-9) speedMmPerSecond = 0;
            else speedMmPerSecond += Math.Max(-accelerationMmPerSecond2 * seconds, Math.Min(accelerationMmPerSecond2 * seconds, target - speedMmPerSecond));
            double delta = speedMmPerSecond * seconds;
            if (cursor.Offset(delta, out var next) && CanOccupy(next)) cursor = next;
            else
            {
                // Stop at the exact safe boundary; no axle may leave the available rails.
                double lo = 0, hi = 1;
                for (int i = 0; i < 36; i++) { double mid = (lo + hi) / 2; if (cursor.Offset(delta * mid, out var trial) && CanOccupy(trial)) lo = mid; else hi = mid; }
                if (cursor.Offset(delta * lo, out var safe)) cursor = safe;
                speedMmPerSecond = 0;
            }
            CanOccupy(cursor, axles);
        }
    }
    public sealed class LocomotiveModel : RollingStockModel
    {
        public LocomotiveModel(string kind = "locomotive") : base(DefinitionFor(kind)) { }
        static StockDefinition DefinitionFor(string kind)
        {
            var definition = RollingStockCatalogue.Find(kind);
            return definition?.Powered == true ? definition : throw new ArgumentException("Unknown locomotive type.", nameof(kind));
        }
    }
    public sealed class WagonModel : RollingStockModel
    {
        public WagonModel(string kind = "open-wagon") : base(DefinitionFor(kind)) { }
        static StockDefinition DefinitionFor(string kind)
        {
            var definition = RollingStockCatalogue.Find(kind);
            return definition?.Powered == false ? definition : throw new ArgumentException("Unknown unpowered stock type.", nameof(kind));
        }
    }
}

