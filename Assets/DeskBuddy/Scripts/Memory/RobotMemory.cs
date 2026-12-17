using System;
using System.Globalization;
using System.IO;
using DeskBuddy.Navigation;
using UnityEngine;

namespace DeskBuddy.Memory
{
    /// <summary>
    /// The robot's long-term memory: name, mood, lifetime stats, where objects were last seen,
    /// and the map. Stored as JSON in Application.persistentDataPath/deskbuddy_memory.json, so it
    /// survives Play-mode restarts. Pure C# apart from the default path.
    /// </summary>
    public class RobotMemory
    {
        /// <summary>File name inside the persistent data folder.</summary>
        public const string FileName = "deskbuddy_memory.json";

        readonly string _path;
        readonly string _defaultName;

        /// <summary>The data (always non-null).</summary>
        public MemoryData Data { get; private set; }

        /// <summary>Where the file lives.</summary>
        public string FilePath => _path;

        /// <summary>Raised after a successful save.</summary>
        public event Action Saved;

        /// <summary>Raised after "forget everything".</summary>
        public event Action Forgotten;

        /// <summary>Default file location.</summary>
        public static string DefaultPath => Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>Create a memory bound to a file (not loaded yet).</summary>
        public RobotMemory(string path, string defaultName)
        {
            _path = path;
            _defaultName = defaultName;
            Data = Fresh();
        }

        /// <summary>Whole days since the robot first woke up.</summary>
        public int DaysTogether
        {
            get
            {
                if (!DateTime.TryParse(Data.stats.firstMet, CultureInfo.InvariantCulture,
                        DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var first)) return 0;
                return Math.Max(0, (int)(DateTime.UtcNow - first).TotalDays);
            }
        }

        /// <summary>Load from disk into this memory and the grid. Returns false if there was no usable file.</summary>
        public bool Load(OccupancyGrid grid, out string detail)
        {
            Data = Fresh();
            if (!File.Exists(_path)) { detail = "no memory file yet: starting fresh"; return false; }
            try
            {
                var loaded = JsonUtility.FromJson<MemoryData>(File.ReadAllText(_path));
                if (loaded == null) { detail = "memory file was empty"; return false; }
                Data = loaded;
                if (string.IsNullOrEmpty(Data.robotName)) Data.robotName = _defaultName;
                if (Data.stats == null) Data.stats = new MemoryStats();
                if (string.IsNullOrEmpty(Data.stats.firstMet)) Data.stats.firstMet = Now();
                if (Data.objects == null) Data.objects = new System.Collections.Generic.List<RememberedObject>();
                bool mapOk = grid != null && grid.FromData(Data.grid);
                // Obstacles are only trusted in the session they were seen in; edges are remembered,
                // but can be crossed or erased (see OccupancyGrid.StartNewSession).
                bool legacy = Data.mapFormat < MemoryData.TrustedEdgesFormat;
                var n = mapOk ? grid.StartNewSession(legacy) : Vector2Int.zero;
                if (Data.mapFormat < MemoryData.CurrentMapFormat)
                    Data.objects.RemoveAll(o => System.Array.IndexOf(MemoryData.OnAStand, o.name) >= 0);
                Data.mapFormat = MemoryData.CurrentMapFormat;
                detail = $"loaded ({Data.objects.Count} objects, " + (!mapOk ? "no map" : legacy
                    ? $"older map: kept free space, dropped {n.x} obstacle and {n.y} edge cells to re-learn"
                    : $"map restored: {n.y} edge cells remembered, {n.x} obstacle cells to be seen again") + ")";
                return true;
            }
            catch (Exception e)
            {
                Data = Fresh();
                detail = "memory file unreadable (" + e.Message + "): starting fresh";
                return false;
            }
        }

        /// <summary>Write memory and the grid to disk. Returns false (with the reason) on failure.</summary>
        public bool Save(OccupancyGrid grid, out string detail)
        {
            try
            {
                Data.grid = grid?.ToData();
                Data.stats.lastSaved = Now();
                Directory.CreateDirectory(Path.GetDirectoryName(_path) ?? ".");
                File.WriteAllText(_path, JsonUtility.ToJson(Data));
                detail = "saved";
                Saved?.Invoke();
                return true;
            }
            catch (Exception e)
            {
                detail = "save failed: " + e.Message;
                return false;
            }
        }

        /// <summary>Delete the file and start over (name back to default, stats zero, map empty).</summary>
        public void Forget(OccupancyGrid grid)
        {
            if (File.Exists(_path)) File.Delete(_path);
            Data = Fresh();
            grid?.Clear();
            Forgotten?.Invoke();
        }

        /// <summary>Record where an object was seen.</summary>
        public void Remember(string name, Vector2 position, float confidence)
        {
            name = name.ToLowerInvariant();
            var o = Data.objects.Find(x => x.name == name);
            if (o == null) { o = new RememberedObject { name = name }; Data.objects.Add(o); }
            o.x = position.x;
            o.z = position.y;
            o.confidence = confidence;
            o.lastSeen = Now();
        }

        /// <summary>Seconds since the object was last seen (wall clock; memory spans sessions).</summary>
        public double AgeSeconds(RememberedObject o) =>
            DateTime.TryParse(o.lastSeen, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t)
                ? (DateTime.UtcNow - t).TotalSeconds : double.PositiveInfinity;

        /// <summary>Look up a remembered object by name.</summary>
        public bool TryRecall(string name, out RememberedObject obj)
        {
            name = name.ToLowerInvariant();
            obj = Data.objects.Find(x => x.name == name);
            return obj != null;
        }

        MemoryData Fresh() => new MemoryData
        {
            robotName = _defaultName,
            stats = new MemoryStats { firstMet = Now() },
            mapFormat = MemoryData.CurrentMapFormat
        };

        static string Now() => DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
    }
}
