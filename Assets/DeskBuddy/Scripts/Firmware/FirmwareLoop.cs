using System;
using DeskBuddy.Core;
using DeskBuddy.Sensors;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Firmware
{
    /// <summary>
    /// The on-board microcontroller program (D2: "Arduino Nano" at 50 Hz; D3: RP2040 at 200 Hz, one tick per
    /// physics step; the rate is SimConfig.firmwareHz, run by an accumulator inside FixedUpdate): sample sensors → count encoders → battery → stall check → SafetyVeto
    /// → motor driver → motors, then send telemetry. It is also the robot end of the Bluetooth
    /// link (IRobotLink): the brain sends MotorRequests here and reads Telemetry.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public partial class FirmwareLoop : ConfiguredBehaviour, IRobotLink
    {
        [Header("Wheels")]
        public ArticulationBody wheelLeft;
        public ArticulationBody wheelRight;
        [Tooltip("D3 tracks: the other wheel links on the left belt, driven together with wheelLeft (the encoder's sprocket).")]
        public ArticulationBody[] trackLinksLeft = new ArticulationBody[0];
        [Tooltip("D3 tracks: the other wheel links on the right belt.")]
        public ArticulationBody[] trackLinksRight = new ArticulationBody[0];

        [Header("Sensors")]
        public SonarHCSR04 sonar;
        public CliffSensor cliffLeft;
        public CliffSensor cliffRight;
        public CliffSensor cliffBack;
        [Tooltip("D3: rear-right cliff sensor (cliffBack is then rear-left). Either one counts as a rear cliff.")]
        public CliffSensor cliffBackRight;
        public IRBeaconReceiver irReceiver;
        [Tooltip("Point under the robot where its charge pads touch the dock contacts.")]
        public Transform chargePads;

        [Header("Start state")]
        [Tooltip("Battery state of charge when Play starts (0..1).")]
        [Range(0f, 1f)] public float initialStateOfCharge = 1f;

        /// <inheritdoc/>
        public event Action<Telemetry> TelemetryReceived;

        /// <inheritdoc/>
        public Telemetry Latest { get; private set; }

        /// <summary>The battery physics (tests and the demo may change its charge).</summary>
        public BatteryModel Battery { get; private set; }

        /// <summary>The safety layer.</summary>
        public SafetyVeto Veto { get; private set; }

        /// <summary>Heading integrated from the encoders (rad). Used by the veto's "turned away" rule.</summary>
        public float EncoderHeading { get; private set; }

        /// <summary>Left motor model (TrackDrive device reads it).</summary>
        public DcMotorModel MotorLeft => _motorLeft;
        /// <summary>Right motor model.</summary>
        public DcMotorModel MotorRight => _motorRight;
        /// <summary>Left encoder.</summary>
        public WheelEncoder EncoderLeft => _encLeft;
        /// <summary>Right encoder.</summary>
        public WheelEncoder EncoderRight => _encRight;

        /// <summary>Distance integrated from the encoders (m, signed).</summary>
        public float EncoderDistance { get; private set; }

        /// <summary>Firmware ticks since Play started.</summary>
        public long TickCount { get; private set; }

        /// <inheritdoc/>
        public bool EStopLatched => Veto != null && Veto.EStopLatched;

        MotorDriver _driver;
        DcMotorModel _motorLeft, _motorRight;
        WheelEncoder _encLeft, _encRight;
        StallDetector _stall;
        SlipDetector _slip;
        LowPassFilter _voltage, _current;
        System.Random _adcNoise;
        ISensor[] _sensors;
        DockStation _chargingAt;
        MotorRequest _request;
        float _lastRequestTime = float.NegativeInfinity;
        float _accumulator;
        long _lastTicksLeft, _lastTicksRight;

        void Awake()
        {
            var c = Cfg;
            _driver = new MotorDriver(c.robot);
            _motorLeft = new DcMotorModel(c.robot, TrackSide(wheelLeft, trackLinksLeft));
            _motorRight = new DcMotorModel(c.robot, TrackSide(wheelRight, trackLinksRight));
            _encLeft = new WheelEncoder(c.robot, SimRandom.CreateStream("encoder-left"), c.sim.firmwareHz);
            _encRight = new WheelEncoder(c.robot, SimRandom.CreateStream("encoder-right"), c.sim.firmwareHz);
            _stall = new StallDetector(c.safety);
            _slip = new SlipDetector(c.safety, c.sim.firmwareHz);
            Battery = new BatteryModel(c.battery, initialStateOfCharge);
            Veto = new SafetyVeto(c.safety, c.robot, (code, msg) => EventBus.Publish(RobotEventType.Veto, code, msg));
            _voltage = new LowPassFilter(0.5f);
            _current = new LowPassFilter(0.5f);
            _adcNoise = SimRandom.CreateStream("battery-adc");
            _sensors = new ISensor[] { sonar, cliffLeft, cliffRight, cliffBack, cliffBackRight, irReceiver, lidar, tof, gyro };
            InitAddOns();
        }

        /// <summary>The driven links of one side: the encoder wheel first, then the rest of its track.</summary>
        static ArticulationBody[] TrackSide(ArticulationBody main, ArticulationBody[] others)
        {
            int n = others != null ? others.Length : 0;
            var side = new ArticulationBody[n + 1];
            side[0] = main;
            for (int i = 0; i < n; i++) side[i + 1] = others[i];
            return side;
        }

        /// <summary>True if any rear cliff sensor sees no desk.</summary>
        bool RearCliff => cliffBack != null && cliffBack.Cliff || cliffBackRight != null && cliffBackRight.Cliff;

        // ------------------------------------------------------------------ IRobotLink
        /// <inheritdoc/>
        public void SendMotorRequest(MotorRequest request)
        {
            _request = request;
            _lastRequestTime = SimClock.Now;
        }

        /// <inheritdoc/>
        public void SetEStop(bool latched) => Veto.SetEStop(latched, SimClock.Now);

        // ------------------------------------------------------------------ loop
        void FixedUpdate()
        {
            float period = 1f / Cfg.sim.firmwareHz;
            _accumulator += Time.fixedDeltaTime;
            // Run whole 20 ms ticks; the remainder carries over (no drift between 200 Hz and 50 Hz).
            while (_accumulator >= period - 1e-6f)
            {
                _accumulator -= period;
                Tick(period);
            }
        }

        void Tick(float dt)
        {
            var c = Cfg;
            float now = SimClock.Now;
            TickCount++;

            foreach (var s in _sensors) if (s as UnityEngine.Object != null) s.Sample(now, dt);   // unity null-check: add-ons may be absent
            UpdateAddOns(dt);
            UpdateEncoders(dt);
            bool onContacts = UpdatePower(dt);

            // Stall check uses last tick's PWM against this tick's encoder speeds.
            float vBatt = _voltage.Value;
            bool stallOnset = _stall.Update(new Vector2(_driver.PwmLeft, _driver.PwmRight),
                new Vector2(_encLeft.Speed, _encRight.Speed),
                new Vector2(_motorLeft.CurrentFraction, _motorRight.CurrentFraction), c.robot.MaxWheelSpeed(vBatt), dt);
            // Wheels rolled but the sonar range didn't change: high-centred or pushing something light.
            if (sonar != null && _slip.Update(EncoderDistance, sonar.FilteredDistance, sonar.HasEcho)) stallOnset = true;

            // Link watchdog: no fresh command from the brain → stop (lost Bluetooth must not mean runaway).
            bool linkLost = now - _lastRequestTime > c.safety.linkTimeout;
            var request = linkLost ? MotorRequest.Stop : _request;

            float forward = sonar != null ? sonar.FilteredDistance : c.sensors.sonarMaxRange;
            bool forwardEcho = sonar != null && sonar.HasEcho;
            ForwardRange(ref forward, ref forwardEcho);
            var inputs = new SafetyInputs
            {
                Request = request,
                CliffLeft = cliffLeft != null && cliffLeft.Cliff,
                CliffRight = cliffRight != null && cliffRight.Cliff,
                CliffBack = RearCliff,
                SonarDistance = forward,
                SonarEcho = forwardEcho,
                BatteryShutdown = Battery.IsShutdown,
                StallDetected = stallOnset,
                EncoderHeading = EncoderHeading,
                EncoderDistance = EncoderDistance
            };
            FillD3Inputs(ref inputs);
            var output = Veto.Evaluate(inputs, now);
            LastSafety = output;
            if (linkLost) output.Flags |= SafetyFlags.LinkTimeout;
            if ((output.Flags & SafetyFlags.Stalled) != 0) { _stall.Reset(); _slip.Reset(); }

            // A watchdog stop (brain lost) decelerates within watchdogStopS, as the RP2040 does (STOP_DECEL_S).
            bool watchdogStop = (output.Flags & SafetyFlags.BrainLost) != 0;
            _driver.Update(output.Applied, output.Brake, vBatt, _encLeft.Speed, _encRight.Speed, dt,
                           watchdogStop ? Cfg.safety.watchdogStopS : 0f, watchdogStop ? Cfg.safety.watchdogPlugPwm : 0f);
            // Hold position when there is nothing to do (L298N "fast motor stop"), else drive.
            bool holdLeft = output.Brake || Mathf.Abs(_driver.PwmLeft) < 1e-4f && Mathf.Abs(_driver.SetPointLeft) < 1e-4f;
            bool holdRight = output.Brake || Mathf.Abs(_driver.PwmRight) < 1e-4f && Mathf.Abs(_driver.SetPointRight) < 1e-4f;
            _motorLeft.Apply(_driver.PwmLeft, holdLeft, Battery.TerminalVoltage);
            _motorRight.Apply(_driver.PwmRight, holdRight, Battery.TerminalVoltage);

            Latest = BuildTelemetry(now, request, output, onContacts);
            TelemetryReceived?.Invoke(Latest);
        }

        void UpdateEncoders(float dt)
        {
            _encLeft.Update(_motorLeft.WheelAngle, dt);
            _encRight.Update(_motorRight.WheelAngle, dt);
            float mpt = _encLeft.MetresPerTick;
            float dl = (_encLeft.Ticks - _lastTicksLeft) * mpt;
            float dr = (_encRight.Ticks - _lastTicksRight) * mpt;
            _lastTicksLeft = _encLeft.Ticks;
            _lastTicksRight = _encRight.Ticks;
            EncoderDistance += 0.5f * (dl + dr);
            // Left wheel further than right = turned right = heading increases.
            EncoderHeading = Pose2D.WrapAngle(EncoderHeading + (dl - dr) / Cfg.robot.effectiveTrackWidth);
        }

        /// <summary>Battery, charger contacts and the voltage/percent "fuel gauge". Returns true on the dock contacts.</summary>
        bool UpdatePower(float dt)
        {
            var b = Cfg.battery;
            var dock = chargePads != null ? DockStation.FindTouching(chargePads.position) : null;
            float load = BaseLoadCurrent(b) + AddOnCurrent + _motorLeft.BatteryCurrent + _motorRight.BatteryCurrent;
            bool wasCharging = Battery.IsCharging;
            Battery.Step(load, dock != null, dt, SimClock.BatteryMultiplier);

            if (_chargingAt != null && _chargingAt != dock) _chargingAt.SetCharging(false);
            _chargingAt = dock;
            if (dock != null) dock.SetCharging(Battery.IsCharging);
            if (Battery.IsCharging != wasCharging)
                EventBus.Publish(RobotEventType.Battery, Battery.IsCharging ? "CHARGING" : "CHARGE_STOPPED",
                    Battery.IsCharging ? "Charge current flowing" : $"Charging stopped at {Battery.StateOfCharge * 100f:F0} %");

            // ADC reading of the pack voltage, smoothed. % is estimated from the voltage with the
            // I·R sag added back (the L298N current-sense pins give the current).
            _voltage.Add(Battery.TerminalVoltage + _adcNoise.NextGaussian(0f, b.adcNoise), dt);
            _current.Add(Battery.NetCurrent, dt);
            return dock != null;
        }

        Telemetry BuildTelemetry(float now, MotorRequest requested, SafetyOutput output, bool onContacts)
        {
            var b = Cfg.battery;
            float restingVolts = _voltage.Value + _current.Value * b.internalResistance;
            return new Telemetry
            {
                Time = now,
                SonarRaw = sonar != null ? sonar.RawDistance : Cfg.sensors.sonarMaxRange,
                SonarFiltered = sonar != null ? sonar.FilteredDistance : Cfg.sensors.sonarMaxRange,
                SonarEcho = sonar != null && sonar.HasEcho,
                CliffLeft = cliffLeft != null && cliffLeft.Cliff,
                CliffRight = cliffRight != null && cliffRight.Cliff,
                CliffBack = RearCliff,
                Ir = irReceiver != null ? irReceiver.Reading : default,
                TicksLeft = _encLeft.Ticks,
                TicksRight = _encRight.Ticks,
                WheelSpeedLeft = _encLeft.Speed,
                WheelSpeedRight = _encRight.Speed,
                PwmLeft = _driver.PwmLeft,
                PwmRight = _driver.PwmRight,
                BatteryVoltage = _voltage.Value,
                BatteryPercent = 100f * b.StateOfChargeFromVoltage(restingVolts),
                BatteryCurrent = _current.Value,
                Charging = Battery.IsCharging,
                OnDockContacts = onContacts,
                Safety = output.Flags,
                Requested = requested,
                Applied = output.Applied,
                Lidar = Cfg.robot.hasLidar && lidar != null ? lidar.Latest : null,
                Tof = Cfg.robot.hasTof && tof != null ? tof.Latest : null,
                GyroHeading = GyroHeading,
                Tof8 = tof8x8 != null ? tof8x8.Latest : null,
                Tof8Floor = tof8x8 != null ? tof8x8.Floor : null,
                Tof8Forward = Tof8Forward,
                TiltDeg = TiltDeg
            };
        }

        /// <summary>
        /// Forget motion state after the robot was moved by hand (tests, FallDetector):
        /// filters, ramps, veto latches and the encoder-heading reference.
        /// </summary>
        public void ResetAfterTeleport()
        {
            _driver.Reset();
            _stall.Reset();
            _slip.Reset();
            ResetAddOns();
            Veto.ResetState();
            _request = MotorRequest.Stop;
        }

        /// <summary>Set the battery to a percentage (demo "force low battery", tests).</summary>
        public void ForceBatteryPercent(float percent)
        {
            Battery.SetStateOfCharge(percent / 100f);
            _voltage.Reset(Battery.TerminalVoltage);
            _current.Reset(0f);
        }

        void OnDrawGizmos()
        {
            // Velocity arrow: what the motors are being told (after the veto).
            var a = Latest.Applied;
            if (a.IsStop) return;
            Vector3 p = transform.position + Vector3.up * 0.07f;
            Vector3 dir = Quaternion.Euler(0f, a.Angular * Mathf.Rad2Deg * 0.3f, 0f) * transform.forward;
            Gizmos.color = Latest.Safety != SafetyFlags.None ? new Color(1f, 0.4f, 0.1f) : new Color(0.2f, 0.8f, 1f);
            Vector3 tip = p + dir * (0.05f + Mathf.Abs(a.Linear)) * Mathf.Sign(a.Linear == 0f ? 1f : a.Linear);
            Gizmos.DrawLine(p, tip);
            Gizmos.DrawWireSphere(tip, 0.004f);
        }
    }
}
