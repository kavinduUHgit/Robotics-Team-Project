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
