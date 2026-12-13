using UnityEngine;

namespace DeskBuddy.UI
{
    /// <summary>Smoothly follows a target from behind and above (camera key 3).</summary>
    public class FollowCam : MonoBehaviour
    {
        public Transform target;
        public string targetName = "PerceptBot";
        [Tooltip("Metres behind the target.")] public float back = 0.25f;
        [Tooltip("Metres above the target.")] public float up = 0.15f;
        [Tooltip("Look at a point this far in front of the robot.")] public float lookAhead = 0.08f;
        public float positionSmoothTime = 0.25f;
        public float rotationSharpness = 8f;

        Vector3 _vel;

        void Start()
        {
            if (target == null)
            {
                var go = GameObject.Find(targetName);
                if (go) target = go.transform;
            }
            Snap();
        }

        public void Snap()
        {
            if (target == null) return;
            transform.position = DesiredPosition();
            transform.rotation = DesiredRotation();
        }

        Vector3 FlatForward()
        {
            var f = Vector3.ProjectOnPlane(target.forward, Vector3.up);
            return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
        }

        Vector3 DesiredPosition() => target.position - FlatForward() * back + Vector3.up * up;

        Quaternion DesiredRotation()
        {
            var lookAt = target.position + FlatForward() * lookAhead + Vector3.up * 0.03f;
            return Quaternion.LookRotation(lookAt - transform.position, Vector3.up);
        }

        void LateUpdate()
        {
            if (target == null) return;
            transform.position = Vector3.SmoothDamp(transform.position, DesiredPosition(), ref _vel, positionSmoothTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, DesiredRotation(),
                1f - Mathf.Exp(-rotationSharpness * Time.deltaTime));
        }
    }
}
