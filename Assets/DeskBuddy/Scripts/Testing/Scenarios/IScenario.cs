using System.Collections;

namespace DeskBuddy.Testing.Scenarios
{
    /// <summary>One test scenario (T1..T10): runs its trials and adds metrics to the context.</summary>
    public interface IScenario
    {
        /// <summary>Short id, e.g. "T1".</summary>
        string Id { get; }
        /// <summary>File-friendly name, e.g. "T1_edge_safety".</summary>
        string FileName { get; }
        /// <summary>Human title.</summary>
        string Title { get; }
        /// <summary>Run all trials (a coroutine).</summary>
        IEnumerator Run(ScenarioContext ctx);
    }
}
