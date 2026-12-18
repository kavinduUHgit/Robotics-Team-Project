using System;
using System.Collections.Generic;
using DeskBuddy.Bridge.Protocol;
using DeskBuddy.Core;
using DeskBuddy.Firmware;
using DeskBuddy.Hardware;
using DeskBuddy.Motion;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace DeskBuddy.Bridge
{
    /// <summary>PBP outbound: telemetry, sensors, events, action feedback. Everything comes from the robot's own sensors and estimates.</summary>
    public partial class PbpBridge
    {
        static readonly SafetyFlags[] AllFlags = (SafetyFlags[])Enum.GetValues(typeof(SafetyFlags));

        PbpTelemetry BuildTelemetry()
        {
            var t = firmware != null ? firmware.Latest : default;
            var bb = brain != null && brain.Ready ? brain.BlackBoard : null;
            var pose = bb != null ? bb.Pose : default;
            var hw = firmware != null ? firmware.config : null;
            float track = hw != null ? Mathf.Max(0.01f, hw.robot.trackWidth) : 0.1f;
            var tel = new PbpTelemetry
            {
                Pose = new PbpPose { X = pose.X, Z = pose.Z, Yaw = pose.Heading * Mathf.Deg2Rad },
                Vel = new PbpVel { V = (t.WheelSpeedLeft + t.WheelSpeedRight) * 0.5, W = (t.WheelSpeedRight - t.WheelSpeedLeft) / track },
                Neck = new PbpNeck { PanCmd = neck != null ? neck.Pan.CommandedAngle : 0, TiltCmd = neck != null ? neck.Tilt.CommandedAngle : 0 },
                Battery = new PbpBattery { V = t.BatteryVoltage, Pct = t.BatteryPercent, Ma = t.BatteryCurrent * 1000f, Charging = t.Charging, Docked = t.OnDockContacts },
                SocTemp = thermal != null && thermal.Model != null ? thermal.Model.TempC : 0,
                Fan = thermal != null && thermal.Model != null ? thermal.Model.FanLevel : 0,
                Throttle = thermal != null && thermal.Model != null && thermal.Model.Throttled,
                Safety = new PbpSafety { Estop = t.Has(SafetyFlags.EStop) },
                Mode = brain?.Arbiter?.Current?.GetType().Name.Replace("Behaviour", "") ?? (BrainOnline ? "Online" : "Offline"),
                ActiveAction = actions != null && actions.MotionBusy ? actions.CurrentMotion.Id : null,
                AttentionTarget = attention != null ? attention.Current.Name : null,
                Emotion = face != null ? face.Engine.EmotionName : null,
                SimTimeScale = Time.timeScale,
            };
            foreach (var f in AllFlags) if (f != 0 && t.Has(f)) tel.Safety.ActiveVetoes.Add(f.ToString());
            if (bb?.Mood != null)
                tel.Mood = new PbpMood { Energy = bb.Mood.Energy, Curiosity = bb.Mood.Curiosity, Social = bb.Mood.Social, Label = bb.Mood.Mood.ToString().ToLowerInvariant() };
            tel.User.Present = bb?.Presence != null && bb.Presence.Present;   // the robot's own belief, not the avatar
            if (mics != null)
            {
                var d = mics.Latest;
                tel.User.Speaking = d.Active;
                if (d.Active)
                {
                    tel.User.Doa.Add(new PbpDoa { Az = d.Theta, Conf = d.Confidence });
                    tel.User.Doa.Add(new PbpDoa { Az = d.Mirror, Conf = d.MirrorConfidence });
                }
            }
            if (room != null)
            {
                var r = room.Read();
                tel.Room = new PbpRoom { TempC = Math.Round(r.TempC, 2), Rh = Math.Round(r.Rh, 1), Co2 = Math.Round(r.Co2), Lux = Math.Round(r.Lux), NoiseDb = Math.Round(r.NoiseDb, 1) };
            }
            return tel;
        }

        PbpSensors BuildSensors()
        {
            var t = firmware != null ? firmware.Latest : default;
            var s = new PbpSensors
            {
                Cliff = new PbpCliff { Fl = t.CliffLeft ? 1 : 0, Fr = t.CliffRight ? 1 : 0, Rl = t.CliffBack ? 1 : 0, Rr = firmware != null && firmware.cliffBackRight != null && firmware.cliffBackRight.Cliff ? 1 : 0 },
                Enc = new PbpLR { L = (int)t.TicksLeft, R = (int)t.TicksRight },
                Ir = new PbpLR { L = irLeft != null ? Mathf.RoundToInt(irLeft.Latest) : 0, R = irRight != null ? Mathf.RoundToInt(irRight.Latest) : 0 },
            };
            var f = tof != null ? tof.Latest : null;
            if (f != null && f.RangeMm != null)
            {
                s.Tof.Mode = f.Zones >= 64 ? "8x8" : "4x4";
                for (int i = 0; i < f.RangeMm.Length; i++)
                {
                    int mm = Mathf.RoundToInt(f.RangeMm[i]);
                    s.Tof.Mm.Add(mm);
                    s.Tof.Status.Add(f.Status != null ? (int)f.Status[i] : 0);
                    s.Tof.Delta.Add(_lastTof != null && i < _lastTof.Length ? mm - _lastTof[i] : 0);
                }
                _lastTof = s.Tof.Mm.ToArray();
            }
            else s.Tof.Mode = "8x8";
            if (imu != null)
            {
                var m = imu.Latest;
                s.Imu = new PbpImu { Ax = m.AccelG.x, Ay = m.AccelG.y, Az = m.AccelG.z, Gx = m.GyroDps.x, Gy = m.GyroDps.y, Gz = m.GyroDps.z, Tilt = m.TiltDeg };
            }
            if (touch != null)
                s.Touch = new PbpTouch { Head = touch.IsTouched("head"), Top = touch.IsTouched("top"), Left = touch.IsTouched("left"), Right = touch.IsTouched("right") };
            return s;
        }

        int[] _lastTof;

        // ------------------------------------------------------------------ events
        void HookEvents(bool on)
        {
            if (on)
            {
                EventBus.Published += OnRobotEvent;
                if (touch != null) touch.OnTouch += OnTouch;
                if (imu != null) imu.OnEvent += OnImuEvent;
                if (firmware != null && firmware.Veto != null) firmware.Veto.EventRaised += OnSafetyEvent;
                if (actions != null) { actions.FeedbackRaised += OnActionFeedback; actions.Finished += OnActionFinished; }
                if (face != null) face.MarkerReached += OnClipMarker;
                if (robotCamera != null) _shutter = robotCamera.ShutterClosed;
            }
            else
            {
                EventBus.Published -= OnRobotEvent;
                if (touch != null) touch.OnTouch -= OnTouch;
                if (imu != null) imu.OnEvent -= OnImuEvent;
                if (firmware != null && firmware.Veto != null) firmware.Veto.EventRaised -= OnSafetyEvent;
                if (actions != null) { actions.FeedbackRaised -= OnActionFeedback; actions.Finished -= OnActionFinished; }
                if (face != null) face.MarkerReached -= OnClipMarker;
            }
        }

        bool _shutter, _wasCharging, _wasDocked, _wasSpeaking, _batteryLowSent;

        /// <summary>Send an event to the brain (dropped while offline).</summary>
        public void SendEvent(string kind, string detail = "", JObject data = null)
        {
            if (client == null || !client.Connected) return;
            client.Send(PbpCodec.Make("event", new PbpEvent { Kind = kind, Detail = detail ?? "", Data = data ?? new JObject() }, SimMs));
        }

        void OnTouch(TouchEvent e)
        {
            string kind = e.Gesture == TouchGesture.DoubleTap ? "touch.double_tap" : "touch." + e.Gesture.ToString().ToLowerInvariant();
            SendEvent(kind, e.Pad, new JObject { ["pad"] = e.Pad, ["dx"] = e.Direction.x, ["dy"] = e.Direction.y });
        }

        void OnImuEvent(ImuEvent e)
        {
            if (e == ImuEvent.PickedUp) SendEvent("picked_up");
            else if (e == ImuEvent.Shake) SendEvent("shake");
            else if (e == ImuEvent.Bump) SendEvent("bump");
        }

        void OnSafetyEvent(SafetyEvent e)
        {
            string r = e.Rule.ToLowerInvariant();
            string kind = r.Contains("cliff") ? "cliff" : r.Contains("drop") ? "dropoff_ahead" : r.Contains("obstacle") || r.Contains("proximity") ? "obstacle"
                : r.Contains("stall") ? "stall" : r.Contains("picked") || r.Contains("tilt") ? "picked_up" : r.Contains("hot") || r.Contains("thermal") ? "thermal.throttle" : "veto";
            SendEvent(kind, e.Detail, new JObject { ["rule"] = e.Rule });
        }

        void OnRobotEvent(RobotEvent e)
        {
            if (e.Type == RobotEventType.Battery && e.Code != null && e.Code.Contains("CRITICAL")) SendEvent("battery.critical", e.Message);
            else if (e.Type == RobotEventType.System && e.Code != null && e.Code.Contains("FAULT")) SendEvent("fault", e.Message, new JObject { ["code"] = e.Code });
            else if (e.Code == "PHONE_HEARD") SendEvent("phone.heard", e.Message);      // the mics heard a ringtone
            else if (e.Code == "PHONE_ALERT") SendEvent("phone.alert", e.Message);      // found it and told the user
            else if (e.Code == "FOUND") SendEvent("object.found", e.Message);
        }

        void OnActionFeedback(RobotAction a)
        {
            if (!a.FromBrain) return;
            client?.Send(PbpCodec.Make("action.feedback", new PbpActionFeedback { ActionId = a.Id, Status = StatusOf(a.State), Detail = a.Feedback, Progress = a.Float("progress", 0f) }, SimMs));
        }

        void OnActionFinished(RobotAction a)
        {
            if (!a.FromBrain) return;
            var r = new PbpActionResult { ActionId = a.Id, Status = StatusOf(a.State), Detail = a.Result };
            r.Metrics["duration_s"] = Math.Round(Time.time - a.StartTime, 3);
            client?.Send(PbpCodec.Make("action.result", r, SimMs));
        }

        void OnClipMarker(string clip, string marker) => SendEvent("clip.marker", marker, new JObject { ["clip"] = clip, ["marker"] = marker });

        static string StatusOf(ActionState s)
        {
            switch (s)
            {
                case ActionState.Pending: return "accepted";
                case ActionState.Running: return "running";
                case ActionState.Succeeded: return "succeeded";
                case ActionState.Cancelled: return "cancelled";
                case ActionState.Preempted: return "preempted";
                case ActionState.TimedOut: return "timed_out";
                case ActionState.Rejected: return "rejected";
                default: return "failed";
            }
        }

        /// <summary>State-change events polled each frame (docked, charging, speaking, shutter, battery low).</summary>
        void PollStateEvents()
        {
            var t = firmware != null ? firmware.Latest : default;
            if (t.OnDockContacts != _wasDocked) { _wasDocked = t.OnDockContacts; SendEvent(_wasDocked ? "docked" : "undocked"); }
            if (_wasCharging && !t.Charging && t.OnDockContacts && t.BatteryPercent > 99f) SendEvent("charge_full");
            _wasCharging = t.Charging;
            bool low = t.Has(SafetyFlags.BatteryLow);
            if (low && !_batteryLowSent) SendEvent("battery.low", $"{t.BatteryPercent:F0} %");
            _batteryLowSent = low;
            bool speaking = mics != null && mics.Latest.Active;
            if (speaking != _wasSpeaking) { _wasSpeaking = speaking; if (speaking) SendEvent("user.speaking"); }
            if (robotCamera != null && robotCamera.ShutterClosed != _shutter) { _shutter = robotCamera.ShutterClosed; SendEvent(_shutter ? "shutter.closed" : "shutter.open"); }
        }
    }
}
