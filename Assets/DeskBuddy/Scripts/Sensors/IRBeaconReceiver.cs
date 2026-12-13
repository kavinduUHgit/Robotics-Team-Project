using DeskBuddy.Core;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Sensors
{
    /// <summary>
    /// Front-facing IR receiver (TSOP38238-style, ±70° field of view) that decodes the dock
    /// beacon's LEFT / RIGHT / near-field codes and estimates signal strength.
    /// Put it on Sensors/IRReceiver (+Z = looking direction).
    /// </summary>
    /// <remarks>Asks the beacons for the physical signal (ground truth allowed in a sensor simulator) and adds noise.</remarks>
    public class IRBeaconReceiver : ConfiguredBehaviour, ISensor
    {
        /// <summary>The latest (noisy) reading.</summary>
        public IrReading Reading { get; private set; }

        /// <inheritdoc/>
        public string SensorName => "IR receiver";

        System.Random _rng;

        void Awake() => _rng = SimRandom.CreateStream("ir-receiver");

        /// <inheritdoc/>
        public void Sample(float time, float dt)
        {
            var c = Cfg.sensors;
            var total = new IrReading();
            foreach (var beacon in DockBeacon.All)
            {
                var r = beacon.ComputeSignal(transform.position, transform.forward);
                total.SeesLeft |= r.SeesLeft;
                total.SeesRight |= r.SeesRight;
                total.SeesNear |= r.SeesNear;
                total.Strength = Mathf.Max(total.Strength, r.Strength);
            }

            // Noise: strength jitters by a few %, and each code can be missed now and then
            // (38 kHz bursts get corrupted by ambient IR).
            if (total.Strength > 0f)
                total.Strength = Mathf.Max(0f, total.Strength * (1f + _rng.NextGaussian(0f, c.irStrengthNoise)));
            if (total.SeesLeft && _rng.Chance(c.irMissChance)) total.SeesLeft = false;
            if (total.SeesRight && _rng.Chance(c.irMissChance)) total.SeesRight = false;
            if (total.SeesNear && _rng.Chance(c.irMissChance)) total.SeesNear = false;
            Reading = total;
        }

        void OnDrawGizmos()
        {
            var r = Reading;
            Gizmos.color = r.CentreBand ? Color.white : r.SeesLeft ? Color.yellow : r.SeesRight ? Color.magenta : Color.grey;
            Gizmos.DrawWireSphere(transform.position, 0.004f + 0.004f * Mathf.Clamp01(r.Strength));
        }
    }
}
