using DeskBuddy.Behaviours;
using DeskBuddy.Brain;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Motion
{
    /// <summary>ActionServer part: motion actions → behaviours, and the parallel neck channel.</summary>
    public partial class ActionServer
    {
        IBehaviour BuildTask(BlackBoard bb, RobotAction a, out string error)
        {
            error = null;
            var f = brain.Tasks;
            switch (a.Type)
            {
                case "move_distance":
                    float m = a.Float("metres", a.Float("distance", float.NaN));
                    if (float.IsNaN(m)) { error = "move_distance needs metres"; return null; }
                    return new MoveExactBehaviour(Mathf.Clamp(m, -0.5f, 0.5f));
                case "turn_angle":
                    return SpinBehaviour.By(a.Float("degrees", 90f), "Turn");
                case "spin":
                    return SpinBehaviour.By(a.Float("degrees", 360f), "Spin");
                case "goto_point":
                    float x = a.Float("x"), z = a.Float("z");
                    if (float.IsNaN(x) || float.IsNaN(z)) { error = "goto_point needs x and z"; return null; }
                    float h = a.Float("heading_deg");
                    return f.WithUndock(bb, f.MakeTrip(bb, new Vector2(x, z), float.IsNaN(h) ? (float?)null : h * Mathf.Deg2Rad));
                case "goto_named":
                    return FromCommand(bb, CommandType.GoTo, a.Text("name"), out error);
                case "come_here":
                    return FromCommand(bb, CommandType.ComeHere, null, out error);
                case "explore":
                    return f.WithUndock(bb, f.MakeExploreRun(a.Float("seconds", 0f)));
                case "dock":
                    return f.DockAndCharge(true);
                case "undock":
                    return UndockBehaviour.DistanceLeft(bb) > 0f ? new UndockBehaviour(UndockBehaviour.DistanceLeft(bb)) : (IBehaviour)new PauseBehaviourShim("already off the dock");
                case "dance":
                    return f.WithUndock(bb, new DanceBehaviour());
                case "play_clip":
                    // On the dock a body move would drive it off the charger (the face part of a clip still plays).
                    if (bb.OnDock) { error = "on the dock: body moves are skipped"; return null; }
                    if (Primitives.TryGetValue(a.Text("name", ""), out var p) && p.UsesBody) return new PrimitiveBehaviour(p);
                    error = $"unknown clip '{a.Text("name", "")}'";
                    return null;
                case "scan_for":
                    string label = a.Text("label");
                    if (string.IsNullOrEmpty(label)) { error = "scan_for needs a label"; return null; }
                    return f.WithUndock(bb, new FindBehaviour(label, f));
            }
            error = $"'{a.Type}' is not a motion action";
            return null;
        }

        IBehaviour FromCommand(BlackBoard bb, CommandType type, string target, out string error)
        {
            error = null;
            var t = brain.Tasks.FromCommand(bb, new Command(type, CommandSource.Brain, float.NaN, target));
            if (t == null) error = $"can't {type} {target}";
            return t;
        }

        // ------------------------------------------------------------------ neck channel
        bool StartNeck(RobotAction a, out string error)
        {
            error = null;
            if (_neck != null && !_neck.Done)
            {
                if (a.Priority < _neck.Priority) return Reject(a, $"neck busy with {_neck.Type}", out error);
                StopNeck();
                End(ref _neck, ActionState.Preempted, $"pre-empted by {a.Type}");
            }
            float seconds = a.Float("seconds", 0f);
            switch (a.Type)
            {
                case "look_at":
                    float pan = a.Float("pan_deg", 0f), tilt = a.Float("tilt_deg", 0f);
                    if (attention != null) attention.SetBrainTarget(pan, tilt, seconds);
                    else lookAt?.SetTarget("brain", pan, tilt);
                    break;
                case "track_face":
                    if (attention == null) return Reject(a, "no attention manager", out error);
                    attention.TrackFace(seconds);
                    break;
                case "neck_pose":
                    // Through the look-at override → NeckFirmware (limits + PoseGuard) like everything else.
                    _neckPose = new Vector2(a.Float("pan_deg", 0f), a.Float("tilt_deg", 0f));
                    _neckPoseActive = true;
                    if (seconds <= 0f) seconds = 1.5f;
                    break;
            }
            a.State = ActionState.Running;
            _neck = a;
            _neckUntil = seconds > 0f ? SimClock.Now + seconds : float.PositiveInfinity;
            Raise(a, "started");
            return true;
        }

        bool TryStartClipOnNeck(RobotAction a, out string error)
        {
            error = null;
            string name = a.Text("name", "");
            if (Primitives.TryGetValue(name, out var p) && !p.UsesBody)
            {
                if (_neck != null && !_neck.Done) { StopNeck(); End(ref _neck, ActionState.Preempted, $"pre-empted by {name}"); }
                _neckPrimitive = p;
                _neckPrimitiveStart = SimClock.Now;
                a.State = ActionState.Running;
                _neck = a;
                _neckUntil = SimClock.Now + p.Duration;
                Raise(a, "playing " + name);
                return true;
            }
            if (PlayFaceClip != null && PlayFaceClip(name))
            {
                a.State = ActionState.Running;
                var done = a;
                End(ref done, ActionState.Succeeded, "face clip " + name);
                return true;
            }
            return false;   // maybe a body primitive: the motion channel tries next
        }

        Vector2 _neckPose;
        bool _neckPoseActive;

        void UpdateNeck(float now)
        {
            if (_neckPrimitive != null && lookAt != null)
            {
                var fr = _neckPrimitive.Sample(now - _neckPrimitiveStart);
                lookAt.Override(float.IsNaN(fr.Pan) ? 0f : fr.Pan, float.IsNaN(fr.Tilt) ? 0f : fr.Tilt);
            }
            else if (_neckPoseActive && lookAt != null) lookAt.Override(_neckPose.x, _neckPose.y);
            if (_neck == null || _neck.Done) return;
            if (_neck.CancelRequested) { Cancel(_neck.Id); return; }
            if (now >= _neckUntil)
            {
                StopNeck();
                End(ref _neck, ActionState.Succeeded, "done");
            }
        }

        void StopNeck()
        {
            _neckPrimitive = null;
            _neckPoseActive = false;
            if (_neck != null && (_neck.Type == "look_at" || _neck.Type == "track_face")) attention?.ClearBrainTarget();
        }

        /// <summary>A task that succeeds at once (no-op actions such as undock when already off the dock).</summary>
        class PauseBehaviourShim : BehaviourBase
        {
            readonly string _why;
            public PauseBehaviourShim(string why) : base("NoOp") => _why = why;
            public override MotorRequest Tick(BlackBoard bb, float dt) => Succeed(_why);
        }
    }
}
