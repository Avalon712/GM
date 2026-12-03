using UnityEngine;
using UnityEngine.InputSystem;

namespace UniGM
{
    /// <summary>
    /// 从 Input System 读取 GM 用到的按键和鼠标。
    /// </summary>
    internal static class GmInput
    {
        /// <summary>
        /// F1 是否正按住。
        /// </summary>
        public static bool GetOpenOrCloseGMShortcutKeyTriggered(out string shortcutKeyName)
        {
            shortcutKeyName = "F1";
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard.f1Key.isPressed;
        }

        /// <summary>
        /// Esc 是否正按住。
        /// </summary>
        public static bool GetCloseGMShortcutKeyTriggered(out string shortcutKeyName)
        {
            shortcutKeyName = "Esc";
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard.escapeKey.isPressed;
        }

        /// <summary>
        /// 鼠标左键是否正按住。
        /// </summary>
        public static bool GetDragOrResizeGMPointerTriggered(out string shortcutKeyName)
        {
            shortcutKeyName = "Left Mouse";
            Mouse mouse = Mouse.current;
            return mouse != null && mouse.leftButton.isPressed;
        }

        /// <summary>
        /// 回车是否正按住。
        /// </summary>
        public static bool GetSubmitGMCommandShortcutKeyTriggered(out string shortcutKeyName)
        {
            shortcutKeyName = "Enter";
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard.enterKey.isPressed;
        }

        /// <summary>
        /// 小键盘回车是否正按住。
        /// </summary>
        public static bool GetSubmitGMCommandKeypadShortcutKeyTriggered(out string shortcutKeyName)
        {
            shortcutKeyName = "KeypadEnter";
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard.numpadEnterKey.isPressed;
        }

        /// <summary>
        /// 上方向键是否正按住。
        /// </summary>
        public static bool GetShowPreviousGMCommandShortcutKeyTriggered(out string shortcutKeyName)
        {
            shortcutKeyName = "↑";
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard.upArrowKey.isPressed;
        }

        /// <summary>
        /// 下方向键是否正按住。
        /// </summary>
        public static bool GetShowNextGMCommandShortcutKeyTriggered(out string shortcutKeyName)
        {
            shortcutKeyName = "↓";
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard.downArrowKey.isPressed;
        }

    }
}
