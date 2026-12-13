using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>
    /// A pose on the desk plane: position (x, z) in metres and heading in radians.
    /// Heading 0 faces +Z (towards the wall); +π/2 faces +X. This matches Unity's yaw, so
    /// a positive turn rate (MotorRequest.Angular &gt; 0) increases the heading.
    /// </summary>
    [System.Serializable]
    public struct Pose2D
    {
        /// <summary>X position in metres.</summary>
        public float X;
        /// <summary>Z position in metres.</summary>
        public float Z;
        /// <summary>Heading in radians, kept in (-π, π].</summary>
        public float Heading;

        /// <summary>Create a pose; the heading is wrapped to (-π, π].</summary>
        public Pose2D(float x, float z, float heading)
        {
            X = x;
            Z = z;
            Heading = WrapAngle(heading);
        }

        /// <summary>Position as a Vector2 (x, z).</summary>
        public Vector2 Position => new Vector2(X, Z);

        /// <summary>Unit vector the robot is facing, in (x, z).</summary>
        public Vector2 Forward => new Vector2(Mathf.Sin(Heading), Mathf.Cos(Heading));

        /// <summary>Heading in degrees (for display).</summary>
        public float HeadingDeg => Heading * Mathf.Rad2Deg;

        /// <summary>Build a pose from a Unity transform (used by simulators and tests only).</summary>
        public static Pose2D FromTransform(Transform t)
        {
            var f = t.forward;
            return new Pose2D(t.position.x, t.position.z, Mathf.Atan2(f.x, f.z));
        }

        /// <summary>Heading (rad) that points from this pose towards a target point.</summary>
        public float BearingTo(Vector2 target)
        {
            var d = target - Position;
            return Mathf.Atan2(d.x, d.y);
        }

        /// <summary>Signed angle (rad) the robot must turn to face the target; positive = turn right.</summary>
        public float RelativeBearingTo(Vector2 target) => WrapAngle(BearingTo(target) - Heading);

        /// <summary>Wrap any angle to (-π, π].</summary>
        public static float WrapAngle(float a)
        {
            // Mathf.Repeat keeps this stable for very large angles (no while loops).
            a = Mathf.Repeat(a + Mathf.PI, 2f * Mathf.PI) - Mathf.PI;
            return a <= -Mathf.PI ? a + 2f * Mathf.PI : a;
        }

        /// <inheritdoc/>
        public override string ToString() => $"({X:F3}, {Z:F3}, {HeadingDeg:F1}°)";
    }
}
