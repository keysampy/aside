using Microsoft.Win32;
using System.Windows.Forms;

namespace Aside
{
    /// <summary>The per-user "start with Windows" entry. Off until the user turns it on.</summary>
    internal static class Startup
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string Name = "Aside";

        public static bool IsOn
        {
            get
            {
                using (RegistryKey run = Registry.CurrentUser.OpenSubKey(RunKey))
                    return run != null && run.GetValue(Name) != null;
            }
        }

        public static bool Set(bool on)
        {
            using (RegistryKey run = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) run.SetValue(Name, "\"" + Application.ExecutablePath + "\"");
                else run.DeleteValue(Name, false);
            }
            return on;
        }
    }
}
