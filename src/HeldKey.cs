using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Aside
{
    /// <summary>
    /// Reports when one key goes down and up, system-wide. Every other key is ignored, and the key itself is always
    /// passed on, so the dictation app still gets it.
    /// </summary>
    public sealed class HeldKey : IDisposable
    {
        private const int LowLevelKeyboard = 13;
        private const int KeyDownMessage = 0x100, SystemKeyDownMessage = 0x104;
        private const int FlagsOffset = 8, Injected = 0x10;
        private const int IdleMs = 2000, HeldMs = 100;

        private readonly LowLevelProc _proc; // kept in a field so the garbage collector can't take it from Windows
        private IntPtr _hook;
        private readonly KeyTracker _key = new KeyTracker();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Timer _watch = new Timer { Interval = IdleMs };

        public HeldKey(Keys key)
        {
            Key = key;
            _proc = OnKeyboardEvent;
            _hook = Attach();
            if (_hook == IntPtr.Zero) throw new Win32Exception();
            _watch.Tick += delegate { Watch(); };
            _watch.Start();
        }

        public event Action<bool> Changed;

        /// <summary>Raised just before <see cref="Changed"/> when the release was hidden and had to be worked out.</summary>
        public event Action ReleaseWasHidden;

        public Keys Key { get; private set; }

        public bool KeyboardRepeats
        {
            get { return _key.KeyboardRepeats; }
        }

        /// <summary>Switches to another key, letting go of the current one first.</summary>
        public void Use(Keys key)
        {
            Release();
            Key = key;
        }

        /// <summary>
        /// Windows calls the newest hook first, and a dictation app that swallows its hotkey hides it from older
        /// hooks. This keeps ours in front, more often while the key is held, and notices a release that was hidden.
        /// </summary>
        private void Watch()
        {
            IntPtr newest = Attach();
            if (newest != IntPtr.Zero) // if Windows refuses, the old one still works
            {
                UnhookWindowsHookEx(_hook); // after attaching, so there is no gap to miss a key in
                _hook = newest;
            }

            if (_key.MissedRelease(_clock.ElapsedMilliseconds))
            {
                if (ReleaseWasHidden != null) ReleaseWasHidden();
                Release();
            }
            _watch.Interval = _key.IsDown ? HeldMs : IdleMs;
        }

        private void Release()
        {
            if (!_key.Up()) return;
            if (Changed != null) Changed(false);
        }

        public void Dispose()
        {
            _watch.Dispose();
            UnhookWindowsHookEx(_hook);
        }

        private IntPtr Attach()
        {
            return SetWindowsHookEx(LowLevelKeyboard, _proc, GetModuleHandle(null), 0);
        }

        private IntPtr OnKeyboardEvent(int code, IntPtr message, IntPtr data)
        {
            if (code >= 0)
            {
                bool down = (int)message == KeyDownMessage || (int)message == SystemKeyDownMessage;
                bool typedByAnApp = (Marshal.ReadInt32(data, FlagsOffset) & Injected) != 0;

                if (Marshal.ReadInt32(data) == (int)Key)
                {
                    if (!down) Release();
                    else if (_key.Down(_clock.ElapsedMilliseconds))
                    {
                        _watch.Interval = HeldMs;
                        if (Changed != null) Changed(true);
                    }
                }
                else if (down && !typedByAnApp) _key.OtherKeyDown();
            }
            return CallNextHookEx(_hook, code, message, data);
        }

        private delegate IntPtr LowLevelProc(int code, IntPtr message, IntPtr data);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int type, LowLevelProc proc, IntPtr module, uint thread);

        [DllImport("user32.dll")]
        private static extern bool UnhookWindowsHookEx(IntPtr hook);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string name);
    }
}
