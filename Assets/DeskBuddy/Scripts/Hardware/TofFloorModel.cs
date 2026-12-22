using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>Per-zone status of a ToF frame (the VL53L5CX's own target status, simplified).</summary>
    public enum TofZoneStatus : byte
    {
        /// <summary>Valid range.</summary>
        Valid = 0,
        /// <summary>No target within range.</summary>
        NoTarget = 1,
        /// <summary>Range too uncertain to report.</summary>
        SigmaFail = 2
    }

    /// <summary>
    /// Geometry of the 8×8 (or 4×4) ToF and its flat-desk "floor model" (spec 6.4): each zone's sub-ray directions in the
    /// sensor frame (+Z forward, +Y up), and the distance each zone should read on an empty flat desk given the mount height
    /// and pitch. <c>delta = measured − expected</c>: delta &lt; −15 mm means something stands on the desk (a 25 mm keyboard
    /// shows up); no return or delta &gt; +40 mm in the bottom row means the desk ends ahead (drop-off).
    /// Pure maths, no Unity objects: unit-tested.
    /// </summary>
    public class TofFloorModel
    {
        /// <summary>Zones per side (8 or 4).</summary>
        public readonly int Zones;
        /// <summary>Sub-rays per zone side.</summary>
        public readonly int SubRays;
        /// <summary>Sub-ray directions in the sensor frame, [zone * SubRays² + k]. Row 0 = top.</summary>
        public readonly Vector3[] Directions;
        /// <summary>Expected empty-desk range per zone (m); +∞ when the zone does not see the desk within range.</summary>
        public readonly float[] Expected;

        readonly float _height, _maxRange;

        /// <summary>Sensor height above the desk (m).</summary>
        public float MountHeight => _height;

        /// <summary>Build the model.</summary>
        /// <param name="zones">Zones per side.</param>
        /// <param name="subRays">Sub-rays per zone side.</param>
        /// <param name="fovDeg">Square field of view.</param>
        /// <param name="heightM">Sensor height above the desk.</param>
        /// <param name="pitchDeg">Mount pitch (negative = looking down).</param>
        /// <param name="maxRange">Longest reported range (m).</param>
        public TofFloorModel(int zones, int subRays, float fovDeg, float heightM, float pitchDeg, float maxRange)
        {
            Zones = zones;
            SubRays = Mathf.Max(1, subRays);
            _height = heightM;
            _maxRange = maxRange;
            int per = SubRays * SubRays;
            Directions = new Vector3[zones * zones * per];
            Expected = new float[zones * zones];
            float step = fovDeg / zones, sub = step / SubRays, half = fovDeg * 0.5f;
            var pitch = Quaternion.Euler(-pitchDeg, 0f, 0f);   // Unity: +X rotation pitches down, so negate
            for (int r = 0; r < zones; r++)
                for (int c = 0; c < zones; c++)
                {
                    int z = r * zones + c;
                    float best = float.PositiveInfinity;
                    for (int i = 0; i < SubRays; i++)
                        for (int j = 0; j < SubRays; j++)
                        {
                            float elev = half - r * step - (i + 0.5f) * sub;          // + = up
                            float azim = -half + c * step + (j + 0.5f) * sub;         // + = right
                            var local = Quaternion.Euler(-elev, azim, 0f) * Vector3.forward;
                            Directions[z * per + i * SubRays + j] = local;
                            float d = FloorDistance(pitch * local);
                            if (d < best) best = d;
                        }
                    Expected[z] = best <= maxRange ? best : float.PositiveInfinity;
                }
        }

        /// <summary>Range along a direction (mount frame, pitch applied) to a flat desk <c>height</c> below.</summary>
        public float FloorDistance(Vector3 dirWorldLevel) =>
            dirWorldLevel.y < -1e-5f ? _height / -dirWorldLevel.y : float.PositiveInfinity;

        /// <summary>Zone index.</summary>
        public int Index(int row, int col) => row * Zones + col;

        /// <summary>Measured − expected (m); NaN when either is missing.</summary>
        public float Delta(int zone, float measuredM, TofZoneStatus status)
        {
            float e = Expected[zone];
            if (status != TofZoneStatus.Valid || float.IsInfinity(e)) return float.NaN;
            return measuredM - e;
        }

        /// <summary>Something stands on the desk in this zone (delta below the obstacle threshold).</summary>
        public bool IsObstacle(int zone, float measuredM, TofZoneStatus status, float thresholdM)
        {
            if (status != TofZoneStatus.Valid) return false;
            float e = Expected[zone];
            // Zones that never see the desk: anything inside the range is an obstacle candidate.
            if (float.IsInfinity(e)) return measuredM < _maxRange;
            return measuredM - e < thresholdM;
        }

        /// <summary>
        /// How far short of the bare desk (m, positive) a zone must read before noise and body wobble can't explain it. At a
        /// shallow angle (far out) both grow: 48 cm away, a fixed 15 mm was only 1.5 sigma and drew walls on empty desk.
        /// </summary>
        public float DeskMargin(int zone, Vector2 noise, float sigmas, float wobbleDeg)
        {
            float e = Expected[zone];
            if (float.IsInfinity(e) || _height <= 0f) return 0f;
            return sigmas * NoiseSigma(e, noise) + e * e / _height * wobbleDeg * Mathf.Deg2Rad;
        }

        /// <summary>Bottom-row zone shows the desk ending (no return where the desk should be, or much farther).</summary>
        public bool IsDropOff(int zone, float measuredM, TofZoneStatus status, float thresholdM)
        {
            if (zone / Zones != Zones - 1) return false;
            float e = Expected[zone];
            if (float.IsInfinity(e)) return false;
            if (status == TofZoneStatus.NoTarget) return true;
            return status == TofZoneStatus.Valid && measuredM - e > thresholdM;
        }

        /// <summary>Range noise σ (m) for a range (spec: 3 mm + 1.5 %).</summary>
        public static float NoiseSigma(float rangeM, Vector2 noise) => noise.x + noise.y * rangeM;

        /// <summary>Max range for the ambient light level (bright light shortens it).</summary>
        public static float MaxRangeForLux(float lux, HardwareConfigD3.TofSection t) => lux > t.brightLux ? t.brightMaxRange : t.maxRange;
    }
}
