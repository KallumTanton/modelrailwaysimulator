using System.Collections.Generic;
using System.Linq;

namespace ModelRailway
{
    public sealed partial class RailwaySimulator
    {
        string followStockId;
        public RollingStockModel FollowTarget => followStockId == null ? null :
            Session.Stock.FirstOrDefault(stock => stock.id == followStockId && stock.placed && !stock.dragging);

        public void ToggleTrainFollow()
        {
            if (FollowTarget != null) { StopTrainFollow(); return; }
            var stock = Session.Stock.Where(v => v.placed && !v.dragging).ToList();
            var selectedStock = stock.FirstOrDefault(v => v.id == primarySelection);
            var locomotive = selectedStock == null ? stock.FirstOrDefault(v => v.Powered) :
                CouplingSystem.Component(selectedStock,Session.couplings).FirstOrDefault(v => v.Powered);
            Follow(locomotive ?? selectedStock ?? stock.FirstOrDefault(), true);
        }

        public void CycleFollowTrain(int direction)
        {
            var remaining = Session.Stock.Where(v => v.placed && !v.dragging).OrderByDescending(v => v.Powered).ToList();
            var trains = new List<List<RollingStockModel>>();
            while (remaining.Count != 0)
            {
                var train = CouplingSystem.Component(remaining[0], Session.couplings);
                trains.Add(train);
                remaining.RemoveAll(train.Contains);
            }
            if (trains.Count == 0) return;
            var current = FollowTarget;
            if (trains.Count == 1 && current != null) return;
            int index = trains.FindIndex(train => train.Contains(current));
            int next = index < 0 ? direction < 0 ? trains.Count - 1 : 0 : Wrap(index + direction, trains.Count);
            var target = trains[next].FirstOrDefault(v => v.Powered) ?? trains[next][0];
            Follow(target, current == null);
        }

        public void CycleFollowStock(int direction)
        {
            var current = FollowTarget;
            if (current == null) { ToggleTrainFollow(); return; }
            var component = CouplingSystem.Component(current, Session.couplings);
            if (component.Count <= 1) return;
            int Links(RollingStockModel vehicle) => Session.couplings.Count(c => c.a == vehicle || c.b == vehicle);
            var end = Session.Stock.FirstOrDefault(v => component.Contains(v) && Links(v) == 1) ?? current;
            var ordered = new List<RollingStockModel>();
            while (end != null && !ordered.Contains(end))
            {
                ordered.Add(end);
                end = Session.couplings.Select(link => link.a == end ? link.b : link.b == end ? link.a : null)
                    .FirstOrDefault(v => v != null && !ordered.Contains(v));
            }
            int index = ordered.IndexOf(current);
            if (index >= 0) Follow(ordered[Wrap(index + direction, ordered.Count)], false);
        }

        static int Wrap(int value, int count) => (value % count + count) % count;

        void Follow(RollingStockModel stock, bool zoom)
        {
            if (stock == null) return;
            followStockId = stock.id;
            if (zoom)
            {
                cameraDistance = 0.62f;
                cameraPitch = 39f;
            }
            UpdateFollowCamera();
        }

        void StopTrainFollow() => followStockId = null;

        void UpdateFollowCamera()
        {
            if (followStockId == null) return;
            var stock = FollowTarget;
            if (stock == null) { StopTrainFollow(); return; }
            stock.BodyPose(out var position, out _);
            cameraTarget = position.Render(RailVisual.RailTop + .022);
            UpdateCamera();
        }
    }
}
