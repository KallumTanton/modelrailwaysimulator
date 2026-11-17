using System;
using System.Collections.Generic;

namespace ModelRailway
{
    /// <summary>Defines the supported Travel Direction values.</summary>
    public enum TravelDirection
    {
        /// <summary>Represents the Left option in the containing type.</summary>
        Left = -1,

        /// <summary>Represents the Off option in the containing type.</summary>
        Off = 0,

        /// <summary>Represents the Right option in the containing type.</summary>
        Right = 1,
    }

    /// <summary>Defines electrical state for connected analytic rail routes.</summary>
    public interface IElectricalSystem
    {
        /// <summary>Updates solve for i Electrical System.</summary>
        /// <param name="layout">Layout model to use.</param>
        /// <param name="controllers">Collection of Controller Model values processed by this operation.</param>
        /// <param name="locos">Collection of Locomotive Model values processed by this operation.</param>
        void Solve(
            LayoutModel layout,
            IReadOnlyList<ControllerModel> controllers,
            IReadOnlyList<LocomotiveModel> locos
        );
    }

    /// <summary>Stores the authoritative Controller state.</summary>
    public sealed class ControllerModel
    {
        /// <summary>Stable identifier for this controller Model.</summary>
        public string id = Guid.NewGuid().ToString("N");

        /// <summary>Position in the layout coordinate frame, in millimetres.</summary>
        public MmPoint position;

        /// <summary>Feeder for this controller Model.</summary>
        public TrackModel feeder;

        /// <summary>Feeder Polarity for this controller Model.</summary>
        public int feederPolarity = 1;

        /// <summary>Direction for this controller Model.</summary>
        public TravelDirection direction;

        /// <summary>Throttle for this controller Model.</summary>
        public double throttle;

        /// <summary>Whether the through route is electrically faulted.</summary>
        public bool fault;

        /// <summary>Stores voltage Volts and current Amps for controller Model.</summary>
        public double voltageVolts,
            currentAmps;

        /// <summary>Gets output for controller Model.</summary>
        /// <value>Output for controller Model.</value>
        public double Output => (int)direction * Math.Max(0, Math.Min(1, throttle));
    }

    // Ideal two-rail DC bus: voltage propagates through physical rail joiners.
    // Current is a documented simplified motor-load estimate, not a resistive circuit simulation.
    /// <summary>Solves two-rail analogue DC voltage, polarity, and short-circuit state.</summary>
    public sealed class AnalogueDcSystem : IElectricalSystem
    {
        /// <summary>Returns ports from analogue DC System.</summary>
        /// <param name="track">Track model to use.</param>
        /// <param name="route">Analytic route index.</param>
        /// <returns>The collection of int values produced by this operation.</returns>
        static IEnumerable<int> Ports(TrackModel track, int route)
        {
            if (!track.spec.IsPoint || track.selectedRoute == route)
                yield return 0;
            yield return track.spec.RouteEnd(route);
        }

        /// <summary>Returns at End from analogue DC System.</summary>
        /// <param name="track">Track model to use.</param>
        /// <param name="end">Physical endpoint index.</param>
        /// <returns>The At End (Track Model track, int route) returned by this operation.</returns>
        static (TrackModel track, int route) AtEnd(TrackModel track, int end) =>
            (
                track,
                end == 0 ? track.selectedRoute
                : end == 2 ? 1
                : 0
            );

        /// <summary>Solves route voltage and faults for each connected analogue DC component.</summary>
        /// <param name="layout">Layout model to use.</param>
        /// <param name="controllers">Collection of Controller Model values processed by this operation.</param>
        /// <param name="locos">Collection of Locomotive Model values processed by this operation.</param>
        public void Solve(
            LayoutModel layout,
            IReadOnlyList<ControllerModel> controllers,
            IReadOnlyList<LocomotiveModel> locos
        )
        {
            foreach (var t in layout.tracks)
            {
                t.drive = 0;
                t.branchDrive = 0;
                t.fault = t.branchFault = t.loaded = t.branchLoaded = false;
            }
            foreach (var c in controllers)
            {
                c.fault = false;
                c.currentAmps = c.voltageVolts = 0;
            }
            var visited = new HashSet<(TrackModel track, int route)>();
            foreach (var track in layout.tracks)
                for (int route = 0; route < track.spec.RouteCount; route++)
                {
                    var seed = (track, route);
                    if (visited.Contains(seed))
                        continue;
                    var orientation = new Dictionary<(TrackModel track, int route), int> { { seed, 1 } };
                    var queue = new Queue<(TrackModel track, int route)>();
                    queue.Enqueue(seed);
                    bool fault = false;
                    while (queue.Count > 0)
                    {
                        var node = queue.Dequeue();
                        visited.Add(node);
                        foreach (int end in Ports(node.track, node.route))
                        {
                            var link = node.track.links[end];
                            if (!link.HasValue)
                                continue;
                            var other = link.Value;
                            var next = AtEnd(other.track, other.end);
                            int expected = orientation[node] * ((end == 0) == (other.end == 0) ? -1 : 1);
                            if (orientation.TryGetValue(next, out int actual))
                            {
                                if (actual != expected)
                                    fault = true;
                            }
                            else
                            {
                                orientation[next] = expected;
                                queue.Enqueue(next);
                            }
                        }
                    }
                    var supplies = new List<ControllerModel>();
                    double voltage = 0;
                    bool hasVoltage = false;
                    int activeSupplies = 0;
                    foreach (var c in controllers)
                    {
                        if (
                            c.feeder == null
                            || !orientation.TryGetValue((c.feeder, c.feeder.selectedRoute), out int polarity)
                        )
                            continue;
                        supplies.Add(c);
                        if (c.direction == TravelDirection.Off)
                            continue;
                        double v = c.Output * c.feederPolarity * polarity;
                        if (hasVoltage && Math.Abs(v - voltage) > 0.0001)
                            fault = true;
                        voltage = v;
                        hasVoltage = true;
                        activeSupplies++;
                    }
                    int loads = 0;
                    foreach (var loco in locos)
                    {
                        if (!loco.placed || loco.dragging)
                            continue;
                        bool pickup = false;
                        foreach (var bogie in loco.bogies)
                        foreach (double offset in bogie.AxleOffsets())
                            if (
                                loco.cursor.Offset(offset, out var axle)
                                && orientation.ContainsKey((axle.track, axle.route))
                                && !axle.track.DeadFrog(axle.distanceMm, axle.route)
                            )
                                pickup = true;
                        if (pickup)
                            loads++;
                    }
                    foreach (var pair in orientation)
                    {
                        var t = pair.Key.track;
                        double drive = fault ? 0 : voltage * pair.Value;
                        bool loaded = !fault && loads > 0 && Math.Abs(voltage) > 0;
                        if (pair.Key.route == 0)
                        {
                            t.drive = drive;
                            t.fault = fault;
                            t.loaded = loaded;
                        }
                        else
                        {
                            t.branchDrive = drive;
                            t.branchFault = fault;
                            t.branchLoaded = loaded;
                        }
                    }
                    foreach (var c in supplies)
                    {
                        c.fault = fault;
                        c.voltageVolts = fault ? 0 : Math.Abs(voltage) * 12;
                        c.currentAmps =
                            fault || c.direction == TravelDirection.Off
                                ? 0
                                : Math.Abs(voltage) * 0.25 * loads / Math.Max(1, activeSupplies);
                    }
                }
        }
    }

    /// <summary>Describes a supported Bogie.</summary>
    [Serializable]
    public sealed class BogieDefinition
    {
        /// <summary>Wheels for this bogie Definition.</summary>
        public int wheels;

        /// <summary>Stores offset millimetre and axle Spacing millimetre for bogie Definition.</summary>
        public double offsetMm,
            axleSpacingMm;

        /// <summary>Gets pivoting for bogie Definition.</summary>
        /// <value>Pivoting for bogie Definition.</value>
        public bool Pivoting { get; }

        /// <summary>Gets wheel Radius in millimetres.</summary>
        /// <value>Wheel Radius in millimetres.</value>
        public double WheelRadiusMm { get; }

        /// <summary>Creates a Bogie Definition from the supplied values.</summary>
        /// <param name="wheels">Wheels index, count, or option used by this operation.</param>
        /// <param name="offsetMm">offset in millimetres.</param>
        /// <param name="axleSpacingMm">axle Spacing in millimetres.</param>
        /// <param name="pivoting">Whether pivoting is enabled.</param>
        /// <param name="wheelRadiusMm">wheel Radius in millimetres.</param>
        public BogieDefinition(
            int wheels,
            double offsetMm,
            double axleSpacingMm = 0,
            bool pivoting = false,
            double wheelRadiusMm = 6.5
        )
        {
            if (wheels < 2 || wheels > (pivoting ? 6 : 8) || wheels % 2 != 0)
                throw new ArgumentOutOfRangeException(nameof(wheels));
            if (!double.IsFinite(offsetMm))
                throw new ArgumentOutOfRangeException(nameof(offsetMm));
            if (!double.IsFinite(axleSpacingMm) || (wheels > 2 && axleSpacingMm <= 0))
                throw new ArgumentOutOfRangeException(nameof(axleSpacingMm));
            if (!double.IsFinite(wheelRadiusMm) || wheelRadiusMm <= 0)
                throw new ArgumentOutOfRangeException(nameof(wheelRadiusMm));
            this.wheels = wheels;
            this.offsetMm = offsetMm;
            this.axleSpacingMm = axleSpacingMm;
            Pivoting = pivoting;
            WheelRadiusMm = wheelRadiusMm;
        }

        /// <summary>Returns axle Offsets from bogie Definition.</summary>
        /// <returns>The collection of double values produced by this operation.</returns>
        public IEnumerable<double> AxleOffsets()
        {
            int count = wheels / 2;
            for (int i = 0; i < count; i++)
                yield return offsetMm + (i - (count - 1) / 2.0) * axleSpacingMm;
        }
    }

    /// <summary>Stores the authoritative Rolling Stock state.</summary>
    public class RollingStockModel
    {
        /// <summary>Stable identifier for this rolling Stock Model.</summary>
        public string id = Guid.NewGuid().ToString("N");

        /// <summary>Stable identifier for the scale definition.</summary>
        public string scaleId = "oo";

        /// <summary>Gets definition for rolling Stock Model.</summary>
        /// <value>Definition for rolling Stock Model.</value>
        public StockDefinition Definition { get; }

        /// <summary>Gets kind for rolling Stock Model.</summary>
        /// <value>Kind for rolling Stock Model.</value>
        public string Kind => Definition.Id;

        /// <summary>Gets label for rolling Stock Model.</summary>
        /// <value>Label for rolling Stock Model.</value>
        public string Label => Definition.Label;

        /// <summary>Gets powered for rolling Stock Model.</summary>
        /// <value>Powered for rolling Stock Model.</value>
        public bool Powered => Definition.Powered;

        /// <summary>Gets coupling Span in millimetres.</summary>
        /// <value>Coupling Span in millimetres.</value>
        public double CouplingSpanMm => Definition.CouplingSpanMm;

        /// <summary>Bogies for this rolling Stock Model.</summary>
        public readonly List<BogieDefinition> bogies;

        /// <summary>Creates a Rolling Stock Model from the supplied values.</summary>
        /// <param name="definition">Stock Definition value supplied as definition.</param>
        protected RollingStockModel(StockDefinition definition)
        {
            Definition = definition;
            bogies = new List<BogieDefinition>(definition.RunningGear());
        }

        /// <summary>Cursor for this rolling Stock Model.</summary>
        public TrackCursor cursor;

        /// <summary>Stores placed and dragging for rolling Stock Model.</summary>
        public bool placed,
            dragging;

        /// <summary>Speed millimetre Per Second for this rolling Stock Model.</summary>
        public double speedMmPerSecond;

        /// <summary>Maximum speed and acceleration used to update vehicle motion.</summary>
        public double maxSpeedMmPerSecond = 260,
            accelerationMmPerSecond2 = 180;

        /// <summary>Axles for this rolling Stock Model.</summary>
        public readonly List<TrackCursor> axles = new List<TrackCursor>();

        /// <summary>Gets motor Drive for rolling Stock Model.</summary>
        /// <value>Motor Drive for rolling Stock Model.</value>
        public double MotorDrive
        {
            get
            {
                double strongest = 0;
                foreach (var bogie in bogies)
                foreach (double offset in bogie.AxleOffsets())
                    if (cursor.Offset(offset, out var axle))
                    {
                        double pickup = axle.track.PickupDrive(axle.distanceMm, axle.route) * axle.forward;
                        if (Math.Abs(pickup) > Math.Abs(strongest))
                            strongest = pickup;
                    }
                return strongest;
            }
        }

        /// <summary>Checks whether occupy.</summary>
        /// <param name="at">Track Cursor value supplied as at.</param>
        /// <param name="output">Collection of Track Cursor values processed by this operation.</param>
        /// <returns>True when can Occupy holds; otherwise false.</returns>
        public bool CanOccupy(TrackCursor at, List<TrackCursor> output = null) => CanOccupy(at, out _, output);

        /// <summary>Checks whether occupy.</summary>
        /// <param name="at">Track Cursor value supplied as at.</param>
        /// <param name="radiusLimited">Output bool stored in radius Limited.</param>
        /// <param name="output">Collection of Track Cursor values processed by this operation.</param>
        /// <returns>True when can Occupy holds; otherwise false.</returns>
        internal bool CanOccupy(TrackCursor at, out bool radiusLimited, List<TrackCursor> output = null)
        {
            radiusLimited = false;
            output?.Clear();
            if (at.track == null || at.track.spec.scaleId != scaleId)
                return false;
            foreach (var b in bogies)
            foreach (double offset in b.AxleOffsets())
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

        /// <summary>Checks whether radius.</summary>
        /// <param name="at">Track Cursor value supplied as at.</param>
        /// <returns>True when fits Radius holds; otherwise false.</returns>
        bool FitsRadius(TrackCursor at) => at.track.spec.MinimumRadius(at.route) + 1e-8 >= Definition.MinimumRadiusMm;

        /// <summary>Attempts to running Gear Pose.</summary>
        /// <param name="group">Bogie Definition value supplied as group.</param>
        /// <param name="pivot">Output Track Point3 stored in pivot.</param>
        /// <param name="direction">Output Track Vector3 stored in direction.</param>
        /// <returns>True when running Gear Pose succeeds; otherwise false.</returns>
        public bool TryRunningGearPose(BogieDefinition group, out TrackPoint3 pivot, out TrackVector3 direction)
        {
            pivot = default;
            direction = default;
            double half = (group.wheels / 2 - 1) * group.axleSpacingMm / 2;
            if (
                !cursor.Offset(group.offsetMm - half, out var rear)
                || !cursor.Offset(group.offsetMm + half, out var front)
            )
                return false;
            var span = front.Position3D - rear.Position3D;
            pivot = rear.Position3D + span / 2;
            direction = half > 0 && span.Length > 1e-8 ? span.Normalized : rear.Tangent3D;
            return true;
        }

        /// <summary>Updates body Pose for rolling Stock Model.</summary>
        /// <param name="position">Output Track Point3 stored in position.</param>
        /// <param name="direction">Output Track Vector3 stored in direction.</param>
        public void BodyPose(out TrackPoint3 position, out TrackVector3 direction)
        {
            position = cursor.Position3D;
            direction = cursor.Tangent3D;
            // Keep the original chassis presentation for existing stock types.
            if (Kind == "locomotive" || Kind == "open-wagon" || Kind == "goods-van")
                return;
            BogieDefinition rear = null,
                front = null,
                fixedGroup = null;
            foreach (var group in bogies)
            {
                if (group.Pivoting)
                {
                    if (rear == null || group.offsetMm < rear.offsetMm)
                        rear = group;
                    if (front == null || group.offsetMm > front.offsetMm)
                        front = group;
                }
                else if (fixedGroup == null || group.wheels > fixedGroup.wheels)
                    fixedGroup = group;
            }
            if (
                rear != null
                && front != rear
                && TryRunningGearPose(rear, out var a, out _)
                && TryRunningGearPose(front, out var b, out _)
                && (b - a).Length > 1e-8
            )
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

        /// <summary>Checks whether coupler is allowed by the current model state.</summary>
        /// <param name="end">Physical endpoint index.</param>
        /// <param name="at">Output Track Cursor stored in at.</param>
        /// <returns>True when coupler holds; otherwise false.</returns>
        public bool Coupler(int end, out TrackCursor at) =>
            cursor.Offset((end == 0 ? -1 : 1) * CouplingSpanMm / 2, out at);

        /// <summary>Updates tick for rolling Stock Model.</summary>
        /// <param name="seconds">Numeric seconds supplied to this operation.</param>
        public void Tick(double seconds)
        {
            if (!placed || dragging || seconds <= 0)
                return;
            double target = Powered ? MotorDrive * maxSpeedMmPerSecond : 0;
            // Off and faults cut the motor immediately. Other speed changes have a short ramp.
            if (Math.Abs(target) < 1e-9)
                speedMmPerSecond = 0;
            else
                speedMmPerSecond += Math.Max(
                    -accelerationMmPerSecond2 * seconds,
                    Math.Min(accelerationMmPerSecond2 * seconds, target - speedMmPerSecond)
                );
            double delta = speedMmPerSecond * seconds;
            if (cursor.Offset(delta, out var next) && CanOccupy(next))
                cursor = next;
            else
            {
                // Stop at the exact safe boundary; no axle may leave the available rails.
                double lo = 0,
                    hi = 1;
                for (int i = 0; i < 36; i++)
                {
                    double mid = (lo + hi) / 2;
                    if (cursor.Offset(delta * mid, out var trial) && CanOccupy(trial))
                        lo = mid;
                    else
                        hi = mid;
                }
                if (cursor.Offset(delta * lo, out var safe))
                    cursor = safe;
                speedMmPerSecond = 0;
            }
            CanOccupy(cursor, axles);
        }
    }

    /// <summary>Stores the authoritative Locomotive state.</summary>
    public sealed class LocomotiveModel : RollingStockModel
    {
        /// <summary>Creates a Locomotive Model from the supplied values.</summary>
        /// <param name="kind">Text used as the kind for this operation.</param>
        public LocomotiveModel(string kind = "locomotive")
            : base(DefinitionFor(kind)) { }

        /// <summary>Returns definition For from locomotive Model.</summary>
        /// <param name="kind">Text used as the kind for this operation.</param>
        /// <returns>The Definition For Stock Definition returned by this operation.</returns>
        static StockDefinition DefinitionFor(string kind)
        {
            var definition = RollingStockCatalogue.Find(kind);
            return definition?.Powered == true
                ? definition
                : throw new ArgumentException("Unknown locomotive type.", nameof(kind));
        }
    }

    /// <summary>Stores the authoritative Wagon state.</summary>
    public sealed class WagonModel : RollingStockModel
    {
        /// <summary>Creates a Wagon Model from the supplied values.</summary>
        /// <param name="kind">Text used as the kind for this operation.</param>
        public WagonModel(string kind = "open-wagon")
            : base(DefinitionFor(kind)) { }

        /// <summary>Returns definition For from wagon Model.</summary>
        /// <param name="kind">Text used as the kind for this operation.</param>
        /// <returns>The Definition For Stock Definition returned by this operation.</returns>
        static StockDefinition DefinitionFor(string kind)
        {
            var definition = RollingStockCatalogue.Find(kind);
            return definition?.Powered == false
                ? definition
                : throw new ArgumentException("Unknown unpowered stock type.", nameof(kind));
        }
    }
}
