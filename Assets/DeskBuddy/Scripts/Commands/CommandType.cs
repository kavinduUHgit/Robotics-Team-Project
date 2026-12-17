namespace DeskBuddy.Commands
{
    /// <summary>Everything the robot can be asked to do (the intents of the IntentParser).</summary>
    public enum CommandType
    {
        /// <summary>Not understood.</summary>
        Unknown,
        /// <summary>Stop everything (latches a soft E-STOP until the next motion command).</summary>
        Stop,
        /// <summary>Space key: latch/release the hard E-STOP.</summary>
        EStopToggle,
        /// <summary>Go and charge on the dock.</summary>
        Dock,
        /// <summary>Come to the front of the desk and face the user.</summary>
        ComeHere,
        /// <summary>Spin on the spot by Value degrees (default 360).</summary>
        Spin,
        /// <summary>Drive straight by Value metres (negative = back).</summary>
        Move,
        /// <summary>Turn by Value degrees (positive = right).</summary>
        Turn,
        /// <summary>Wander around and map the desk.</summary>
        Explore,
        /// <summary>Find an object (Target = class label).</summary>
        Find,
        /// <summary>Go to a place or a remembered object (Target).</summary>
        GoTo,
        /// <summary>Start a focus (Pomodoro) session of Value minutes.</summary>
        Focus,
        /// <summary>End the focus session.</summary>
        EndFocus,
        /// <summary>Take a break now.</summary>
        Break,
        /// <summary>Little celebration routine.</summary>
        Dance,
        /// <summary>Go to sleep.</summary>
        Sleep,
        /// <summary>Wake up.</summary>
        Wake,
        /// <summary>Report the battery.</summary>
        Battery,
        /// <summary>List what the camera sees.</summary>
        WhatDoYouSee,
        /// <summary>Show stats and memories.</summary>
        Remember,
        /// <summary>Microphone off (privacy mode).</summary>
        Privacy,
        /// <summary>Microphone back on.</summary>
        Unmute,
        /// <summary>Forget everything (needs "confirm").</summary>
        Forget,
        /// <summary>Confirm a pending "forget everything".</summary>
        Confirm,
        /// <summary>Say the robot's name.</summary>
        Name,
        /// <summary>Simulate a phone notification (N key).</summary>
        PhoneNotify,
        /// <summary>Toggle user present/away (U key).</summary>
        PresenceToggle,
        /// <summary>A companion routine run by the robot itself (Target names it: focus-rest, break, greet, attention, phone, nap).</summary>
        Routine,
        /// <summary>
        /// Something for the app, not the robot (camera, HUD, help, demo, test run, detector):
        /// Command.Target names it. Handled by the control centre; never reaches the brain.
        /// </summary>
        App
    }
}
