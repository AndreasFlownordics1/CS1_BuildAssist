using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ColossalFramework.UI;
using CS1BuildAssist;
using UnityEngine;
using Input = CS1BuildAssist.Input;

namespace Bench
{
    /// <summary>For the tests that build on the map: reads what the mod shows there, and what the game's road tool really holds.</summary>
    public abstract class MapTest : BenchTest
    {
        protected override bool WithCity { get { return true; } }

        private static readonly FieldInfo Held = typeof(NetTool).GetField("m_controlPoints", Hidden), HeldCount = typeof(NetTool).GetField("m_controlPointCount", Hidden);
        private static readonly FieldInfo Drawn = typeof(NetTool).GetField("m_cachedControlPoints", Hidden), DrawnCount = typeof(NetTool).GetField("m_cachedControlPointCount", Hidden);

        /// <summary>16 m wide.</summary>
        protected NetInfo Road { get { return Net("Basic Road"); } }

        protected NetInfo Net(string name)
        {
            NetInfo n = Stage.Nets.Find(delegate(NetInfo o) { return o.name == name; });
            if (n == null) throw new Exception("There is no road called " + name + ".");
            return n;
        }

        /// <summary>
        /// A straight road from west to east with a node every 80 m, and one that goes south from it at -80. The game only lets the player
        /// pick a node where roads meet or end.
        /// </summary>
        protected void MakeRoad()
        {
            City.Road(Road, City.Land(-160f, 0f), City.Land(-80f, 0f), City.Land(0f, 0f), City.Land(80f, 0f), City.Land(160f, 0f));
            Join(Road, City.Land(-80f, 0f), City.Land(-80f, -80f));
            City.Finish();
        }

        /// <summary>A straight road from a node that is already there.</summary>
        protected ushort Join(NetInfo kind, Vector3 from, Vector3 to)
        {
            ushort end = City.Node(kind, to);
            City.Segment(kind, NodeAt(from), end, (to - from).normalized, (from - to).normalized);
            return end;
        }

        protected static ushort NodeAt(Vector3 place)
        {
            NetNode[] all = NetManager.instance.m_nodes.m_buffer;
            for (int i = 1; i < all.Length; i++) if (all[i].m_flags != 0 && Vector3.Distance(all[i].m_position, place) < 1f) return (ushort)i;
            throw new Exception("There is no node at " + place + ".");
        }

        protected IEnumerator Pick(NetInfo road, NetTool.Mode mode, NetTool.Snapping snap)
        {
            City.Tools.CurrentTool = City.Roads;
            City.Roads.Prefab = road;
            City.Roads.m_mode = mode;
            yield return Frames(2);
            City.Roads.m_snap = snap;
            yield return Frames(2);
        }

        /// <summary>Lets go of every point that has been clicked.</summary>
        protected IEnumerator Drop() { while (Clicked > 0) yield return Click(1); }

        protected IEnumerator Hold(params KeyCode[] keys)
        {
            Input.Keys = keys;
            Input.PressedAt = Time.frameCount + 1;
            return Frames(4);
        }

        // What the tool holds

        protected int Clicked { get { return (int)HeldCount.GetValue(City.Roads); } }
        protected NetTool.ControlPoint Place(int i) { return ((NetTool.ControlPoint[])Held.GetValue(City.Roads))[i]; }
        /// <summary>The place that a click would use.</summary>
        protected NetTool.ControlPoint End { get { return Place(Clicked); } }
        /// <summary>The place on the map that the card belongs to.</summary>
        protected virtual Vector3 AtMouse { get { return End.m_position; } }
        /// <summary>The place that the game draws in this frame.</summary>
        protected NetTool.ControlPoint Shown { get { return ((NetTool.ControlPoint[])Drawn.GetValue(City.Roads))[(int)DrawnCount.GetValue(City.Roads)]; } }

        /// <summary>In degrees clockwise from north, worked out without the mod's own code.</summary>
        protected static double Bearing(Vector3 from, Vector3 to) { return (Math.Atan2(to.x - from.x, to.z - from.z) * 180.0 / Math.PI + 360.0) % 360.0; }

        // What the mod shows

        protected List<UIComponent> Chips
        {
            get
            {
                List<UIComponent> all = new List<UIComponent>();
                if (Numbers != null && Numbers.isVisible) for (int i = 1; i < Numbers.childCount; i++) if (Numbers.components[i].isVisible) all.Add(Numbers.components[i]);
                return all;
            }
        }

        protected string OnChips
        {
            get
            {
                string all = "";
                foreach (UIComponent c in Chips) foreach (UILabel l in All<UILabel>(c)) all += (all == "" ? "" : " | ") + l.text;
                return all;
            }
        }

        protected void Shows(string when, string card, string chips)
        {
            Check(OnCard == card, when + ", the card says: " + OnCard + ". It should say: " + card);
            Check(OnChips == chips, when + ", the chips say: " + OnChips + ". They should say: " + chips);
            CheckPlaces(when);
        }

        /// <summary>Nothing is cut off, on top of something else or in the way of the mouse.</summary>
        protected void CheckPlaces(string when)
        {
            string bad = "";
            Rect screen = new Rect(-0.1f, -0.1f, Stage.View.GetScreenResolution().x + 0.2f, Stage.View.GetScreenResolution().y + 0.2f);
            List<UIComponent> parts = Chips;
            if (Card != null && Card.isVisible)
            {
                Rect card = Place(Card);
                if (card.xMin < screen.xMin || card.yMin < screen.yMin || card.xMax > screen.xMax || card.yMax > screen.yMax) bad += ", the card is outside the screen: " + card;
                Rect text = Place(ToolBase.cursorInfoLabel);
                bool below = Mathf.Abs(card.yMin - text.yMax) < 1f || Mathf.Abs(card.yMax - text.yMin) < 1f, beside = Mathf.Abs(card.xMin - text.xMin) < 1f || Mathf.Abs(card.xMax - screen.xMax) < 1f;
                if (ToolBase.cursorInfoLabel.isVisible && !(below && beside)) bad += ", the card is at " + card + " and the game's text at " + text;
                Vector3 end = City.OnScreen(AtMouse) * screen.height / Stage.Camera.pixelHeight;
                if (!ToolBase.cursorInfoLabel.isVisible && Vector2.Distance(card.position, new Vector2(end.x, screen.height - end.y)) > 60f && card.xMax < screen.xMax - 1f && card.yMax < screen.yMax - 1f) bad += ", the card is at " + card + " and the mouse at " + end;
                parts.Insert(0, Card);
            }
            if (ToolBase.cursorInfoLabel.isVisible) parts.Insert(0, ToolBase.cursorInfoLabel);
            for (int i = 0; i < parts.Count; i++)
            {
                Rect a = Place(parts[i]);
                for (int j = i + 1; j < parts.Count; j++)
                {
                    Rect b = Place(parts[j]);
                    if (a.xMin < b.xMax - 0.6f && b.xMin < a.xMax - 0.6f && a.yMin < b.yMax - 0.6f && b.yMin < a.yMax - 0.6f) bad += ", " + Said(parts[i]) + " and " + Said(parts[j]) + " are on top of each other";
                }
                if (parts[i] == ToolBase.cursorInfoLabel) continue;
                foreach (UILabel l in All<UILabel>(parts[i])) if (!Fits(l, l.text)) bad += ", " + l.text + " is cut off";
            }
            if (City.Tools.IsInsideUI) bad += ", the mouse cannot reach the map because of " + UIInput.hoveredComponent;
            Check(bad == "", when + bad);
        }

        private static string Said(UIComponent c)
        {
            UILabel own = c as UILabel;
            if (own != null) return "the game's text";
            foreach (UILabel l in All<UILabel>(c)) return l.text;
            return c.name;
        }
    }
}
