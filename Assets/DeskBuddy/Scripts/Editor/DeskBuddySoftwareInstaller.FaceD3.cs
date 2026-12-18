using DeskBuddy.Attention;
using DeskBuddy.Brain;
using DeskBuddy.Face;
using DeskBuddy.Hardware;
using DeskBuddy.Motion;
using DeskBuddy.Personality;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>Installer part (D3, P5): the face controller on the companion app, wired to the OLED, LEDs and speaker.</summary>
    public static partial class DeskBuddySoftwareInstaller
    {
        static void InstallFaceD3(GameObject app, GameObject robot)
        {
            if (robot == null) return;
            EmotionAssets.BuildMissing();
            var face = Ensure<FaceController>(app);
            face.oled = robot.GetComponentInChildren<OledDisplay>(true);
            face.ledBar = robot.GetComponentInChildren<LedBar>(true);
            face.chirps = robot.GetComponentInChildren<ChirpSynth>(true);
            face.speaker = robot.GetComponentInChildren<SpeakerDevice>(true);
            face.lookAt = app.GetComponent<LookAtController>();
            face.actions = app.GetComponent<ActionServer>();
            face.brain = app.GetComponent<RobotBrain>();
            face.emotions = EmotionAssets.LoadAll();
            // The face owns the LED bar on D3 (emotion colours); the DESKBUDDY mood LED steps aside.
            var expr = app.GetComponent<ExpressionController>();
            if (expr != null) { expr.ledBar = null; EditorUtility.SetDirty(expr); }
            if (face.oled != null) { face.oled.testPatternUntilDrawn = false; EditorUtility.SetDirty(face.oled); }
            EditorUtility.SetDirty(face);
        }
    }
}
