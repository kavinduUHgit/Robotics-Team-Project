using Newtonsoft.Json.Linq;

namespace DeskBuddy.Bridge.Protocol
{
    /// <summary>PBP v1 envelope: <c>{"v":1,"t":"telemetry","id":"u-000123","ts":1765966800123,"src":"unity","p":{}}</c>.</summary>
    public class PbpEnvelope
    {
        /// <summary>Protocol version (1).</summary>
        public int V { get; set; } = 1;
        /// <summary>Message type.</summary>
        public string T { get; set; }
        /// <summary>Message id.</summary>
        public string Id { get; set; }
        /// <summary>Sim time (ms).</summary>
        public long Ts { get; set; }
        /// <summary>Sender: unity, brain or robot.</summary>
        public string Src { get; set; }
        /// <summary>Payload.</summary>
        public JObject P { get; set; } = new JObject();
    }
}
