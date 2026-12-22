using System.IO;
using System.Linq;
using DeskBuddy.Bridge.Protocol;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DeskBuddy.Tests
{
    /// <summary>PBP v1 contract (C# side): every golden example parses into its DTO and serialises back unchanged.</summary>
    public class PbpContractTests
    {
        static string Dir => Path.Combine(Application.dataPath, "..", "Protocol", "examples");

        static string[] Files() => Directory.Exists(Dir) ? Directory.GetFiles(Dir, "*.json").OrderBy(f => f).ToArray() : new string[0];

        [Test]
        public void EveryType_HasAnExample_AndADto()
        {
            var names = Files().Select(Path.GetFileNameWithoutExtension).ToArray();
            Assert.That(names, Is.EquivalentTo(PbpCodec.Payloads.Keys));
        }

        [TestCaseSource(nameof(Files))]
        public void Example_RoundTrips(string path)
        {
            var text = File.ReadAllText(path);
            var env = PbpCodec.Decode(text);
            Assert.That(env.T, Is.EqualTo(Path.GetFileNameWithoutExtension(path)));
            Assert.That(env.V, Is.EqualTo(1));
            var dto = PbpCodec.PayloadOf(env);
            Assert.That(dto, Is.Not.Null);
            var back = JObject.FromObject(dto, PbpCodec.Serializer);
            Assert.That(JToken.DeepEquals(Normalise(back), Normalise(env.P)), Is.True, $"{env.T}\nexample: {env.P}\nC#:      {back}");
            var again = PbpCodec.Decode(PbpCodec.Encode(env));
            Assert.That(JToken.DeepEquals(Normalise(again.P), Normalise(env.P)), Is.True);
        }

        [Test]
        public void FaceFrameVariant_Parses()
        {
            var env = PbpCodec.Decode(File.ReadAllText(Path.Combine(Dir, "variants", "frame.face.json")));
            var h = (PbpFrameHeader)PbpCodec.PayloadOf(env);
            Assert.That(h.Stream, Is.EqualTo("face"));
            Assert.That(h.Format, Is.EqualTo("png"));
            Assert.That(h.W, Is.EqualTo(128));
            Assert.That(h.H, Is.EqualTo(64));
        }

        [Test]
        public void FaceAlertVariant_Parses()
        {
            var f = (PbpFace)PbpCodec.PayloadOf(PbpCodec.Decode(File.ReadAllText(Path.Combine(Dir, "variants", "face.alert.json"))));
            Assert.That(f.Op, Is.EqualTo("mode"));
            Assert.That(DeskBuddy.Face.FaceController.TryParseMode(f.Mode, out var mode), Is.True);
            Assert.That(mode, Is.EqualTo(DeskBuddy.Face.FaceMode.Alert));
            Assert.That(f.Args.Split('|').Length, Is.EqualTo(3));
        }

        [Test]
        public void ConfigSetSensorsVariant_IsAllowed()
        {
            var c = (PbpConfigSet)PbpCodec.PayloadOf(PbpCodec.Decode(File.ReadAllText(Path.Combine(Dir, "variants", "config.set.sensors.json"))));
            Assert.That(DeskBuddy.Bridge.ConfigWhitelist.IsAllowed(c.Key), Is.True);
            Assert.That((bool)c.Value, Is.True);
        }

        [Test]
        public void SimWorld_RingsThePhone()
        {
            var w = (PbpSimWorld)PbpCodec.PayloadOf(PbpCodec.Decode(File.ReadAllText(Path.Combine(Dir, "sim.world.json"))));
            Assert.That(w.Event, Is.EqualTo("phone_ring"));
            Assert.That(w.Seconds, Is.EqualTo(15.0));
        }

        [Test]
        public void UiPanel_CarriesTodos()
        {
            var ui = (PbpUi)PbpCodec.PayloadOf(PbpCodec.Decode(File.ReadAllText(Path.Combine(Dir, "ui.json"))));
            Assert.That(ui.Panel.Todos.Count, Is.EqualTo(1));
            Assert.That((string)ui.Panel.Todos[0]["text"], Is.EqualTo("buy stamps"));
        }

        [Test]
        public void Binary_RoundTrips()
        {
            var env = PbpCodec.Make("photo", new PbpPhotoHeader { RequestId = "x", W = 2, H = 1 }, 5);
            var data = new byte[] { 0xFF, 0xD8, 1, 2, 3, 0xFF, 0xD9 };
            var back = PbpCodec.DecodeBinary(PbpCodec.EncodeBinary(env, data), out var got);
            Assert.That(back.T, Is.EqualTo("photo"));
            Assert.That(got, Is.EqualTo(data));
        }

        [Test]
        public void UnknownFields_Ignored_UnknownType_Null()
        {
            var env = PbpCodec.Decode("{\"v\":1,\"t\":\"face\",\"id\":\"b-1\",\"ts\":1,\"src\":\"brain\",\"p\":{\"op\":\"clip\",\"name\":\"love\",\"future\":1}}");
            Assert.That(((PbpFace)PbpCodec.PayloadOf(env)).Name, Is.EqualTo("love"));
            Assert.That(PbpCodec.PayloadOf(PbpCodec.Decode("{\"v\":1,\"t\":\"warp\",\"id\":\"b\",\"ts\":1,\"src\":\"brain\",\"p\":{}}")), Is.Null);
        }

        /// <summary>Integers and floats compare as numbers (1 == 1.0).</summary>
        static JToken Normalise(JToken t)
        {
            switch (t.Type)
            {
                case JTokenType.Integer: return new JValue((double)t);
                case JTokenType.Float: return new JValue((double)t);
                case JTokenType.Object:
                    var o = new JObject();
                    foreach (var p in ((JObject)t).Properties()) o[p.Name] = Normalise(p.Value);
                    return o;
                case JTokenType.Array: return new JArray(((JArray)t).Select(Normalise));
                default: return t.DeepClone();
            }
        }
    }
}
