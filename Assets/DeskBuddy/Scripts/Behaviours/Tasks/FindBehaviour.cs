using DeskBuddy.Brain;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// "Find my phone": if the object was seen recently, go where it was; otherwise scan on the
    /// spot (45° steps, pausing to let the detector look); otherwise explore for up to a minute.
    /// Whenever the camera sees it, head for it, stop a short way off, turn to face the user,
    /// wiggle, and say "Found your phone!".
    /// </summary>
    public class FindBehaviour : BehaviourBase
    {
        enum Step { Recall, Scan, ScanPause, Explore, Centre, Approach, FaceUser, Wiggle }

        readonly string _label;
        readonly TaskFactory _factory;
        Step _step;
        int _scanSteps, _wiggles;
        float _pauseUntil;
        float _exploreUntil;
        float _nextRetarget;
        Vector2 _target;

        /// <param name="label">COCO class to find.</param>
        /// <param name="factory">Builds trips and explore runs.</param>
        public FindBehaviour(string label, TaskFactory factory) : base("Find")
        {
            _label = label;
            _factory = factory;
        }

        /// <summary>No "Found your ..." toast (used when another routine announces the result).</summary>
        public bool Quiet { get; set; }

        /// <summary>Friendly name for messages ("cell phone" → "phone").</summary>
        public static string Friendly(string label) => label == "cell phone" ? "phone" : label == "cup" ? "mug" : label;

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            _scanSteps = 0;
            _wiggles = 0;
            var p = bb.Config.perception;
            if (bb.Memory.TryRecall(_label, out var o) && bb.Memory.AgeSeconds(o) < p.recallMaxAge)
            {
                Go(bb, new Vector2(o.x, o.z), Step.Recall, $"I remember the {Friendly(_label)} at ({o.x:F2}, {o.z:F2})");
                return;
            }
            BeginScan(bb, $"looking around for the {Friendly(_label)}");
        }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (Status != BehaviourStatus.Running) return MotorRequest.Stop;
            var p = bb.Config.perception;

            // Seen it? (Not while already heading for it or celebrating.)
            if (_step <= Step.Centre && bb.TrySee(_label, p.findConfidence, out var det))
            {
                if (ObjectMemory.Estimate(bb, det, out var where, out _))
                {
                    if (_step != Step.Centre || !ChildRunning)
                    {
                        Go(bb, where, Step.Approach, $"I can see the {Friendly(_label)} ({det.Confidence:0.00}): going over");
                        EventBus.Publish(RobotEventType.Behaviour, "FIND_SEEN", Reason);
                    }
                }
                else if (RightInFront(det, p))
                {
                    // Cut off only at the bottom and roughly centred: it is just in front of the
                    // robot, too close to range. That's "found" (turning would not help).
                    StopChild(bb);
                    StartChild(SpinBehaviour.ToHeading(p.faceUserHeading * Mathf.Deg2Rad, "FaceUser"), bb);
                    _step = Step.FaceUser;
                    Reason = $"the {Friendly(_label)} is right here: turning to face you";
                    EventBus.Publish(RobotEventType.Behaviour, "FIND_SEEN", Reason);
                }
                else if (_step != Step.Centre)
                {
                    // Cut off at the image edge: turn towards it to get a proper look.
                    float bearing = Mathf.Atan((det.Box.center.x - 0.5f) * 2f *
                        Mathf.Tan(bb.Config.robot.cameraVerticalFov * 0.5f * Mathf.Deg2Rad) * bb.Config.robot.cameraAspect);
                    StopChild(bb);
                    StartChild(SpinBehaviour.By(bearing * Mathf.Rad2Deg, "LookAt"), bb);
                    _step = Step.Centre;
                    Reason = $"glimpsed the {Friendly(_label)}: turning to look";
                }
            }

            // On the way: a closer look gives a better position estimate, so re-aim if it moved.
            if (_step == Step.Approach && bb.Time >= _nextRetarget && bb.TrySee(_label, p.findConfidence, out var again)
                && ObjectMemory.Estimate(bb, again, out var better, out _) && Vector2.Distance(better, _target) > p.retargetDistance)
            {
                _nextRetarget = bb.Time + p.retargetInterval;
                Go(bb, better, Step.Approach, $"closer look: the {Friendly(_label)} is at ({better.x:F2}, {better.y:F2})");
            }

            switch (_step)
            {
                case Step.ScanPause:
                    if (bb.Time < _pauseUntil) return MotorRequest.Stop;
                    if (++_scanSteps * p.scanStep >= 360f) return BeginExplore(bb);
                    StartChild(SpinBehaviour.By(p.scanStep, "Scan"), bb);
                    _step = Step.Scan;
                    return MotorRequest.Stop;
                case Step.Explore:
                    if (bb.Time > _exploreUntil) return Fail($"couldn't find the {Friendly(_label)} after exploring");
                    break;
            }

            var r = TickChild(bb, dt);
            if (ChildRunning) return r;
            return NextStep(bb, p);
        }

        MotorRequest NextStep(BlackBoard bb, PerceptionConfig p)
        {
            switch (_step)
            {
                case Step.Recall:
                    BeginScan(bb, $"the {Friendly(_label)} isn't where I last saw it: looking around");
                    return MotorRequest.Stop;
                case Step.Scan:
                case Step.Centre:
                    _step = Step.ScanPause;
                    _pauseUntil = bb.Time + p.scanPause;
                    return MotorRequest.Stop;
                case Step.Explore:
                    StartChild(_factory.MakeExploreRun(p.findExploreTime), bb);   // keep wandering until time is up
                    return MotorRequest.Stop;
                case Step.Approach:
                    StartChild(SpinBehaviour.ToHeading(p.faceUserHeading * Mathf.Deg2Rad, "FaceUser"), bb);
                    _step = Step.FaceUser;
                    Reason = "turning to face you";
                    return MotorRequest.Stop;
                case Step.FaceUser:
                case Step.Wiggle:
                    if (_wiggles < p.wiggleCount * 2)
                    {
                        // First swing goes half way, then full swings either side, ending centred.
                        float a = p.wiggleAngle * (_wiggles == 0 ? 1f : 2f) * (_wiggles % 2 == 0 ? 1f : -1f);
                        if (_wiggles == p.wiggleCount * 2 - 1) a = -p.wiggleAngle;
                        StartChild(SpinBehaviour.By(a, "Wiggle"), bb);
                        _wiggles++;
                        _step = Step.Wiggle;
                        Reason = "wiggle!";
                        return MotorRequest.Stop;
                    }
                    if (!Quiet)
                    {
                        Toasts.Show($"Found your {Friendly(_label)}!", ToastKind.Success);
                        EventBus.Publish(RobotEventType.Personality, "FOUND", $"Found your {Friendly(_label)}!");
                    }
                    return Succeed($"found the {Friendly(_label)}");
            }
            return MotorRequest.Stop;
        }

        void BeginScan(BlackBoard bb, string why)
        {
            StopChild(bb);
            _scanSteps = 0;
            _step = Step.ScanPause;
            _pauseUntil = bb.Time + bb.Config.perception.scanPause;   // look before the first turn too
            Reason = why;
        }

        MotorRequest BeginExplore(BlackBoard bb)
        {
            var p = bb.Config.perception;
            _step = Step.Explore;
            _exploreUntil = bb.Time + p.findExploreTime;
            StartChild(_factory.MakeExploreRun(p.findExploreTime), bb);
            Reason = $"not in sight: exploring for up to {p.findExploreTime:0} s";
            return MotorRequest.Stop;
        }

        // Trip to a stand-off point in front of the object, on the line from where we are now.
        static bool RightInFront(Detection d, PerceptionConfig p) =>
            d.Box.yMin < p.borderMargin && Mathf.Abs(d.Box.center.x - 0.5f) < p.rightInFrontHalfWidth;

        void Go(BlackBoard bb, Vector2 target, Step step, string why)
        {
            StopChild(bb);
            _target = target;
            float standOff = bb.Config.perception.findStopDistance + bb.Config.robot.bumperForward;
            Vector2 from = bb.Pose.Position;
            Vector2 dir = (target - from).sqrMagnitude > 1e-6f ? (target - from).normalized : bb.Pose.Forward;
            Vector2 goal = Vector2.Distance(from, target) > standOff ? target - dir * standOff : from;
            StartChild(_factory.MakeTrip(bb, goal, Mathf.Atan2(dir.x, dir.y)), bb);
            _step = step;
            Reason = why;
        }
    }
}
