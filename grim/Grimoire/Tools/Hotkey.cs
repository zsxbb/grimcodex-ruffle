using System.Windows.Forms;

namespace Grimoire.Tools
{
    public class Hotkey
    {
        public string Text
        {
            get;
            set;
        }

        public Keys Key
        {
            get;
            set;
        }

        public int ActionIndex
        {
            get;
            set;
        }

        public override string ToString()
        {
            return this.Text;
        }

        public void Install()
        {
            if (!KeyboardHook.Instance.TargetedKeys.Contains(Key))
                KeyboardHook.Instance.TargetedKeys.Add(Key);
            KeyboardHook.Instance.SyncHookState();
        }

        public void Uninstall()
        {
            KeyboardHook.Instance.TargetedKeys.Remove(Key);
            KeyboardHook.Instance.SyncHookState();
        }
    }
}