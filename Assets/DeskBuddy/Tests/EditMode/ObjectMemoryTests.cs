using DeskBuddy.Brain;
using DeskBuddy.Core;
using DeskBuddy.Memory;
using DeskBuddy.Navigation;
using NUnit.Framework;
using UnityEngine;

namespace DeskBuddy.Tests
{
    /// <summary>
    /// Where the robot believes things are. A monitor seen side-on with the sonar echo coming
    /// from the plant behind it was remembered 43 cm off, and the robot then drove onto the
    /// monitor's stand: these pin the three fixes.
    /// </summary>
    public class ObjectMemoryTests
    {
        static BlackBoard Board()
        {
            var cfg = ScriptableObject.CreateInstance<DeskBuddyConfig>();
            cfg.robot = ScriptableObject.CreateInstance<RobotConfig>();
            cfg.perception = ScriptableObject.CreateInstance<PerceptionConfig>();
            var bb = new BlackBoard
            {
                Config = cfg,
                Odometry = new Odometry(cfg.robot),
                Telemetry = new Telemetry(),
                Memory = new RobotMemory(System.IO.Path.Combine(Application.temporaryCachePath, "objmem_test.json"), "Test"),
            };
            bb.Odometry.SetPose(new Pose2D(0f, 0f, 0f));   // at the origin facing +z
            return bb;
        }

        /// <summary>A monitor dead ahead, its box above the horizon (held up on a stand), sized to be <paramref name="range"/> away.</summary>
        static Detection Monitor(BlackBoard bb, float range)
        {
            float tanV = Mathf.Tan(bb.Config.robot.cameraVerticalFov * 0.5f * Mathf.Deg2Rad);
            float h = 0.35f / (2f * tanV * range);
            return new Detection { Label = "tv", Confidence = 0.95f, Box = new Rect(0.3f, 0.55f, 0.4f, h) };
        }

        [Test]
        public void SonarEchoFromSomethingElse_IsNotUsedForTheObject()
        {
            var bb = Board();
            var tv = Monitor(bb, 0.9f);   // a whole box: nearer, the 35 cm panel runs off the top of the frame
            bb.Telemetry.SonarEcho = true;
            bb.Telemetry.SonarFiltered = 0.2f;   // the beam went under the panel to something nearer

            Assert.That(ObjectMemory.Estimate(bb, tv, out var at, out var how), Is.True);
            Assert.That(how, Is.EqualTo("box size"));
            Assert.That(at.y, Is.EqualTo(0.9f + bb.Config.robot.cameraForward).Within(0.03f));

            bb.Telemetry.SonarFiltered = 0.85f;  // an echo that agrees is used: it is the more precise range
            Assert.That(ObjectMemory.Estimate(bb, tv, out _, out how), Is.True);
            Assert.That(how, Is.EqualTo("sonar"));
        }

        [Test]
        public void OneSightingElsewhere_DoesNotMoveARememberedObject_AgreeingOnesDo()
        {
            var bb = Board();
            var mem = new ObjectMemory();
            var p = bb.Config.perception;
            Vector2 home = new Vector2(0f, 0.25f), elsewhere = new Vector2(-0.43f, 0.3f);
            mem.Observe(bb, "tv", home, 0.9f);

            bb.Time = 1f;
            mem.Observe(bb, "tv", elsewhere, 0.9f);
            Assert.That(Recall(bb, "tv"), Is.EqualTo(home), "a single sighting somewhere else is ignored");

            for (int i = 1; i < p.moveConfirmations; i++) { bb.Time += p.moveConfirmTime; mem.Observe(bb, "tv", elsewhere, 0.9f); }
            Assert.That(Vector2.Distance(Recall(bb, "tv"), elsewhere), Is.LessThan(0.01f), "repeated sightings that agree: it really moved");

            mem.Observe(bb, "tv", elsewhere + new Vector2(0.05f, 0f), 0.9f);
            Assert.That(Recall(bb, "tv").x, Is.GreaterThan(elsewhere.x).And.LessThan(elsewhere.x + 0.05f), "the same place again is averaged in");
        }

        [Test]
        public void MonitorStand_IsKeptOut()
        {
            var bb = Board();
            var nav = ScriptableObject.CreateInstance<NavConfig>();
            nav.cellSize = 0.02f;
            nav.gridMin = new Vector2(-0.5f, -0.5f);
            nav.gridMax = new Vector2(0.5f, 0.5f);
            var grid = new OccupancyGrid(nav);
            bb.Costs = new CostMap(grid, nav);
            var mem = new ObjectMemory();
            mem.Observe(bb, "tv", new Vector2(0f, 0.25f), 0.9f);

            mem.UpdateKeepOuts(bb);
            Assert.That(bb.Config.perception.TryGetSize("tv", out var size), Is.True);
            float half = size.standSize * 0.5f;
            Assert.That(bb.Costs.IsBlocked(new Vector2(half - 0.02f, 0.25f)), Is.True, "the base is a wall");
            Assert.That(bb.Costs.IsBlocked(new Vector2(0f, -0.1f)), Is.False, "the middle of the desk is free");
        }

        [Test]
        public void MonitorCutOffAtTheEdgeOfTheFrame_IsNotPlaced()
        {
            var bb = Board();
            // Only the panel's end in view, running off the top and the left of the frame: the box's
            // bottom is desk under the overhang, nowhere near the stand.
            var end = new Detection { Label = "tv", Confidence = 0.9f, Box = Rect.MinMaxRect(0f, 0.26f, 0.3f, 1f) };
            Assert.That(ObjectMemory.Estimate(bb, end, out _, out _), Is.False);
            var cup = new Detection { Label = "cup", Confidence = 0.9f, Box = Rect.MinMaxRect(0f, 0.2f, 0.1f, 0.4f) };
            Assert.That(ObjectMemory.Estimate(bb, cup, out _, out _), Is.True, "objects standing on the desk still use the ground plane");
        }

        [Test]
        public void OlderMemory_DropsTheMonitorOnce_KeepsTheRest()
        {
            string path = System.IO.Path.Combine(Application.temporaryCachePath, "objmem_migrate.json");
            var old = new MemoryData { mapFormat = MemoryData.TrustedEdgesFormat };
            old.objects.Add(new RememberedObject { name = "tv", x = 0.23f, z = 0.26f, confidence = 0.9f });
            old.objects.Add(new RememberedObject { name = "potted plant", x = -0.27f, z = 0.24f, confidence = 0.9f });
            System.IO.File.WriteAllText(path, JsonUtility.ToJson(old));

            var mem = new RobotMemory(path, "Test");
            Assert.That(mem.Load(null, out _), Is.True);
            Assert.That(mem.TryRecall("tv", out _), Is.False, "placed from cut-off views by older versions: re-learnt");
            Assert.That(mem.TryRecall("potted plant", out _), Is.True);
            Assert.That(mem.Data.mapFormat, Is.EqualTo(MemoryData.CurrentMapFormat));
            System.IO.File.Delete(path);
        }

        static Vector2 Recall(BlackBoard bb, string label)
        {
            Assert.That(bb.Memory.TryRecall(label, out var o), Is.True);
            return new Vector2(o.x, o.z);
        }
    }
}
