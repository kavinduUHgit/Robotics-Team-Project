using DeskBuddy.Behaviours;
using DeskBuddy.Core;
using DeskBuddy.Memory;
using DeskBuddy.Navigation;
using UnityEngine;

namespace DeskBuddy.Brain
{
    /// <summary>
    /// Brain, part 2: the map (built from the robot's own sensors), the planner wired into every
    /// trip, and long-term memory (loaded on start, saved on docking and when Play stops).
    /// </summary>
    public partial class RobotBrain
    {
        MapBuilder _mapBuilder;
        float _lastOdoDistance;

        /// <summary>The robot's name (from memory, else the personality config).</summary>
        public string RobotName => BlackBoard?.Memory != null ? BlackBoard.Memory.Data.robotName : Cfg.personality.robotName;

        void SetupNavigationAndMemory(DeskBuddyConfig cfg)
        {
            var bb = BlackBoard;
            bb.Map = new OccupancyGrid(cfg.nav);
            bb.Costs = new CostMap(bb.Map, cfg.nav);
            bb.Planner = new AStarPlanner(bb.Costs, cfg.nav);
            // The robot's own dock, from its drawing: the rails are too low for the LiDAR to map.
            if (cfg.nav.dockFootprint != null)
                foreach (var box in cfg.nav.dockFootprint) bb.Costs.AddFixedKeepOut(bb.DockPose, box);
            _mapBuilder = new MapBuilder();

            bb.Memory = new RobotMemory(RobotMemory.DefaultPath, cfg.personality.robotName);
            bool loaded = bb.Memory.Load(bb.Map, out string detail);
            EventBus.Publish(RobotEventType.Memory, loaded ? "MEMORY_LOADED" : "MEMORY_NEW", $"Memory: {detail}");
            // Tests only: the desk outline is given instead of learnt.
            if (cfg.nav.assumeDeskBoundsKnown) bb.Map.AddKnownBounds(cfg.nav.deskMin, cfg.nav.deskMax);

            // Every trip now plans a path on the map instead of driving straight.
            Tasks.MakeTrip = (b, target, heading) => new GoToBehaviour(target, heading, b.Config.robot.speedNormal);
            Tasks.PickWanderHeading = b => FrontierPicker.PickHeading(b.Pose, b.Costs, b.Config.nav, b.Random);
            _lastOdoDistance = Odometry.TotalDistance;
        }

        void UpdateNavigationAndMemory(BlackBoard bb)
        {
            _mapBuilder.Update(bb);
            float d = Odometry.TotalDistance;
            bb.Memory.Data.stats.distanceDriven += Mathf.Max(0f, d - _lastOdoDistance);
            _lastOdoDistance = d;
        }

        void OnRobotEvent(RobotEvent e)
        {
            var mem = BlackBoard?.Memory;
            if (mem == null) return;
            switch (e.Code)
            {
                case "DOCKED":
                    mem.Data.stats.docks++;
                    SaveMemory("docked");
                    break;
                case "ACCEPTED":
                    mem.Data.stats.commands++;
                    break;
                case "CLIFF_FRONT":
                case "CLIFF_BACK":
                    mem.Data.stats.fallsPrevented++;
                    break;
            }
        }

        /// <summary>Save memory and the map now.</summary>
        public void SaveMemory(string why)
        {
            var bb = BlackBoard;
            if (bb?.Memory == null) return;
            bool ok = bb.Memory.Save(bb.Map, out string detail);
            EventBus.Publish(RobotEventType.Memory, ok ? "MEMORY_SAVED" : "MEMORY_ERROR", $"Memory {detail} ({why})");
        }

        /// <summary>Forget everything: delete the memory file, clear the map, reset stats and name.</summary>
        public void ForgetEverything()
        {
            var bb = BlackBoard;
            if (bb?.Memory == null) return;
            bb.Memory.Forget(bb.Map);
            if (Cfg.nav.assumeDeskBoundsKnown) bb.Map.AddKnownBounds(Cfg.nav.deskMin, Cfg.nav.deskMax);
            EventBus.Publish(RobotEventType.Memory, "MEMORY_FORGOTTEN", "Forgot everything: map, objects and stats");
        }

        void OnApplicationQuit() => SaveMemory("quitting");
    }
}
