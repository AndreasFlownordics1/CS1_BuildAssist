using System;
using UnityEngine;

namespace CS1BuildAssist
{
    /// <summary>
    /// The one tool the mod adds to the game. While it is in use the game puts its own tools away, so a click on the map measures and does
    /// nothing else. It has nothing to do in the simulation.
    /// </summary>
    public class RulerTool : ToolBase
    {
        /// <summary>Called for every click on the map with the number of the button. 0 is the left one, and 1 the right one.</summary>
        public Action<int> Clicked;

        protected override void Awake()
        {
            base.Awake();
            // Unity turns a new tool on at once, and that would put away the one the player is using.
            enabled = false;
        }

        protected override void OnToolGUI(Event e)
        {
            if (e.type == EventType.MouseDown && !m_toolController.IsInsideUI && Clicked != null) Clicked(e.button);
        }

        /// <summary>Like the game's tools that have no information view of their own.</summary>
        protected override void OnToolLateUpdate() { OverrideInfoMode = false; }

        /// <summary>The game would draw the brush of its terrain tools here.</summary>
        public override void RenderOverlay(RenderManager.CameraInfo camera) { }
    }
}
