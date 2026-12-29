using UnityEngine;
using ColossalFramework.UI;

namespace CS1BuildAssist
{
    /// <summary>Shortcuts the player can choose between. The game uses none of them.</summary>
    public static class Shortcuts
    {
        public const string Off = "None";
        public static readonly string[] Open = { "Ctrl+Shift+B", "Ctrl+Shift+N", "Alt+B", "F9", Off };
        public static readonly string[] Fold = { "T", "H", "Alt+T", Off };
        public static readonly string[] Ruler = { Settings.DefaultRulerKey, "J", "Alt+J", Off };
        public static readonly string[] Icons = { Settings.DefaultIconsKey, Settings.OtherIconsKey, Off };
        /// <summary>Held down. The game's own keys for the camera and the height of a road do nothing while Ctrl or Alt is down, but they do with C.</summary>
        public static readonly string[] Steps = { "Ctrl", "Alt", "C" };

        /// <summary>True while the player types a name or answers a question.</summary>
        public static bool Typing { get { return UIView.HasInputFocus() || UIView.HasModalInput(); } }

        public static bool Pressed(string name)
        {
            switch (name)
            {
                case "Ctrl+Shift+B": return Input.GetKeyDown(KeyCode.B) && Ctrl && Shift;
                case "Ctrl+Shift+N": return Input.GetKeyDown(KeyCode.N) && Ctrl && Shift;
                case "Alt+B": return Input.GetKeyDown(KeyCode.B) && Alt && !Ctrl;
                case "F9": return Input.GetKeyDown(KeyCode.F9);
                case "T": return Input.GetKeyDown(KeyCode.T) && !Ctrl && !Shift && !Alt;
                case "H": return Input.GetKeyDown(KeyCode.H) && !Ctrl && !Shift && !Alt;
                case "Alt+T": return Input.GetKeyDown(KeyCode.T) && Alt && !Ctrl;
                case "J": return Input.GetKeyDown(KeyCode.J) && !Ctrl && !Shift && !Alt;
                case "N": return Input.GetKeyDown(KeyCode.N) && !Ctrl && !Shift && !Alt;
                case "Alt+N": return Input.GetKeyDown(KeyCode.N) && Alt && !Ctrl;
                case "Alt+J": return Input.GetKeyDown(KeyCode.J) && Alt && !Ctrl;
                default: return false;
            }
        }

        public static bool Held(string name)
        {
            switch (name)
            {
                case "Ctrl": return Ctrl;
                case "Alt": return Alt;
                case "C": return Input.GetKey(KeyCode.C);
                default: return false;
            }
        }

        public static bool Shift { get { return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift); } }
        private static bool Ctrl { get { return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl); } }
        private static bool Alt { get { return Input.GetKey(KeyCode.LeftAlt); } }
    }
}
