namespace DeskBuddy.Core
{
    /// <summary>
    /// A simulated sensor sampled by the firmware loop. Implementations may use ground truth
    /// (raycasts, transforms) because they ARE the physics of the sensor; the brain only ever
    /// sees what Sample() produces.
    /// </summary>
    public interface ISensor
    {
        /// <summary>Name shown in the HUD and logs.</summary>
        string SensorName { get; }

        /// <summary>Take one reading. Called by FirmwareLoop at its tick rate.</summary>
        /// <param name="time">Simulation time in seconds.</param>
        /// <param name="dt">Seconds since the previous call.</param>
        void Sample(float time, float dt);
    }
}
