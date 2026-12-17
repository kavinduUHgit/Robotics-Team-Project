using DeskBuddy.Firmware;
using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// The two N20 track motors, DRV8833 and encoders (spec 6.1, 6.8) as one device. The physics lives in
    /// <see cref="DcMotorModel"/> (V = I·R + k·ω, dead band, current limit, velocity drive on every link of a belt) and
    /// <see cref="WheelEncoder"/> (quantised counts with slip noise), both run by the firmware loop; this device exposes
    /// their readings, health and the motor power.
    /// </summary>
    public class TrackDrive : DeviceBehaviour
    {
        [Tooltip("Firmware loop that runs the motors.")] public FirmwareLoop firmware;

        /// <inheritdoc/>
        protected override string DefaultId => "tracks";

        /// <summary>Encoder counts, left track.</summary>
        public long CountsLeft => firmware != null && firmware.EncoderLeft != null ? firmware.EncoderLeft.Ticks : 0;
        /// <summary>Encoder counts, right track.</summary>
        public long CountsRight => firmware != null && firmware.EncoderRight != null ? firmware.EncoderRight.Ticks : 0;
        /// <summary>Track speed from the encoder, left (m/s).</summary>
        public float SpeedLeft => firmware != null && firmware.EncoderLeft != null ? firmware.EncoderLeft.Speed : 0f;
        /// <summary>Track speed from the encoder, right (m/s).</summary>
        public float SpeedRight => firmware != null && firmware.EncoderRight != null ? firmware.EncoderRight.Speed : 0f;
        /// <summary>Winding current, left (A).</summary>
        public float CurrentLeft => firmware != null && firmware.MotorLeft != null ? firmware.MotorLeft.WindingCurrent : 0f;
        /// <summary>Winding current, right (A).</summary>
        public float CurrentRight => firmware != null && firmware.MotorRight != null ? firmware.MotorRight.WindingCurrent : 0f;
        /// <summary>Battery current both motors draw (A).</summary>
        public float BatteryCurrent => firmware != null && firmware.MotorLeft != null ? firmware.MotorLeft.BatteryCurrent + firmware.MotorRight.BatteryCurrent : 0f;
    }
}
