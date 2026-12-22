using System;
using System.Diagnostics;
using System.Threading;

namespace Aside
{
    public enum MuteResult { Muted, Unmuted, LeftAlone, NotFound }

    /// <summary>
    /// Decides when to touch the microphone. The one rule that matters: only undo a mute we made ourselves,
    /// so someone who was already muted is never unmuted by surprise.
    /// </summary>
    public sealed class MuteSession
    {
        private static readonly TimeSpan ConfirmWithin = TimeSpan.FromMilliseconds(1000);
        private static readonly TimeSpan SettleWithin = TimeSpan.FromMilliseconds(2000);
        private const int Attempts = 3;

        private readonly IMicrophone _mic;
        private bool _mutedByUs;

        public MuteSession(IMicrophone mic)
        {
            _mic = mic;
        }

        /// <summary>True while the microphone still has to be given back.</summary>
        public bool OwesUnmute
        {
            get { return _mutedByUs; }
        }

        public MuteResult KeyDown()
        {
            bool? muted = _mic.IsMuted;
            if (muted == null) return MuteResult.NotFound;
            if (muted.Value) return _mutedByUs ? MuteResult.Muted : MuteResult.LeftAlone; // ours if the key came back down
            _mutedByUs = true; // before the press: if anything fails halfway, the key coming up still puts it right
            return Switch(true) ? MuteResult.Muted : MuteResult.NotFound;
        }

        public MuteResult KeyUp()
        {
            if (!_mutedByUs) return MuteResult.LeftAlone;

            bool? muted = _mic.IsMuted;
            if (muted == null) return MuteResult.NotFound; // still ours: OwesUnmute stays true

            if (!muted.Value) // unmuted by hand while the key was held
            {
                _mutedByUs = false;
                return MuteResult.LeftAlone;
            }

            if (!Switch(false)) return MuteResult.NotFound; // still ours, so it is tried again
            _mutedByUs = false;
            return MuteResult.Unmuted;
        }

        /// <summary>
        /// Presses until the switch shows. Discord sometimes ignores a press while it redraws, and keeps reporting the
        /// old state after one it did take, for most of a second when the graphics card is busy. Pressing again too
        /// early undoes the first press, so give it time.
        /// </summary>
        private bool Switch(bool muted)
        {
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                if (!_mic.Toggle()) return false;
                if (WaitUntil(muted, ConfirmWithin) && (attempt == 0 || StaysAt(muted))) return true;
            }
            return false;
        }

        /// <summary>
        /// After a second press, the first may only have been slow. Then both arrive and cancel out, so make sure the
        /// state doesn't flip back.
        /// </summary>
        private bool StaysAt(bool muted)
        {
            return !WaitUntil(!muted, SettleWithin);
        }

        private bool WaitUntil(bool muted, TimeSpan limit)
        {
            var waited = Stopwatch.StartNew();
            while (_mic.IsMuted != muted)
            {
                if (waited.Elapsed > limit) return false;
                Thread.Sleep(10);
            }
            return true;
        }
    }
}
