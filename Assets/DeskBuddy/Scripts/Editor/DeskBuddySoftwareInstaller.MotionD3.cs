using DeskBuddy.Attention;
using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Firmware;
using DeskBuddy.Hardware;
using DeskBuddy.Motion;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>Installer part (D3, P4): look-at controller, attention manager, action server and their console verbs.</summary>
    public static partial class DeskBuddySoftwareInstaller
    {
        static void InstallMotionD3(DeskBuddyConfig cfg, GameObject app, GameObject robot, NeckLink link)
        {
            if (robot == null) return;
            var motion = D3ConfigBuilder.Motion();
            D3ConfigBuilder.ApplyMotionValues(cfg);

            var look = Ensure<LookAtController>(app);
            look.config = motion;
            look.neck = robot.GetComponent<NeckFirmware>();
            link.lookAt = look;

            var server = Ensure<ActionServer>(app);
            server.config = motion;
            server.brain = app.GetComponent<RobotBrain>();
            server.lookAt = look;
            server.firmware = robot.GetComponent<FirmwareLoop>();

            var att = Ensure<AttentionManager>(app);
            att.config = motion;
            att.lookAt = look;
            att.mics = robot.GetComponentInChildren<MicArray>(true);
            att.touch = robot.GetComponent<TouchPads>();
            att.actions = server;
            server.attention = att;

            Ensure<ActionConsole>(app).server = server;
            InstallFaceD3(app, robot);
            InstallWorldD3(app, robot);
            EditorUtility.SetDirty(app);
        }
    }
}
