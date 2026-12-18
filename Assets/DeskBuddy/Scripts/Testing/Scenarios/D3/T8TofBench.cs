using System.Collections;
using DeskBuddy.Hardware;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios.D3
{
    /// <summary>
    /// T8 (D3) ToF bench: a flat board square-on at 10, 20, 40 and 80 cm in front of the VL53L8CX; per zone that sees
    /// the board, the reading against the true range along that zone (set-up and scoring use ground truth).
    /// </summary>
    public class T8TofBench : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T8";
        /// <inheritdoc/>
        public string FileName => "T8_tof";
        /// <inheritdoc/>
        public string Title => "ToF bench (per zone)";

        static readonly float[] Distances = { 0.1f, 0.2f, 0.4f, 0.8f };
        static readonly Vector3 BoardSize = new Vector3(0.6f, 0.4f, 0.01f);
        const int SpecFrames = 20;

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            var tof = D3Find.One<Tof8x8>();
            var s = ctx.Summary;
            if (tof == null) { s.Note(Id, "No ToF in this scene (D2?)."); yield break; }
            var props = GameObject.Find("Environment/Props");
            if (props != null) RandomDesk.SetAllActive(props.transform, false);
            var csv = ctx.Csv(FileName, "distance_m", "frame", "zone", "reading_mm", "true_mm", "status");
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "T8_Board";
            board.layer = LayerMask.NameToLayer("Environment");
            board.transform.localScale = BoardSize;
            D3Find.PlaceCentre(ctx, 90f);
            yield return new WaitForSeconds(0.5f);
            int frames = Mathf.Max(5, ctx.Trials(SpecFrames));
            foreach (float d in Distances)
            {
                ctx.Progress?.Invoke($"{Id} board at {d * 100f:0} cm");
                var origin = tof.transform.position;
                var fwd = Vector3.ProjectOnPlane(tof.transform.forward, Vector3.up).normalized;
                board.transform.SetPositionAndRotation(origin + fwd * (d + BoardSize.z * 0.5f), Quaternion.LookRotation(fwd));
                Physics.SyncTransforms();
                yield return new WaitForSeconds(0.3f);
                var err = s.Get(Id, $"{d * 100f:0} cm: zone error (mm)", $"|mean| ≤ {Tol(d):0}", m => System.Math.Abs(m.Mean) <= Tol(d));
                var seen = s.Get(Id, $"{d * 100f:0} cm: zones on board");
                for (int f = 0; f < frames; f++)
                {
                    int seq = tof.Latest.Sequence;
                    yield return ctx.WaitUntil(() => tof.Latest.Sequence != seq, 1f);
                    var fr = tof.Latest;
                    var floor = tof.Floor;
                    int onBoard = 0;
                    for (int z = 0; z < fr.RangeMm.Length; z++)
                    {
                        // True range along the zone's centre ray (ground truth: scoring only).
                        // A zone "sees the board" only if all its sub-rays do: at 80 cm the lower zones' cones also take in
                        // the desk in front, and a real VL53L8CX zone then reports that nearer return (not a ranging error).
                        if (!WholeZoneOnBoard(tof, floor, z, board)) continue;
                        var dir = tof.transform.TransformDirection(ZoneDir(floor, z));
                        if (!Physics.Raycast(tof.transform.position, dir, out var hit, 2f) || hit.collider.gameObject != board) continue;
                        onBoard++;
                        float trueMm = hit.distance * 1000f;
                        if (fr.Status[z] == TofZoneStatus.Valid) err.Values.Add(fr.RangeMm[z] - trueMm);
                        csv.Row(d, f, z, fr.RangeMm[z], trueMm, fr.Status[z]);
                    }
                    seen.Values.Add(onBoard);
                }
            }
            Object.Destroy(board);
            if (props != null) RandomDesk.SetAllActive(props.transform, true);
            csv.Flush();
            s.Note(Id, "Only zones whose whole cone (every sub-ray) is on the board are scored. Each zone that sees the board is compared with the true range along that zone's centre ray. The error is the " +
                       "modelled noise (3 mm + 1.5 % of range) plus the spread of the zone's sub-rays.");
        }

        static bool WholeZoneOnBoard(Tof8x8 tof, TofFloorModel floor, int zone, GameObject board)
        {
            int k = floor.SubRays * floor.SubRays;
            for (int i = 0; i < k; i++)
            {
                var dir = tof.transform.TransformDirection(floor.Directions[zone * k + i]);   // ground truth: scoring only
                if (!Physics.Raycast(tof.transform.position, dir, out var hit, 2f) || hit.collider.gameObject != board) return false;
            }
            return true;
        }

        static Vector3 ZoneDir(TofFloorModel floor, int zone)
        {
            int k = floor.SubRays * floor.SubRays;
            var sum = Vector3.zero;
            for (int i = 0; i < k; i++) sum += floor.Directions[zone * k + i];
            return sum.normalized;
        }

        /// <summary>Allowed mean error: 10 mm + 3 % of range.</summary>
        static float Tol(float d) => 10f + 30f * d;
    }
}
