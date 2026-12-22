using DeskBuddy.Brain;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// "Find my phone": if the object was seen recently, go where it was; otherwise scan on the
    /// spot (45° steps, pausing to let the detector look); otherwise explore for up to a minute.
    /// Whenever the camera sees it, head for it, stop a short way off, turn to face the user,
    /// wiggle, and say "Found your phone!". If the way to it is blocked, try again from another
    /// side; after that, or after <see cref="PerceptionConfig.findTimeout"/>, give up and say where
    /// it was seen. A safety stop resumes the step it interrupted rather than starting over.
    /// </summary>
    public class FindBehaviour : BehaviourBase
    {
        enum Step { Recall, Scan, ScanPause, Explore, Centre, Approach, FaceUser, Wiggle }

        readonly string _label;
        readonly TaskFactory _factory;
        Step _step;
        int _scanSteps;
        float _pauseUntil;
        float _exploreUntil;
        float _nextRetarget;
        Vector2 _target;
        int _approachTries;
        float _approachTurnDeg;
        bool _seen;
        Vector2 _seenAt;
        float _startedAt, _lastSightFrame, _firstSightAt;
        int _sightFrames;

        /// <param name="label">COCO class to find.</param>
        /// <param name="factory">Builds trips and explore runs.</param>
        public FindBehaviour(string label, TaskFactory factory) : base("Find")
        {
            _label = label;
            _factory = factory;
        }

        /// <summary>No "Found your ..." toast (used when another routine announces the result).</summary>
        public bool Quiet { get; set; }

        /// <summary>
        /// Where the robot believes the object is (world heading, deg), e.g. from hearing it ring; NaN = no idea. The first
        /// look-around starts by turning that way.
        /// </summary>
        public float HintHeadingDeg { get; set; } = float.NaN;

        bool _hintUsed;

        /// <summary>Friendly name for messages ("cell phone" → "phone").</summary>
        public static string Friendly(string label) => label == "cell phone" ? "phone" : label == "cup" ? "mug" : label;

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            _scanSteps = 0;
            _approachTries = 0;
            _approachTurnDeg = 0f;
            _seen = false;
            _hintUsed = false;
            _exploreUntil = 0f;
            _startedAt = bb.Time;
            _lastSightFrame = float.NegativeInfinity;
            _sightFrames = 0;
            var p = bb.Config.perception;
            if (bb.Memory.TryRecall(_label, out var o) && bb.Memory.AgeSeconds(o) < p.recallMaxAge)
            {
                Go(bb, new Vector2(o.x, o.z), Step.Recall, $"I remember the {Friendly(_label)} at ({o.x:F2}, {o.z:F2})");
                return;
            }
            BeginScan(bb, $"looking around for the {Friendly(_label)}");
        }

        /// <inheritdoc/>
        public override void OnExit(BlackBoard bb)
        {
            if (bb.Config.perception.findNeckTiltDeg != 0f) bb.LookRequest?.Invoke(0f, 0f);   // hand the neck back to attention
            base.OnExit(bb);
        }

        /// <summary>Carry on with the same step (a trip replans from here, avoiding where it got stuck).</summary>
        public override void OnResume(BlackBoard bb) => ResumeHere(bb);

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (Status != BehaviourStatus.Running) return MotorRequest.Stop;
            var p = bb.Config.perception;
            if (p.findNeckTiltDeg != 0f) bb.LookRequest?.Invoke(0f, p.findNeckTiltDeg);   // search pose (held, see config)
            if (_step < Step.FaceUser && Elapsed(bb) > p.findTimeout) return GiveUp($"after {p.findTimeout:0} s");

            // Seen it? (Not while already heading for it or celebrating.)
            if (_step <= Step.Centre && Sighted(bb, p, out var det, out bool sure))
            {
                if (!sure)
                {
                    // Once can be a false alarm (a real detector has them): stand still for a second look before acting on it.
                    if (_step == Step.ScanPause) _pauseUntil = Mathf.Max(_pauseUntil, bb.Time + p.findConfirmPause);
                    else
                    {
                        StopChild(bb);
                        _step = Step.ScanPause;
                        _pauseUntil = bb.Time + p.findConfirmPause;
                    }
                    Reason = $"is that the {Friendly(_label)}? looking again";
                    return MotorRequest.Stop;
                }
                if (ObjectMemory.Estimate(bb, det, out var where, out _))
                {
                    _seen = true;
                    _seenAt = where;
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
                    // The camera rides on the neck: the body turns by the bearing plus where the head was pointing.
                    StartChild(SpinBehaviour.By(bearing * Mathf.Rad2Deg + bb.DetectionsNeck.x, "LookAt"), bb);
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

        // A new camera frame, taken after the command, shows it. Sure once enough separate frames have within the window.
        bool Sighted(BlackBoard bb, PerceptionConfig p, out Detection det, out bool sure)
        {
            sure = false;
            if (!bb.TrySee(_label, p.findConfidence, out det) || bb.DetectionsTime <= _startedAt || bb.DetectionsTime <= _lastSightFrame) return false;
            if (_sightFrames == 0 || bb.DetectionsTime - _firstSightAt > p.findConfirmWindow) { _sightFrames = 0; _firstSightAt = bb.DetectionsTime; }
            _lastSightFrame = bb.DetectionsTime;
            sure = ++_sightFrames >= p.findConfirmFrames;
            return true;
        }

        MotorRequest NextStep(BlackBoard bb, PerceptionConfig p)
        {
            switch (_step)
            {
                case Step.Recall:
                    BeginScan(bb, Child.Status == BehaviourStatus.Failed
                        ? $"couldn't get to where I last saw the {Friendly(_label)}: looking around from here"
                        : $"the {Friendly(_label)} isn't where I last saw it: looking around");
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
                    if (Child.Status == BehaviourStatus.Failed)
                    {
                        // Blocked: come at it from another side (the stuck spots stay avoided), or stop
                        // trying. Celebrating here was the old bug: the robot wiggled and said "Found!"
                        // wherever the failed trip had left it.
                        if (++_approachTries >= p.findApproachAttempts)
                            return GiveUp($"after {_approachTries} tries ({Child.Reason})");
                        int k = (_approachTries + 1) / 2;
                        _approachTurnDeg = p.findApproachTurnDeg * k * (_approachTries % 2 == 1 ? 1f : -1f);
                        Go(bb, _target, Step.Approach, $"that way is blocked: trying from another side ({_approachTurnDeg:+0;-0}°)");
                        return MotorRequest.Stop;
                    }
                    StartChild(SpinBehaviour.ToHeading(p.faceUserHeading * Mathf.Deg2Rad, "FaceUser"), bb);
                    _step = Step.FaceUser;
                    Reason = "turning to face you";
                    return MotorRequest.Stop;
                case Step.FaceUser:
                    // A quick timed twist: a gesture, not a manoeuvre, so it needn't settle on each angle.
                    StartChild(new DanceBehaviour(p.wiggleCount, false, "Wiggle"), bb);
                    _step = Step.Wiggle;
                    Reason = "wiggle!";
                    return MotorRequest.Stop;
                case Step.Wiggle:
                    if (!Quiet)
                    {
                        Toasts.Show($"Found your {Friendly(_label)}!", ToastKind.Success);
                        EventBus.Publish(RobotEventType.Personality, "FOUND", $"Found your {Friendly(_label)}!");
                    }
                    return Succeed($"found the {Friendly(_label)}");
            }
            return MotorRequest.Stop;
        }

        // Stop, saying where the object was seen (so the user can go and get it) if it was.
        MotorRequest GiveUp(string when)
        {
            string name = Friendly(_label);
            string msg = _seen
                ? $"I can see the {name} at ({_seenAt.x:F2}, {_seenAt.y:F2}) but can't get to it {when}"
                : $"couldn't find the {name} {when}";
            if (!Quiet) Toasts.Show(_seen ? $"I can see your {name} but can't reach it" : $"Couldn't find your {name}", ToastKind.Alert);
            return Fail(msg);
        }

        void BeginScan(BlackBoard bb, string why)
        {
            StopChild(bb);
            _scanSteps = 0;
            if (!_hintUsed && !float.IsNaN(HintHeadingDeg))
            {
                // Heard it (or was told roughly where): turn that way first, then look around from there.
                _hintUsed = true;
                StartChild(SpinBehaviour.ToHeading(HintHeadingDeg * Mathf.Deg2Rad, "TowardHint"), bb);
                _step = Step.Centre;
                Reason = $"I hear the {Friendly(_label)} over this way: turning to look";
                return;
            }
            _step = Step.ScanPause;
            _pauseUntil = bb.Time + bb.Config.perception.scanPause;   // look before the first turn too
            Reason = why;
        }

        MotorRequest BeginExplore(BlackBoard bb)
        {
            var p = bb.Config.perception;
            _step = Step.Explore;
            if (_exploreUntil <= 0f) _exploreUntil = bb.Time + p.findExploreTime;   // a second look on the way doesn't restart the clock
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
            if (_approachTurnDeg != 0f)
            {
                // Approach from further round the object: the stand-off point moves to another side.
                float a = _approachTurnDeg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
                dir = new Vector2(dir.x * c - dir.y * s, dir.x * s + dir.y * c);
            }
            Vector2 goal = Vector2.Distance(from, target) > standOff ? target - dir * standOff : from;
            StartChild(_factory.MakeTrip(bb, goal, Mathf.Atan2(dir.x, dir.y)), bb);
            _step = step;
            Reason = why;
        }
    }
}
