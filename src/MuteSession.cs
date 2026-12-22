namespace Aside
{
    public enum MuteResult { Muted, Unmuted, LeftAlone, NotFound }

    /// <summary>
    /// Decides when to touch the microphone. The one rule that matters: only undo a mute we made ourselves,
    /// so someone who was already muted is never unmuted by surprise.
    /// </summary>
    public sealed class MuteSession
    {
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
            if (muted.Value) return MuteResult.LeftAlone;
            if (!_mic.Toggle()) return MuteResult.NotFound;

            _mutedByUs = true;
            return MuteResult.Muted;
        }

        public MuteResult KeyUp()
        {
            if (!_mutedByUs) return MuteResult.LeftAlone;

            bool? muted = _mic.IsMuted;
            if (muted == null) return MuteResult.NotFound; // still ours: OwesUnmute stays true

            if (muted.Value && !_mic.Toggle()) return MuteResult.NotFound;
            _mutedByUs = false;
            return muted.Value ? MuteResult.Unmuted : MuteResult.LeftAlone;
        }
    }
}
