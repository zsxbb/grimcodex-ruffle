using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Grimoire.UI;

namespace Grimoire.Tools
{
    public class KeyboardHook : IDisposable
    {
        public delegate IntPtr CallbackDelegate(int code, IntPtr wParam, IntPtr lParam);

        private const int WH_KEYBOARD_LL = 13;

        private const int WM_KEYDOWN = 256;

        private const int WM_SYSKEYDOWN = 260;

        private readonly CallbackDelegate hookCallback;

        public readonly List<Keys> TargetedKeys;

        private IntPtr _hookId = IntPtr.Zero;

        private static KeyboardHook _instance;

        public static KeyboardHook Instance => _instance ?? (_instance = new KeyboardHook());

        public event Action<Keys> KeyDown;

        [DllImport("user32", CallingConvention = CallingConvention.StdCall)]
        private static extern IntPtr SetWindowsHookEx(int idHook, CallbackDelegate lpfn, IntPtr hInstance, uint threadId);

        [DllImport("user32", CallingConvention = CallingConvention.StdCall)]
        private static extern bool UnhookWindowsHookEx(IntPtr idHook);

        [DllImport("user32", CallingConvention = CallingConvention.StdCall)]
        private static extern IntPtr CallNextHookEx(IntPtr idHook, int nCode, IntPtr wParam, IntPtr lParam);

        private KeyboardHook()
        {
            hookCallback = HookProc;
            TargetedKeys = new List<Keys>();
        }

        /// <summary>
        /// Installs the global WH_KEYBOARD_LL hook only when at least one hotkey is active,
        /// and unhooks immediately when none remain so normal typing incurs zero hook overhead.
        /// </summary>
        public void SyncHookState()
        {
            if (TargetedKeys.Count > 0)
            {
                if (_hookId == IntPtr.Zero)
                {
                    _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, hookCallback, IntPtr.Zero, 0);
                }
            }
            else if (_hookId != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hookId);
                _hookId = IntPtr.Zero;
            }
        }

        public static void DisposeIfCreated()
        {
            _instance?.Dispose();
        }

        private IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0 && TargetedKeys.Count > 0)
            {
                int msg = wParam.ToInt32();
                if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                {
                    Keys keys = (Keys)Marshal.ReadInt32(lParam);
                    if (TargetedKeys.Contains(keys))
                    {
                        var handler = KeyDown;
                        if (handler != null)
                        {
                            // Dispatch asynchronously so the low-level keyboard hook never blocks
                            // keystrokes or hits Windows' LowLevelHooksTimeout.
                            var root = Root.Instance;
                            if (root != null && root.IsHandleCreated && !root.IsDisposed)
                            {
                                try { root.BeginInvoke(new Action(() => handler(keys))); } catch { }
                            }
                            else
                            {
                                try { handler(keys); } catch { }
                            }
                        }
                    }
                }
            }
            return CallNextHookEx(_hookId, code, wParam, lParam);
        }

        public void Dispose()
        {
            if (_hookId != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hookId);
                _hookId = IntPtr.Zero;
            }
        }
    }
}