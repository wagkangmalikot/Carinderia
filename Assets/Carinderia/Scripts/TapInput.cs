using UnityEngine;

namespace Carinderia
{
    /// <summary>Works with mouse (editor) and touch (phone), on both input systems.</summary>
    public static class TapInput
    {
        public static bool GetTapDown(out Vector2 screenPos)
        {
#if ENABLE_INPUT_SYSTEM
            var pointer = UnityEngine.InputSystem.Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame)
            {
                screenPos = pointer.position.ReadValue();
                return true;
            }
#else
            if (Input.GetMouseButtonDown(0))
            {
                screenPos = Input.mousePosition;
                return true;
            }
#endif
            screenPos = default;
            return false;
        }

        /// <summary>Pointer for dragging (mouse or first touch): position plus pressed-this-frame / held / released.</summary>
        public static bool Pointer(out Vector2 pos, out bool down, out bool held, out bool up)
        {
#if ENABLE_INPUT_SYSTEM
            var p = UnityEngine.InputSystem.Pointer.current;
            if (p == null) { pos = default; down = held = up = false; return false; }
            pos = p.position.ReadValue();
            down = p.press.wasPressedThisFrame;
            held = p.press.isPressed;
            up = p.press.wasReleasedThisFrame;
            return true;
#else
            pos = Input.mousePosition;
            down = Input.GetMouseButtonDown(0);
            held = Input.GetMouseButton(0);
            up = Input.GetMouseButtonUp(0);
            return true;
#endif
        }

        /// <summary>Android back button / gesture (Escape key in the editor).</summary>
        public static bool BackPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }
    }
}
