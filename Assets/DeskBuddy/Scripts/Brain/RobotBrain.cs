using System;
using DeskBuddy.Behaviours;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Firmware;
using DeskBuddy.Navigation;
using UnityEngine;

namespace DeskBuddy.Brain
{
    /// <summary>
    /// The companion app's brain. Ticks at 10 Hz on the physics clock: reads the latest telemetry
    /// from the robot link, updates odometry and the BlackBoard, lets the BehaviourArbiter pick a
    /// behaviour, and sends the resulting MotorRequest back over the link (where the firmware's
    /// safety veto has the last word). It only ever sees telemetry, never Unity transforms.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public partial class RobotBrain : ConfiguredBehaviour
    {
        [Tooltip("The robot's firmware: the far end of the (simulated) Bluetooth link.")]
        public FirmwareLoop robot;

        [Tooltip("WASD manual drive. The brain takes over sending its requests.")]
        public ManualDriveSource manualDrive;

        /// <summary>Raised after every brain tick.</summary>
        public event Action<RobotBrain> Ticked;

        /// <summary>Raised on every behaviour switch: (from, to, reason).</summary>
        public event Action<IBehaviour, IBehaviour, string> BehaviourSwitched;

        /// <summary>Shared working memory.</summary>
        public BlackBoard BlackBoard { get; private set; }

        /// <summary>The behaviour arbiter.</summary>
        public BehaviourArbiter Arbiter { get; private set; }

        /// <summary>Command router: submit commands here.</summary>
        public CommandRouter Router { get; private set; }

        SafetyRecoverBehaviour _recover;
        BatteryDockBehaviour _criticalDock, _lowDock;

        /// <summary>Builds behaviours for commands (later phases plug navigation and perception in).</summary>
        public TaskFactory Tasks { get; private set; }

        /// <summary>Dead-reckoning pose estimate.</summary>
        public Odometry Odometry { get; private set; }

        /// <summary>Last request sent to the robot.</summary>
        public MotorRequest LastRequest { get; private set; }

        /// <summary>True once Awake has built everything.</summary>
        public bool Ready => BlackBoard != null;

        int _fixedStepsPerTick, _fixedCount;
        float _lastTick;
        bool _wasOnDock;
        SafetyFlags _prevFlags;
        float _sonarBlockedSince = -1f;
        bool _sonarHazardRaised;

        void Awake()
        {
            var cfg = Cfg;
            Odometry = new Odometry(cfg.robot);
            Odometry.SlipMinTurn = Cfg.nav.slipMinTurnDeg * Mathf.Deg2Rad;
            Odometry.SlipGyroShare = Cfg.nav.slipGyroShare;
            Router = new CommandRouter();
            Tasks = new TaskFactory();
            BlackBoard = new BlackBoard
            {
                Config = cfg,
                Link = robot,
                Odometry = Odometry,
                Router = Router,
                Random = SimRandom.CreateStream("brain"),
                DockPose = new Pose2D(cfg.nav.dockPose.x, cfg.nav.dockPose.y, cfg.nav.dockHeadingDeg * Mathf.Deg2Rad),
            };
            // The robot wakes up on its dock, so that is where it believes it is. The contacts confirm it.
            Odometry.SetPose(BlackBoard.DockPose);
            InitLocalisation();

            Arbiter = new BehaviourArbiter();
            Arbiter.Add(new EStopBehaviour());
            Arbiter.Add(_recover = new SafetyRecoverBehaviour());
            Arbiter.Add(_criticalDock = new BatteryDockBehaviour(Tasks, true));
            Arbiter.Add(new UserCommandBehaviour(Tasks, false));
            Arbiter.Add(new BrainActionBehaviour());
            Arbiter.Add(new UserCommandBehaviour(Tasks, true));
            Arbiter.Add(_lowDock = new BatteryDockBehaviour(Tasks, false));
            Arbiter.Add(new AutonomousBehaviour(Tasks));
            Arbiter.Add(new IdleBehaviour());
            Arbiter.Switched += OnSwitched;

            Router.Accepted += c => Log("ACCEPTED", c, c.Describe());
            Router.Rejected += c => Log("REJECTED", c, $"{c.Describe()}: {c.Detail}");
            Router.Completed += c => Log("COMPLETED", c, $"{c.Describe()}: {c.Detail}");
            Router.Failed += c => Log("FAILED", c, $"{c.Describe()}: {c.Detail}");
            Router.Cancelled += c => Log("CANCELLED", c, $"{c.Describe()}: {c.Detail}");
            Router.Dispatched += OnDispatched;

            SetupNavigationAndMemory(cfg);
            SetupCompanion(cfg);
            SetupPersonality(cfg);

            int physicsHz = Mathf.RoundToInt(1f / Time.fixedDeltaTime);
            _fixedStepsPerTick = Mathf.Max(1, Mathf.RoundToInt(physicsHz / cfg.behaviour.brainHz));
        }

        void OnEnable()
        {
            if (robot != null) robot.TelemetryReceived += OnTelemetry;
            // From now on manual driving goes through the brain (and so through the arbiter).
            if (manualDrive != null) manualDrive.sendDirectlyToRobot = false;
            EventBus.Published += OnRobotEvent;
            SetupHearing();
        }

        void OnDisable()
        {
            if (robot != null) robot.TelemetryReceived -= OnTelemetry;
            if (manualDrive != null) manualDrive.sendDirectlyToRobot = true;
            EventBus.Published -= OnRobotEvent;
            TeardownHearing();
            SaveMemory("brain stopped");
        }

        /// <summary>Submit a command (keyboard, console, voice, schedule, demo, tests).</summary>
        public Command Submit(Command c) => Router.Submit(c);

        /// <summary>Overwrite the pose estimate (tests placing the robot; never used by behaviours).</summary>
        public void SetPoseEstimate(Pose2D pose)
        {
            Odometry.SetPose(pose);
            _localiser?.PoseKnown();
            _poseHistory.Clear();
        }

        /// <summary>
        /// Overwrite the pose estimate with a known uncertainty (tests: a robot whose odometry has
        /// drifted while it drove about; never used by behaviours).
        /// </summary>
        public void SetPoseEstimate(Pose2D pose, float positionSigma, float headingSigmaDeg)
        {
            Odometry.SetPose(pose);
            _localiser?.SetUncertainty(positionSigma, headingSigmaDeg);
            _poseHistory.Clear();
            BlackBoard.PoseSigma = positionSigma;
        }

        /// <summary>
        /// The robot was picked up and put down somewhere else (tests, FallDetector): forget the
        /// hazard it was recovering from, as a real robot's brain would on a reset button. A
        /// half-done dock trip is dropped too: its plan started from the old pose. If the battery
        /// is still low the slot latches again on the next tick and plans from here.
        /// </summary>
        public void ResetAfterPickUp()
        {
            BlackBoard.Hazard.Pending = false;
            _recover?.Abort();
            _criticalDock?.Reset(BlackBoard);
            _lowDock?.Reset(BlackBoard);
        }

        void OnTelemetry(Telemetry t) => BlackBoard.RecentFlags |= t.Safety;   // 50 Hz: don't miss short flags

        void FixedUpdate()
        {
            if (robot == null) return;
            if (++_fixedCount < _fixedStepsPerTick) return;
            _fixedCount = 0;
            Tick();
        }

        void Tick()
        {
            var bb = BlackBoard;
            float now = SimClock.Now;
            bb.Dt = _lastTick > 0f ? now - _lastTick : 1f / Cfg.behaviour.brainHz;
            bb.Time = now;
            _lastTick = now;
            bb.Telemetry = robot.Latest;
            Odometry.Update(bb.Telemetry.TicksLeft, bb.Telemetry.TicksRight, bb.Telemetry.GyroHeading);

            UpdateLocalisation(bb);
            UpdateDock(bb);
            UpdateManual(bb);
            UpdateHazards(bb);
            UpdateNavigationAndMemory(bb);
            UpdateCompanion(bb);
            UpdatePersonality(bb);

            var request = ApplyMood(bb, Arbiter.Tick(bb, bb.Dt));
            LastRequest = request;
            robot.SendMotorRequest(request);
            bb.RecentFlags = 0;
            Ticked?.Invoke(this);
        }

        void UpdateDock(BlackBoard bb)
        {
            // Charge contacts closed = we are exactly on the dock: re-localise odometry there.
            if (bb.OnDock && !_wasOnDock)
            {
                var before = Odometry.Pose;
                Odometry.SetPose(bb.DockPose);
                _localiser.PoseKnown();
                _poseHistory.Clear();
                float err = Vector2.Distance(before.Position, bb.DockPose.Position);
                float headErr = Pose2D.WrapAngle(before.Heading - bb.DockPose.Heading) * Mathf.Rad2Deg;
                EventBus.Publish(RobotEventType.Navigation, "RELOCALISED",
                    $"On the dock: odometry reset (it was {err * 1000f:F0} mm / {headErr:F1}° off)");
            }
            _wasOnDock = bb.OnDock;
        }

        void UpdateManual(BlackBoard bb)
        {
            bb.ManualActive = manualDrive != null && manualDrive.IsActive;
            bb.ManualRequest = manualDrive != null ? manualDrive.Request : MotorRequest.Stop;
            if (bb.ManualActive)
            {
                bb.StopHoldUntil = float.NegativeInfinity;
                bb.Sleeping = false;
            }
        }

        void UpdateHazards(BlackBoard bb)
        {
            var flags = bb.RecentFlags | bb.Telemetry.Safety;
            var rising = flags & ~_prevFlags;
            _prevFlags = flags;
            var t = bb.Telemetry;

            if ((rising & SafetyFlags.CliffFront) != 0) RaiseHazard(bb, "CLIFF_FRONT", "edge ahead", t.CliffLeft, t.CliffRight);
            else if ((rising & SafetyFlags.Stalled) != 0) RaiseHazard(bb, "STALLED", "bumped into something the sonar can't see");
            else if ((rising & SafetyFlags.CliffBack) != 0) RaiseHazard(bb, "CLIFF_BACK", "edge behind");

            // Tracks turning, gyro not: jammed while turning. The firmware's stall check can't see it (the wheels do turn).
            _jammedFor = Odometry.Slipping ? _jammedFor + bb.Dt : 0f;
            if (_jammedFor >= Cfg.nav.jamTime && !bb.ManualActive && !bb.Hazard.Pending)
            {
                _jammedFor = 0f;
                EventBus.Publish(RobotEventType.Navigation, "TURN_JAMMED", "Tracks slipping, not turning: caught on something");
                RaiseHazard(bb, "TURN_JAMMED", "caught on something while turning");
            }

            // Sonar veto holding a forward request for a while: treat as a hazard so we turn away.
            if ((flags & SafetyFlags.SonarBlock) != 0 && !bb.ManualActive)
            {
                if (_sonarBlockedSince < 0f) _sonarBlockedSince = bb.Time;
                if (!_sonarHazardRaised && bb.Time - _sonarBlockedSince > Cfg.behaviour.blockedHazardTime)
                {
                    _sonarHazardRaised = true;
                    RaiseHazard(bb, "SONAR_BLOCK", "path blocked");
                }
            }
            else
            {
                _sonarBlockedSince = -1f;
                _sonarHazardRaised = false;
            }
        }

        float _jammedFor;

        void RaiseHazard(BlackBoard bb, string code, string message, bool left = false, bool right = false)
        {
            bb.Hazard = new HazardInfo
            {
                Code = code, Message = message, Time = bb.Time, Pose = bb.Pose,
                CliffLeft = left, CliffRight = right, Pending = true, Requested = LastRequest
            };
        }

        void OnSwitched(IBehaviour from, IBehaviour to, string reason)
        {
            string msg = $"{(from != null ? from.Name : "none")} → {(to != null ? to.Name : "none")}: {reason}";
            EventBus.Publish(RobotEventType.Behaviour, "SWITCH", msg);
            BehaviourSwitched?.Invoke(from, to, reason);
        }

        static void Log(string code, Command c, string msg) => EventBus.Publish(RobotEventType.Command, code, msg);
    }
}
