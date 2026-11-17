using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace ModelRailway
{
    public sealed partial class RailwayHud
    {
        /// <summary>Represents Job Card data and behavior.</summary>
        sealed class JobCard
        {
            /// <summary>Definition for this job Card.</summary>
            public OperatingJobDefinition definition;

            /// <summary>Stores state and steps for job Card.</summary>
            public TMP_Text state,
                steps;

            /// <summary>Start for this job Card.</summary>
            public UnityEngine.UI.Button start;
        }

        /// <summary>Job Cards for this railway Hud.</summary>
        readonly Dictionary<string, JobCard> jobCards = new Dictionary<string, JobCard>();

        /// <summary>Builds jobs.</summary>
        /// <param name="parent">Transform value supplied as parent.</param>
        void BuildJobs(Transform parent)
        {
            Text("Jobs heading", parent, "OPERATING JOBS", 14, 0, 292, 34, 22, Palette.Accent);
            Text(
                "Jobs introduction",
                parent,
                "Follow a shunting plan using the track, locomotive, wagons and uncoupler provided.",
                14,
                42,
                292,
                54,
                14,
                Palette.Muted
            );
            var definitions = OperatingJobCatalogue.All;
            if (definitions.Count == 0)
            {
                Text(
                    "No jobs available",
                    parent,
                    "No operating jobs are available yet.",
                    14,
                    112,
                    292,
                    52,
                    15,
                    Palette.Muted
                );
                return;
            }

            float y = 112;
            foreach (var definition in definitions)
            {
                var card = new JobCard { definition = definition };
                Text("Job title " + definition.id, parent, definition.title, 14, y, 292, 32, 19, Palette.Paper);
                y += 38;
                Text(
                    "Job description " + definition.id,
                    parent,
                    definition.description,
                    14,
                    y,
                    292,
                    60,
                    14,
                    Palette.Muted
                );
                y += 68;
                card.state = Text(
                    "Job state " + definition.id,
                    parent,
                    "Ready to start",
                    14,
                    y,
                    292,
                    38,
                    14,
                    Palette.Accent
                );
                y += 42;
                card.steps = Text("Job steps " + definition.id, parent, "", 14, y, 292, 350, 14, Palette.Paper);
                y += 358;
                string jobId = definition.id;
                card.start = Button(
                    "Start job " + jobId,
                    parent,
                    "Start job",
                    14,
                    y,
                    292,
                    42,
                    () => sim.StartOperatingJob(jobId),
                    Palette.Green
                );
                y += 56;
                jobCards.Add(jobId, card);
            }
            RefreshJobs();
        }

        /// <summary>Refreshes jobs.</summary>
        public void RefreshJobs()
        {
            foreach (var pair in jobCards)
            {
                var card = pair.Value;
                var progress = sim.ActiveJob != null && sim.ActiveJob.Definition.id == pair.Key ? sim.ActiveJob : null;
                card.start.GetComponentInChildren<TMP_Text>().text = progress == null ? "Start job" : "Restart job";
                card.start.GetComponentInChildren<TMP_Text>().color = Palette.Paper;
                if (progress == null)
                {
                    card.state.text = "Ready to start";
                    card.steps.text = ObjectiveText(card.definition, 0);
                    continue;
                }
                card.state.text = progress.Complete
                    ? "JOB COMPLETE — all moves finished."
                    : "CURRENT MOVE  "
                        + (progress.CompletedSteps + 1)
                        + " / "
                        + card.definition.steps.Length
                        + "\n"
                        + progress.CurrentStep.instruction;
                card.state.color = progress.Complete ? Palette.Green : Palette.Accent;
                card.steps.text = ObjectiveText(card.definition, progress.CompletedSteps);
            }
        }

        /// <summary>Formats the operating-job steps as a numbered list with completed steps marked.</summary>
        /// <param name="definition">Operating Job Definition value supplied as definition.</param>
        /// <param name="completed">Completed index, count, or option used by this operation.</param>
        /// <returns>Numbered operating-job objective text with the completed count marked.</returns>
        static string ObjectiveText(OperatingJobDefinition definition, int completed)
        {
            var text = new StringBuilder();
            for (int i = 0; i < definition.steps.Length; i++)
            {
                if (i > 0)
                    text.Append('\n');
                text.Append(
                    i < completed ? "<color=#9BB78B>✓  "
                    : i == completed ? "<color=#E2A64A>▶  "
                    : "<color=#B8B5A9>·  "
                );
                text.Append(i + 1).Append(". ").Append(definition.steps[i].instruction).Append("</color>");
            }
            return text.ToString();
        }
    }
}
