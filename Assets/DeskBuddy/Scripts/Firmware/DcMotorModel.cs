using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Firmware
{
    /// <summary>
    /// Physics of one N20 gear motor behind its H-bridge, applied to a wheel's ArticulationBody (D2), or to
    /// every wheel link of one track side (D3: two sprockets + two road wheels, all on one belt).
    /// A DC motor has a straight-line torque/speed curve:
    ///     τ = τ_stall·(V/V_rated) − (τ_stall/ω_noload)·ω
    /// i.e. a velocity drive with target ω_noload·V/V_rated and damping τ_stall/ω_noload.
    /// One wheel: the PhysX drive is the motor. A track: PhysX cannot couple sibling links like a belt, so the motor
    /// and belt are a 1-DOF state ω_b (with the rotor inertia reflected through the gearbox), solved implicitly each
    /// step together with stiff velocity couplings to every link. A stalled wheel then stalls the belt and gets the
    /// motor's torque; a wheel off the ground cannot run ahead of the belt.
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
        float _beltOmega, _beltAngle;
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

        bool IsTrack => _links.Length > 1;

        /// <summary>Motor speed at the sprocket (rad/s, + = forward): what the encoder on the motor shaft sees.</summary>
        public float WheelOmega => IsTrack ? _beltOmega : JointVel(_wheel);

        /// <summary>Encoder angle at the sprocket (rad).</summary>
        public float WheelAngle => IsTrack ? _beltAngle : (_wheel != null && _wheel.dofCount > 0 ? _wheel.jointPosition[0] : 0f);

        /// <summary>Last torque the motor produced at the wheel (N·m).</summary>
        public float Torque { get; private set; }

        /// <summary>Last current in the motor winding (A).</summary>
        public float WindingCurrent { get; private set; }

        /// <summary>Last current drawn from the battery by this motor (A).</summary>
        public float BatteryCurrent { get; private set; }

        /// <summary>Winding current as a fraction of the rated stall current.</summary>
        public float CurrentFraction => _cfg.stallCurrent > 0f ? WindingCurrent / _cfg.stallCurrent : 0f;

        static float JointVel(ArticulationBody b) => b != null && b.dofCount > 0 ? b.jointVelocity[0] : 0f;

        /// <summary>Apply a PWM to the motor for the next physics steps.</summary>
        /// <param name="pwm">Duty -1..1 (sign = direction).</param>
        /// <param name="brake">Short the windings (strong electrical braking).</param>
        /// <param name="batteryVolts">Battery terminal voltage.</param>
        public void Apply(float pwm, bool brake, float batteryVolts)
        {
            if (_wheel == null) return;
            float omegaNoLoadRated = _cfg.maxWheelRPM * 2f * Mathf.PI / 60f;           // rad/s at rated V
            float backEmfDamping = _cfg.stallTorque / omegaNoLoadRated;                  // N·m per rad/s

            // Dead band: below it the motor cannot overcome its own friction.
            float magnitude = Mathf.Abs(pwm);
            float effective = magnitude <= _cfg.pwmDeadband ? 0f : (magnitude - _cfg.pwmDeadband) / (1f - _cfg.pwmDeadband);
            float vEff = Mathf.Sign(pwm) * effective * _cfg.MotorVoltage(batteryVolts);

            float targetOmega = omegaNoLoadRated * vEff / _cfg.ratedVoltage;
            float damping = backEmfDamping;
            if (!brake && effective <= 0f)
            {
                // Coasting (motor off, not shorted): only the gearbox friction holds the wheel.
                damping = backEmfDamping * 0.3f;
                targetOmega = 0f;
            }
            float forceLimit = _cfg.stallTorque * Mathf.Max(1f, _cfg.MotorVoltage(batteryVolts) / _cfg.ratedVoltage) * 1.2f;

            // Parked: the gearbox friction holds the wheel where it is (a velocity drive alone would let the robot
            // creep down the dock ramp).
            bool park = brake && Mathf.Abs(WheelOmega) < HoldBelowOmega;
            float torque = IsTrack ? ApplyTrack(targetOmega, damping, forceLimit, park) : ApplyWheel(targetOmega, damping, forceLimit, park);
            _holding = park;

            // Current: τ = Kt·I with Kt = τ_stall / I_stall (both at the wheel).
            Torque = torque;
            float kt = _cfg.stallTorque / Mathf.Max(1e-4f, _cfg.stallCurrent);
            bool powered = !brake && effective > 0f;
            WindingCurrent = powered ? _cfg.noLoadCurrent + Mathf.Abs(torque) / kt : 0f;
            // With PWM the battery only supplies current while the switch is on: I_batt ≈ duty·I_winding.
            BatteryCurrent = powered ? magnitude * WindingCurrent : 0f;
        }

        float ApplyWheel(float targetOmega, float damping, float forceLimit, bool park)
        {
            var drive = _wheel.xDrive;
            if (park && !_holding) _holdAnglesDeg[0] = _wheel.dofCount > 0 ? _wheel.jointPosition[0] * Mathf.Rad2Deg : 0f;
            drive.stiffness = park ? _cfg.gearboxHoldStiffness : 0f;
            drive.target = park ? _holdAnglesDeg[0] : drive.target;
            drive.damping = damping;
            drive.forceLimit = park ? _cfg.gearboxHoldTorque : forceLimit;
            drive.targetVelocity = targetOmega * Mathf.Rad2Deg;
            _wheel.xDrive = drive;
            return Mathf.Clamp(damping * (targetOmega - JointVel(_wheel)), -forceLimit, forceLimit);
        }

        float ApplyTrack(float targetOmega, float damping, float forceLimit, bool park)
        {
            float dt = Time.fixedDeltaTime;
            int n = _links.Length;
            float j = Mathf.Max(1e-6f, _cfg.trackBeltInertia);
            float dl = _cfg.trackBeltCoupling;
            float sum = 0f;
            foreach (var l in _links) sum += JointVel(l);

            float torque;
            if (park)
            {
                _beltOmega = 0f;
                torque = 0f;
            }
            else
            {
                // Implicit step of J·dω_b/dt = τ_motor(ω_b) − Σ D_l(ω_b − ω_i):
                // ω_b' (J + dt·D_m + dt·n·D_l) = J·ω_b + dt·(D_m·ω_t + D_l·Σω_i)
                float next = (j * _beltOmega + dt * (damping * targetOmega + dl * sum)) / (j + dt * damping + dt * n * dl);
                torque = damping * (targetOmega - next);
                if (Mathf.Abs(torque) > forceLimit)
                {
                    // Current limit: the motor torque is fixed at its cap.
                    torque = Mathf.Sign(torque) * forceLimit;
                    next = (j * _beltOmega + dt * (torque + dl * sum)) / (j + dt * n * dl);
                }
                _beltOmega = next;
            }
            _beltAngle += _beltOmega * dt;

            float holdShare = 1f / n;
            for (int i = 0; i < n; i++)
            {
                var link = _links[i];
                var drive = link.xDrive;
                if (park && !_holding) _holdAnglesDeg[i] = link.dofCount > 0 ? link.jointPosition[0] * Mathf.Rad2Deg : 0f;
                drive.stiffness = park ? _cfg.gearboxHoldStiffness * holdShare : 0f;
                drive.target = park ? _holdAnglesDeg[i] : drive.target;
                // The belt drags every wheel towards its speed; one wheel can take up to the whole motor torque.
                drive.damping = park ? damping * holdShare : dl;
                drive.forceLimit = park ? _cfg.gearboxHoldTorque * holdShare : forceLimit;
                drive.targetVelocity = park ? 0f : _beltOmega * Mathf.Rad2Deg;
                link.xDrive = drive;
            }
            return torque;
        }
    }
}
