using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Firmware
{
    /// <summary>
    /// Physics of one N20 gear motor behind its H-bridge, applied to a wheel's ArticulationBody, or to
    /// every wheel link of one track side (D3: two sprockets + two road wheels, all on one belt). The
    /// torque is shared equally between the links, so the side as a whole behaves like one motor.
    /// A DC motor has a straight-line torque/speed curve:
    ///     τ = τ_stall·(V/V_rated) − (τ_stall/ω_noload)·ω
    /// which is exactly a velocity drive with target ω_noload·V/V_rated and damping τ_stall/ω_noload.
    /// So the PhysX drive reproduces the real motor (including stalling) without a custom solver.
    /// </summary>
    /// <remarks>
    /// Units (measured in this project): ArticulationDrive.targetVelocity is in deg/s for a revolute
    /// joint, damping in N·m per rad/s, forceLimit and driveForce in N·m.
    /// </remarks>
    public class DcMotorModel
    {
        const float HoldBelowOmega = 0.5f;   // rad/s: slower than this, a braked wheel is "parked"

        readonly RobotConfig _cfg;
        readonly ArticulationBody _wheel;
        readonly ArticulationBody[] _links;
        readonly float[] _holdAnglesDeg;
        bool _holding;

        /// <summary>Wire a motor model to one wheel, or to all the wheel links of a track side.</summary>
        /// <param name="cfg">Motor and gearbox numbers.</param>
        /// <param name="wheels">The driven links; the first one is the encoder's (sprocket) link.</param>
        public DcMotorModel(RobotConfig cfg, params ArticulationBody[] wheels)
        {
            _cfg = cfg;
            int n = 0;
            if (wheels != null) foreach (var w in wheels) if (w != null) n++;
            _links = new ArticulationBody[n];
            int i = 0;
            if (wheels != null) foreach (var w in wheels) if (w != null) _links[i++] = w;
            _wheel = n > 0 ? _links[0] : null;
            _holdAnglesDeg = new float[n];
        }

        /// <summary>Wheel angular speed from the physics (rad/s, + = forward).</summary>
        public float WheelOmega => Mean(true);

        /// <summary>Wheel angle from the physics (rad).</summary>
        public float WheelAngle => Mean(false);

        /// <summary>
        /// Mean joint speed or angle of the side's links. With one wheel that is the wheel; on a track it is
        /// where the belt is (PhysX links are independent, a real belt makes them turn together).
        /// </summary>
        float Mean(bool velocity)
        {
            if (_wheel == null) return 0f;
            float sum = 0f;
            int n = 0;
            foreach (var l in _links)
            {
                if (l.dofCount == 0) continue;
                sum += velocity ? l.jointVelocity[0] : l.jointPosition[0];
                n++;
            }
            return n > 0 ? sum / n : 0f;
        }

        /// <summary>Last torque the motor produced at the wheel (N·m).</summary>
        public float Torque { get; private set; }

        /// <summary>Last current in the motor winding (A).</summary>
        public float WindingCurrent { get; private set; }

        /// <summary>Last current drawn from the battery by this motor (A).</summary>
        public float BatteryCurrent { get; private set; }

        /// <summary>Winding current as a fraction of the rated stall current.</summary>
        public float CurrentFraction => _cfg.stallCurrent > 0f ? WindingCurrent / _cfg.stallCurrent : 0f;

        /// <summary>Apply a PWM to the motor for the next physics steps.</summary>
        /// <param name="pwm">Duty -1..1 (sign = direction).</param>
        /// <param name="brake">Short the windings (strong electrical braking).</param>
        /// <param name="batteryVolts">Battery terminal voltage.</param>
        public void Apply(float pwm, bool brake, float batteryVolts)
        {
            if (_wheel == null) return;
            float omegaNoLoadRated = _cfg.maxWheelRPM * 2f * Mathf.PI / 60f;           // rad/s at rated V
            float backEmfDamping = _cfg.stallTorque / omegaNoLoadRated;                  // N·m per rad/s

            // Dead band: below about 15 % PWM the motor cannot overcome its own friction.
            float magnitude = Mathf.Abs(pwm);
            float effective = magnitude <= _cfg.pwmDeadband ? 0f : (magnitude - _cfg.pwmDeadband) / (1f - _cfg.pwmDeadband);
            float vEff = Mathf.Sign(pwm) * effective * _cfg.MotorVoltage(batteryVolts);

            float targetOmega = omegaNoLoadRated * vEff / _cfg.ratedVoltage;
            float damping = backEmfDamping;
            if (!brake && effective <= 0f)
            {
                // Coasting (motor off, not shorted): only the N20's 1:150 gearbox friction holds the wheel.
                damping = backEmfDamping * 0.3f;
                targetOmega = 0f;
            }
            float forceLimit = _cfg.stallTorque * Mathf.Max(1f, _cfg.MotorVoltage(batteryVolts) / _cfg.ratedVoltage) * 1.2f;

            // Parked: the gearbox friction holds the wheel where it is (a velocity drive alone
            // would let the robot creep down the dock ramp).
            bool park = brake && Mathf.Abs(WheelOmega) < HoldBelowOmega;
            float share = 1f / _links.Length;   // a track's torque is spread over its wheel links
            for (int i = 0; i < _links.Length; i++)
            {
                var link = _links[i];
                var drive = link.xDrive;
                if (park && !_holding) _holdAnglesDeg[i] = link.dofCount > 0 ? link.jointPosition[0] * Mathf.Rad2Deg : 0f;
                drive.stiffness = park ? _cfg.gearboxHoldStiffness * share : 0f;
                drive.target = park ? _holdAnglesDeg[i] : drive.target;
                drive.damping = damping * share;
                drive.forceLimit = (park ? _cfg.gearboxHoldTorque : forceLimit) * share;
                drive.targetVelocity = targetOmega * Mathf.Rad2Deg;
                link.xDrive = drive;
            }
            _holding = park;

            // Current: τ = Kt·I with Kt = τ_stall / I_stall (both at the wheel).
            float torque = Mathf.Clamp(damping * (targetOmega - WheelOmega), -forceLimit, forceLimit);
            Torque = torque;
            float kt = _cfg.stallTorque / Mathf.Max(1e-4f, _cfg.stallCurrent);
            bool powered = !brake && effective > 0f;
            WindingCurrent = powered ? _cfg.noLoadCurrent + Mathf.Abs(torque) / kt : 0f;
            // With PWM the battery only supplies current while the switch is on: I_batt ≈ duty·I_winding.
            BatteryCurrent = powered ? magnitude * WindingCurrent : 0f;
        }
    }
}
