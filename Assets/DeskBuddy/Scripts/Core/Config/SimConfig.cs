using UnityEngine;

namespace DeskBuddy.Core
{
    /// <summary>Loop rates, demo mode and random seed for the whole simulation.</summary>
    [CreateAssetMenu(menuName = "DeskBuddy/Config/Simulation", fileName = "SimConfig")]
    public class SimConfig : ScriptableObject
    {
        [Header("Loop rates (Hz)")]
        [Tooltip("Physics rate. Must match Project Settings > Time > Fixed Timestep (0.005 s).")]
        public float physicsHz = 200f;
        [Tooltip("On-board firmware loop (Arduino).")] public float firmwareHz = 50f;
        [Tooltip("Object detector rate.")] public float detectorHz = 5f;

        [Header("Demo mode")]
        [Tooltip("Start Play with demo mode on.")] public bool demoModeOnStart = false;
        [Tooltip("Seconds that one 'minute' lasts in demo mode (focus/break timers).")] public float demoSecondsPerMinute = 1f;

        [Header("Randomness")]
        [Tooltip("Global seed for all noise streams.")] public int seed = 12345;

        [Header("Tests")]
        [Tooltip("Largest Time.timeScale the test runner may use.")] public float maxTestTimeScale = 4f;
        [Tooltip("The runner slows down (never below ×1) so one frame covers at most this much simulated time (s). Camera, marker " +
                 "and neck loops run once per frame: on a busy computer ×4 starved them and docking failed for that reason alone.")]
        public float maxTestFrameTime = 0.045f;
    }
}
