namespace DeskBuddy.Hardware
{
    /// <summary>One VL53L5CX frame: ranges in mm and a status per zone (row 0 = top).</summary>
    public class TofFrame8x8
    {
        /// <summary>Zones per side (8 or 4).</summary>
        public int Zones;
        /// <summary>Range per zone (mm); 0 when not valid.</summary>
        public float[] RangeMm;
        /// <summary>Status per zone.</summary>
        public TofZoneStatus[] Status;
        /// <summary>Sim time (s).</summary>
        public float Time;
        /// <summary>Frame counter.</summary>
        public int Sequence;

        /// <summary>Allocate a frame.</summary>
        public TofFrame8x8(int zones)
        {
            Zones = zones;
            RangeMm = new float[zones * zones];
            Status = new TofZoneStatus[zones * zones];
        }
    }
}
