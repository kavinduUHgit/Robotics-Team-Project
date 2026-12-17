using UnityEngine;

namespace DeskBuddy.Hardware
{
    /// <summary>
    /// Makes the rubber belts look like they move: the tread pattern of each belt (TrackTread shader) is
    /// shifted by how far that side's sprocket has turned. Visual only.
    /// </summary>
    public class TrackVisuals : MonoBehaviour
    {
        [Tooltip("Left belt renderer.")] public Renderer beltLeft;
        [Tooltip("Right belt renderer.")] public Renderer beltRight;
        [Tooltip("A driven sprocket link on the left.")] public ArticulationBody sprocketLeft;
        [Tooltip("A driven sprocket link on the right.")] public ArticulationBody sprocketRight;
        [Tooltip("Sprocket radius (m).")] public float radius = 0.016f;

        static readonly int TravelId = Shader.PropertyToID("_TreadTravel");
        MaterialPropertyBlock _mpb;

        void LateUpdate()
        {
            _mpb ??= new MaterialPropertyBlock();
            Apply(beltLeft, sprocketLeft);
            Apply(beltRight, sprocketRight);
        }

        void Apply(Renderer belt, ArticulationBody sprocket)
        {
            if (belt == null || sprocket == null || sprocket.dofCount == 0) return;
            // Driving forward the bottom run moves backwards relative to the body: negative arc length.
            float travel = -sprocket.jointPosition[0] * radius;
            belt.GetPropertyBlock(_mpb);
            _mpb.SetFloat(TravelId, travel);
            belt.SetPropertyBlock(_mpb);
        }
    }
}
