using System;
using System.Collections.Concurrent;
using System.Threading;

namespace Aside
{
    /// <summary>
    /// Talks to Discord on its own thread. Windows drops a keyboard hook that answers slowly, so the hook only
    /// queues key events and this does the work. When it falls behind, it skips to the latest one: only what the
    /// key is doing now matters.
    /// </summary>
    public sealed class MuteWorker : IDisposable
    {
        private static readonly TimeSpan RetryUnmute = TimeSpan.FromMilliseconds(500);

        private readonly BlockingCollection<bool> _events = new BlockingCollection<bool>();
        private readonly IMicrophone _mic;
        private readonly TimeSpan _idleCheck;
        private readonly MuteSession _session;
        private readonly Thread _thread;
        private bool? _lastSeen;

        public MuteWorker(IMicrophone mic) : this(mic, TimeSpan.FromSeconds(1)) { }

        public MuteWorker(IMicrophone mic, TimeSpan idleCheck)
        {
            _mic = mic;
            _idleCheck = idleCheck;
            _session = new MuteSession(mic);
            _thread = new Thread(Run) { IsBackground = true, Name = "Aside mute worker" };
        }

        /// <summary>Starts with a look for Discord. Subscribe to <see cref="Reported"/> first.</summary>
        public void Start()
        {
            _thread.Start();
        }

        /// <summary>
        /// Raised on the worker thread at the start, after key events, and now and then while idle. Carries the last
        /// thing that happened (null if nothing has yet) and whether Discord's button is in reach.
        /// </summary>
        public event Action<MuteResult?, bool> Reported;

        /// <summary>Raised on the worker thread when something else switched the microphone. True if it is now muted.</summary>
        public event Action<bool> SwitchedElsewhere;

        public void Post(bool keyIsDown)
        {
            _events.Add(keyIsDown);
        }

        /// <summary>Finishes what is queued and gives the microphone back before the app closes.</summary>
        public void Dispose()
        {
            _events.Add(false);
            _events.CompleteAdding();
            if (_thread.IsAlive) _thread.Join(TimeSpan.FromSeconds(3));
        }

        private void Run()
        {
            bool held = false;
            MuteResult? result = null;
            TimeSpan wait = TimeSpan.Zero;
            while (!_events.IsCompleted)
            {
                bool keyIsDown;
                bool retrying = !held && _session.OwesUnmute; // Discord was out of reach when the key came up
                bool found;
                try
                {
                    bool keyMoved = _events.TryTake(out keyIsDown, wait);
                    LookForOutsideSwitch();
                    if (keyMoved)
                    {
                        bool newer;
                        while (_events.TryTake(out newer)) keyIsDown = newer;
                        held = keyIsDown;
                        result = held ? _session.KeyDown() : _session.KeyUp();
                    }
                    else if (retrying)
                    {
                        result = _session.KeyUp();
                    }
                    _lastSeen = _mic.IsMuted; // also keeps the button cached, so the next press is instant
                    found = _lastSeen != null;
                }
                catch (Exception) // Discord can close or redraw in the middle of any call
                {
                    result = MuteResult.NotFound;
                    found = false;
                }
                if (Reported != null) Reported(result, found);
                wait = !held && _session.OwesUnmute ? RetryUnmute
                     : found ? _idleCheck
                     : TimeSpan.FromTicks(_idleCheck.Ticks * 5); // searching costs more than reading a known button
            }
        }

        private void LookForOutsideSwitch()
        {
            bool? muted = _mic.IsMuted;
            if (muted != null && _lastSeen != null && muted != _lastSeen && SwitchedElsewhere != null)
                SwitchedElsewhere(muted.Value);
        }
    }
}
