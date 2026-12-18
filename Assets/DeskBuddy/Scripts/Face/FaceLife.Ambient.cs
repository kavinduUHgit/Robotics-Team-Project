using DeskBuddy.Core;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Face
{
    /// <summary>Standby clock, auto-brightness, dark sleep and the privacy icon.</summary>
    public partial class FaceLife
    {
        float _privacyIconAt = -10f, _faultIconAt = -10f;
        string _faulted = "";

        /// <summary>Fault face (spec T22): any device Degraded/Failed → confused face + wrench icon, repeated while it lasts.</summary>
        void Faults()
        {
            string bad = "";
            foreach (var d in DeskBuddy.Hardware.DeviceRegistry.All)
                if (d.Health != DeskBuddy.Hardware.DeviceHealth.Ok) bad += d.Id + " ";
            if (bad != _faulted)
            {
                if (bad.Length > 0) Core.EventBus.Publish(Core.RobotEventType.System, "DEVICE_FAULT", "Device fault: " + bad.Trim());
                else if (_faulted.Length > 0) Core.EventBus.Publish(Core.RobotEventType.System, "DEVICE_OK", "All devices OK");
                _faulted = bad;
                if (bad.Length > 0) face.SetEmotion("confused", 0.8f, 3f);
            }
            if (bad.Length > 0 && Time.time - _faultIconAt > 3f)
            {
                _faultIconAt = Time.time;
                face.ShowOverlay("wrench", 3f);
            }
        }

        void Standby(Telemetry t)
        {
            bool docked = t.OnDockContacts;
            bool idle = Time.time - _lastActivity > standbyAfterS;
            if (!_standby && !_sleeping && docked && idle && face.Engine.Mode == FaceMode.Eyes && face.Engine.Clips.Current == null)
            {
                _standby = true;
                face.SetMode(FaceMode.Clock);
            }
            else if (_standby && !docked) Activity();
        }

        void Brightness()
        {
            var room = RoomEnvironment.Active;
            if (room == null || face.oled == null) return;
            float lux = room.Read().Lux;   // the robot's own VEML7700 reading
            float k = Mathf.InverseLerp(luxRange.x, luxRange.y, lux);
            float b = Mathf.Lerp(brightnessRange.x, brightnessRange.y, k);
            if (Mathf.Abs(b - _lastBrightness) > 0.03f) { _lastBrightness = b; face.oled.SetBrightness(b); }
            if (lux < darkLux)
            {
                if (_darkSince < 0f) _darkSince = Time.time;
                if (!_sleeping && Time.time - _darkSince > sleepAfterS && Time.time - _lastActivity > sleepAfterS)
                {
                    _sleeping = true;
                    _standby = false;
                    face.PlayClip("falling_asleep");
                    face.SetMode(FaceMode.Sleeping);
                }
            }
            else
            {
                _darkSince = -1f;
                if (_sleeping) { _sleeping = false; face.SetMode(FaceMode.Eyes); face.PlayClip("waking_up"); }
            }
        }

        void Privacy()
        {
            if (robotCamera == null || !robotCamera.ShutterClosed || Time.time - _privacyIconAt < 2f) return;
            _privacyIconAt = Time.time;
            face.ShowOverlay("camera", 2.5f);   // shutter closed: the camera icon stays up (crossed-out style handled by the icon set)
        }
    }
}
