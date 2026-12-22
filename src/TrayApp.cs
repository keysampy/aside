using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Aside
{
    /// <summary>The tray icon and its menu. Everything the user sees is here.</summary>
    public sealed class TrayApp : ApplicationContext
    {
        private const int HookRefreshMs = 10000;

        private static readonly Dictionary<Keys, string> CommonKeys = new Dictionary<Keys, string>
        {
            { Keys.RControlKey, "Right Ctrl" },
            { Keys.RMenu, "Right Alt" },
            { Keys.RShiftKey, "Right Shift" },
            { Keys.CapsLock, "Caps Lock" },
            { Keys.Pause, "Pause" },
            { Keys.F9, "F9" },
        };

        private readonly Settings _settings;
        private readonly string _settingsPath;
        private readonly HeldKey _key;
        private readonly MuteWorker _worker;
        private readonly NotifyIcon _tray;
        private readonly ToolStripMenuItem _status;
        private readonly Timer _hookRefresh;
        private readonly Control _ui = new Control();

        public TrayApp(Settings settings, string settingsPath)
        {
            _settings = settings;
            _settingsPath = settingsPath;
            IntPtr handle = _ui.Handle; // creates the window that lets the worker thread reach this one

            _status = new ToolStripMenuItem("Looking for Discord...") { Enabled = false };
            _tray = new NotifyIcon
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath),
                Text = "Aside",
                ContextMenuStrip = BuildMenu(),
                Visible = true,
            };

            _worker = new MuteWorker(new DiscordMicrophone(settings.ButtonName));
            _worker.Reported += delegate(MuteResult? result, bool found)
            {
                _ui.BeginInvoke((Action)delegate { ShowStatus(result, found); });
            };
            _worker.Start();

            _key = new HeldKey(settings.Key);
            _key.Changed += _worker.Post;

            _hookRefresh = new Timer { Interval = HookRefreshMs };
            _hookRefresh.Tick += delegate { _key.Refresh(); };
            _hookRefresh.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _hookRefresh.Dispose();
                _key.Dispose();
                _worker.Dispose();
                _tray.Dispose();
                _ui.Dispose();
            }
            base.Dispose(disposing);
        }

        private ContextMenuStrip BuildMenu()
        {
            var keys = new ToolStripMenuItem("Key to hold");
            foreach (KeyValuePair<Keys, string> choice in CommonKeys)
            {
                Keys key = choice.Key;
                var item = new ToolStripMenuItem(choice.Value);
                item.Click += delegate { ChooseKey(key); };
                keys.DropDownItems.Add(item);
            }
            keys.DropDownOpening += delegate
            {
                int i = 0;
                foreach (Keys key in CommonKeys.Keys)
                    ((ToolStripMenuItem)keys.DropDownItems[i++]).Checked = key == _settings.Key;
            };

            var startup = new ToolStripMenuItem("Start with Windows") { Checked = Startup.IsOn };
            startup.Click += delegate { startup.Checked = Startup.Set(!startup.Checked); };

            var menu = new ContextMenuStrip();
            menu.Items.Add(_status);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(keys);
            menu.Items.Add(startup);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit", null, delegate { ExitThread(); });
            return menu;
        }

        private void ChooseKey(Keys key)
        {
            _settings.Key = key;
            _settings.Save(_settingsPath);
            _key.Key = key;
        }

        private void ShowStatus(MuteResult? result, bool found)
        {
            string name;
            if (!CommonKeys.TryGetValue(_settings.Key, out name)) name = _settings.Key.ToString();

            string text = !found ? "Can't find Discord's Mute button"
                        : result == MuteResult.Muted ? "Muted while you hold " + name
                        : "Ready. Hold " + name + " to mute";
            _status.Text = text;
            _tray.Text = "Aside: " + text;
        }
    }
}
