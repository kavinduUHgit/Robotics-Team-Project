using System.Collections.Generic;
using DeskBuddy.Core;

namespace DeskBuddy.Testing
{
    /// <summary>
    /// Logs every robot event of every trial to <c>&lt;scenario&gt;_events.csv</c> (trial, time
    /// since trial start, type, code, message), so a failed trial can be read back step by step.
    /// </summary>
    public class TrialLogger
    {
        readonly CsvWriter _csv;
        int _rows;

        /// <summary>Start the event log for one scenario.</summary>
        public TrialLogger(string folder, string scenario)
        {
            _csv = new CsvWriter(System.IO.Path.Combine(folder, scenario + "_events.csv"), "trial", "t_s", "type", "code", "message");
        }

        /// <summary>Rows written so far.</summary>
        public int Rows => _rows;

        /// <summary>Append one trial's events (times relative to <paramref name="trialStart"/>).</summary>
        public void Trial(int trial, float trialStart, IReadOnlyList<RobotEvent> events)
        {
            foreach (var e in events)
            {
                _csv.Row(trial, e.Time - trialStart, e.Type.ToString(), e.Code, e.Message);
                _rows++;
            }
            _csv.Flush();   // after every trial, so an aborted run still leaves its log
        }
    }
}
