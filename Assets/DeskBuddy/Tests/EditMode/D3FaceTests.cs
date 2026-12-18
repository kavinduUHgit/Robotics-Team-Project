using System.Diagnostics;
using DeskBuddy.Choreography;
using DeskBuddy.Face;
using DeskBuddy.Motion;
using NUnit.Framework;

namespace DeskBuddy.Tests
{
    /// <summary>P5: emotions, clips, renderer speed, modes, QR structure.</summary>
    public class D3FaceTests
    {
        static FaceEngine Engine() => new FaceEngine(null, new System.Random(3));

        [Test]
        public void Library_Has18Emotions_And40Clips()
        {
            var e = Engine();
            Assert.That(e.Emotions.Count, Is.GreaterThanOrEqualTo(18));
            Assert.That(e.ClipLibraryMap.Count, Is.GreaterThanOrEqualTo(40));
        }

        [Test]
        public void Clips_ReferenceOnlyKnownThings()
        {
            var e = Engine();
            var prims = PrimitiveLibrary.Build(new PrimitiveConfig());
            foreach (var c in e.ClipLibraryMap.Values)
            {
                Assert.That(c.duration, Is.LessThanOrEqualTo(ExpressionClip.MaxDuration), c.name);
                foreach (var k in c.face) Assert.That(e.Emotions.ContainsKey(k.emotion), $"{c.name}: {k.emotion}");
                foreach (var k in c.overlays) Assert.That(FaceIcons.Has(k.icon), $"{c.name}: {k.icon}");
                foreach (var k in c.body) Assert.That(prims.ContainsKey(k.primitive), $"{c.name}: {k.primitive}");
            }
        }

        [Test]
        public void EveryEmotion_DrawsSomething()
        {
            foreach (var name in EmotionLibrary.Names)
            {
                var e = Engine();
                e.Tick(0f);
                e.SetEmotion(name);
                e.Tick(1f);
                int lit = 0;
                foreach (var p in e.Canvas.Pixels) if (p > 0) lit++;
                Assert.That(lit, Is.GreaterThan(200), name);
            }
        }

        [Test]
        public void Render_IsFast()
        {
            var e = Engine();
            e.SetEmotion("curious");
            e.Tick(0f);
            var sw = Stopwatch.StartNew();
            for (int i = 1; i <= 200; i++) e.Tick(i / 60f);
            double ms = sw.Elapsed.TotalMilliseconds / 200.0;
            Assert.That(ms, Is.LessThan(2.0), $"{ms:F3} ms per frame (spec target 0.3 ms in a build)");
        }

        [Test]
        public void ClipPlayer_FiresKeys_AndEnds()
        {
            var e = Engine();
            e.Tick(0f);
            Assert.That(e.PlayClip("answer_yes"));
            e.Tick(0.5f);
            Assert.That(e.EmotionName, Is.EqualTo("happy"));
            e.Tick(3f);
            Assert.That(e.Clips.Current, Is.Null);
        }

        [Test]
        public void HigherPriorityClip_Interrupts_LowerWaits()
        {
            var e = Engine();
            e.Tick(0f);
            e.PlayClip("think_loop");          // priority 1
            e.PlayClip("react_edge_scared");   // priority 6 → now
            Assert.That(e.Clips.Current.name, Is.EqualTo("react_edge_scared"));
            e.PlayClip("speak_idle");          // priority 1 → queued
            Assert.That(e.Clips.Current.name, Is.EqualTo("react_edge_scared"));
        }

        [Test]
        public void Modes_Render()
        {
            foreach (FaceMode m in System.Enum.GetValues(typeof(FaceMode)))
            {
                var e = Engine();
                e.SetMode(m, m == FaceMode.Qr ? "HELLO" : m == FaceMode.Timer ? "30/60" : m == FaceMode.IconCaption ? "battery_2|LOW BATTERY" : "HI");
                e.Tick(0.5f);
                int lit = 0;
                foreach (var p in e.Canvas.Pixels) if (p > 0) lit++;
                Assert.That(lit, Is.GreaterThan(10), m.ToString());
            }
        }

        [Test]
        public void Qr_FormatBits_AndFinders()
        {
            Assert.That(QrCode.FormatBits(0), Is.EqualTo(0b111011111000100));
            var q = QrCode.Encode("PERCEPTBOT");
            Assert.That(q, Is.Not.Null);
            // Finder corners dark, separator light.
            Assert.That(q[0, 0] && q[0, 24] && q[24, 0]);
            Assert.That(q[7, 7], Is.False);
            Assert.That(q[17, 8], Is.True, "dark module");
            Assert.That(QrCode.Encode(new string('x', 40)), Is.Null);
        }
    }
}
