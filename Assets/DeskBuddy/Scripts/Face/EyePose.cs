using System;
using UnityEngine;

namespace DeskBuddy.Face
{
    /// <summary>Eye outline shapes beyond the default rounded rectangle.</summary>
    public enum EyeShape { Rounded, Heart, Cross, Closed }

    /// <summary>One eye's parameters (spec 9.1). Pixels on the 128×64 panel, angles in degrees.</summary>
    [Serializable]
    public struct EyeParams
    {
        [Tooltip("Offset from the eye's home position (px).")] public Vector2 offset;
        [Tooltip("Width (px).")] public float width;
        [Tooltip("Height (px).")] public float height;
        [Tooltip("Corner radius (px).")] public float radius;
        [Tooltip("Upper lid: fraction of the height covered (0..1).")] [Range(0f, 1f)] public float upperLid;
        [Tooltip("Upper lid angle (deg, + = inner corner down: angry; - = outer corner down: sad/worried).")] public float lidAngle;
        [Tooltip("Lower lid: fraction covered from below (0..1).")] [Range(0f, 1f)] public float lowerLid;
        [Tooltip("Happy arc: an ellipse cut from below (0 = none, 1 = thin ^).")] [Range(0f, 1f)] public float arc;
        [Tooltip("Pupil (dark dot) offset (px).")] public Vector2 pupil;
        [Tooltip("Pupil radius (px, 0 = solid eye).")] public float pupilRadius;
        [Tooltip("Vertical squash/stretch (1 = none).")] public float squash;
        [Tooltip("Slant: rotate the whole eye (deg).")] public float slant;
        [Tooltip("Brightness 0..1.")] [Range(0f, 1f)] public float brightness;

        /// <summary>The neutral eye.</summary>
        public static EyeParams Neutral => new EyeParams { width = 26f, height = 30f, radius = 8f, squash = 1f, brightness = 1f };

        /// <summary>Blend two eyes.</summary>
        public static EyeParams Lerp(EyeParams a, EyeParams b, float t) => new EyeParams
        {
            offset = Vector2.LerpUnclamped(a.offset, b.offset, t), width = Mathf.LerpUnclamped(a.width, b.width, t),
            height = Mathf.LerpUnclamped(a.height, b.height, t), radius = Mathf.LerpUnclamped(a.radius, b.radius, t),
            upperLid = Mathf.LerpUnclamped(a.upperLid, b.upperLid, t), lidAngle = Mathf.LerpUnclamped(a.lidAngle, b.lidAngle, t),
            lowerLid = Mathf.LerpUnclamped(a.lowerLid, b.lowerLid, t), arc = Mathf.LerpUnclamped(a.arc, b.arc, t),
            pupil = Vector2.LerpUnclamped(a.pupil, b.pupil, t), pupilRadius = Mathf.LerpUnclamped(a.pupilRadius, b.pupilRadius, t),
            squash = Mathf.LerpUnclamped(a.squash, b.squash, t), slant = Mathf.LerpUnclamped(a.slant, b.slant, t),
            brightness = Mathf.LerpUnclamped(a.brightness, b.brightness, t)
        };
    }

    /// <summary>Both eyes plus the global face parameters.</summary>
    [Serializable]
    public struct EyePose
    {
        public EyeParams left;
        public EyeParams right;
        [Tooltip("Distance between eye centres (px).")] public float spacing;
        [Tooltip("Whole-face tilt (deg, + = clockwise).")] public float tilt;
        [Tooltip("Face vertical offset (px, + = down).")] public float rise;
        [Tooltip("Shape of both eyes.")] public EyeShape shape;
        [Tooltip("Scanline flicker strength (0..1).")] [Range(0f, 1f)] public float scanline;

        /// <summary>The neutral face.</summary>
        public static EyePose Neutral => new EyePose { left = EyeParams.Neutral, right = EyeParams.Neutral, spacing = 48f };

        /// <summary>Blend two poses (the shape switches at the half-way point).</summary>
        public static EyePose Lerp(EyePose a, EyePose b, float t) => new EyePose
        {
            left = EyeParams.Lerp(a.left, b.left, t), right = EyeParams.Lerp(a.right, b.right, t),
            spacing = Mathf.LerpUnclamped(a.spacing, b.spacing, t), tilt = Mathf.LerpUnclamped(a.tilt, b.tilt, t),
            rise = Mathf.LerpUnclamped(a.rise, b.rise, t), shape = t < 0.5f ? a.shape : b.shape,
            scanline = Mathf.LerpUnclamped(a.scanline, b.scanline, t)
        };

        /// <summary>Same pose mirrored left/right (for asymmetric emotions looking the other way).</summary>
        public EyePose Mirrored()
        {
            var m = this;
            m.left = right;
            m.right = left;
            m.left.offset.x = -right.offset.x;
            m.right.offset.x = -left.offset.x;
            m.tilt = -tilt;
            return m;
        }
    }

    /// <summary>Easing curves for pose blends.</summary>
    public static class Ease
    {
        /// <summary>Smooth in-out (cubic).</summary>
        public static float InOut(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
        }

        /// <summary>Overshoot (back-out), lively for surprise.</summary>
        public static float BackOut(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }
    }
}
