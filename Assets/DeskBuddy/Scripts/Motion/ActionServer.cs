using System;
using System.Collections.Generic;
using DeskBuddy.Attention;
using DeskBuddy.Behaviours;
using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Firmware;
using UnityEngine;

namespace DeskBuddy.Motion
{
    /// <summary>
    /// The robot's action server (spec 8.4): actions with id, type, args, priority, timeout and cancel; feedback and
    /// a result for each. One motion action at a time (a higher priority pre-empts); neck and face actions run in
    /// parallel. Motion actions become behaviours in the arbiter's BrainAction level, so safety, the battery guard and
    /// the keyboard still come first. Used by the PBP bridge (P6), the console and attention.
    /// </summary>
    public partial class ActionServer : MonoBehaviour
    {
        [Tooltip("Motion config (actions, primitives).")] public MotionConfigD3 config;
        public RobotBrain brain;
        public LookAtController lookAt;
        public AttentionManager attention;
        [Tooltip("Firmware: told when the brain owns motion (heartbeat watchdog).")] public FirmwareLoop firmware;

        /// <summary>Motion types.</summary>
        public static readonly string[] MotionTypes =
            { "drive_velocity", "move_distance", "turn_angle", "goto_point", "goto_named", "come_here", "explore", "dock", "undock", "spin", "stop" };
        /// <summary>Neck types.</summary>
        public static readonly string[] NeckTypes = { "look_at", "track_face", "neck_pose" };
        /// <summary>Choreography types.</summary>
        public static readonly string[] ChoreoTypes = { "play_clip", "dance" };
        /// <summary>Vision types.</summary>
        public static readonly string[] VisionTypes = { "scan_for" };

        /// <summary>Progress of a running action.</summary>
        public event Action<RobotAction> FeedbackRaised;

        /// <summary>An action finished (any terminal state).</summary>
        public event Action<RobotAction> Finished;

        /// <summary>Face/choreography hook (P5): play a named clip, return false if unknown.</summary>
        public Func<string, bool> PlayFaceClip;

        readonly Queue<RobotAction> _history = new Queue<RobotAction>();
        BrainActionBehaviour _slot;
        RobotAction _motion, _neck;
        Dictionary<string, MotionPrimitive> _primitives;
        MotionPrimitive _neckPrimitive;
        float _neckPrimitiveStart, _neckUntil;

        /// <summary>The running motion action, or null.</summary>
        public RobotAction CurrentMotion => _motion;

        /// <summary>The running neck action, or null.</summary>
        public RobotAction CurrentNeck => _neck;

        /// <summary>True while a motion action runs.</summary>
        public bool MotionBusy => _motion != null && !_motion.Done;

        /// <summary>Finished actions, oldest first.</summary>
        public IEnumerable<RobotAction> History => _history;

        /// <summary>All primitives by name.</summary>
        public IReadOnlyDictionary<string, MotionPrimitive> Primitives => _primitives ?? (_primitives = PrimitiveLibrary.Build(Cfg.primitives));

        MotionConfigD3 Cfg => config != null ? config : (config = ScriptableObject.CreateInstance<MotionConfigD3>());
        BlackBoard Bb => brain != null ? brain.BlackBoard : null;

        void Start()
        {
            if (brain == null || !brain.Ready) return;
            HookSlot();
        }

        void HookSlot()
        {
            if (_slot != null || brain == null || brain.Arbiter == null) return;
            _slot = brain.Arbiter.Get<BrainActionBehaviour>();
            if (_slot == null) return;
            _slot.Finished = OnSlotFinished;
            // D3 motion stack: complementary gyro/encoder heading and docking v2.
            brain.Odometry.GyroWeight = Cfg.estimator.gyroWeight;
            if (Cfg.dock.useDockV2) brain.Tasks.MakeDock = () => new DockV2Behaviour(Cfg);
        }

        /// <summary>Find the channel of a type, or null if unknown.</summary>
        public static ActionChannel? ChannelOf(string type)
        {
            if (Array.IndexOf(MotionTypes, type) >= 0) return ActionChannel.Motion;
            if (Array.IndexOf(NeckTypes, type) >= 0) return ActionChannel.Neck;
            if (Array.IndexOf(ChoreoTypes, type) >= 0) return ActionChannel.Choreography;
            if (Array.IndexOf(VisionTypes, type) >= 0) return ActionChannel.Vision;
            return null;
        }

        /// <summary>Start an action. Returns false (and the reason) if it is rejected.</summary>
        public bool Submit(RobotAction a, out string error)
        {
            error = null;
            HookSlot();
            var ch = ChannelOf(a.Type);
            if (ch == null) return Reject(a, $"unknown action type '{a.Type}'", out error);
            a.Channel = ch.Value;
            if (a.TimeoutS <= 0f) a.TimeoutS = Cfg.actions.defaultTimeoutS;
            a.StartTime = SimClock.Now;

            switch (a.Channel)
            {
                case ActionChannel.Neck: return StartNeck(a, out error);
                case ActionChannel.Choreography:
                    if (a.Type == "play_clip" && TryStartClipOnNeck(a, out error)) return error == null;
                    break;
            }
            return StartMotion(a, out error);
        }

        /// <summary>Cancel an action by id. Returns false if no such running action.</summary>
        public bool Cancel(string id)
        {
            if (_motion != null && _motion.Id == id && !_motion.Done)
            {
                _slot?.Cancel(Bb);
                End(ref _motion, ActionState.Cancelled, "cancelled");
                return true;
            }
            if (_neck != null && _neck.Id == id && !_neck.Done)
            {
                StopNeck();
                End(ref _neck, ActionState.Cancelled, "cancelled");
                return true;
            }
            return false;
        }

        /// <summary>Cancel everything (brain lost, E-STOP from the brain side).</summary>
        public void CancelAll(string why)
        {
            if (MotionBusy)
            {
                _slot?.Cancel(Bb);
                End(ref _motion, ActionState.Cancelled, why);
            }
            if (_neck != null && !_neck.Done)
            {
                StopNeck();
                End(ref _neck, ActionState.Cancelled, why);
            }
        }

        bool StartMotion(RobotAction a, out string error)
        {
            error = null;
            var bb = Bb;
            if (bb == null || _slot == null) return Reject(a, "motion stack not ready", out error);
            if (a.Type == "stop")
            {
                if (MotionBusy) { _slot.Cancel(bb); End(ref _motion, ActionState.Cancelled, "stop requested"); }
                a.State = ActionState.Running;
                var stop = a;
                End(ref stop, ActionState.Succeeded, "stopped");
                return true;
            }
            if (MotionBusy && a.Priority < _motion.Priority)
                return Reject(a, $"busy with {_motion.Type} (priority {_motion.Priority})", out error);
            if (MotionBusy) End(ref _motion, ActionState.Preempted, $"pre-empted by {a.Type}");

            if (a.Type == "drive_velocity")
            {
                var mode = a.Text("mode") == "careful" ? DriveMode.Careful : DriveMode.Normal;
                _slot.Velocity(new MotorRequest(a.Float("linear", 0f), a.Float("angular", 0f), mode), bb.Time + Cfg.actions.driveVelocityDeadmanS, bb);
            }
            else
            {
                var task = BuildTask(bb, a, out error);
                if (task == null) return Reject(a, error ?? "can't do that", out error);
                _slot.Run(task, bb);
            }
            a.State = ActionState.Running;
            _motion = a;
            Raise(a, "started");
            return true;
        }

        /// <summary>Refresh a running drive_velocity (deadman) with new speeds.</summary>
        public bool RefreshVelocity(string id, float linear, float angular)
        {
            var bb = Bb;
            if (bb == null || _motion == null || _motion.Id != id || _motion.Type != "drive_velocity" || _motion.Done) return false;
            _slot.Velocity(new MotorRequest(linear, angular, DriveMode.Normal), bb.Time + Cfg.actions.driveVelocityDeadmanS, bb);
            return true;
        }

        void OnSlotFinished(bool ok, string why)
        {
            if (!MotionBusy) return;
            End(ref _motion, ok ? ActionState.Succeeded : ActionState.Failed, why);
        }

        void Update()
        {
            HookSlot();
            float now = SimClock.Now;
            if (MotionBusy)
            {
                if (_motion.CancelRequested) Cancel(_motion.Id);
                else if (now - _motion.StartTime > _motion.TimeoutS)
                {
                    _slot?.Cancel(Bb);
                    End(ref _motion, ActionState.TimedOut, $"timed out after {_motion.TimeoutS:F0} s");
                }
                else if (_slot != null && _slot.Task != null && _motion.Feedback != _slot.Task.Reason) Raise(_motion, _slot.Task.Reason);
            }
            if (firmware != null) firmware.BrainOwnsMotion = MotionBusy && _motion.FromBrain;
            UpdateNeck(now);
        }

        void Raise(RobotAction a, string feedback)
        {
            a.Feedback = feedback ?? "";
            FeedbackRaised?.Invoke(a);
        }

        void End(ref RobotAction a, ActionState state, string result)
        {
            if (a == null || a.Done) return;
            a.State = state;
            a.Result = result ?? "";
            _history.Enqueue(a);
            while (_history.Count > Mathf.Max(1, Cfg.actions.historySize)) _history.Dequeue();
            EventBus.Publish(RobotEventType.Command, "ACTION_" + state.ToString().ToUpperInvariant(), $"{a.Type}#{a.Id}: {a.Result}");
            Finished?.Invoke(a);
        }

        bool Reject(RobotAction a, string why, out string error)
        {
            error = why;
            a.State = ActionState.Running;
            End(ref a, ActionState.Rejected, why);
            return false;
        }
    }
}
