using System;
using System.IO;
using System.Windows.Forms;

namespace Aside
{
    /// <summary>A small "name = value" file. Anything missing or unreadable falls back to the default.</summary>
    public sealed class Settings
    {
        public const Keys DefaultKey = Keys.RControlKey;
        public const string DefaultButtonName = "Mute";

        public Settings()
        {
            Key = DefaultKey;
            ButtonName = DefaultButtonName;
        }

        public Keys Key { get; set; }

        public string ButtonName { get; set; }

        public bool Log { get; set; }

        public static string DefaultPath
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(appData, "Aside", "settings.ini");
            }
        }

        public static Settings Parse(string text)
        {
            var settings = new Settings();
            foreach (string line in text.Split('\n'))
            {
                int equals = line.IndexOf('=');
                if (equals < 0 || line.TrimStart().StartsWith("#")) continue;

                string name = line.Substring(0, equals).Trim().ToLowerInvariant();
                string value = line.Substring(equals + 1).Trim();

                Keys key;
                if (name == "key" && Enum.TryParse(value, true, out key) && Enum.IsDefined(typeof(Keys), key)) settings.Key = key;
                if (name == "button" && value.Length > 0) settings.ButtonName = value;
                if (name == "log") settings.Log = value.ToLowerInvariant() == "on";
            }
            return settings;
        }

        public static Settings Load(string path)
        {
            try { return Parse(File.ReadAllText(path)); }
            catch (IOException) { return new Settings(); }
            catch (UnauthorizedAccessException) { return new Settings(); }
        }

        /// <summary>Returns false if the file can't be written. The choice then lasts until Aside closes.</summary>
        public bool Save(string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, ToString());
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        public override string ToString()
        {
            return "# The key you hold to talk to your PC. Any name from System.Windows.Forms.Keys works.\r\n"
                 + "key = " + Key + "\r\n"
                 + "# The name of Discord's Mute button, if Discord isn't in English.\r\n"
                 + "button = " + ButtonName + "\r\n"
                 + "# on = note when that key goes down and up in settings.log, to find a problem.\r\n"
                 + "log = " + (Log ? "on" : "off") + "\r\n";
        }
    }
}
