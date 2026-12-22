using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Automation;

namespace Aside
{
    /// <summary>
    /// Discord's own Mute button, pressed through Windows UI Automation (the interface screen readers use).
    /// No bot account, token or network call is involved.
    /// </summary>
    public sealed class DiscordMicrophone : IMicrophone
    {
        private static readonly string[] ProcessNames = { "Discord", "DiscordPTB", "DiscordCanary" };

        private readonly Condition _muteButton;
        private AutomationElement _cached;

        /// <param name="buttonName">The button's name in Discord's language, "Mute" in English.</param>
        public DiscordMicrophone(string buttonName)
        {
            _muteButton = new AndCondition(
                new PropertyCondition(AutomationElement.NameProperty, buttonName),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                new PropertyCondition(AutomationElement.IsTogglePatternAvailableProperty, true));
        }

        public bool? IsMuted
        {
            get
            {
                TogglePattern button = FindButton();
                if (button == null) return null;
                return button.Current.ToggleState == ToggleState.On;
            }
        }

        public bool Toggle()
        {
            _cached = null; // pressing a button Discord has since redrawn does nothing, so look again first
            TogglePattern button = FindButton();
            if (button == null) return false;
            button.Toggle();
            _cached = null;
            return true;
        }

        /// <summary>Searching Discord's window is slow and reading a known button is not, so remember it.</summary>
        private TogglePattern FindButton()
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    if (_cached == null) _cached = Search();
                    if (_cached == null) return null;

                    var pattern = (TogglePattern)_cached.GetCurrentPattern(TogglePattern.Pattern);
                    ToggleState probe = pattern.Current.ToggleState; // throws if Discord redrew the button
                    return pattern;
                }
                catch (ElementNotAvailableException) { _cached = null; }
                catch (InvalidOperationException) { _cached = null; }
            }
            return null;
        }

        private AutomationElement Search()
        {
            HashSet<int> discord = DiscordProcessIds();
            if (discord.Count == 0) return null;

            var windows = AutomationElement.RootElement.FindAll(
                TreeScope.Children,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Window));

            foreach (AutomationElement window in windows)
            {
                if (!discord.Contains(window.Current.ProcessId)) continue;
                AutomationElement button = window.FindFirst(TreeScope.Descendants, _muteButton);
                if (button != null) return button;
            }
            return null;
        }

        private static HashSet<int> DiscordProcessIds()
        {
            var ids = new HashSet<int>();
            foreach (string name in ProcessNames)
                foreach (Process process in Process.GetProcessesByName(name))
                    using (process) ids.Add(process.Id);
            return ids;
        }
    }
}
