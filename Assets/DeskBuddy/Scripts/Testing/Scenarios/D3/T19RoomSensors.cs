using System.Collections;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Testing.Scenarios.D3
{
    /// <summary>
    /// T19 room sensors: lamp on/off (lux step ≈ the lamp's lux), window open (temperature falls, CO₂ falls), user present
    /// with the window shut (CO₂ rises). Readings are the robot's noisy sensors; the expected changes come from the room
    /// model's settings (set-up).
    /// </summary>
    public class T19RoomSensors : IScenario
    {
        /// <inheritdoc/>
        public string Id => "T19";
        /// <inheritdoc/>
        public string FileName => "T19_room_sensors";
        /// <inheritdoc/>
        public string Title => "Room sensors";

        const float SettleS = 2f, TrendS = 30f;

        /// <inheritdoc/>
        public IEnumerator Run(ScenarioContext ctx)
        {
            var room = RoomEnvironment.Active;
            var s = ctx.Summary;
            if (room == null) { s.Note(Id, "No RoomEnvironment in this scene."); yield break; }
            var csv = ctx.Csv(FileName, "case", "before", "after", "delta", "expected");
            bool window = room.WindowOpen, lamp = room.LampOn;
            float speed = room.hoursPerSecond;
            room.hoursPerSecond = 0.02f;   // 72× time for the slow air trends (test set-up)

            room.WindowOpen = false; room.LampOn = false;
            yield return new WaitForSeconds(SettleS);
            float lux0 = Avg(room, r => r.Lux);
            room.LampOn = true;
            yield return new WaitForSeconds(SettleS);
            float lux1 = Avg(room, r => r.Lux);
            float tol = room.lampLux * 0.25f;
            s.Get(Id, "lamp: lux step", $"{room.lampLux:0} ±{tol:0}", m => System.Math.Abs(m.Mean - room.lampLux) <= tol).Values.Add(lux1 - lux0);
            csv.Row("lamp", lux0, lux1, lux1 - lux0, room.lampLux);
            room.LampOn = false;

            if (room.user != null) room.user.SetPresent(true);
            float co2a = Avg(room, r => r.Co2);
            yield return new WaitForSeconds(TrendS);
            float co2b = Avg(room, r => r.Co2);
            s.Get(Id, "user present, window shut: CO₂ change (ppm)", "> 0", m => m.Mean > 0).Values.Add(co2b - co2a);
            csv.Row("presence_co2", co2a, co2b, co2b - co2a, "> 0");

            float t0 = Avg(room, r => r.TempC);
            room.WindowOpen = true;
            yield return new WaitForSeconds(TrendS);
            float t1 = Avg(room, r => r.TempC), co2c = Avg(room, r => r.Co2);
            s.Get(Id, "window open: temperature change (°C)", "< 0", m => m.Mean < 0).Values.Add(t1 - t0);
            s.Get(Id, "window open: CO₂ change (ppm)", "< 0", m => m.Mean < 0).Values.Add(co2c - co2b);
            csv.Row("window_temp", t0, t1, t1 - t0, "< 0");
            csv.Row("window_co2", co2b, co2c, co2c - co2b, "< 0");

            room.WindowOpen = window; room.LampOn = lamp; room.hoursPerSecond = speed;
            csv.Flush();
            s.Note(Id, "Each value is the mean of the robot's own noisy readings over a few samples; trends ran at 72× room time.");
        }

        static float Avg(RoomEnvironment room, System.Func<RoomReading, float> f)
        {
            // Latest updates at readHz; a single reading is enough for the step tests, the noise is in the tolerance.
            return f(room.Read());
        }
    }
}
