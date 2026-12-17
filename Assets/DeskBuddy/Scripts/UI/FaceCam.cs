using UnityEngine;

namespace DeskBuddy.UI
{
    /// <summary>
    /// View 5: a camera that stays a fixed distance in front of the robot's face and looks at it, so the
    /// OLED expression can be read whatever the robot and its neck are doing.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class FaceCam : MonoBehaviour
    {
        [Tooltip("The face quad to look at (found by name under the robot if empty).")] public Transform face;
        [Tooltip("Robot root name used to find the face.")] public string robotName = "PerceptBot_D3";
        [Tooltip("Distance in front of the face (m).")] public float distance = 0.25f;
        [Tooltip("Camera height above the face centre (m).")] public float lift = 0.01f;
        [Tooltip("Position smoothing time (s).")] public float smoothing = 0.08f;

        Vector3 _vel;

        void LateUpdate()
        {
            if (face == null)
            {
                var robot = GameObject.Find(robotName);
                var t = robot != null ? FindDeep(robot.transform, "FaceDisplay") : null;
                if (t == null) return;
                face = t;
            }
            // The quad is turned 180° about Y, so its −forward is the direction the face shows.
            Vector3 front = -face.forward;
            front.y = Mathf.Clamp(front.y, -0.5f, 0.5f);
            var goal = face.position + front.normalized * distance + Vector3.up * lift;
            transform.position = Vector3.SmoothDamp(transform.position, goal, ref _vel, smoothing, Mathf.Infinity, Time.unscaledDeltaTime);
            transform.rotation = Quaternion.LookRotation(face.position - transform.position, Vector3.up);
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
