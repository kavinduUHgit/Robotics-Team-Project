using System;
using DeskBuddy.Core;

namespace DeskBuddy.Motion
{
    /// <summary>One sample of a primitive: neck pose (deg, NaN = leave alone) and a body velocity.</summary>
    public struct PrimitiveFrame
    {
        /// <summary>Pan (deg, + = right) or NaN.</summary>
        public float Pan;
        /// <summary>Tilt (deg, + = up) or NaN.</summary>
        public float Tilt;
        /// <summary>Body speed (m/s).</summary>
        public float Linear;
        /// <summary>Body turn rate (rad/s, + = right).</summary>
        public float Angular;
    }

    /// <summary>
    /// A short expressive movement (nod, wiggle, bow, ...): a function of time. Head primitives only move the
    /// neck (run beside any motion action); body primitives also drive, and go through the safety veto like
    /// everything else.
    /// </summary>
    public class MotionPrimitive
    {
        readonly Func<float, PrimitiveFrame> _sample;

        /// <summary>Create a primitive.</summary>
        public MotionPrimitive(string name, float duration, bool body, Func<float, PrimitiveFrame> sample)
        {
            Name = name;
            Duration = duration;
            UsesBody = body;
            _sample = sample;
        }

        /// <summary>Name, e.g. nod_yes.</summary>
        public string Name { get; }

        /// <summary>Length (s).</summary>
        public float Duration { get; }

        /// <summary>True if it drives the body (needs the motion channel).</summary>
        public bool UsesBody { get; }

        /// <summary>The frame at time t (0..Duration).</summary>
        public PrimitiveFrame Sample(float t) => _sample(t < 0f ? 0f : t > Duration ? Duration : t);

        /// <summary>Body part of a frame as a motor request (careful mode: these are small moves near people).</summary>
        public static MotorRequest Drive(PrimitiveFrame f) => new MotorRequest(f.Linear, f.Angular, DriveMode.Careful);
    }
}
