using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ModelRailway
{
    [Serializable]
    public sealed class OperatingJobStep
    {
        public string id;
        public string instruction;
        public string condition;
        public string targetId;
        public string relatedId;
        public string[] stockIds;
        public string[] trackIds;
        public int route;
    }

    [Serializable]
    public sealed class OperatingJobDefinition
    {
        public int formatVersion = 1;
        public string id;
        public string title;
        public string description;
        public string layoutResource;
        public string locomotiveId;
        public string pointId;
        public string[] wagonIds;
        public string[] straightTrackIds;
        public OperatingJobStep[] steps;
        [NonSerialized] public string layoutJson;
    }

    public static class OperatingJobCatalogue
    {
        public static IReadOnlyList<OperatingJobDefinition> All
        {
            get
            {
                var result = new List<OperatingJobDefinition>();
                foreach (var asset in Resources.LoadAll<TextAsset>("Jobs"))
                {
                    if (asset.name.EndsWith("-layout", StringComparison.OrdinalIgnoreCase)) continue;
                    OperatingJobDefinition definition;
                    try { definition = JsonUtility.FromJson<OperatingJobDefinition>(asset.text); }
                    catch { continue; }
                    if (definition == null || definition.formatVersion != 1 || string.IsNullOrWhiteSpace(definition.id) || string.IsNullOrWhiteSpace(definition.title) ||
                        string.IsNullOrWhiteSpace(definition.layoutResource) || definition.steps == null || definition.steps.Length == 0 ||
                        definition.steps.Any(x => x == null || string.IsNullOrWhiteSpace(x.id) || string.IsNullOrWhiteSpace(x.instruction) || !SupportedCondition(x.condition)) ||
                        definition.steps.Select(x => x.id).Distinct().Count() != definition.steps.Length) continue;
                    var layout = Resources.Load<TextAsset>(definition.layoutResource);
                    if (layout == null) continue;
                    try { LayoutPersistence.Deserialize(layout.text); }
                    catch { continue; }
                    definition.layoutJson = layout.text;
                    result.Add(definition);
                }
                return result.OrderBy(x => x.title, StringComparer.OrdinalIgnoreCase).ToArray();
            }
        }

        static bool SupportedCondition(string condition) => condition == "point_route" || condition == "consist_complete" ||
            condition == "point_clear" || condition == "consist_clear" ||
            condition == "stock_on_tracks" || condition == "ramp_raised" || condition == "loco_detached" || condition == "loco_clear";

        public static OperatingJobDefinition Find(string id) => All.FirstOrDefault(x => x.id == id);
    }

    public sealed class OperatingJobProgress
    {
        public OperatingJobDefinition Definition { get; }
        public int CompletedSteps { get; private set; }
        public bool Complete => CompletedSteps >= Definition.steps.Length;
        public OperatingJobStep CurrentStep => Complete ? null : Definition.steps[CompletedSteps];

        public OperatingJobProgress(OperatingJobDefinition definition, LayoutSession session)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            if (session == null) throw new ArgumentNullException(nameof(session));
        }

        public void Tick(LayoutSession session)
        {
            while (!Complete && Satisfied(CurrentStep, session)) CompletedSteps++;
        }

        bool Satisfied(OperatingJobStep step, LayoutSession session)
        {
            switch (step.condition)
            {
                case "point_route":
                    var point = session.layout.tracks.FirstOrDefault(x => x.id == step.targetId && x.spec.IsPoint);
                    return point != null && point.selectedRoute == step.route;
                case "consist_complete":
                    var locomotive = FindStock(session, step.targetId);
                    if (locomotive == null || step.stockIds == null || step.stockIds.Length == 0) return false;
                    var consist = CouplingSystem.Component(locomotive, session.couplings);
                    bool locoHasDirectWagonCoupling = session.couplings.Any(link =>
                        link.a == locomotive && step.stockIds.Contains(link.b.id) || link.b == locomotive && step.stockIds.Contains(link.a.id));
                    return locoHasDirectWagonCoupling && step.stockIds.All(id => consist.Any(x => x.id == id));
                case "point_clear":
                    var clearPoint = session.layout.tracks.FirstOrDefault(x => x.id == step.targetId && x.spec.IsPoint);
                    return clearPoint != null && !TurnoutOperations.Occupied(clearPoint, step.stockIds.Select(id => FindStock(session, id)).Where(x => x != null));
                case "consist_clear":
                    var consistPoint = session.layout.tracks.FirstOrDefault(x => x.id == step.targetId && x.spec.IsPoint);
                    var consistStock = step.stockIds?.Select(id => FindStock(session, id)).ToArray();
                    return consistPoint != null && consistStock != null && consistStock.Length > 0 && consistStock.All(x => x != null && x.cursor.track != null && step.trackIds != null && step.trackIds.Contains(x.cursor.track.id)) && !TurnoutOperations.Occupied(consistPoint, consistStock);
                case "stock_on_tracks":
                    return step.stockIds.All(id =>
                    {
                        var stock = FindStock(session, id);
                        return stock != null && stock.cursor.track != null && step.trackIds != null && step.trackIds.Contains(stock.cursor.track.id);
                    });
                case "ramp_raised":
                    return session.ramps.Any(x => x.id == step.targetId && x.raised);
                case "loco_detached":
                    var detachedLoco = FindStock(session, step.targetId);
                    if (detachedLoco == null) return false;
                    var component = CouplingSystem.Component(detachedLoco, session.couplings);
                    if (component.Count != 1 || step.stockIds == null || step.stockIds.Length == 0) return false;
                    var firstWagon = FindStock(session, step.stockIds[0]);
                    if (firstWagon == null) return false;
                    var wagonGroup = CouplingSystem.Component(firstWagon, session.couplings);
                    return step.stockIds.All(id => wagonGroup.Any(x => x.id == id));
                case "loco_clear":
                    var clearLoco = FindStock(session, step.targetId);
                    var occupiedPoint = session.layout.tracks.FirstOrDefault(x => x.id == step.relatedId && x.spec.IsPoint);
                    return clearLoco != null && occupiedPoint != null && step.trackIds.Contains(clearLoco.cursor.track.id) && !TurnoutOperations.Occupied(occupiedPoint, new[] { clearLoco });
                default:
                    return false;
            }
        }

        static RollingStockModel FindStock(LayoutSession session, string id) => session.Stock.FirstOrDefault(x => x.id == id);
        static bool Connects(string a, string b, CouplerLink link) =>
            link.a.id == a && link.b.id == b || link.a.id == b && link.b.id == a;
    }
}
