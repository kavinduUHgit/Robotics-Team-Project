using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Personality;
using DeskBuddy.UI;
using DeskBuddy.Voice;
using DeskBuddy.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeskBuddy.EditorTools
{
    public static partial class DeskBuddySoftwareInstaller
    {
        const string LedMaterialPath = "Assets/DeskBuddy/Materials/M_StatusLED.mat";
        // StatusLED: a 12 mm emissive dome on top of the robot, towards the back.
        const float LedDiameter = 0.012f;
        const float LedBack = -0.02f;

        /// <summary>Status LED, expression controller, phone notifier and the remember panel.</summary>
        static void InstallPersonality(DeskBuddyConfig cfg, GameObject systems, GameObject app, GameObject robot)
        {
            Renderer ledRenderer = null;
            if (robot != null && !IsD3)   // D3: the RGB LED bar device shows the status (InstallSystemsD3)
            {
                var led = robot.transform.Find("StatusLED");
                if (led == null)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    go.name = "StatusLED";
                    Object.DestroyImmediate(go.GetComponent<Collider>());   // a light, not a bumper
                    go.transform.SetParent(robot.transform, false);
                    led = go.transform;
                }
                {
                    var visual = robot.transform.Find("Visual");
                    float top = 0.07f;
                    if (visual != null)
                    {
                        var b = new Bounds(robot.transform.position, Vector3.zero);
                        foreach (var r in visual.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                        top = b.max.y - robot.transform.position.y;
                    }
                    led.localPosition = new Vector3(0f, top, LedBack);
                    led.localScale = Vector3.one * LedDiameter;
                }
                led.gameObject.layer = robot.layer;
                ledRenderer = led.GetComponent<Renderer>();
                ledRenderer.sharedMaterial = LedMaterial();
                ledRenderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            var expr = Ensure<ExpressionController>(app);
            expr.config = cfg;
            expr.brain = app.GetComponent<RobotBrain>();
            expr.led = ledRenderer;
            expr.chirps = robot != null ? robot.GetComponentInChildren<ChirpSynth>(true) : null;
            expr.voice = app.GetComponent<VoiceController>();

            var phone = GameObject.Find("Environment/Props/Phone");
            if (phone != null)
            {
                var pn = Ensure<PhoneNotifier>(phone);
                pn.config = cfg;
                var glass = phone.transform.Find("Glass");
                pn.screen = glass != null ? glass.GetComponent<Renderer>() : null;
            }

            var hud = EnsureChild(systems, "HUD");
            var panel = Place(EnsureChild(hud, "Remember"), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(720f, 520f));
            var rp = Ensure<RememberPanel>(panel);
            rp.config = cfg;
            rp.brain = app.GetComponent<RobotBrain>();
            var help = hud.transform.Find("Help");
            if (help != null) help.SetAsLastSibling();
        }

        static Material LedMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(LedMaterialPath);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_StatusLED" };
            mat.SetColor("_BaseColor", new Color(0.0f, 0.8f, 0.9f));
            mat.SetFloat("_Smoothness", 0.9f);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.SetColor("_EmissionColor", new Color(0.0f, 0.8f, 0.9f) * 2f);
            AssetDatabase.CreateAsset(mat, LedMaterialPath);
            return mat;
        }
    }
}
