using System.Collections;
using DeskBuddy.Commands;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios
{
    /// <summary>
    /// T11 everyday commands from the dock: "come here" and "find my keyboard", each started with
    /// the robot docked on the original desk layout, as a user would ask. The robot lives on this
    /// desk: its map starts empty for the first trial and each later trial is a new session (what
    /// it would load after a restart: edges remembered, obstacles to be seen again). Every trial
    /// starts with the undock, which no other scenario covers. Scored on success and time, with the
    /// stalls and cliff stops on the way counted, because those are what make a trip slow.
    /// Pass rules were fixed before the first run.
    /// </summary>
    public class T11EverydayCommands : IScenario
    {
        /// <inheritdoc/>
        public string Id => IdOverride ?? "T11";

        /// <summary>D3 renumbers this D2 test (T11 is neck tracking there).</summary>
        public string IdOverride { get; set; }
        /// <inheritdoc/>
        public string FileName => "T11_everyday_commands";
        /// <inheritdoc/>
        public string Title => "Everyday commands from the dock: come here, find the keyboard";

        const int SpecTrials = 5;
        const float Timeout = 90f;
        const float ComeHereNear = 0.10f;      // m from the front spot (ground truth) that counts as "here"
        const float FoundNear = 0.35f;         // m from the keyboard's centre, as T7 uses for the phone
        const string Keyboard = "keyboard";

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            var csv = ctx.Csv(FileName, "task", "trial", "success", "seconds", "end_distance_mm", "stalls", "cliff_stops", "replans", "result");
            var s = ctx.Summary;
            s.Get(Id, "come here: success (%)", "≥ 80 %", m => m.Mean >= 80);
            s.Get(Id, "come here: time (s)", "mean ≤ 25", m => m.Mean <= 25);
            s.Get(Id, "find keyboard: success (%)", "≥ 80 %", m => m.Mean >= 80);
            s.Get(Id, "find keyboard: time (s)", "mean ≤ 45", m => m.Mean <= 45);
            s.Get(Id, "stalls per trial");
            s.Get(Id, "cliff stops per trial");
            int n = ctx.Trials(SpecTrials);
            ctx.ForgetMap();
            foreach (bool find in new[] { false, true })
            {
                string task = find ? "find keyboard" : "come here";
                for (int t = 0; t < n; t++)
                {
                    ctx.Progress?.Invoke($"{Id} {task} trial {t + 1}/{n}");
                    ctx.Desk.Restore();
                    ctx.BB.Map.StartNewSession();
                    ctx.BB.Memory.Data.objects.Clear();   // "find" has to search, not recall
                    yield return ctx.PlaceOnDock();
                    ctx.BeginTrial();
                    var cmd = find ? ctx.Submit(CommandType.Find, float.NaN, Keyboard) : ctx.Submit(CommandType.ComeHere);
                    yield return ctx.WaitDone(cmd, Timeout);
                    float secs = ctx.TrialTime;
                    // Ground truth, for scoring only.
                    var goal = find ? ctx.Desk.PositionOf("Keyboard") : ctx.Cfg.nav.frontSpot;
                    float dist = Vector2.Distance(ctx.TruePos, goal);
                    bool done = cmd.Status == CommandStatus.Completed;
                    bool success = find ? done && ctx.Saw("FOUND") && dist <= FoundNear : done && dist <= ComeHereNear;
                    int stalls = ctx.Count("STALLED"), cliffs = ctx.Count("CLIFF_FRONT") + ctx.Count("CLIFF_BACK");
                    int replans = ctx.Count("REPLAN");
                    s.Add(Id, $"{task}: success (%)", success ? 100 : 0);
                    if (success) s.Add(Id, $"{task}: time (s)", secs);
                    s.Add(Id, "stalls per trial", stalls);
                    s.Add(Id, "cliff stops per trial", cliffs);
                    csv.Row(task, t + 1, success, secs, dist * 1000f, stalls, cliffs, replans, cmd.Status + ": " + cmd.Detail);
                    ctx.Brain.Router.CancelAll("trial done");
                    ctx.EndTrial(t + 1);
                }
            }
            ctx.Desk.Restore();
            csv.Flush();
            s.Note(Id, "Each trial starts docked, as a new session on the robot's own map (empty for the first), so the robot " +
                       "first backs off the dock, and \"find\" starts with no memory of where the keyboard was. Times are only " +
                       "averaged over successful trials; the CSV has every trial with its stalls, cliff stops and replans.");
        }
    }
}
