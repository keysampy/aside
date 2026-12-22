namespace Aside
{
    /// <summary>A microphone switch that lives in another app.</summary>
    public interface IMicrophone
    {
        /// <summary>True or false when the state is known, null when the switch can't be found.</summary>
        bool? IsMuted { get; }

        /// <summary>Presses the switch. Returns false when it can't be found; true doesn't promise that it moved.</summary>
        bool Toggle();
    }
}
