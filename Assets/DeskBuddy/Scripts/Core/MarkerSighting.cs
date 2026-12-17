namespace DeskBuddy.Core
{
    /// <summary>
    /// One detection of the dock's ArUco marker, as OpenCV's detectMarkers + solvePnP would give it on
    /// the real robot, reduced to the desk plane. Everything is relative to the camera: the brain
    /// turns it into a pose using where it knows the dock is.
    /// </summary>
    public struct MarkerSighting
    {
        /// <summary>Marker id: which face of the dock's marker cube (0 front, 1 left, 2 right).</summary>
        public int Id;
        /// <summary>Horizontal distance from the camera lens to the marker centre (m).</summary>
        public float Range;
        /// <summary>Angle from the camera's optical axis to the marker centre (rad, + = to the right).</summary>
        public float Bearing;
        /// <summary>
        /// The marker's facing relative to the line of sight (rad): 0 when it faces the camera square on,
        /// + when its face is turned clockwise (seen from above).
        /// </summary>
        public float RelativeYaw;
        /// <summary>Sim time of the camera frame (s).</summary>
        public float Time;
    }
}
