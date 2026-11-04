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
        public double Output => (int)direction * Math.Max(0, Math.Min(1, throttle));
    }
    // Ideal two-rail DC bus: voltage propagates through physical rail joiners.
    // Current is a documented simplified motor-load estimate, not a resistive circuit simulation.
    public sealed class AnalogueDcSystem : IElectricalSystem
    {
        public void Solve(LayoutModel layout, IReadOnlyList<ControllerModel> controllers, IReadOnlyList<LocomotiveModel> locos)
        {
            foreach (var t in layout.tracks) { t.drive = 0; t.fault = false; t.loaded = false; }
            foreach (var c in controllers) c.fault = false;
            var visited = new HashSet<TrackModel>();
            foreach (var seed in layout.tracks)
            {
                if (visited.Contains(seed)) continue;
                var orientation = new Dictionary<TrackModel, int> { [seed] = 1 };
                var queue = new Queue<TrackModel>(); queue.Enqueue(seed); bool fault = false;
                while (queue.Count > 0)
                {
                    var t = queue.Dequeue(); visited.Add(t);
                    for (int e = 0; e < 2; e++)
                    {
                        if (!t.links[e].HasValue) continue;
                        var next = t.links[e].Value;
                        int expected = orientation[t] * (e == next.end ? -1 : 1);
                        if (orientation.TryGetValue(next.track, out int actual)) { if (actual != expected) fault = true; }
                        else { orientation[next.track] = expected; queue.Enqueue(next.track); }
                    }
                }
                var supplies = new List<ControllerModel>(); double voltage = 0; bool hasVoltage = false;
                foreach (var c in controllers)
                {
                    if (c.feeder == null || !orientation.ContainsKey(c.feeder)) continue;
                    supplies.Add(c);
                    if (c.direction == TravelDirection.Off) continue; // centre-off is disconnected
                    double v = c.Output * c.feederPolarity * orientation[c.feeder];
                    if (hasVoltage && Math.Abs(v - voltage) > 0.0001) fault = true;
                    voltage = v; hasVoltage = true;
                }
                bool load = false;
                foreach (var loco in locos) if (loco.placed && orientation.ContainsKey(loco.cursor.track)) load = true;
                foreach (var pair in orientation) { pair.Key.drive = fault ? 0 : voltage * pair.Value; pair.Key.fault = fault; pair.Key.loaded = load && Math.Abs(voltage) > 0; }
                foreach (var c in supplies) c.fault = fault;
            }
        }
    }
    [Serializable]
    public sealed class BogieDefinition
    {
        public int wheels;
        public double offsetMm, axleSpacingMm;
        public BogieDefinition(int wheels, double offsetMm, double axleSpacingMm = 0)
        {
            if (wheels != 2 && wheels != 4) throw new ArgumentOutOfRangeException(nameof(wheels), "Only 2- and 4-wheel bogies are supported.");
            if (wheels == 4 && axleSpacingMm <= 0) throw new ArgumentOutOfRangeException(nameof(axleSpacingMm));
            this.wheels = wheels; this.offsetMm = offsetMm; this.axleSpacingMm = axleSpacingMm;
        }
        public IEnumerable<double> AxleOffsets()
        {
            if (wheels == 2) yield return offsetMm;
            else { yield return offsetMm - axleSpacingMm / 2; yield return offsetMm + axleSpacingMm / 2; }
        }
    }
    public class RollingStockModel
    {
        public string id = Guid.NewGuid().ToString("N");
        public string scaleId = "oo";
        public virtual string Kind => "locomotive";
        public virtual string Label => "0-4-0 tank locomotive";
        public virtual bool Powered => false;
        public virtual double CouplingSpanMm => 100;
        public readonly List<BogieDefinition> bogies = new List<BogieDefinition> { new BogieDefinition(4, 0, 32) };
        public TrackCursor cursor;
        public bool placed, dragging;
        public double speedMmPerSecond;
        public double maxSpeedMmPerSecond = 260, accelerationMmPerSecond2 = 180;
        public readonly List<TrackCursor> axles = new List<TrackCursor>();
        public bool CanOccupy(TrackCursor at, List<TrackCursor> output = null)
        {
            if (at.track == null || at.track.spec.scaleId != scaleId) return false;
            output?.Clear();
            foreach (var b in bogies) foreach (double offset in b.AxleOffsets())
            {
                if (!at.Offset(offset, out var axle)) return false;
                output?.Add(axle);
            }
            return true;
        }
        public bool Coupler(int end, out TrackCursor at) => cursor.Offset((end == 0 ? -1 : 1) * CouplingSpanMm / 2, out at);
        public void Tick(double seconds)
        {
            if (!placed || dragging || seconds <= 0) return;
            double target = Powered ? cursor.track.drive * cursor.forward * maxSpeedMmPerSecond : 0;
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
        public override bool Powered => true;
    }
    public sealed class WagonModel : RollingStockModel
    {
        public readonly string wagonKind;
        public override string Kind => wagonKind;
        public override string Label => wagonKind == "open-wagon" ? "Open mineral wagon" : "Covered goods van";
        public override double CouplingSpanMm => wagonKind == "open-wagon" ? 90 : 100;
        public WagonModel(string kind = "open-wagon")
        {
            if(kind != "open-wagon" && kind != "goods-van") throw new ArgumentException("Unknown wagon type.");
            wagonKind = kind; bogies.Clear(); bogies.Add(new BogieDefinition(4, 0, kind == "open-wagon" ? 36 : 42));
        }
    }
}

