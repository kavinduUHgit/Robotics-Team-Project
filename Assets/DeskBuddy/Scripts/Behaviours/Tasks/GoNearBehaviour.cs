using System.Collections.Generic;
using DeskBuddy.Brain;
using DeskBuddy.Core;
using UnityEngine;

namespace DeskBuddy.Behaviours
{
    /// <summary>
    /// "Go near the mug": drive to a free spot beside a remembered object, stop as soon as it is near, and turn to face it.
    /// (Driving at the object itself ends in nudging it, or in giving up a hand's width away.) If one side can't be reached
    /// it tries another; if it sees the object somewhere else on the way, it heads there instead.
    /// </summary>
    public class GoNearBehaviour : BehaviourBase
    {
        const int Sides = 12;
        const float SpotFraction = 0.9f;   // aim just inside the "near" circle

        readonly string _label;
        readonly TaskFactory _factory;
        readonly List<Vector2> _spots = new List<Vector2>(Sides);
        Vector2 _object;
        int _tries;
        bool _facing, _turnInterrupted;
        float _nextRecall;

        /// <param name="label">Object name, as in the robot's memory.</param>
        /// <param name="where">Where it was last seen (map frame, m).</param>
        /// <param name="factory">Builds the trips.</param>
        public GoNearBehaviour(string label, Vector2 where, TaskFactory factory) : base("GoNear")
        {
            _label = label;
            _object = where;
            _factory = factory;
        }

        string Friendly => FindBehaviour.Friendly(_label);

        /// <inheritdoc/>
        public override void OnEnter(BlackBoard bb)
        {
            base.OnEnter(bb);
            _tries = 0;
            _facing = _turnInterrupted = false;
            PickSpots(bb);
            NextSpot(bb);
        }

        /// <summary>Carry on with the same trip; a final turn that was stopped is not tried again (something is in the way).</summary>
        public override void OnResume(BlackBoard bb)
        {
            if (_facing) _turnInterrupted = true;
            else ResumeHere(bb);
        }

        /// <inheritdoc/>
        public override MotorRequest Tick(BlackBoard bb, float dt)
        {
            if (Status != BehaviourStatus.Running) return MotorRequest.Stop;
            var p = bb.Config.perception;
            if (_facing)
            {
                if (_turnInterrupted) return Succeed($"I'm near the {Friendly}");
                var turn = TickChild(bb, dt);
                return ChildRunning ? turn : Succeed($"I'm near the {Friendly}");
            }
            Recall(bb, p);
            float distance = Vector2.Distance(bb.Pose.Position, _object);
            if (distance <= p.nearDistance) return Face(bb);

            var r = TickChild(bb, dt);
            if (ChildRunning) return r;
            distance = Vector2.Distance(bb.Pose.Position, _object);
            if (distance <= p.nearEnoughDistance) return Face(bb);
            if (_tries >= p.findApproachAttempts || _spots.Count == 0)
                return Fail($"couldn't get to the {Friendly} ({distance:F2} m away): {Child?.Reason}");
            NextSpot(bb);
            return MotorRequest.Stop;
        }

        // The camera may see it better, or somewhere else, on the way.
        void Recall(BlackBoard bb, PerceptionConfig p)
        {
            if (bb.Time < _nextRecall) return;
            _nextRecall = bb.Time + p.retargetInterval;
            if (bb.Memory == null || !bb.Memory.TryRecall(_label, out var o)) return;
            var now = new Vector2(o.x, o.z);
            if (Vector2.Distance(now, _object) <= p.retargetDistance) return;
            _object = now;
            _tries--;   // re-aiming is not a failed try
            PickSpots(bb);
            NextSpot(bb);
        }

        // Free spots around the object, nearest to the robot first.
        void PickSpots(BlackBoard bb)
        {
            _spots.Clear();
            float radius = bb.Config.perception.nearDistance * SpotFraction;
            for (int i = 0; i < Sides; i++)
            {
                float a = i * 2f * Mathf.PI / Sides;
                var s = _object + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * radius;
                if (bb.Costs == null || !bb.Costs.IsBlocked(s)) _spots.Add(s);
            }
            if (_spots.Count == 0) _spots.Add(_object);   // boxed in: the planner picks the nearest free cell
            var from = bb.Pose.Position;
            _spots.Sort((x, y) => (x - from).sqrMagnitude.CompareTo((y - from).sqrMagnitude));
        }

        void NextSpot(BlackBoard bb)
        {
            _tries++;
            var spot = _spots[0];
            // Drop its neighbours too, so the next try really comes from another side.
            _spots.RemoveAll(s => Vector2.Distance(s, spot) < bb.Config.perception.nearDistance * 0.5f);
            StartChild(_factory.MakeTrip(bb, spot, null), bb);
            Reason = $"going to the {Friendly} at ({_object.x:F2}, {_object.y:F2})";
        }

        MotorRequest Face(BlackBoard bb)
        {
            var to = _object - bb.Pose.Position;
            _facing = true;
            StartChild(SpinBehaviour.ToHeading(Mathf.Atan2(to.x, to.y), "FaceIt"), bb);
            Reason = $"turning to the {Friendly}";
            return MotorRequest.Stop;
        }
    }
}
