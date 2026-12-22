using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DeskBuddy.Bridge
{
    /// <summary>
    /// Turns the Python brain (and with it the web control panel) on and off from Unity: the same as `make brain`, without a
    /// terminal. The brain is a separate program that outlives Play mode, so the panel stays open between runs; for the same
    /// reason the statics here are kept across Play instead of being reset. A brain started in a terminal is recognised (its
    /// port answers) and is never stopped from here.
    /// </summary>
    public static class BrainLauncher
    {
        /// <summary>What the button should show.</summary>
        public enum Status { Off, Starting, On, Failed }

        const int PanelPort = 8081;
        const float PollS = 1f, StartTimeoutS = 90f;

        static Process _process;
        static bool _starting, _up, _restarting, _openWhenUp;
        static double _startedAt, _nextPoll;

        /// <summary>Why the last start failed (empty if it didn't).</summary>
        public static string Error { get; private set; } = "";
        /// <summary>The control panel's address on this machine.</summary>
        public static string Url => $"http://localhost:{PanelPort}";
        /// <summary>True if the running brain was started from Unity, so Unity may stop it.</summary>
        public static bool Owned => File.Exists(PidFile);

        static string BrainDir => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Brain");
        static string PidFile => Path.Combine(BrainDir, "data", "unity_brain.pid");
        /// <summary>Where the brain's output goes when Unity starts it.</summary>
        public static string LogFile => Path.Combine(BrainDir, "data", "logs", "unity_brain.log");
        static double Now => Time.realtimeSinceStartupAsDouble;

        /// <summary>Turn the brain on; the panel opens in the browser when it is ready (at once if it already runs).</summary>
        public static void TurnOn()
        {
            if (_starting || _restarting) return;
            Error = "";
            RestartIfOutdated();
            _openWhenUp = true;
            if (_restarting) return;
            if (PortOpen()) { _up = true; Application.OpenURL(Url); return; }
            Launch();
        }

        /// <summary>
        /// Restart a brain that Unity started before its code last changed: it outlives Play mode, so without this it would
        /// keep running the old version. Called when Play starts. A brain started in a terminal is left alone.
        /// </summary>
        public static void RestartIfOutdated()
        {
            if (_starting || _restarting || !Owned || !PortOpen() || !Outdated()) return;
            Debug.Log("[Brain] its code has changed since it started: restarting it");
            TurnOff();
            _restarting = true;
            _openWhenUp = false;   // the panel's open tabs reconnect by themselves
            _startedAt = Now;
        }

        static bool Outdated()
        {
            var started = File.GetLastWriteTimeUtc(PidFile);
            foreach (var f in Directory.EnumerateFiles(Path.Combine(BrainDir, "src"), "*.py", SearchOption.AllDirectories))
                if (File.GetLastWriteTimeUtc(f) > started) return true;
            return false;
        }

        static void Launch()
        {
            string percy = Path.Combine(BrainDir, ".venv", "bin", "percy");
            if (!File.Exists(percy)) { Error = "The brain isn't installed: run `make setup` once"; return; }
            Directory.CreateDirectory(Path.GetDirectoryName(LogFile));
            try
            {
                // exec keeps the pid, so the pid file names the brain itself. Homebrew tools aren't on a GUI app's PATH.
                _process = Shell("echo $$ > \"$1\"; export PATH=\"/opt/homebrew/bin:/usr/local/bin:$HOME/.local/bin:$PATH\"; exec \"$2\" run --profile laptop > \"$3\" 2>&1 < /dev/null",
                    PidFile, percy, LogFile);
            }
            catch (Exception e) { Error = "Couldn't start the brain: " + e.Message; return; }
            _starting = true;
            _startedAt = Now;
            _nextPoll = 0;
        }

        /// <summary>Turn off a brain that Unity started (a normal shutdown, not a kill).</summary>
        public static void TurnOff()
        {
            if (!Owned) return;
            // The pid may have been reused since: only signal it if it is still percy.
            try { Shell("p=$(cat \"$1\"); ps -p \"$p\" -o command= | grep -q 'percy.* run' && kill -TERM \"$p\"; rm -f \"$1\"", PidFile).WaitForExit(2000); }
            catch (Exception e) { Error = "Couldn't stop the brain: " + e.Message; }
            _starting = _restarting = false;
            _process = null;
            _nextPoll = 0;
        }

        /// <summary>Current status; checks the panel's port at most once a second. Call it regularly while starting.</summary>
        public static Status Poll()
        {
            if (Now >= _nextPoll)
            {
                _nextPoll = Now + PollS;
                _up = PortOpen();
                if (_restarting)
                {
                    if (!_up) { _restarting = false; Launch(); }   // the old one has let go of the port
                    else if (Now - _startedAt > StartTimeoutS) { _restarting = false; Error = "The old brain didn't stop"; }
                }
                else if (_starting && _up) { _starting = false; if (_openWhenUp) Application.OpenURL(Url); }
                else if (_starting && (_process == null || _process.HasExited || Now - _startedAt > StartTimeoutS))
                {
                    TurnOff();
                    Error = "The brain didn't start: see Brain/data/logs/unity_brain.log";
                }
            }
            return _starting || _restarting ? Status.Starting : _up ? Status.On : Error.Length > 0 ? Status.Failed : Status.Off;
        }

        static bool PortOpen()
        {
            try { using (new TcpClient("127.0.0.1", PanelPort)) return true; }
            catch (SocketException) { return false; }
        }

        /// <summary>Run a shell script; the paths are passed as $1, $2… so spaces and quotes in them are safe.</summary>
        static Process Shell(string script, params string[] args)
        {
            var info = new ProcessStartInfo("/bin/sh") { WorkingDirectory = BrainDir, UseShellExecute = false, CreateNoWindow = true };
            info.ArgumentList.Add("-c");
            info.ArgumentList.Add(script);
            info.ArgumentList.Add("percy");
            foreach (var a in args) info.ArgumentList.Add(a);
            return Process.Start(info);
        }
    }
}
