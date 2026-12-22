using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Navigation
{
    /// <summary>
    /// Chooses where to explore next: casts rays from the robot over its map and scores each
    /// direction by the unvisited ground it reaches before hitting an obstacle, an edge or the
    /// inflated keep-out zone (unknown ground scores highest, ground only seen scores half).
    /// </summary>
    public static class FrontierPicker
    {
        const float UnknownScore = 1f;
        const float SeenFreeScore = 0.5f;

        /// <summary>Best heading (rad) to explore towards, or null if every direction is blocked or visited.</summary>
        public static float? PickHeading(Pose2D pose, CostMap map, NavConfig nav, System.Random random)
        {
            var grid = map.Grid;
            float best = 0f;
            float? bestHeading = null;
            float step = grid.CellSize;
            for (int k = 0; k < nav.frontierRays; k++)
            {
                // Small random offset so repeated picks from the same spot don't always tie the same way.
                float h = pose.Heading + (k + (float)random.NextDouble() * 0.5f) * (2f * Mathf.PI / nav.frontierRays);
                var dir = new Vector2(Mathf.Sin(h), Mathf.Cos(h));
                float score = 0f;
                for (float d = nav.robotRadius; d <= nav.frontierRange; d += step)
                {
                    var c = grid.ToCell(pose.Position + dir * d);
                    if (map.Cost(c.x, c.y) >= nav.tightCost) break;   // the body (not just its centre) must fit
                    if (grid.Visited(c.x, c.y)) continue;
                    score += grid.Get(c.x, c.y) == CellState.Unknown ? UnknownScore : SeenFreeScore;
                }
                if (score > best) { best = score; bestHeading = Pose2D.WrapAngle(h); }
            }
            return bestHeading;
        }

        /// <summary>
        /// The heading (rad) with the longest drive the whole body fits, nearest to straight ahead when several tie:
        /// the way out when there is nothing new to explore. Null if the robot is hemmed in.
        /// </summary>
        public static float? ClearestHeading(Pose2D pose, CostMap map, NavConfig nav)
        {
            var grid = map.Grid;
            float best = 0f;
            float? bestHeading = null;
            for (int k = 0; k < nav.frontierRays; k++)
            {
                // 0, +1, -1, +2, -2...: small turns first, so ties go to the smallest turn.
                float turn = ((k + 1) / 2) * (k % 2 == 1 ? 1f : -1f) * (2f * Mathf.PI / nav.frontierRays);
                float h = pose.Heading + turn, clear = 0f;
                var dir = new Vector2(Mathf.Sin(h), Mathf.Cos(h));
                for (float d = nav.robotRadius; d <= nav.frontierRange; d += grid.CellSize)
                {
                    var c = grid.ToCell(pose.Position + dir * d);
                    if (map.Cost(c.x, c.y) >= nav.tightCost) break;
                    clear = d;
                }
                if (clear > best + grid.CellSize * 0.5f) { best = clear; bestHeading = Pose2D.WrapAngle(h); }
            }
            return bestHeading;
        }
    }
}
