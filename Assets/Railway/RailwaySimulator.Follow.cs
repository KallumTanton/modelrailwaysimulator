using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    public sealed partial class RailwaySimulator
    {
        /// <summary>Follow Stock ID for this railway Simulator.</summary>
        string followStockId;

        /// <summary>Gets placed stock model followed by the workshop camera, or null.</summary>
        /// <value>Placed stock model followed by the workshop camera, or null.</value>
        public RollingStockModel FollowTarget =>
            followStockId == null
                ? null
                : Session.Stock.FirstOrDefault(stock => stock.id == followStockId && stock.placed && !stock.dragging);

        /// <summary>Starts following the selected train or stops following the current train.</summary>
        public void ToggleTrainFollow()
        {
            if (FollowTarget != null)
            {
                StopTrainFollow();
                return;
            }
            var stock = Session.Stock.Where(v => v.placed && !v.dragging).ToList();
            var selectedStock = stock.FirstOrDefault(v => v.id == primarySelection);
            var locomotive =
                selectedStock == null
                    ? stock.FirstOrDefault(v => v.Powered)
                    : CouplingSystem.Component(selectedStock, Session.couplings).FirstOrDefault(v => v.Powered);
            Follow(locomotive ?? selectedStock ?? stock.FirstOrDefault(), true);
        }

        /// <summary>Moves camera follow to the previous or next placed coupled train.</summary>
        /// <param name="direction">Step direction: negative for previous/lower and positive for next/higher.</param>
        public void CycleFollowTrain(int direction)
        {
            var remaining = Session
                .Stock.Where(v => v.placed && !v.dragging)
                .OrderByDescending(v => v.Powered)
                .ToList();
            var trains = new List<List<RollingStockModel>>();
            while (remaining.Count != 0)
            {
                var train = CouplingSystem.Component(remaining[0], Session.couplings);
                trains.Add(train);
                remaining.RemoveAll(train.Contains);
            }
            if (trains.Count == 0)
                return;
            var current = FollowTarget;
            if (trains.Count == 1 && current != null)
                return;
            int index = trains.FindIndex(train => train.Contains(current));
            int next =
                index < 0
                    ? direction < 0
                        ? trains.Count - 1
                        : 0
                    : Wrap(index + direction, trains.Count);
            var target = trains[next].FirstOrDefault(v => v.Powered) ?? trains[next][0];
            Follow(target, current == null);
        }

        /// <summary>Moves camera follow to the previous or next vehicle within the followed consist.</summary>
        /// <param name="direction">Step direction: negative for previous/lower and positive for next/higher.</param>
        public void CycleFollowStock(int direction)
        {
            var current = FollowTarget;
            if (current == null)
            {
                ToggleTrainFollow();
                return;
            }
            var component = CouplingSystem.Component(current, Session.couplings);
            if (component.Count <= 1)
                return;
            int Links(RollingStockModel vehicle) => Session.couplings.Count(c => c.a == vehicle || c.b == vehicle);
            var end = Session.Stock.FirstOrDefault(v => component.Contains(v) && Links(v) == 1) ?? current;
            var ordered = new List<RollingStockModel>();
            while (end != null && !ordered.Contains(end))
            {
                ordered.Add(end);
                end = Session
                    .couplings.Select(link =>
                        link.a == end ? link.b
                        : link.b == end ? link.a
                        : null
                    )
                    .FirstOrDefault(v => v != null && !ordered.Contains(v));
            }
            int index = ordered.IndexOf(current);
            if (index >= 0)
                Follow(ordered[Wrap(index + direction, ordered.Count)], false);
        }

        /// <summary>Wraps an integer index into the range from zero to count minus one.</summary>
        /// <param name="value">Integer value to wrap into the valid index range.</param>
        /// <param name="count">Number of valid indices in the range.</param>
        /// <returns>Index wrapped into the inclusive range from zero to count minus one.</returns>
        static int Wrap(int value, int count) => (value % count + count) % count;

        /// <summary>Sets the followed stock ID and optionally frames it with the camera.</summary>
        /// <param name="stock">Stock model whose ID becomes the camera-follow target.</param>
        /// <param name="zoom">Whether zoom is enabled.</param>
        void Follow(RollingStockModel stock, bool zoom)
        {
            if (stock == null)
                return;
            followStockId = stock.id;
            if (zoom)
            {
                cameraDistance = 0.62f;
                cameraPitch = 39f;
            }
            UpdateFollowCamera();
        }

        /// <summary>Stops train Follow.</summary>
        void StopTrainFollow() => followStockId = null;

        /// <summary>Updates follow Camera.</summary>
        void UpdateFollowCamera()
        {
            if (followStockId == null)
                return;
            var stock = FollowTarget;
            if (stock == null)
            {
                StopTrainFollow();
                return;
            }
            stock.BodyPose(out var position, out _);
            cameraTarget = position.Render(RailVisual.RailTop + .022);
            UpdateCamera();
        }
    }
}
