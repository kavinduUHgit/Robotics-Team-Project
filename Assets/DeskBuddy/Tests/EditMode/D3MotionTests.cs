using DeskBuddy.Motion;
using DeskBuddy.Navigation;
using NUnit.Framework;
using UnityEngine;

namespace DeskBuddy.Tests
{
    /// <summary>P4 pure parts: primitives, action arguments and channels, complementary heading.</summary>
    public class D3MotionTests
    {
        static readonly string[] Names =
        {
            "nod_yes", "shake_no", "maybe", "look_around", "look_down_at_desk", "stretch", "shy_turn",
            "wiggle", "happy_bounce", "startle_back", "dizzy", "peek_edge", "spin_360",
            "dance_step_a", "dance_step_b", "dance_step_c", "dance_step_d", "bow"
        };

        [Test]
        public void Library_HasEverySpecPrimitive()
        {
            var lib = PrimitiveLibrary.Build(new PrimitiveConfig());
            foreach (var n in Names)
            {
                Assert.That(lib.ContainsKey(n), n);
                Assert.That(lib[n].Duration, Is.GreaterThan(0.2f), n);
            }
        }

        [Test]
        public void NodYes_MovesTiltNotPan_AndEndsCentred()
        {
            var nod = PrimitiveLibrary.Build(new PrimitiveConfig())["nod_yes"];
            Assert.That(nod.UsesBody, Is.False);
            float maxTilt = 0f;
            for (float t = 0f; t <= nod.Duration; t += 0.01f)
            {
                var f = nod.Sample(t);
                maxTilt = Mathf.Max(maxTilt, Mathf.Abs(f.Tilt));
                Assert.That(f.Pan, Is.EqualTo(0f).Within(1e-4f));
            }
            Assert.That(maxTilt, Is.GreaterThan(8f));
            Assert.That(nod.Sample(nod.Duration).Tilt, Is.EqualTo(0f).Within(0.5f));
        }

        [Test]
        public void ShakeNo_MovesPan()
        {
            var shake = PrimitiveLibrary.Build(new PrimitiveConfig())["shake_no"];
            float maxPan = 0f;
            for (float t = 0f; t <= shake.Duration; t += 0.01f) maxPan = Mathf.Max(maxPan, Mathf.Abs(shake.Sample(t).Pan));
            Assert.That(maxPan, Is.GreaterThan(15f));
        }

        [Test]
        public void BodyPrimitives_AreCareful()
        {
            var lib = PrimitiveLibrary.Build(new PrimitiveConfig());
            Assert.That(lib["wiggle"].UsesBody && lib["spin_360"].UsesBody);
            var r = MotionPrimitive.Drive(lib["happy_bounce"].Sample(0.05f));
            Assert.That(r.Mode, Is.EqualTo(DeskBuddy.Core.DriveMode.Careful));
        }

        [Test]
        public void Action_ArgsAndChannels()
        {
            var a = RobotAction.Make("look_at").With("pan_deg", 40.5f).With("name", "x");
            Assert.That(a.Float("pan_deg"), Is.EqualTo(40.5f));
            Assert.That(a.Float("missing", -1f), Is.EqualTo(-1f));
            Assert.That(a.Text("name"), Is.EqualTo("x"));
            Assert.That(ActionServer.ChannelOf("look_at"), Is.EqualTo(ActionChannel.Neck));
            Assert.That(ActionServer.ChannelOf("dock"), Is.EqualTo(ActionChannel.Motion));
            Assert.That(ActionServer.ChannelOf("play_clip"), Is.EqualTo(ActionChannel.Choreography));
            Assert.That(ActionServer.ChannelOf("scan_for"), Is.EqualTo(ActionChannel.Vision));
            Assert.That(ActionServer.ChannelOf("fly"), Is.Null);
        }

        [Test]
        public void Odometry_ComplementaryHeading()
        {
            var o = new Odometry(0.015f, 1200, 0.1f) { GyroWeight = 0.5f };
            o.Integrate(0.01f, -0.01f, 0.1f);    // encoders say 0.2 rad, gyro 0.1 rad
            Assert.That(o.Pose.Heading, Is.EqualTo(0.15f).Within(1e-4f));
        }

        [Test]
        public void Odometry_SlippingTracks_HoldThePose()
        {
            var o = new Odometry(0.015f, 1200, 0.1f) { GyroWeight = 0.98f, SlipMinTurn = 0.02f, SlipGyroShare = 0.3f };
            o.Integrate(0.01f, 0f, 0.001f);      // one track runs, the gyro sees no turn
            Assert.That(o.Slipping, Is.True);
            Assert.That(o.Pose.Position.magnitude, Is.LessThan(1e-5f), "a slipping track moves nothing");
            Assert.That(o.Pose.Heading, Is.EqualTo(0.001f).Within(1e-5f), "the gyro has the last word");
            o.Integrate(0.01f, -0.01f, 0.19f);   // a real turn
            Assert.That(o.Slipping, Is.False);
        }

        [Test]
        public void Odometry_StraightDrive_IsNotSlip()
        {
            var o = new Odometry(0.015f, 1200, 0.1f) { GyroWeight = 0.98f, SlipMinTurn = 0.02f };
            o.Integrate(0.01f, 0.01f, 0f);
            Assert.That(o.Slipping, Is.False);
            Assert.That(o.Pose.Z, Is.EqualTo(0.01f).Within(1e-5f));
        }
    }
}
