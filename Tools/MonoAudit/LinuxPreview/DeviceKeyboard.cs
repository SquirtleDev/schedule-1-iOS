using System;
using UnityEngine;

namespace PrivateWorld
{
    // Bridge the existing gamepad text-entry callbacks to Unity's device keyboard.
    public sealed class DeviceKeyboard : MonoBehaviour
    {
        static DeviceKeyboard active;
        TouchScreenKeyboard keyboard;
        Action<string> submit;
        Action cancel, close;

        public static bool Available() => TouchScreenKeyboard.isSupported;
        public static bool Open(Action<string> submit, Action cancel, string prompt, uint limit, string initial, Action close)
        {
            if (!Available() || active != null) return false;
            var input = TouchScreenKeyboard.Open(initial ?? "", TouchScreenKeyboardType.Default,
                false, false, false, false, prompt ?? "", (int)Math.Min(limit, (uint)int.MaxValue));
            if (input == null) return false;
            var host = new GameObject("Device keyboard");
            DontDestroyOnLoad(host);
            active = host.AddComponent<DeviceKeyboard>();
            active.keyboard = input;
            active.submit = submit;
            active.cancel = cancel;
            active.close = close;
            return true;
        }

        public static bool Dismiss()
        {
            if (active == null) return true;
            var current = active;
            active = null;
            current.keyboard.active = false;
            Destroy(current.gameObject);
            return true;
        }

        void Update()
        {
            if (active != this || keyboard.status == TouchScreenKeyboard.Status.Visible) return;
            bool accepted = keyboard.status == TouchScreenKeyboard.Status.Done;
            var value = keyboard.text;
            Dismiss();
            close?.Invoke();
            if (accepted) submit?.Invoke(value); else cancel?.Invoke();
        }
    }
}
