using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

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

        private readonly IntPtr _hookId;

        public static KeyboardHook Instance
        {
            get;
        } = new KeyboardHook();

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
            _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, hookCallback, IntPtr.Zero, 0);
            TargetedKeys = new List<Keys>();
        }

        private IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code < 0)
            {
                return CallNextHookEx(_hookId, code, wParam, lParam);
            }
            int msg = wParam.ToInt32();
            if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
            {
                Keys keys = (Keys)Marshal.ReadInt32(lParam);
                if (TargetedKeys.Contains(keys))
                {
                    this.KeyDown?.Invoke(keys);
                }
            }
            return CallNextHookEx(_hookId, code, wParam, lParam);
        }

        public void Dispose()
        {
            if (_hookId != IntPtr.Zero)
                UnhookWindowsHookEx(_hookId);
        }
    }
}