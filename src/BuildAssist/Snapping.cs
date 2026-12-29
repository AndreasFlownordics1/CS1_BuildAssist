using System;

namespace CS1BuildAssist
{
    /// <summary>
    /// Gives roads, paths, fences and the rest each their own snapping. What the player ticks in the game's snapping panel is remembered
    /// for the kind of thing being built.
    /// </summary>
    public class Snapping
    {
        private readonly NetTool _tool;
        private NetInfo _picked;
        private Kind _kind;
        private int _shown = -1;
        private bool _on;

        public Snapping()
        {
            _tool = ToolsModifierControl.GetTool<NetTool>();
            if (_tool == null) throw new InvalidOperationException("The game's road tool was not found.");
        }

        public void Set(bool on)
        {
            if (on == _on) return;
            _on = on;
            _picked = null;
            _shown = -1;
            // This is what the game starts every city with.
            if (!on) Show(Snaps.All);
        }

        /// <summary>Called every frame. True when the player has changed something in the game's own panel.</summary>
        public bool Tick(Settings s)
        {
            if (!_on) return false;
            NetInfo now = _tool.m_prefab;
            if (!ReferenceEquals(now, _picked))
            {
                _picked = now;
                if (now == null) return false;
                _kind = Roads.KindOf(now);
                Show(s.Snap(_kind));
                return false;
            }
            int snap = (int)_tool.m_snap;
            if (now == null || snap == _shown) return false;
            _shown = snap;
            s.SetSnap(_kind, snap);
            return true;
        }

        /// <summary>Uses a choice made in the mod's own window at once.</summary>
        public void Refresh(Settings s) { if (_on && _picked != null) Show(s.Snap(_kind)); }

        private void Show(int snap)
        {
            _shown = snap;
            _tool.m_snap = (NetTool.Snapping)snap;
            // Setting one of them makes the game's panel show all of them.
            SnapSettingsPanel.snapToGrid = SnapSettingsPanel.snapToGrid;
        }
    }
}
