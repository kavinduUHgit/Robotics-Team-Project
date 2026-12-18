using System.Collections.Generic;
using Newtonsoft.Json.Linq;

// PBP v1 DTOs, Unity → brain. Field names map to snake_case (PbpCodec.Settings). Mirrors percy/protocol/models.py:
// keep both in step (protocol-change skill). DTO-only file: several small classes by design.
namespace DeskBuddy.Bridge.Protocol
{
    public class PbpCaps { public List<string> Sensors { get; set; } = new List<string>(); public List<string> Actions { get; set; } = new List<string>(); public List<string> Emotions { get; set; } = new List<string>(); public List<string> Clips { get; set; } = new List<string>(); public List<string> FaceModes { get; set; } = new List<string>(); }
    public class PbpHello { public string Robot { get; set; } public bool Sim { get; set; } public string FwVersion { get; set; } public PbpCaps Caps { get; set; } = new PbpCaps(); public string ConfigHash { get; set; } public string Token { get; set; } }
    public class PbpPose { public double X { get; set; } public double Z { get; set; } public double Yaw { get; set; } public List<double> Cov { get; set; } = new List<double>(); }
    public class PbpVel { public double V { get; set; } public double W { get; set; } }
    public class PbpNeck { public double PanCmd { get; set; } public double TiltCmd { get; set; } }
    public class PbpBattery { public double V { get; set; } public double Pct { get; set; } public double Ma { get; set; } public bool Charging { get; set; } public bool Docked { get; set; } }
    public class PbpMood { public double Energy { get; set; } public double Curiosity { get; set; } public double Social { get; set; } public string Label { get; set; } }
    public class PbpSafety { public bool Estop { get; set; } public List<string> ActiveVetoes { get; set; } = new List<string>(); }
    public class PbpDoa { public double Az { get; set; } public double Conf { get; set; } }
    public class PbpUser { public bool Present { get; set; } public bool Speaking { get; set; } public List<PbpDoa> Doa { get; set; } = new List<PbpDoa>(); public List<double> HeadPos { get; set; } }
    public class PbpRoom { public double TempC { get; set; } public double Rh { get; set; } public double Co2 { get; set; } public double Lux { get; set; } public double NoiseDb { get; set; } }

    public class PbpTelemetry
    {
        public PbpPose Pose { get; set; } = new PbpPose();
        public PbpVel Vel { get; set; } = new PbpVel();
        public PbpNeck Neck { get; set; } = new PbpNeck();
        public PbpBattery Battery { get; set; } = new PbpBattery();
        public double SocTemp { get; set; }
        public int Fan { get; set; }
        public bool Throttle { get; set; }
        public PbpMood Mood { get; set; } = new PbpMood();
        public PbpSafety Safety { get; set; } = new PbpSafety();
        public string Mode { get; set; }
        public string ActiveAction { get; set; }
        public string AttentionTarget { get; set; }
        public PbpUser User { get; set; } = new PbpUser();
        public PbpRoom Room { get; set; } = new PbpRoom();
        public double SimTimeScale { get; set; } = 1.0;
        public string Emotion { get; set; }
    }

    public class PbpTof { public string Mode { get; set; } public List<int> Mm { get; set; } = new List<int>(); public List<int> Status { get; set; } = new List<int>(); public List<int> Delta { get; set; } = new List<int>(); }
    public class PbpLR { public int L { get; set; } public int R { get; set; } }
    public class PbpCliff { public int Fl { get; set; } public int Fr { get; set; } public int Rl { get; set; } public int Rr { get; set; } }
    public class PbpImu { public double Ax { get; set; } public double Ay { get; set; } public double Az { get; set; } public double Gx { get; set; } public double Gy { get; set; } public double Gz { get; set; } public double Tilt { get; set; } }
    public class PbpTouch { public bool Head { get; set; } public bool Top { get; set; } public bool Left { get; set; } public bool Right { get; set; } }
    public class PbpSensors { public PbpTof Tof { get; set; } = new PbpTof(); public PbpLR Ir { get; set; } = new PbpLR(); public PbpCliff Cliff { get; set; } = new PbpCliff(); public PbpImu Imu { get; set; } = new PbpImu(); public PbpLR Enc { get; set; } = new PbpLR(); public PbpTouch Touch { get; set; } = new PbpTouch(); }

    public class PbpEvent { public string Kind { get; set; } public string Detail { get; set; } = ""; public JObject Data { get; set; } = new JObject(); }
    public class PbpActionFeedback { public string ActionId { get; set; } public string Status { get; set; } public double Progress { get; set; } public string Detail { get; set; } = ""; }
    public class PbpActionResult { public string ActionId { get; set; } public string Status { get; set; } public string Detail { get; set; } = ""; public Dictionary<string, double> Metrics { get; set; } = new Dictionary<string, double>(); }
    public class PbpFrameHeader { public string Stream { get; set; } = "robotcam"; public int W { get; set; } public int H { get; set; } public long Seq { get; set; } public long Ts { get; set; } public PbpNeck Neck { get; set; } = new PbpNeck(); public List<double> CamPose { get; set; } = new List<double>(); public int Q { get; set; } = 80; public string Format { get; set; } = "jpeg"; }
    public class PbpPhotoHeader { public string RequestId { get; set; } public int W { get; set; } public int H { get; set; } public int Q { get; set; } = 92; public string Format { get; set; } = "jpeg"; }
    public class PbpSpeakState { public string UtteranceId { get; set; } public string State { get; set; } public List<double> AmpEnv { get; set; } }
    public class PbpUiInput { public string Kind { get; set; } public string Panel { get; set; } public string Value { get; set; } }
}
