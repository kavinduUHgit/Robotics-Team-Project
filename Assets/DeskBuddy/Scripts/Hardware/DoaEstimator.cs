using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>One direction-of-arrival reading from the two-mic array (spec 6.10).</summary>
    public struct DoaReading
    {
        /// <summary>Someone is speaking.</summary>
        public bool Active;
        /// <summary>Azimuth relative to the head (deg, + = right, 0 = ahead).</summary>
        public float Theta;
        /// <summary>The mirror solution a two-mic array cannot tell apart (180° − θ, i.e. behind).</summary>
        public float Mirror;
        /// <summary>Confidence of <see cref="Theta"/> (0..1).</summary>
        public float Confidence;
        /// <summary>Confidence of <see cref="Mirror"/>.</summary>
        public float MirrorConfidence;
        /// <summary>Sound level at the mics (dB SPL).</summary>
        public float LevelDb;
    }

    /// <summary>
    /// Two microphones on a line can only measure the angle to the mic axis, so a talker at θ and one at 180° − θ
    /// sound the same. The estimator reports both, with the true side slightly favoured (head shadow).
    /// Pure maths: unit-tested.
    /// </summary>
    public static class DoaEstimator
    {
        /// <summary>Make a reading from the true azimuth (sim) and the noise draw.</summary>
        /// <param name="trueAzimuthDeg">Azimuth of the talker relative to the head (deg).</param>
        /// <param name="distanceM">Distance talker → head (m).</param>
        /// <param name="gaussian">A standard normal draw.</param>
        /// <param name="m">Mic config.</param>
        /// <param name="levelDbAt1m">Source level at 1 m (dB SPL); NaN = speech (the config's speech level).</param>
        public static DoaReading Estimate(float trueAzimuthDeg, float distanceM, float gaussian, HardwareConfigD3.MicSection m,
                                          float levelDbAt1m = float.NaN)
        {
            float at1m = float.IsNaN(levelDbAt1m) ? m.speechDbAt1m : levelDbAt1m;
            float level = at1m - 20f * Mathf.Log10(Mathf.Max(distanceM, 0.1f));
            float snr = level - m.noiseFloorDb;
            float theta = Mathf.DeltaAngle(0f, trueAzimuthDeg + gaussian * m.doaNoiseDeg);
            // Two mics measure sin(θ): fold to the front half-plane, then the mirror is 180° − θ.
            float front = Mathf.Abs(theta) <= 90f ? theta : Mathf.Sign(theta) * 180f - theta;
            float mirror = Mathf.DeltaAngle(0f, Mathf.Sign(front == 0f ? 1f : front) * 180f - front);
            bool behind = Mathf.Abs(Mathf.DeltaAngle(0f, trueAzimuthDeg)) > 90f;
            float conf = Mathf.Clamp01(snr / 30f);
            // The head shadows sound from behind a little: the true side gets 60 % of the confidence.
            float cFront = conf * (behind ? 0.4f : 0.6f), cBack = conf * (behind ? 0.6f : 0.4f);
            return new DoaReading { Active = true, Theta = front, Mirror = mirror, Confidence = cFront, MirrorConfidence = cBack, LevelDb = level };
        }

        /// <summary>Room noise level with nobody speaking (dB SPL).</summary>
        public static DoaReading Quiet(HardwareConfigD3.MicSection m) => new DoaReading { LevelDb = m.noiseFloorDb };
    }
}
