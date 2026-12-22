using System;
using System.ComponentModel;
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

        private readonly LowLevelProc _proc; // kept in a field so the garbage collector can't take it from Windows
        private IntPtr _hook;
        private bool _isDown;

        public HeldKey(Keys key)
        {
            Key = key;
            _proc = OnKeyboardEvent;
            Attach();
        }

        public event Action<bool> Changed;

        public Keys Key { get; set; }

        /// <summary>
        /// Windows calls the newest hook first, and a dictation app that swallows its hotkey hides it from older
        /// hooks. Call this now and then to stay in front.
        /// </summary>
        public void Refresh()
        {
            if (_isDown) return;
            Detach();
            Attach();
        }

        public void Dispose()
        {
            Detach();
        }

        private void Attach()
        {
            _hook = SetWindowsHookEx(LowLevelKeyboard, _proc, GetModuleHandle(null), 0);
            if (_hook == IntPtr.Zero) throw new Win32Exception();
        }

        private void Detach()
        {
            if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }

        private IntPtr OnKeyboardEvent(int code, IntPtr message, IntPtr data)
        {
            if (code >= 0 && Marshal.ReadInt32(data) == (int)Key)
            {
                bool down = (int)message == KeyDownMessage || (int)message == SystemKeyDownMessage;
                if (down != _isDown) // holding a key repeats the down event
                {
                    _isDown = down;
                    if (Changed != null) Changed(down);
                }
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
