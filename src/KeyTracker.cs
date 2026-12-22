namespace Aside
{
    /// <summary>
    /// Works out whether the key is really still down. Another app can take over the keyboard mid-hold and hide the
    /// release, and a release nobody saw would leave the microphone muted. A held key keeps repeating, so when the
    /// repeats stop, it was let go.
    /// </summary>
    public sealed class KeyTracker
    {
        // Windows' slowest settings are 1000 ms before the first repeat and 400 ms between repeats.
        private const int FirstRepeatMs = 1500, NextRepeatMs = 800;

        private bool _repeated;
        private bool _otherKeyPressed;
        private long _lastSeen;

        public bool IsDown { get; private set; }

        /// <summary>
        /// True once a held key has been seen repeating. Learned, because repeating can be turned off, and without it a
        /// hidden release can't be noticed.
        /// </summary>
        public bool KeyboardRepeats { get; private set; }

        /// <summary>Returns true for a new press, false for a repeat.</summary>
        public bool Down(long now)
        {
            _lastSeen = now;
            if (IsDown)
            {
                _repeated = KeyboardRepeats = true;
                return false;
            }
            IsDown = true;
            _repeated = _otherKeyPressed = false;
            return true;
        }

        /// <summary>Returns true if the key was down.</summary>
        public bool Up()
        {
            bool wasDown = IsDown;
            IsDown = false;
            return wasDown;
        }

        /// <summary>Only the newest key repeats, so after this the silence of ours means nothing.</summary>
        public void OtherKeyDown()
        {
            _otherKeyPressed = true;
        }

        /// <summary>True when the key still counts as down but has been silent for too long to be held.</summary>
        public bool MissedRelease(long now)
        {
            return IsDown && KeyboardRepeats && !_otherKeyPressed
                && now - _lastSeen > (_repeated ? NextRepeatMs : FirstRepeatMs);
        }
    }
}
