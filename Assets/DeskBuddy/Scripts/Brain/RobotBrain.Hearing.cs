using DeskBuddy.Behaviours;
using DeskBuddy.Commands;
using DeskBuddy.Core;
using DeskBuddy.Hardware;
using UnityEngine;

namespace DeskBuddy.Brain
{
    /// <summary>
    /// RobotBrain, hearing part: the head mics' sound classifier hears a phone ringing. A few detections in a row and the
    /// robot reacts: says it heard it (and which side), then goes to find the phone, starting by turning towards the
    /// sound, and tells the user where it is. Only the robot's own readings are used (direction relative to the head +
    /// its neck pan + its pose estimate); during a focus session it stays put and only pulses amber.
    /// </summary>
    public partial class RobotBrain
    {
        [Tooltip("Head mics (D3). Empty: found once at start-up (none on D2: no hearing).")]
        public MicArray mics;

        int _ringHits;
        float _lastRingAt = float.NegativeInfinity, _phoneReactUntil = float.NegativeInfinity;

        void SetupHearing()
        {
            if (mics == null) mics = FindFirstObjectByType<MicArray>();
            if (mics != null) mics.OnSound += OnSoundHeard;
        }

        void TeardownHearing()
        {
            if (mics != null) mics.OnSound -= OnSoundHeard;
        }

        void OnSoundHeard(SoundReading s)
        {
            if (!Ready || s.Label != SoundReading.Ringtone) return;
            var bb = BlackBoard;
            var p = bb.Config.personality;
            float conf = Mathf.Max(s.Confidence, s.MirrorConfidence);
            if (conf < p.phoneHearMinConfidence) return;
            float now = bb.Time;
            if (now - _lastRingAt > p.phoneHearGapS) _ringHits = 0;
            _lastRingAt = now;
            if (++_ringHits < p.phoneHearHits || now < _phoneReactUntil) return;
            _phoneReactUntil = now + p.phoneReactCooldownS;

            // Body-frame direction: the mics are on the head, so add the neck's own pan; take the likelier of the mirror pair.
            float headPan = bb.NeckAngles != null ? bb.NeckAngles().x : 0f;
            float rel = Mathf.DeltaAngle(0f, headPan + (s.MirrorConfidence > s.Confidence ? s.Mirror : s.Theta));
            float heading = bb.Pose.Heading * Mathf.Rad2Deg + rel;
            EventBus.Publish(RobotEventType.Personality, "PHONE_HEARD", $"I hear your phone ringing {Side(rel)}");
            if (bb.Focusing)
            {
                EventBus.Publish(RobotEventType.Personality, "PHONE_QUIET", "Phone ringing (focus: not moving)");
                return;
            }
            Router.Submit(new Command(CommandType.Routine, CommandSource.Schedule, heading, CompanionRoutines.Phone));
        }

        static string Side(float relDeg)
        {
            float a = Mathf.Abs(relDeg);
            if (a <= 25f) return "in front of me";
            if (a >= 135f) return "behind me";
            return relDeg > 0f ? "on my right" : "on my left";
        }
    }
}
