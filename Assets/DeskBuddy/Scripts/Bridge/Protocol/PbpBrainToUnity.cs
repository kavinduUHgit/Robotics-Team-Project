using System.Collections.Generic;
using Newtonsoft.Json.Linq;

// PBP v1 DTOs, brain → Unity. Mirrors percy/protocol/models.py. DTO-only file: several small classes by design.
namespace DeskBuddy.Bridge.Protocol
{
    public class PbpHelloAck { public string BrainVersion { get; set; } public string SessionId { get; set; } public bool Accepted { get; set; } = true; public string Reason { get; set; } = ""; }
    public class PbpHeartbeat { public long Seq { get; set; } public string BrainState { get; set; } = "ok"; public Dictionary<string, string> Modules { get; set; } = new Dictionary<string, string>(); }
    public class PbpActionRequest { public string ActionId { get; set; } public string Type { get; set; } public JObject Args { get; set; } = new JObject(); public int Priority { get; set; } = 50; public double TimeoutS { get; set; } = 30.0; public string Source { get; set; } = "skill"; }
    public class PbpActionCancel { public string ActionId { get; set; } public string Reason { get; set; } = ""; }
    public class PbpFace { public string Op { get; set; } public string Name { get; set; } public double? Intensity { get; set; } public double? DurationS { get; set; } public string Mode { get; set; } public string Args { get; set; } public string Text { get; set; } public double? Seconds { get; set; } public List<double> Gaze { get; set; } }
    public class PbpLed { public string Pattern { get; set; } public string Colour { get; set; } = "#33aaff"; public double Speed { get; set; } = 1.0; public double Brightness { get; set; } = 1.0; public double Seconds { get; set; } public double? Progress { get; set; } }
    public class PbpHeadlights { public double Level { get; set; } }
    /// <summary>Simulation only: change the simulated world (phone_ring / phone_silence); the robot senses the result.</summary>
    public class PbpSimWorld { public string Event { get; set; } public double Seconds { get; set; } = 15.0; }
    public class PbpSpeakHeader { public string UtteranceId { get; set; } public string Text { get; set; } public string Emotion { get; set; } = "neutral"; public int SampleRate { get; set; } = 22050; public bool Interruptible { get; set; } = true; public string Format { get; set; } = "wav"; }
    public class PbpSpeakStop { public string UtteranceId { get; set; } }
    public class PbpSound { public string Name { get; set; } public double Volume { get; set; } = 1.0; }
    public class PbpSubscribe { public string Stream { get; set; } = "robotcam"; public bool Enabled { get; set; } = true; public double Fps { get; set; } = 5.0; public int W { get; set; } = 640; public int H { get; set; } = 480; }
    public class PbpPhotoRequest { public string RequestId { get; set; } public string Res { get; set; } = "full"; public bool Flash { get; set; } public double CountdownS { get; set; } }
    public class PbpMoodNudge { public double Energy { get; set; } public double Curiosity { get; set; } public double Social { get; set; } public string Reason { get; set; } = ""; }
    public class PbpConfigSet { public string Key { get; set; } public JToken Value { get; set; } }
    public class PbpToast { public string Text { get; set; } public double Seconds { get; set; } = 3.0; }
    public class PbpPanel { public List<JObject> Timers { get; set; } = new List<JObject>(); public List<JObject> Alarms { get; set; } = new List<JObject>(); public List<JObject> Reminders { get; set; } = new List<JObject>(); public List<JObject> Todos { get; set; } = new List<JObject>(); public string ChatLine { get; set; } public string Transcript { get; set; } public string Intent { get; set; } public Dictionary<string, double> Latency { get; set; } = new Dictionary<string, double>(); }
    public class PbpUi { public string Kind { get; set; } public PbpToast Toast { get; set; } public PbpPanel Panel { get; set; } }
    public class PbpDetection { public string Label { get; set; } public double Conf { get; set; } public List<double> Bbox { get; set; } = new List<double>(); public int? TrackId { get; set; } public string Name { get; set; } public double? Az { get; set; } public double? El { get; set; } }
    public class PbpGesture { public string Name { get; set; } public double Conf { get; set; } }
    public class PbpTagPose { public int Id { get; set; } public double Range { get; set; } public double Bearing { get; set; } public double Yaw { get; set; } }
    public class PbpVisionResults { public long FrameSeq { get; set; } public string Source { get; set; } = "robotcam"; public List<double> UserHead { get; set; } public List<PbpDetection> Detections { get; set; } = new List<PbpDetection>(); public List<PbpGesture> Gestures { get; set; } = new List<PbpGesture>(); public List<PbpTagPose> TagPoses { get; set; } = new List<PbpTagPose>(); }
}
