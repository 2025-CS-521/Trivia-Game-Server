using UnityEngine;

namespace MultiArena.UI
{
    /// <summary>Keyboard shortcuts that work with the old Input Manager, the new Input System, or both.</summary>
    public static class Kb
    {
        public static bool SpaceDown()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Space);
#elif ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            return k != null && k.spaceKey.wasPressedThisFrame;
#else
            return false;
#endif
        }

        /// <summary>True on the frame digit key n (1-9) goes down.</summary>
        public static bool NumberDown(int n)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Alpha1 + (n - 1));
#elif ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k == null) return false;
            switch (n)
            {
                case 1: return k.digit1Key.wasPressedThisFrame;
                case 2: return k.digit2Key.wasPressedThisFrame;
                case 3: return k.digit3Key.wasPressedThisFrame;
                case 4: return k.digit4Key.wasPressedThisFrame;
                default: return false;
            }
#else
            return false;
#endif
        }
    }
}
