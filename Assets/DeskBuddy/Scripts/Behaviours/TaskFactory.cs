using DeskBuddy.Brain;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Navigation;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// Builds the behaviour that carries out a command, and shared recipes like "dock and
    /// charge". Navigation is injected through <see cref="MakeTrip"/> so the planner-based
    /// GoTo (Phase 3) replaces the straight-line drive without touching the callers.
    /// </summary>
    public class TaskFactory
    {
        /// <summary>
        /// Builds a "go to this point (and face this heading)" behaviour.
        /// Default: straight-line DriveToPoint.
        /// </summary>
        public System.Func<BlackBoard, Vector2, float?, IBehaviour> MakeTrip;

        /// <summary>
        /// Builds the behaviour for commands handled by later phases (Find, GoTo to a named place).
        /// Returns null if the command can't be carried out.
        /// </summary>
        public System.Func<BlackBoard, Command, IBehaviour> MakeExtra;

        /// <summary>An explore run (0 = until stopped) that steers towards unmapped space.</summary>
        public IBehaviour MakeExploreRun(float seconds) => new ExploreBehaviour(seconds) { PickWanderHeading = PickWanderHeading };

        /// <summary>True for the object classes the robot can look for.</summary>
        public static bool IsObjectLabel(string label) =>
            !string.IsNullOrEmpty(label) && System.Linq.Enumerable.Contains(Commands.IntentPhrases.Objects.Values, label);

        /// <summary>Where Explore should head next (Phase 3: unvisited map cells), or null to wander.</summary>
        public System.Func<BlackBoard, float?> PickWanderHeading;

        /// <summary>Create a factory with the default straight-line trips.</summary>
        public TaskFactory()
        {
            MakeTrip = (bb, target, heading) => new DriveToPointBehaviour(target, bb.Config.behaviour.gotoTolerance,
                bb.Config.robot.speedNormal, heading, "GoTo");
        }

        /// <summary>The behaviour for a motion command, or null if it can't be done.</summary>
        public IBehaviour FromCommand(BlackBoard bb, Command c)
        {
            IBehaviour task = null;
            switch (c.Type)
            {
                case CommandType.Spin:
                    task = SpinBehaviour.By(c.HasValue ? c.Value : 360f, "Spin");
                    break;
                case CommandType.Turn:
                    task = SpinBehaviour.By(c.HasValue ? c.Value : 90f, "Turn");
                    break;
                case CommandType.Move:
                    task = new MoveExactBehaviour(c.HasValue ? c.Value : 0.1f);
                    break;
                case CommandType.Explore:
                    task = MakeExploreRun(c.HasValue ? c.Value : 0f);
                    break;
                case CommandType.Dock:
                    return DockAndCharge(true);
                case CommandType.ComeHere:
                    task = new ComeHereBehaviour(MakeTrip);
                    break;
                case CommandType.Dance:
                    task = new DanceBehaviour();
                    break;
                case CommandType.Sleep:
                    return new SleepBehaviour();
                case CommandType.Routine:
                    task = CompanionRoutines.Make(bb, this, c.Target, c.Value);
                    // Routines that go home must not be wrapped in an undock; the rest are.
                    if (c.Target == CompanionRoutines.FocusRest || c.Target == CompanionRoutines.Nap || c.Target == CompanionRoutines.Greet)
                        return task;
                    break;
                case CommandType.Find:
                    if (string.IsNullOrEmpty(c.Target)) break;
                    task = new FindBehaviour(c.Target, this);
                    break;
                case CommandType.GoTo:
                    switch (NamedPlaces.Resolve(c.Target, bb.Config.nav, bb.Memory, out var place, out var heading))
                    {
                        case NamedPlaces.Kind.Dock: return DockAndCharge(true);
                        case NamedPlaces.Kind.Spot: task = MakeTrip(bb, place, heading); break;
                        // An object: stop beside it, facing it.
                        case NamedPlaces.Kind.Object: task = new GoNearBehaviour(c.Target, place, this); break;
                        // An object we have never seen (or can't place): look for it.
                        default: task = IsObjectLabel(c.Target) ? new FindBehaviour(c.Target, this) : MakeExtra?.Invoke(bb, c); break;
                    }
                    break;
                default:
                    task = MakeExtra?.Invoke(bb, c);
                    break;
            }
            return task == null ? null : WithUndock(bb, task);
        }

        /// <summary>Dock, then charge (until full, or until a command arrives if <paramref name="yieldToCommands"/>).</summary>
        public IBehaviour DockAndCharge(bool yieldToCommands) =>
            new SequenceBehaviour("DockAndCharge", MakeDock != null ? MakeDock() : new DockBehaviour(this), new ChargingBehaviour(yieldToCommands));

        /// <summary>D3: makes the docking behaviour (docking v2 with the AprilTag); null = the DESKBUDDY dock behaviour.</summary>
        public System.Func<IBehaviour> MakeDock;

        /// <summary>If the robot is on the dock, or still between its rails, reverse off it first (it faces the dock wall).</summary>
        public IBehaviour WithUndock(BlackBoard bb, IBehaviour task)
        {
            float left = UndockBehaviour.DistanceLeft(bb);
            if (left <= 0f) return task;
            var undock = new UndockBehaviour(left);
            return new SequenceBehaviour(task.Name, undock, task);
        }
    }
}
