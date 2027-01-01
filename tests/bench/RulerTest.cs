using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using ColossalFramework.UI;
using CS1BuildAssist;
using UnityEngine;
using Input = CS1BuildAssist.Input;

namespace Bench
{
    /// <summary>Measures between places on the map with the ruler, and compares the numbers with what is really there.</summary>
    public class RulerTest : MapTest
    {
        private static readonly FieldInfo Points = typeof(Ruler).GetField("_points", Hidden), UnderMouse = typeof(Ruler).GetField("_end", Hidden), Count = typeof(Ruler).GetField("_count", Hidden);
        /// <summary>In metres. How high the bridge is.</summary>
        private const float Up = 24f;
        private readonly System.Random _random = new System.Random(7);

        protected override IEnumerator Play()
        {
            MakeRoad();
            City.Raise(Road);
            NetInfo bridge = ((RoadAI)Road.m_netAI).m_elevatedInfo;
            City.Road(bridge, Air(-160f, 160f), Air(0f, 160f), Air(160f, 160f));
            foreach (float x in new float[] { -160f, 0f, 160f }) NetManager.instance.m_nodes.m_buffer[NodeAt(Air(x, 160f))].m_elevation = (byte)Up;
            City.Finish();
            yield return StartMod();
            string city = Everything();
            yield return Opening();
            yield return Places();
            yield return Legs();
            yield return Heights();
            yield return Corners();
            yield return Held();
            yield return Hiding();
            yield return Keys();
            yield return Tools();
            yield return Settings();
            yield return Crowded();
            Check(Everything() == city, "nothing in the city has changed");
            yield return Cost();
            yield return OldMod();
            yield return Breaking();
        }

        private static Vector3 Air(float x, float z) { return City.Land(x, z) + Vector3.up * Up; }

        // What the ruler holds

        private Ruler Tool { get { return (Ruler)typeof(Controller).GetField("_ruler", Hidden).GetValue(Mod); } }
        private bool On { get { return City.Tools.CurrentTool is RulerTool; } }
        /// <summary>True when Esc goes to the ruler, and not to the game.</summary>
        private static bool HasKeys { get { return UIView.activeComponent != null && UIView.activeComponent.name == Ruler.KeysName; } }
        /// <summary>True when there is nothing on the map.</summary>
        private bool Silent { get { return OnCard == "" && OnChips == ""; } }
        private List<NetTool.ControlPoint> Set { get { return (List<NetTool.ControlPoint>)Points.GetValue(Tool); } }
        private NetTool.ControlPoint Under { get { return (NetTool.ControlPoint)UnderMouse.GetValue(Tool); } }
        protected override Vector3 AtMouse { get { return !On ? base.AtMouse : (int)Count.GetValue(Tool) > Set.Count ? Under.m_position : Set[Set.Count - 1].m_position; } }

        private IEnumerator Open() { return On ? Frames(1) : Shortcut(KeyCode.N); }

        /// <summary>Lets go of every place, but keeps the ruler.</summary>
        private IEnumerator Clear() { while (Set.Count > 0) yield return Click(1); }

        // The same sums again, without the mod's own code

        private static double Flat(Vector3 a, Vector3 b) { double x = b.x - a.x, z = b.z - a.z; return Math.Sqrt(x * x + z * z); }
        private static string One(double v) { return Math.Round(Math.Abs(v), 1).ToString("0.#", CultureInfo.InvariantCulture); }
        private static string Metres(double v) { return (Math.Round(v, 1) < 0 ? "\u2212" : "") + (Math.Abs(v) < 99.95 ? One(v) : Math.Round(Math.Abs(v)).ToString("0")) + " m"; }
        private static string Signed(double v, string unit) { return (Math.Round(v, 1) < 0 ? "\u2212" : Math.Round(v, 1) > 0 ? "+" : "") + One(v) + unit; }

        /// <summary>From 0 to 180.</summary>
        private static double Apart(double a, double b) { double d = Math.Abs(a - b) % 360.0; return d > 180.0 ? 360.0 - d : d; }

        /// <summary>What the card should say about a line through some places.</summary>
        private static string Line(params Vector3[] p)
        {
            double length = 0, rise = p[p.Length - 1].y - p[0].y, turn = Bearing(p[0], p[p.Length - 1]);
            for (int i = 1; i < p.Length; i++) length += Flat(p[i - 1], p[i]);
            string s = Metres(length) + " " + One(length / 8.0) + " cells";
            if (p.Length > 2) s += ", Straight line " + Metres(Flat(p[0], p[p.Length - 1]));
            s += ", Slope " + Signed(rise / length * 100.0, "%") + ", Rise " + Signed(rise, " m");
            if (p.Length == 2) s += ", Direction " + Math.Round(turn) % 360 + "\u00b0 " + new string[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" }[(int)Math.Round(turn / 45.0) % 8];
            return s + ", Above sea " + Metres(p[p.Length - 1].y - City.Sea);
        }

        /// <summary>Everything the game keeps about the roads, and what it counts when something is built.</summary>
        private static string Everything()
        {
            System.Text.StringBuilder all = new System.Text.StringBuilder(SimulationManager.instance.m_currentBuildIndex.ToString());
            NetNode[] nodes = NetManager.instance.m_nodes.m_buffer;
            NetSegment[] segments = NetManager.instance.m_segments.m_buffer;
            for (int i = 0; i < nodes.Length; i++) if (nodes[i].m_flags != 0) all.Append(i).Append(nodes[i].m_flags).Append(nodes[i].m_position.ToString("R")).Append(nodes[i].m_buildIndex).Append(nodes[i].m_elevation);
            for (int i = 0; i < segments.Length; i++) if (segments[i].m_flags != 0) all.Append(i).Append(segments[i].m_flags).Append(segments[i].m_startNode).Append(segments[i].m_endNode).Append(segments[i].m_startDirection.ToString("R")).Append(segments[i].m_buildIndex);
            return all.ToString();
        }

        private IEnumerator Opening()
        {
            RulerTool tool = City.Tools.GetComponent<RulerTool>();
            Check(tool != null && !tool.enabled && !On && !Numbers.isVisible, "the ruler waits until it is asked for");
            yield return Pick(Road, NetTool.Mode.Straight, NetTool.Snapping.None);
            yield return Point(City.Land(-20f, 100f));
            Shows("with the road tool", "", "");
            yield return Shortcut(KeyCode.N);
            Check(On && Set.Count == 0, "N opens the ruler");
            Shows("before the first click", "Above sea 20 m, Click to measure", "");
            Check(HasKeys, "the ruler gets the keys: " + UIView.activeComponent);
            yield return Shoot("1-start");
            yield return Click(0);
            Check(Set.Count == 1, "a click sets the first place");
            Shows("after the first click", "Above sea 20 m", "");
            yield return Click(0);
            Check(Set.Count == 1, "a second click in the same place does nothing");
            yield return Shortcut(KeyCode.N);
            Check(City.Tools.CurrentTool == City.Roads && City.Roads.Prefab == Road && Silent && UIView.activeComponent == null, "N again gives the road tool back, with its road");
            yield return Shortcut(KeyCode.N);
            Check(On && Set.Count == 0, "the ruler starts over");
        }

        /// <summary>What the mouse points at: the land, the middle of a road, where roads meet, or a bridge.</summary>
        private IEnumerator Places()
        {
            yield return Open();
            for (int i = 0; i < 12; i++)
            {
                Vector3 place = City.Land(-120f + 240f * (float)_random.NextDouble(), 25f + 90f * (float)_random.NextDouble());
                yield return Point(place);
                Check(Vector3.Distance(Under.m_position, place) < 0.02f && Under.m_node == 0 && Under.m_segment == 0, "on the land at " + place + ": " + Under.m_position);
            }
            yield return Point(City.Land(-78f, 2f));
            Check(Under.m_node == NodeAt(City.Land(-80f, 0f)) && Under.m_segment == 0 && Vector3.Distance(Under.m_position, City.Land(-80f, 0f)) < 0.001f, "close to where roads meet: " + Under.m_position);
            yield return Point(City.Land(158f, -1f));
            Check(Under.m_node == NodeAt(City.Land(160f, 0f)), "close to the end of a road: " + Under.m_position);
            yield return Shoot("2-node");
            yield return Point(City.Land(24f, 2.5f));
            Check(Under.m_segment != 0 && Under.m_node == 0 && Vector3.Distance(Under.m_position, City.Land(24f, 0f)) < 0.05f, "close to the middle of a road: " + Under.m_position);
            // The game never lets the player pick this one, because the road just goes on.
            yield return Point(City.Land(0f, 1f));
            Check(Under.m_segment != 0 && Under.m_node == 0 && Vector3.Distance(Under.m_position, City.Land(0f, 0f)) < 0.05f, "where a road just goes on: " + Under.m_position);
            yield return Point(City.Land(24f, 6.5f));
            Check(Under.m_segment == 0 && Under.m_node == 0 && Vector3.Distance(Under.m_position, City.Land(24f, 6.5f)) < 0.05f, "on the side of a road: " + Under.m_position);
            yield return Point(City.Land(24f, 14f));
            Check(Under.m_segment == 0 && Under.m_node == 0 && Vector3.Distance(Under.m_position, City.Land(24f, 14f)) < 0.05f, "beside a road: " + Under.m_position);

            yield return Point(Air(40f, 161f));
            Check(Under.m_segment != 0 && Vector3.Distance(Under.m_position, Air(40f, 160f)) < 0.05f, "on a bridge: " + Under.m_position);
            City.Look(Air(40f, 160f), 250f, 50f, 0f);
            yield return Point(Air(40f, 166f));
            Check(Under.m_segment == 0 && Vector3.Distance(Under.m_position, Air(40f, 166f)) < 0.05f, "on the side of a bridge: " + Under.m_position);
            City.Look(City.Land(0f, 0f), 420f, 50f, 0f);
            yield return Point(Air(-159f, 160.5f));
            Check(Under.m_node == NodeAt(Air(-160f, 160f)), "at the end of a bridge: " + Under.m_position);
            yield return Point(Air(40f, 170f));
            Check(Near(Under.m_position.y, City.Ground, 0.01), "past the edge of a bridge is the land below: " + Under.m_position);
            yield return Point(City.Land(40f, 150f));
            Check(Vector3.Distance(Under.m_position, City.Land(40f, 150f)) < 0.05f, "in front of a bridge: " + Under.m_position);

            // Far away and close, the mouse has to be as near on the screen.
            foreach (float far in new float[] { 120f, 1500f })
            {
                City.Look(City.Land(24f, 0f), far, 60f, 0f);
                float unit = far * 2f * Mathf.Tan(22.5f * Mathf.Deg2Rad) / 1080f, tilt = Mathf.Sin(60f * Mathf.Deg2Rad);
                float near = Mathf.Min(8f * unit / tilt, 6f), away = Mathf.Min(13f * unit / tilt, 7f);
                yield return Point(City.Land(24f, near));
                Check(Under.m_segment != 0, "from " + far + " m away, " + near + " m from the middle is on it");
                yield return Point(City.Land(24f, away));
                Check(far > 500f || Under.m_segment == 0, "from " + far + " m away, " + away + " m from the middle is beside it");
            }
            City.Look(City.Land(0f, 0f), 420f, 50f, 0f);
        }

        private static bool Near(double a, double b, double apart) { return Math.Abs(a - b) <= apart; }

        private IEnumerator Legs()
        {
            yield return Open();
            yield return Click(City.Land(-40f, 60f));
            Check(Set.Count == 1 && Vector3.Distance(Set[0].m_position, City.Land(-40f, 60f)) < 0.02f, "the first place is where the mouse was");
            yield return Point(City.Land(20f, 140f));
            Shows("one leg", "100 m 12.5 cells, Slope 0%, Rise 0 m, Direction 37\u00b0 NE, Above sea 20 m", "");
            yield return Shoot("3-leg");
            yield return Click(0);
            yield return Click(City.Land(100f, 80f));
            yield return Point(City.Land(100f, 28f));
            Shows("three legs", "252 m 31.5 cells, Straight line 144 m, Slope 0%, Rise 0 m, Above sea 20 m", "90\u00b0 | 126.9\u00b0 | 100 m | 100 m | 52 m");
            yield return Shoot("4-legs");
            yield return Point(City.Land(100f, 66f));
            Shows("a leg that is short on the screen", Line(City.Land(-40f, 60f), City.Land(20f, 140f), City.Land(100f, 80f), City.Land(100f, 66f)), "90\u00b0 | 100 m | 100 m");
            yield return Point(City.Land(100f, 58f));
            Shows("a leg with room for its angle only", Line(City.Land(-40f, 60f), City.Land(20f, 140f), City.Land(100f, 80f), City.Land(100f, 58f)), "90\u00b0 | 126.9\u00b0 | 100 m | 100 m");
            yield return Click(1);
            Shows("without the last place", Line(City.Land(-40f, 60f), City.Land(20f, 140f), City.Land(100f, 58f)), OnChips);
            Check(Set.Count == 2 && Chips.Count == 3, "a right click takes the last place away: " + OnChips);
            yield return Click(1);
            Shows("with one place left", Line(City.Land(-40f, 60f), City.Land(100f, 58f)), "");
            yield return Click(1);
            Shows("with no place left", "Above sea 20 m, Click to measure", "");
            Check(On, "the ruler is still open");
            yield return Click(1);
            Check(!On && City.Tools.CurrentTool == City.Roads && Silent, "one more puts it away");
        }

        private IEnumerator Heights()
        {
            yield return Open();
            yield return Click(City.Land(-100f, 100f));
            yield return Point(Air(-60f, 160f));
            Shows("up to a bridge", Line(City.Land(-100f, 100f), Air(-60f, 160f)), "56.3\u00b0");
            Check(OnCard.IndexOf("Rise +24 m, Direction 34\u00b0 NE, Above sea 44 m") > 0, "the bridge is 24 m up: " + OnCard);
            yield return Shoot("5-bridge");
            yield return Clear();
            City.Look(City.Land(0f, 330f), 420f, 50f, 0f);
            for (int i = 0; i < 6; i++)
            {
                Vector3 a = City.Land(-100f + 200f * (float)_random.NextDouble(), 270f + 120f * (float)_random.NextDouble()), b = City.Land(-100f + 200f * (float)_random.NextDouble(), 270f + 120f * (float)_random.NextDouble());
                yield return Click(a);
                yield return Point(b);
                Check(Vector3.Distance(Set[0].m_position, a) < 0.05f && Vector3.Distance(Under.m_position, b) < 0.05f, "on the hill from " + a + " to " + b + ": " + Set[0].m_position + " to " + Under.m_position);
                Shows("on the hill", Line(Set[0].m_position, Under.m_position), "");
                yield return Clear();
            }
            City.Look(City.Land(0f, 0f), 420f, 50f, 0f);
        }

        private IEnumerator Corners()
        {
            yield return Open();
            // From the middle of a road, and from where three of them meet.
            yield return Click(City.Land(0f, 0f));
            yield return Point(City.Land(60f, 80f));
            Shows("from a road", "100 m 12.5 cells, Slope 0%, Rise 0 m, Direction 37\u00b0 NE, Above sea 20 m", "53.1\u00b0");
            yield return Hold(KeyCode.LeftShift);
            Shows("from a road with Shift", "100 m 12.5 cells, Slope 0%, Rise 0 m, Direction 37\u00b0 NE, Above sea 20 m", "53.1\u00b0 | 126.9\u00b0");
            yield return Shoot("6-shift");
            yield return Hold();
            yield return Click(0);
            yield return Point(City.Land(24f, 0f));
            double back = Bearing(City.Land(60f, 80f), City.Land(24f, 0f)), corner = Apart(back, Bearing(City.Land(60f, 80f), City.Land(0f, 0f))), end = Apart(Bearing(City.Land(24f, 0f), City.Land(60f, 80f)), 90.0);
            Check(OnChips.StartsWith(One(corner) + "\u00b0 | 53.1\u00b0 | " + One(end) + "\u00b0"), "from a road and back to it: " + OnChips);
            CheckPlaces("from a road and back to it");
            yield return Clear();
            yield return Click(City.Land(-80f, 0f));
            yield return Point(City.Land(-140f, -80f));
            Shows("between two roads", Line(City.Land(-80f, 0f), City.Land(-140f, -80f)), "36.9\u00b0");
            yield return Hold(KeyCode.LeftShift);
            Shows("between two roads with Shift", Line(City.Land(-80f, 0f), City.Land(-140f, -80f)), "36.9\u00b0 | 53.1\u00b0");
            yield return Hold();
            yield return Clear();

            // Straight on has no side, and back again none either.
            yield return Click(City.Land(-60f, 60f));
            yield return Click(City.Land(0f, 60f));
            yield return Point(City.Land(60f, 60f));
            Shows("straight on", Line(City.Land(-60f, 60f), City.Land(0f, 60f), City.Land(60f, 60f)), "180\u00b0 | 60 m | 60 m");
            yield return Point(City.Land(-40f, 60f));
            Shows("back again", Line(City.Land(-60f, 60f), City.Land(0f, 60f), City.Land(-40f, 60f)), OnChips);
            yield return Clear();
        }

        private IEnumerator Held()
        {
            foreach (int step in new int[] { 5, 15, 45 })
            {
                yield return Change(delegate(CS1BuildAssist.Settings s) { s.AngleStep = step; });
                yield return Open();
                yield return Click(City.Land(-40f, 60f));
                yield return Hold(KeyCode.LeftControl);
                string bad = "";
                for (int i = 0; i < 8; i++)
                {
                    Vector3 mouse = City.Land(-110f + 220f * (float)_random.NextDouble(), 20f + 110f * (float)_random.NextDouble());
                    if (Flat(mouse, Set[0].m_position) < 10) continue;
                    yield return Point(mouse);
                    double angle = Bearing(Set[0].m_position, Under.m_position), aim = Bearing(Set[0].m_position, mouse), length = Flat(Set[0].m_position, mouse) * Math.Cos(Apart(angle, aim) * Math.PI / 180.0);
                    if (Math.Abs(angle / step - Math.Round(angle / step)) * step > 0.03 || Apart(angle, aim) > step / 2.0 + 0.1 || !Near(Flat(Set[0].m_position, Under.m_position), length, 0.05)) bad += "\n    the mouse at " + mouse + " gives " + Under.m_position + ", at " + angle;
                    if (OnCard != Line(Set[0].m_position, Under.m_position)) bad += "\n    " + OnCard;
                    CheckPlaces("with an angle that is held");
                }
                Check(bad == "", "the angle is held to " + step + " degrees from north" + bad);
                yield return Point(City.Land(24f, 125f));
                yield return Click(0);
                Check(Set.Count == 2 && Near(Bearing(Set[0].m_position, Set[1].m_position) % step, 0, 0.03) | Near(Bearing(Set[0].m_position, Set[1].m_position) % step, step, 0.03), "a click sets the held place: " + Bearing(Set[0].m_position, Set[1].m_position));
                yield return Point(City.Land(90f, 77f));
                double turn = Apart(Bearing(Set[1].m_position, Set[0].m_position), Bearing(Set[1].m_position, Under.m_position));
                Check(Near(Math.Round(turn / step) * step, turn, 0.03) && Gold.StartsWith(One(turn) + "\u00b0"), "the next leg counts from the one before: " + turn + " and " + Gold);
                if (step == 15) yield return Shoot("7-held");
                yield return Hold();
                Check(Vector3.Distance(Under.m_position, City.Land(90f, 77f)) < 0.02f && Gold == "", "without the key the end is at the mouse again");
                yield return Clear();
            }

            // From a leg that is at no whole step itself.
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.AngleStep = 15; });
            yield return Click(City.Land(-40f, 60f));
            yield return Click(City.Land(20f, 140f));
            yield return Hold(KeyCode.LeftControl);
            yield return Point(City.Land(90f, 77f));
            double between = Apart(Bearing(Set[1].m_position, Set[0].m_position), Bearing(Set[1].m_position, Under.m_position));
            Check(Near(between, 90, 0.03) && Gold == "90\u00b0", "the steps count from the leg before: " + between + " and " + Gold);
            yield return Hold();
            yield return Clear();

            // The first place still finds the road, and then the steps count from it.
            yield return Hold(KeyCode.LeftControl);
            yield return Click(City.Land(-90f, 121f));
            yield return Clear();
            yield return Click(City.Land(24f, 2f));
            Check(Set[0].m_segment != 0, "the first place finds the road, also with the key down");
            yield return Point(City.Land(60f, 60f));
            Shows("held from a road", Line(Set[0].m_position, Under.m_position), "60\u00b0");
            Check(Gold == "60\u00b0", "the held angle stands out: " + Gold);
            yield return Clear();
            // Along the bridge, past its edge and below it.
            yield return Click(Air(-60f, 160f));
            yield return Point(Air(40f, 163f));
            Check(Vector3.Distance(Under.m_position, Air(40f, 160f)) < 0.05f, "held along the bridge: " + Under.m_position);
            yield return Point(City.Land(-60f, 60f));
            Check(Vector3.Distance(Under.m_position, City.Land(-60f, 60f)) < 0.05f, "held from the bridge to the land: " + Under.m_position);
            yield return Hold();
            yield return Clear();
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.AngleStep = 0; });
            yield return Click(City.Land(-40f, 60f));
            yield return Hold(KeyCode.LeftControl);
            yield return Point(City.Land(21f, 133f));
            Check(Vector3.Distance(Under.m_position, City.Land(21f, 133f)) < 0.02f, "with the steps turned off, the key does nothing");
            yield return Hold();
            yield return Clear();
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.AngleStep = 5; });
        }

        /// <summary>The chips in the color of something the player has chosen.</summary>
        private string Gold
        {
            get
            {
                string all = "";
                foreach (UIComponent c in Chips) foreach (UILabel l in All<UILabel>(c)) if (l.textColor.Equals(UiKit.Accent)) all += (all == "" ? "" : " | ") + l.text;
                return all;
            }
        }

        private IEnumerator Hiding()
        {
            yield return Open();
            yield return Click(City.Land(-40f, 60f));
            yield return Click(City.Land(20f, 140f));
            yield return Point(City.Land(100f, 80f));
            Vector3 was = Input.mousePosition;
            yield return Point(MainTabs.components[0]);
            yield return Frames(3);
            Check(City.Tools.IsInsideUI && OnCard == Line(City.Land(-40f, 60f), City.Land(20f, 140f)) && OnChips == "", "with the mouse on the toolbar only what is clicked is measured: " + OnCard + " and " + OnChips);
            yield return Shoot("8-toolbar");
            City.Click(0);
            Check(Set.Count == 2, "and a click there sets no place");
            Input.mousePosition = was;
            yield return Frames(4);
            Shows("with the mouse back on the map", Line(City.Land(-40f, 60f), City.Land(20f, 140f), City.Land(100f, 80f)), "90\u00b0 | 100 m | 100 m");
            // The game hides the mouse while the player turns the camera.
            Cursor.visible = false;
            Input.mousePosition = was + new Vector3(80f, 40f);
            City.Look(City.Land(0f, 30f), 380f, 55f, 25f);
            yield return Frames(3);
            Check(!Cursor.visible && OnCard == Line(City.Land(-40f, 60f), City.Land(20f, 140f), City.Land(100f, 80f)), "the line stays while the camera turns: " + OnCard);
            CheckPlaces("while the camera turns");
            Cursor.visible = true;
            City.Look(City.Land(0f, 0f), 420f, 50f, 0f);
            yield return Frames(3);
            yield return Clear();
        }

        private IEnumerator Keys()
        {
            yield return Open();
            yield return Click(City.Land(-40f, 60f));
            Check(HasKeys, "the ruler has the keys");
            // The game would close its toolbar if it heard of Esc as well.
            string heard = "";
            UIInput.ProcessKeyEventHandler game = delegate(UnityEngine.EventType type, KeyCode key, EventModifiers with) { heard += key; };
            UIInput.eventProcessKeyEvent += game;
            yield return Key(KeyCode.Q);
            Check(On && heard == "Q", "other keys go on to the game: " + heard);
            yield return Key(KeyCode.Escape);
            Check(!On && City.Tools.CurrentTool == City.Roads && UIView.activeComponent == null, "Esc puts the ruler away: " + UIView.activeComponent);
            Check(heard == "Q", "and the game does not hear of it: " + heard);
            yield return Key(KeyCode.Escape);
            Check(heard == "QEscape", "but it does the next time: " + heard);
            UIInput.eventProcessKeyEvent -= game;

            // With the window open, Esc closes the window first.
            yield return Open();
            yield return Shortcut(KeyCode.LeftControl, KeyCode.LeftShift, KeyCode.B);
            UIComponent window = UIView.Find("CS1_BuildAssist_Window");
            Check(window != null && window.isVisible, "the window opens on top of the ruler");
            window.Focus();
            yield return Frames(2);
            Check(UIView.activeComponent == window, "the ruler does not take the keys from the window: " + UIView.activeComponent);
            yield return Key(KeyCode.Escape);
            yield return Frames(2);
            Check(!window.isVisible && On, "Esc closes the window first");
            yield return Key(KeyCode.Escape);
            Check(!On, "and then the ruler");
        }

        private IEnumerator Tools()
        {
            // The button in the toolbar, with the roads open.
            yield return OpenPage(0);
            CheckPage("with the button for the ruler");
            UIButton button = UIView.Find<UIButton>("CS1_BuildAssist_Ruler");
            yield return Click(button);
            yield return Frames(2);
            Check(On && button.normalBgSprite == "SubBarButtonBaseFocused" && button.tooltip == "Ruler (N)", "the button opens the ruler: " + button.tooltip);
            yield return Point(City.Land(20f, 140f));
            Check(HasKeys && Page.isVisible, "and then the ruler has the keys, and not the button: " + UIView.activeComponent);
            yield return Shoot("9-button");
            yield return Click(button);
            yield return Frames(2);
            Check(!On && button.normalBgSprite == "SubBarButtonBase", "the button puts it away again");
            yield return Click(button);
            ((UIButton)Icons(List)[1]).SimulateClick();
            yield return Frames(3);
            Check(!On && City.Tools.CurrentTool == City.Roads && button.normalBgSprite == "SubBarButtonBase", "a road from the toolbar puts it away too");
            yield return OpenPage(0);
            yield return Click(MainTabs.components[0]);

            // An information view stays, and the game's own way back to a tool works.
            City.Tools.CurrentTool = City.Tools.GetComponent<DefaultTool>();
            InfoManager info = InfoManager.instance;
            info.SetCurrentMode(InfoManager.InfoMode.Districts, InfoManager.SubInfoMode.WaterPower);
            yield return Point(City.Land(20f, 140f));
            yield return Shortcut(KeyCode.N);
            Check(On && info.NextMode == InfoManager.InfoMode.Districts && info.NextSubMode == InfoManager.SubInfoMode.WaterPower, "the information view stays when the ruler opens: " + info.NextMode);
            yield return Click(0);
            yield return Shortcut(KeyCode.N);
            Check(City.Tools.CurrentTool is DefaultTool && info.NextMode == InfoManager.InfoMode.Districts, "and when it closes: " + info.NextMode);
            info.SetCurrentMode(InfoManager.InfoMode.None, InfoManager.SubInfoMode.Default);
            yield return Shortcut(KeyCode.N);
            yield return Click(0);
            ToolBase ruler = City.Tools.CurrentTool;
            City.Tools.CurrentTool = City.Roads;
            yield return Frames(3);
            Check(!On && Silent && !HasKeys, "another tool puts the ruler away");
            City.Tools.CurrentTool = ruler;
            yield return Point(City.Land(80f, 60f));
            Shows("when the game brings it back", Line(City.Land(20f, 140f), City.Land(80f, 60f)), "");
            yield return Shortcut(KeyCode.N);
            Check(City.Tools.CurrentTool is DefaultTool, "and it still knows the tool from before");

            // The tool for districts forgets what it was painting when it is put away.
            DistrictTool districts = City.Tools.gameObject.AddComponent<DistrictTool>();
            City.Tools.CurrentTool = districts;
            districts.m_mode = DistrictTool.Mode.Specialize;
            districts.m_specialization = DistrictPolicies.Policies.Farming;
            UIComponent moving = UIView.GetAView().AddUIComponent(typeof(UIPanel));
            moving.name = "MovingPanel";
            yield return Shortcut(KeyCode.N);
            Check(On && !moving.isVisible, "the panel for moving a building is hidden while the ruler is on");
            yield return Shortcut(KeyCode.N);
            Check(City.Tools.CurrentTool == districts && districts.m_mode == DistrictTool.Mode.Specialize && districts.m_specialization == DistrictPolicies.Policies.Farming, "the player can go on painting: " + districts.m_specialization);
            City.Tools.CurrentTool = City.Tools.GetComponent<DefaultTool>();
            UnityEngine.Object.Destroy(moving.gameObject);
            UnityEngine.Object.Destroy(districts);
            yield return Frames(3);
        }

        private IEnumerator Settings()
        {
            yield return Open();
            yield return Click(City.Land(0f, 0f));
            yield return Click(City.Land(60f, 80f));
            yield return Point(City.Land(120f, 0.5f));
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Feet = true; });
            Check(OnCard == "656 ft 25 cells, Straight line 394 ft, Slope 0%, Rise 0 ft, Above sea 66 ft", "in feet: " + OnCard);
            CheckPlaces("in feet");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Feet = false; s.Squares = false; });
            Check(OnCard.StartsWith("200 m, Straight line 120 m"), "without cells: " + OnCard);
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Squares = true; s.Angles = false; });
            Check(OnChips == "100 m | 100 m", "without angles: " + OnChips);
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Angles = true; s.TextSize = 150; });
            CheckPlaces("in a large size");
            yield return Shoot("10-large");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.TextSize = 100; s.Measure = false; });
            Check(On && OnCard.StartsWith("200 m 25 cells"), "the ruler does not need the numbers while the player builds: " + OnCard);
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Measure = true; });
            yield return OpenPage(0);
            yield return Frames(3);
            Check(!On, "opening a page puts the ruler away, as with the game's own tools");
            yield return Open();
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Ruler = false; });
            Check(!On && !UIView.Find("CS1_BuildAssist_Ruler").isVisible, "the ruler goes away when it is turned off");
            CheckPage("without the button for the ruler");
            yield return Shortcut(KeyCode.N);
            Check(!On, "and N does nothing");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Ruler = true; s.RulerKey = "J"; });
            yield return Shortcut(KeyCode.N);
            Check(!On, "N does nothing with another key");
            yield return Shortcut(KeyCode.J);
            Check(On && UIView.Find("CS1_BuildAssist_Ruler").tooltip == "Ruler (J)", "the other key opens it");
            CheckPage("with the button back");
            yield return Shortcut(KeyCode.J);
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.RulerKey = "N"; });
            yield return Click(MainTabs.components[0]);
        }

        /// <summary>The card and the chips stay out of each other's way everywhere on the screen.</summary>
        private IEnumerator Crowded()
        {
            yield return Open();
            yield return Hold(KeyCode.LeftShift);
            foreach (Vector3 p in new Vector3[] { City.Land(0f, 0f), City.Land(20f, 60f), City.Land(50f, 60f), City.Land(24f, 0f), City.Land(60f, 30f) }) yield return Click(p);
            float wide = Stage.Camera.pixelWidth, tall = Stage.Camera.pixelHeight;
            for (int x = 0; x <= 4; x++)
            {
                for (int y = 0; y <= 4; y++)
                {
                    // Not on the toolbar.
                    Input.mousePosition = new Vector3(Mathf.Lerp(2f, wide - 2f, x / 4f), Mathf.Lerp(0.14f * tall, 0.93f * tall, y / 4f));
                    yield return Frames(3);
                    if (!City.Tools.IsInsideUI) CheckPlaces("with the mouse at " + x + ", " + y);
                }
            }
            for (int i = 0; i < 12; i++)
            {
                yield return Point(City.Land(30f + 25f * Mathf.Sin(i / 6f * Mathf.PI), 35f + 25f * Mathf.Cos(i / 6f * Mathf.PI)));
                CheckPlaces("in between, " + i * 30 + " degrees");
            }
            yield return Shoot("11-crowded");
            yield return Hold();
            yield return Clear();
        }

        /// <summary>What the ruler costs in a frame, with one leg and with a lot of them.</summary>
        private IEnumerator Cost()
        {
            yield return Open();
            yield return Click(City.Land(0f, 0f));
            yield return Point(City.Land(60f, 80f));
            double one = Frame("one leg", false), moving = Frame("one leg", true);
            Check(one < 60 && moving < 300, "one leg costs next to nothing: " + one + " and " + moving);
            yield return Clear();
            List<NetTool.ControlPoint> set = Set;
            for (int i = 0; i < 40; i++)
            {
                NetTool.ControlPoint p = new NetTool.ControlPoint();
                p.m_position = City.Land(-120f + i % 8 * 34f + i / 8 * 5f, 18f + i / 8 * 26f + i % 2 * 9f);
                set.Add(p);
            }
            yield return Point(City.Land(-150f, 100f));
            yield return Frames(3);
            double many = Frame("40 legs", false), turning = Frame("40 legs", true);
            Check(many < 1000 && turning < 4000, "40 legs cost little: " + many + " and " + turning);
            yield return Frames(3);
            CheckPlaces("with 40 legs");
            yield return Shoot("12-many");
            set.RemoveRange(1, 39);
            yield return Clear();
        }

        /// <param name="turning">True while the player turns the camera, and everything on the map has to move.</param>
        private double Frame(string what, bool turning)
        {
            Action update = (Action)Delegate.CreateDelegate(typeof(Action), Mod, typeof(Controller).GetMethod("Update", Hidden));
            const int times = 300;
            for (int i = 0; i < 20; i++) update();
            GC.Collect();
            long before = GC.GetTotalMemory(false);
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < times; i++)
            {
                if (turning) City.Look(City.Land(0f, 0f), 420f, 50f, i % 20 * 0.5f);
                update();
            }
            clock.Stop();
            long bytes = (GC.GetTotalMemory(false) - before) / times;
            double each = clock.Elapsed.TotalMilliseconds * 1000.0 / times;
            Note("With " + what + (turning ? " and a camera that turns" : "") + " the ruler takes " + each.ToString("0.0") + " microseconds in a frame, and " + bytes + " bytes.");
            Check(turning || bytes < 64, "with " + what + " the ruler leaves " + bytes + " bytes behind in a frame");
            City.Look(City.Land(0f, 0f), 420f, 50f, 0f);
            return each;
        }

        private IEnumerator OldMod()
        {
            yield return Open();
            OldMods old = (OldMods)typeof(Controller).GetField("_old", Hidden).GetValue(Mod);
            old.Notice("MeasureIt");
            yield return Frames(3);
            Check(!On && Mod.Problem == string.Format(Text.OldMod, "Measure It!"), "the ruler makes room for Measure It!: " + Mod.Problem);
            yield return Shortcut(KeyCode.N);
            Check(!On, "and N is free for it");
            typeof(Controller).GetField("_old", Hidden).SetValue(Mod, new OldMods());
        }

        /// <summary>The ruler breaks. The tool from before takes over, and the rest goes on.</summary>
        private IEnumerator Breaking()
        {
            yield return Pick(Road, NetTool.Mode.Straight, NetTool.Snapping.None);
            yield return Open();
            yield return Click(City.Land(0f, 0f));
            Expect("[CS1_BuildAssist] Ruler stopped.");
            Stage.Set(Tool, "_points", null);
            yield return Frames(4);
            Check(!On && City.Tools.CurrentTool == City.Roads && Mod.Problem == string.Format(Text.Broken, Text.Ruler), "the window tells, and the road tool is back: " + Mod.Problem);
            Check(City.Tools.GetComponent<RulerTool>() == null, "the tool is gone from the game");
            yield return Shortcut(KeyCode.N);
            Check(!On, "N does nothing any more");
            yield return Click(City.Land(0f, 0f));
            yield return Point(City.Land(60f, 80f));
            Shows("with the road tool, after the ruler broke", "100 m 12.5 cells, Slope 0%", "53.1\u00b0");
            yield return Drop();

            // Another city, and the mod stops while the ruler is open.
            yield return StopMod();
            Check(Numbers == null, "nothing is left on the map");
            yield return StartMod();
            yield return Open();
            yield return Click(City.Land(-40f, 60f));
            yield return Point(City.Land(20f, 140f));
            Shows("in the next city", Line(City.Land(-40f, 60f), City.Land(20f, 140f)), "");
            yield return StopMod();
            Check(City.Tools.CurrentTool == City.Roads && City.Tools.GetComponent<RulerTool>() == null && Numbers == null && UIView.Find(Ruler.KeysName) == null, "the mod takes its ruler with it");
        }
    }
}
