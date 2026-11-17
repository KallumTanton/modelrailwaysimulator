using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ModelRailway
{
    /// <summary>Represents Operating Job Step data and behavior.</summary>
    [Serializable]
    public sealed class OperatingJobStep
    {
        /// <summary>Stable identifier for this operating Job Step.</summary>
        public string id;

        /// <summary>Instruction for this operating Job Step.</summary>
        public string instruction;

        /// <summary>Condition for this operating Job Step.</summary>
        public string condition;

        /// <summary>Target ID for this operating Job Step.</summary>
        public string targetId;

        /// <summary>Related ID for this operating Job Step.</summary>
        public string relatedId;

        /// <summary>Stock IDs for this operating Job Step.</summary>
        public string[] stockIds;

        /// <summary>Track IDs for this operating Job Step.</summary>
        public string[] trackIds;

        /// <summary>Analytic route index.</summary>
        public int route;
    }

    /// <summary>Describes a supported Operating Job.</summary>
    [Serializable]
    public sealed class OperatingJobDefinition
    {
        /// <summary>Format Version for this operating Job Definition.</summary>
        public int formatVersion = 1;

        /// <summary>Stable identifier for this operating Job Definition.</summary>
        public string id;

        /// <summary>Title for this operating Job Definition.</summary>
        public string title;

        /// <summary>Description for this operating Job Definition.</summary>
        public string description;

        /// <summary>Layout Resource for this operating Job Definition.</summary>
        public string layoutResource;

        /// <summary>Locomotive ID for this operating Job Definition.</summary>
        public string locomotiveId;

        /// <summary>Point ID for this operating Job Definition.</summary>
        public string pointId;

        /// <summary>Wagon IDs for this operating Job Definition.</summary>
        public string[] wagonIds;

        /// <summary>Straight Track IDs for this operating Job Definition.</summary>
        public string[] straightTrackIds;

        /// <summary>Steps for this operating Job Definition.</summary>
        public OperatingJobStep[] steps;

        /// <summary>Layout Json for this operating Job Definition.</summary>
        [NonSerialized]
        public string layoutJson;
    }

    /// <summary>Provides the supported operating-job instructions.</summary>
    public static class OperatingJobCatalogue
    {
        /// <summary>Gets all for operating Job Catalogue.</summary>
        /// <value>All for operating Job Catalogue.</value>
        public static IReadOnlyList<OperatingJobDefinition> All
        {
            get
            {
                var result = new List<OperatingJobDefinition>();
                foreach (var asset in Resources.LoadAll<TextAsset>("Jobs"))
                {
                    if (asset.name.EndsWith("-layout", StringComparison.OrdinalIgnoreCase))
                        continue;
                    OperatingJobDefinition definition;
                    try
                    {
                        definition = JsonUtility.FromJson<OperatingJobDefinition>(asset.text);
                    }
                    catch
                    {
                        continue;
                    }
                    if (
                        definition == null
                        || definition.formatVersion != 1
                        || string.IsNullOrWhiteSpace(definition.id)
                        || string.IsNullOrWhiteSpace(definition.title)
                        || string.IsNullOrWhiteSpace(definition.layoutResource)
                        || definition.steps == null
                        || definition.steps.Length == 0
                        || definition.steps.Any(x =>
                            x == null
                            || string.IsNullOrWhiteSpace(x.id)
                            || string.IsNullOrWhiteSpace(x.instruction)
                            || !SupportedCondition(x.condition)
                        )
                        || definition.steps.Select(x => x.id).Distinct().Count() != definition.steps.Length
                    )
                        continue;
                    var layout = Resources.Load<TextAsset>(definition.layoutResource);
                    if (layout == null)
                        continue;
                    try
                    {
                        LayoutPersistence.Deserialize(layout.text);
                    }
                    catch
                    {
                        continue;
                    }
                    definition.layoutJson = layout.text;
                    result.Add(definition);
                }
                return result.OrderBy(x => x.title, StringComparer.OrdinalIgnoreCase).ToArray();
            }
        }

        /// <summary>Checks whether supported Condition is allowed by the current model state.</summary>
        /// <param name="condition">Text used as the condition for this operation.</param>
        /// <returns>True when supported Condition holds; otherwise false.</returns>
        static bool SupportedCondition(string condition) =>
            condition == "point_route"
            || condition == "consist_complete"
            || condition == "point_clear"
            || condition == "consist_clear"
            || condition == "stock_on_tracks"
            || condition == "ramp_raised"
            || condition == "loco_detached"
            || condition == "loco_clear";

        /// <summary>Finds an operating-job definition by its stable identifier.</summary>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <returns>The Find Operating Job Definition returned by this operation.</returns>
        public static OperatingJobDefinition Find(string id) => All.FirstOrDefault(x => x.id == id);
    }

    /// <summary>Tracks the active step and completion state of an operating job.</summary>
    public sealed class OperatingJobProgress
    {
        /// <summary>Gets definition for operating Job Progress.</summary>
        /// <value>Definition for operating Job Progress.</value>
        public OperatingJobDefinition Definition { get; }

        /// <summary>Gets or sets completed Steps for operating Job Progress.</summary>
        /// <value>Completed Steps for operating Job Progress.</value>
        public int CompletedSteps { get; private set; }

        /// <summary>Gets complete for operating Job Progress.</summary>
        /// <value>Complete for operating Job Progress.</value>
        public bool Complete => CompletedSteps >= Definition.steps.Length;

        /// <summary>Gets current Step for operating Job Progress.</summary>
        /// <value>Current Step for operating Job Progress.</value>
        public OperatingJobStep CurrentStep => Complete ? null : Definition.steps[CompletedSteps];

        /// <summary>Creates a Operating Job Progress from the supplied values.</summary>
        /// <param name="definition">Operating Job Definition value supplied as definition.</param>
        /// <param name="session">Layout session to use.</param>
        public OperatingJobProgress(OperatingJobDefinition definition, LayoutSession session)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            if (session == null)
                throw new ArgumentNullException(nameof(session));
        }

        /// <summary>Updates tick for operating Job Progress.</summary>
        /// <param name="session">Layout session to use.</param>
        public void Tick(LayoutSession session)
        {
            while (!Complete && Satisfied(CurrentStep, session))
                CompletedSteps++;
        }

        /// <summary>Checks whether satisfied is allowed by the current model state.</summary>
        /// <param name="step">Spacing between terrain sample locations, in millimetres.</param>
        /// <param name="session">Layout session to use.</param>
        /// <returns>True when satisfied holds; otherwise false.</returns>
        bool Satisfied(OperatingJobStep step, LayoutSession session)
        {
            switch (step.condition)
            {
                case "point_route":
                    var point = session.layout.tracks.FirstOrDefault(x => x.id == step.targetId && x.spec.IsPoint);
                    return point != null && point.selectedRoute == step.route;
                case "consist_complete":
                    var locomotive = FindStock(session, step.targetId);
                    if (locomotive == null || step.stockIds == null || step.stockIds.Length == 0)
                        return false;
                    var consist = CouplingSystem.Component(locomotive, session.couplings);
                    bool locoHasDirectWagonCoupling = session.couplings.Any(link =>
                        link.a == locomotive && step.stockIds.Contains(link.b.id)
                        || link.b == locomotive && step.stockIds.Contains(link.a.id)
                    );
                    return locoHasDirectWagonCoupling && step.stockIds.All(id => consist.Any(x => x.id == id));
                case "point_clear":
                    var clearPoint = session.layout.tracks.FirstOrDefault(x => x.id == step.targetId && x.spec.IsPoint);
                    return clearPoint != null
                        && !TurnoutOperations.Occupied(
                            clearPoint,
                            step.stockIds.Select(id => FindStock(session, id)).Where(x => x != null)
                        );
                case "consist_clear":
                    var consistPoint = session.layout.tracks.FirstOrDefault(x =>
                        x.id == step.targetId && x.spec.IsPoint
                    );
                    var consistStock = step.stockIds?.Select(id => FindStock(session, id)).ToArray();
                    return consistPoint != null
                        && consistStock != null
                        && consistStock.Length > 0
                        && consistStock.All(x =>
                            x != null
                            && x.cursor.track != null
                            && step.trackIds != null
                            && step.trackIds.Contains(x.cursor.track.id)
                        )
                        && !TurnoutOperations.Occupied(consistPoint, consistStock);
                case "stock_on_tracks":
                    return step.stockIds.All(id =>
                    {
                        var stock = FindStock(session, id);
                        return stock != null
                            && stock.cursor.track != null
                            && step.trackIds != null
                            && step.trackIds.Contains(stock.cursor.track.id);
                    });
                case "ramp_raised":
                    return session.ramps.Any(x => x.id == step.targetId && x.raised);
                case "loco_detached":
                    var detachedLoco = FindStock(session, step.targetId);
                    if (detachedLoco == null)
                        return false;
                    var component = CouplingSystem.Component(detachedLoco, session.couplings);
                    if (component.Count != 1 || step.stockIds == null || step.stockIds.Length == 0)
                        return false;
                    var firstWagon = FindStock(session, step.stockIds[0]);
                    if (firstWagon == null)
                        return false;
                    var wagonGroup = CouplingSystem.Component(firstWagon, session.couplings);
                    return step.stockIds.All(id => wagonGroup.Any(x => x.id == id));
                case "loco_clear":
                    var clearLoco = FindStock(session, step.targetId);
                    var occupiedPoint = session.layout.tracks.FirstOrDefault(x =>
                        x.id == step.relatedId && x.spec.IsPoint
                    );
                    return clearLoco != null
                        && occupiedPoint != null
                        && step.trackIds.Contains(clearLoco.cursor.track.id)
                        && !TurnoutOperations.Occupied(occupiedPoint, new[] { clearLoco });
                default:
                    return false;
            }
        }

        /// <summary>Finds stock.</summary>
        /// <param name="session">Layout session to use.</param>
        /// <param name="id">Stable identifier of the item to use.</param>
        /// <returns>The Find Stock Rolling Stock Model returned by this operation.</returns>
        static RollingStockModel FindStock(LayoutSession session, string id) =>
            session.Stock.FirstOrDefault(x => x.id == id);

        /// <summary>Connects s.</summary>
        /// <param name="a">Text used as the a for this operation.</param>
        /// <param name="b">Text used as the b for this operation.</param>
        /// <param name="link">Coupler Link value supplied as link.</param>
        /// <returns>True when connects holds; otherwise false.</returns>
        static bool Connects(string a, string b, CouplerLink link) =>
            link.a.id == a && link.b.id == b || link.a.id == b && link.b.id == a;
    }
}
