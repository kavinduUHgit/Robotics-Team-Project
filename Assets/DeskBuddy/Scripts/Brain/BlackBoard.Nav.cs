using System.Collections.Generic;
using DeskBuddy.Core;
using DeskBuddy.Memory;
using DeskBuddy.Navigation;
using UnityEngine;

namespace DeskBuddy.Brain
{
    /// <summary>Navigation and memory services on the blackboard (Phase 3).</summary>
    public partial class BlackBoard
    {
        /// <summary>The robot's occupancy grid (its own map, built from its sensors and odometry).</summary>
        public OccupancyGrid Map;

        /// <summary>Planning costs from the map.</summary>
        public CostMap Costs;

        /// <summary>A* planner on <see cref="Costs"/>.</summary>
        public AStarPlanner Planner;

        /// <summary>Long-term memory (name, stats, objects, mood), saved to disk.</summary>
        public RobotMemory Memory;

        /// <summary>The path being followed right now (start first), or null. For the minimap.</summary>
        public IReadOnlyList<Vector2> CurrentPath;

        /// <summary>A dock-marker sighting waiting to be fused (set by the marker detector, consumed each tick).</summary>
        public MarkerSighting? PendingMarker;

        /// <summary>The last marker sighting the localiser consumed (docking v2 servos on it).</summary>
        public MarkerSighting? LastMarker;

        /// <summary>When the pose was last corrected from the dock marker (s).</summary>
        public float LastFixTime = float.NegativeInfinity;

        /// <summary>Range of the last marker sighting that was fused (m).</summary>
        public float LastFixRange;

        /// <summary>Current position uncertainty of the pose estimate (m, 1σ).</summary>
        public float PoseSigma;

        /// <summary>
        /// True if the pose estimate is certain enough to plan a trip straight to the dock: just fixed
        /// from the marker, or not driven far (or bumped much) since the last fix or the dock.
        /// </summary>
        public bool PoseFixed => PoseSigma < Config.behaviour.dockFixMaxSigma;

        /// <summary>A point in the robot frame (forward, right; m) converted to the map frame with the pose estimate.</summary>
        public Vector2 RobotToMap(float forward, float right)
        {
            var p = Pose;
            var fwd = p.Forward;
            var rgt = new Vector2(Mathf.Cos(p.Heading), -Mathf.Sin(p.Heading));
            return p.Position + fwd * forward + rgt * right;
        }
    }
}
