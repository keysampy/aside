using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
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

        private static readonly Condition OnOffButton = new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
            new PropertyCondition(AutomationElement.IsTogglePatternAvailableProperty, true));

        private readonly Condition _muteButton;
        private AutomationElement _cached;

        /// <param name="buttonName">The button's name in Discord's language, "Mute" in English.</param>
        public DiscordMicrophone(string buttonName)
        {
            _muteButton = new AndCondition(
                new PropertyCondition(AutomationElement.NameProperty, buttonName), OnOffButton);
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

        /// <summary>
        /// Asks Windows for Discord's open windows first, and looks inside only those. Closed to the tray, Discord has
        /// none, and asking UI Automation for every window on the desktop every few seconds used more memory each time.
        /// </summary>
        private AutomationElement Search()
        {
            HashSet<int> discord = DiscordProcessIds();
            if (discord.Count == 0) return null;

            foreach (IntPtr handle in OpenWindows(discord))
            {
                AutomationElement window;
                try { window = AutomationElement.FromHandle(handle); }
                catch (ElementNotAvailableException) { continue; } // closed since Windows listed it
                catch (ArgumentException) { continue; }
                AutomationElement button = Pick(window.FindAll(TreeScope.Descendants, _muteButton));
                if (button != null) return button;
            }
            return null;
        }

        /// <summary>The windows of these processes that are on the desktop, minimised ones included.</summary>
        internal static List<IntPtr> OpenWindows(HashSet<int> processIds)
        {
            var found = new List<IntPtr>();
            EnumWindows(delegate(IntPtr handle, IntPtr unused)
            {
                uint processId;
                GetWindowThreadProcessId(handle, out processId);
                if (IsWindowVisible(handle) && processIds.Contains((int)processId)) found.Add(handle);
                return true;
            }, IntPtr.Zero);
            return found;
        }

        private delegate bool EnumWindowsProc(IntPtr handle, IntPtr parameter);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr parameter);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr handle);

        /// <summary>
        /// A call can show more buttons with this name, and they come and go. The one beside Deafen is always there, so
        /// prefer it: reading one button and then another would look like someone else had switched the microphone.
        /// </summary>
        private static AutomationElement Pick(AutomationElementCollection buttons)
        {
            if (buttons.Count == 0) return null;
            if (buttons.Count > 1)
            {
                foreach (AutomationElement button in buttons)
                {
                    AutomationElement panel = TreeWalker.RawViewWalker.GetParent(button);
                    if (panel != null && panel.FindAll(TreeScope.Children, OnOffButton).Count > 1) return button;
                }
            }
            return buttons[0];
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
