using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using ColossalFramework.UI;
using CS1BuildAssist;
using UnityEngine;
using Input = CS1BuildAssist.Input;

namespace Bench
{
    /// <summary>Builds with the key for whole angles down, and looks at what the game's own tool then holds, shows and builds.</summary>
    public class StepsTest : MapTest
    {
        /// <summary>In degrees. Places are kept in fractions of a metre, so no angle is ever exact.</summary>
        private const double Exact = 0.031;
        private const NetTool.Snapping None = NetTool.Snapping.None, Angle = NetTool.Snapping.Angle, Length = NetTool.Snapping.Length, Grid = NetTool.Snapping.Grid, Lines = NetTool.Snapping.HelperLine;
        private readonly System.Random _random = new System.Random(5);

        protected override IEnumerator Play()
        {
            MakeRoad();
            City.Raise(Road);
            // One that crosses the map at 18.4 degrees, and a quarter of a circle.
            City.Road(Road, City.Land(-150f, 110f), City.Land(-60f, 140f), City.Land(30f, 170f));
            ushort a = City.Node(Road, City.Land(100f, 50f)), b = City.Node(Road, City.Land(180f, 130f));
            City.Segment(Road, a, b, Vector3.forward, Vector3.left);
            City.Finish();
            yield return StartMod();
            yield return Starts();
            yield return Lengths();
            yield return Roads();
            yield return Curves();
            yield return Kinds();
            yield return Heights();
            yield return Keys();
            yield return Beside();
            yield return Building();
            yield return Cost();
            yield return Breaking();
            yield return StopMod();
        }

        private float Between(float a, float b) { return a + (b - a) * (float)_random.NextDouble(); }

        /// <summary>How far an angle is from a whole step.</summary>
        private static double Off(double angle, double step) { return Math.Abs(angle / step - Math.Round(angle / step)) * step; }

        /// <summary>From 0 to 180.</summary>
        private static double Apart(double a, double b) { double d = Math.Abs(a - b) % 360.0; return d > 180.0 ? 360.0 - d : d; }

        private IEnumerator Steps(int step) { return Change(delegate(CS1BuildAssist.Settings s) { s.AngleStep = step; }); }

        /// <summary>What is wrong with the end of the road for a place of the mouse, or nothing.</summary>
        /// <param name="from">The direction that the steps count from.</param>
        private string Wrong(Vector3 mouse, double from, double step)
        {
            NetTool.ControlPoint start = Place(Clicked - 1), end = End;
            // The corner of another road wins, or nobody could meet it.
            if (end.m_node != 0) return Vector3.Distance(NetManager.instance.m_nodes.m_buffer[end.m_node].m_position, end.m_position) < 0.001f ? "" : ", it is not at the node";
            double angle = Bearing(start.m_position, end.m_position), aim = Bearing(start.m_position, mouse);
            bool whole = Off(angle - from, step) <= Exact;
            if (end.m_segment == 0)
            {
                string bad = whole ? "" : ", it is at " + angle;
                if (Apart(angle, aim) > step / 2.0 + 0.6) bad += ", the mouse is at " + aim + " and the end at " + angle;
                float y = NetSegment.SampleTerrainHeight(Road, end.m_position, false, end.m_elevation);
                return Mathf.Abs(end.m_position.y - y) < 0.05f ? bad : bad + ", it is at a height of " + end.m_position.y + " and not " + y;
            }
            NetSegment road = NetManager.instance.m_segments.m_buffer[end.m_segment];
            Vector3 middle = road.GetClosestPosition(end.m_position);
            if (Vector2.Distance(Flat(middle), Flat(end.m_position)) > 0.05f) return ", it is " + Vector2.Distance(Flat(middle), Flat(end.m_position)) + " m from the middle of the road";
            // On the road that it starts from there is only one direction.
            if (Vector2.Distance(Flat(road.GetClosestPosition(start.m_position)), Flat(start.m_position)) < 1f) return "";
            // The nearest whole angle first, then the one on the other side of the mouse, and then none.
            double steps = Relative(aim, from) / step, first = Math.Round(steps), second = steps < first ? first - 1 : first + 1;
            foreach (double s in new double[] { first, second })
            {
                if (Apart(angle, from + s * step) <= Exact) return "";
                if (CouldMeet(end.m_segment, start.m_position, from, step, mouse, s)) return ", it is at " + angle + " and could be at " + (from + s * step);
            }
            // The game's own place, right under the mouse.
            return Mod.Holding.Basis != Vector3.zero ? ", it is held at " + angle + ", far from the mouse at " + aim : "";
        }

        private static Vector2 Flat(Vector3 v) { return new Vector2(v.x, v.z); }

        /// <summary>From -180 to 180.</summary>
        private static double Relative(double angle, double from) { return (angle - from + 900.0) % 360.0 - 180.0; }

        /// <summary>Walks along a road in small steps, and looks for a place near the mouse that is at a whole angle from the start.</summary>
        private static bool CouldMeet(ushort road, Vector3 start, double from, double step, Vector3 mouse, double whole)
        {
            NetSegment[] roads = NetManager.instance.m_segments.m_buffer;
            NetNode[] nodes = NetManager.instance.m_nodes.m_buffer;
            for (int i = 1; i < roads.Length; i++)
            {
                if (roads[i].m_flags == 0) continue;
                ushort a = roads[i].m_startNode, d = roads[i].m_endNode;
                bool next = (nodes[a].CountSegments() == 2 && (a == roads[road].m_startNode || a == roads[road].m_endNode)) || (nodes[d].CountSegments() == 2 && (d == roads[road].m_startNode || d == roads[road].m_endNode));
                if (i != road && !next) continue;
                ColossalFramework.Math.Bezier3 b = new ColossalFramework.Math.Bezier3();
                b.a = nodes[a].m_position;
                b.d = nodes[d].m_position;
                NetSegment.CalculateMiddlePoints(b.a, roads[i].m_startDirection, b.d, roads[i].m_endDirection, (nodes[a].m_flags & NetNode.Flags.Middle) != 0, (nodes[d].m_flags & NetNode.Flags.Middle) != 0, out b.b, out b.c);
                double last = double.NaN;
                for (int j = 0; j <= 400; j++)
                {
                    Vector3 at = b.Position(j / 400f);
                    double now = Vector2.Distance(Flat(at), Flat(mouse)) < 38f && Vector2.Distance(Flat(at), Flat(start)) > 2f ? Relative(Bearing(start, at), from) - whole * step : double.NaN;
                    if (now * last < 0 && Math.Abs(now - last) < 20) return true;
                    last = now;
                }
            }
            return false;
        }

        /// <summary>True while a number has the color of what the player has chosen.</summary>
        private bool Held { get { foreach (UIComponent c in Chips) foreach (UILabel l in All<UILabel>(c)) if (l.textColor.Equals(UiKit.Accent)) return true; return false; } }

        /// <summary>The first angle is a whole one and in the color of what the player has chosen. An end that nothing holds has no such color.</summary>
        private string WrongNumber(double from, double step)
        {
            if (End.m_node != 0) return "";
            double angle = Apart(Bearing(Place(Clicked - 1).m_position, End.m_position), from);
            // An angle of nothing is not shown.
            if (angle < 1.0) return "";
            bool whole = Off(angle, step) <= Exact;
            string wanted = Math.Round(angle).ToString("0") + "\u00b0";
            foreach (UIComponent c in Chips)
            {
                foreach (UILabel l in All<UILabel>(c))
                {
                    if (!l.textColor.Equals(UiKit.Accent)) continue;
                    if (whole && l.text == wanted) return "";
                    if (!whole) return ", the numbers are " + OnChips + " and " + l.text + " looks like a whole angle";
                }
            }
            return whole ? ", the numbers are " + OnChips + " and not " + wanted : "";
        }

        /// <summary>A lot of places on open land around a start, with the key down.</summary>
        /// <param name="sides">The directions the steps can count from.</param>
        private IEnumerator Around(string from, Vector3 start, int step, NetTool.Snapping snap, int times, params double[] sides)
        {
            yield return Steps(step);
            yield return Pick(Road, NetTool.Mode.Straight, snap);
            yield return Click(start);
            Check(Clicked == 1, from + ", the first click is there");
            yield return Hold(KeyCode.LeftControl);
            string bad = "";
            int nodes = 0, roads = 0;
            for (int i = 0; i < times; i++)
            {
                Vector3 mouse = City.Land(start.x + Between(-90f, 90f), start.z + Between(-60f, 90f));
                yield return Point(mouse);
                if (Vector2.Distance(Flat(start), Flat(End.m_position)) < 1f) continue;
                // The steps count from the nearest road.
                double nearest = sides[0], angle = Bearing(Place(0).m_position, mouse);
                foreach (double s in sides) if (Apart(angle, s) < Apart(angle, nearest)) nearest = s;
                string wrong = Wrong(mouse, nearest, step) + WrongNumber(nearest, step);
                if (End.m_node != 0) nodes++;
                if (End.m_segment != 0) roads++;
                if (wrong != "" && bad.Length < 500) bad += "\n    with the mouse at " + mouse + wrong;
            }
            Check(bad == "", from + " in steps of " + step + bad);
            Check(nodes + roads < times * 2 / 3, from + ", most of it is open land");
            yield return Hold();
            yield return Drop();
        }

        private IEnumerator Starts()
        {
            yield return Around("from the middle of a road", City.Land(0f, 0f), 5, None, 40, 90, 270);
            yield return Around("from the middle of a road", City.Land(0f, 0f), 1, None, 15, 90, 270);
            yield return Around("from the middle of a road", City.Land(0f, 0f), 15, None, 15, 90, 270);
            yield return Around("from the middle of a road", City.Land(0f, 0f), 45, None, 15, 90, 270);
            yield return Around("from a crossing", City.Land(-80f, 0f), 5, None, 20, 90, 180, 270);
            yield return Around("from the end of a road", City.Land(160f, 0f), 15, None, 20, 270);
            yield return Around("from a slanted road", City.Land(-60f, 140f), 15, None, 20, 71.565051, 251.565051);
            yield return Around("from open land", City.Land(20f, 60f), 5, None, 20, 0);
            // The game's own snapping would pull the end away from the step.
            yield return Around("with all the game's snapping", City.Land(0f, 0f), 5, Angle | Grid | Lines | Length, 20, 90, 270);
            yield return Shot();
        }

        private IEnumerator Shot()
        {
            yield return Steps(15);
            yield return Pick(Road, NetTool.Mode.Straight, Angle | Length);
            yield return Click(City.Land(0f, 0f));
            yield return Hold(KeyCode.LeftControl);
            yield return Point(City.Land(50f, 91f));
            Check(OnChips == "60\u00b0" && OnCard.StartsWith("104 m 13 cells"), "whole angles and whole cells: " + OnChips + ", " + OnCard);
            yield return Shoot("1-held");
            yield return Hold();
            yield return Drop();
        }

        /// <summary>Whole angles and whole lengths at the same time.</summary>
        private IEnumerator Lengths()
        {
            yield return Steps(5);
            yield return Pick(Road, NetTool.Mode.Straight, Length);
            yield return Click(City.Land(0f, 0f));
            yield return Hold(KeyCode.LeftControl);
            string bad = "";
            for (int i = 0; i < 20; i++)
            {
                Vector3 mouse = City.Land(Between(-60f, 60f), Between(30f, 80f));
                yield return Point(mouse);
                double length = Vector2.Distance(Flat(Place(0).m_position), Flat(End.m_position));
                if (End.m_node != 0 || End.m_segment != 0) continue;
                bad += Wrong(mouse, 90, 5);
                if (Off(length, 8) > 0.01) bad += ", it is " + length + " m long";
            }
            Check(bad == "", "with whole lengths" + bad);
            yield return Hold();
            yield return Drop();
        }

        /// <summary>The end on another road is where the line at the whole angle crosses its middle.</summary>
        private IEnumerator Roads()
        {
            yield return OnRoad("a slanted road", City.Land(0f, 0f), new Vector3[] { City.Land(-130f, 116.67f), City.Land(-85f, 131.67f), City.Land(-25f, 151.67f), City.Land(10f, 163.33f) });
            // On the circle, away from its ends.
            Vector3[] round = new Vector3[5];
            for (int i = 0; i < 5; i++) { double t = (25 + 10 * i) * Math.PI / 180; round[i] = City.Land(180f - 80f * (float)Math.Cos(t), 50f + 80f * (float)Math.Sin(t)); }
            yield return OnRoad("a round road", City.Land(40f, 0f), round);
            yield return OnRoad("a straight road", City.Land(-20f, 100f), new Vector3[] { City.Land(-50f, 0f), City.Land(-30f, 0f), City.Land(20f, 0f), City.Land(50f, 0f), City.Land(110f, 0f) });
        }

        private IEnumerator OnRoad(string what, Vector3 start, Vector3[] places)
        {
            foreach (int step in new int[] { 5, 15 })
            {
                yield return Steps(step);
                yield return Pick(Road, NetTool.Mode.Straight, None);
                yield return Click(start);
                double from = Place(0).m_segment != 0 ? 90 : 0;
                yield return Hold(KeyCode.LeftControl);
                string bad = "";
                int met = 0;
                foreach (Vector3 place in places)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 mouse = place + new Vector3(Between(-5f, 5f), 0f, Between(-5f, 5f));
                        yield return Point(mouse);
                        if (End.m_segment != 0) met++;
                        string wrong = Wrong(mouse, from, step) + WrongNumber(Apart(Bearing(Place(0).m_position, mouse), from) > 90 && from == 90 ? from + 180 : from, step);
                        if (wrong != "" && bad.Length < 500) bad += "\n    with the mouse at " + mouse + " on " + End.m_segment + wrong;
                    }
                }
                Check(bad == "", "to " + what + " in steps of " + step + bad);
                Check(met >= places.Length, "the end is often on " + what + ": " + met);
                if (step == 5) yield return Shoot("2-" + what.Replace(' ', '-'));
                yield return Hold();
                yield return Drop();
            }
        }

        private IEnumerator Curves()
        {
            yield return Steps(15);
            yield return Pick(Road, NetTool.Mode.Curved, None);
            yield return Click(City.Land(0f, 0f));
            yield return Hold(KeyCode.LeftControl);
            string bad = "";
            for (int i = 0; i < 10; i++)
            {
                Vector3 mouse = City.Land(Between(-60f, 60f), Between(20f, 80f));
                yield return Point(mouse);
                bad += Wrong(mouse, 90, 15) + WrongNumber(mouse.x < 0f ? 270 : 90, 15);
            }
            Check(bad == "", "the first leg of a curve" + bad);
            yield return Point(City.Land(22f, 70f));
            yield return Click(0);
            Check(Clicked == 2, "the corner is clicked");
            double leg = Bearing(Place(0).m_position, Place(1).m_position);
            Check(Off(leg, 15) < Exact, "the corner is where it was shown: " + leg);
            bad = "";
            for (int i = 0; i < 15; i++)
            {
                Vector3 corner = Place(1).m_position, mouse = City.Land(corner.x + Between(-70f, 70f), corner.z + Between(-10f, 40f));
                yield return Point(mouse);
                if (End.m_segment != 0 || End.m_node != 0 || Vector3.Distance(corner, End.m_position) < 1f) continue;
                string wrong = Wrong(mouse, leg, 15);
                // The number at the bend is the angle between its legs.
                double bend = 180.0 - Apart(Bearing(corner, End.m_position), leg);
                string number = Math.Round(bend).ToString("0") + "\u00b0";
                bool found = bend < 1.0 || Vector3.Distance(corner, End.m_position) < 2f;
                foreach (UIComponent c in Chips) foreach (UILabel l in All<UILabel>(c)) if (l.text == number && l.textColor.Equals(UiKit.Accent)) found = true;
                if (!found) wrong += ", the numbers are " + OnChips + " and not " + number;
                if (wrong != "" && bad.Length < 500) bad += "\n    with the mouse at " + mouse + wrong;
            }
            Check(bad == "", "the second leg of a curve" + bad);
            bad = "";
            int met = 0;
            for (int i = 0; i < 16; i++)
            {
                Vector3 mouse = City.Land(-50f + 12f * i, Between(-5f, 5f));
                yield return Point(mouse);
                if (End.m_segment != 0 && Mod.Holding.Basis != Vector3.zero) met++;
                bad += Wrong(mouse, leg, 15);
            }
            Check(bad == "" && met > 8, "the second leg of a curve, down to a road, " + met + " times" + bad);
            yield return Point(City.Land(90f, 80f));
            yield return Shoot("3-curve");
            yield return Hold();
            yield return Drop();

            yield return Pick(Road, NetTool.Mode.Freeform, Length);
            yield return Click(City.Land(0f, 0f));
            yield return Hold(KeyCode.LeftControl);
            bad = "";
            for (int i = 0; i < 8; i++)
            {
                Vector3 mouse = City.Land(Between(-60f, 60f), Between(20f, 80f));
                yield return Point(mouse);
                bad += Wrong(mouse, 90, 15) + WrongNumber(mouse.x < 0f ? 270 : 90, 15);
            }
            Check(bad == "", "the first leg of a road drawn by hand" + bad);
            // Its second leg goes on from the first, and the game bends it as it likes.
            yield return Click(0);
            yield return Point(City.Land(63f, 41f));
            Check(Clicked == 2 && !Mod.Holding.On && Vector2.Distance(Flat(End.m_position), new Vector2(63f, 41f)) < 0.1f, "the second leg is free: " + End.m_position);
            yield return Hold();
            yield return Drop();
        }

        /// <summary>One of every kind of thing that the game builds in lines, from power lines to fences.</summary>
        private IEnumerator Kinds()
        {
            yield return Steps(15);
            Dictionary<Type, NetInfo> kinds = new Dictionary<Type, NetInfo>();
            // The game knows more about ships and planes than there is here.
            foreach (NetInfo n in Stage.Nets) if (!kinds.ContainsKey(n.m_netAI.GetType()) && !(n.m_netAI is ShipPathAI) && !(n.m_netAI is FlightPathAI)) kinds[n.m_netAI.GetType()] = n;
            string bad = "";
            foreach (KeyValuePair<Type, NetInfo> k in kinds)
            {
                yield return Pick(k.Value, NetTool.Mode.Straight, Length);
                yield return Click(City.Land(-40f, 70f));
                yield return Hold(KeyCode.LeftControl);
                yield return Point(City.Land(13f, 52f));
                double angle = Bearing(Place(0).m_position, End.m_position);
                if (Math.Abs(angle - 105) > Exact || !OnCard.StartsWith("56 m 7 cells") || OnChips != "105\u00b0" || !Held || !ToolBase.cursorInfoLabel.isVisible) bad += "\n    " + k.Value.name + " is at " + angle + " and says " + OnCard + ", " + OnChips;
                yield return Hold();
                yield return Drop();
            }
            Check(bad == "" && kinds.Count > 15, "each of " + kinds.Count + " kinds is held" + bad);
        }

        /// <summary>When the game is not what the mod expects, the tool goes on as if the key did nothing.</summary>
        private IEnumerator Breaking()
        {
            NetTool.Snapping all = Angle | Length | Grid | Lines;
            yield return Steps(15);
            yield return Pick(Road, NetTool.Mode.Straight, all);
            yield return Click(City.Land(20f, 90f));
            yield return Hold(KeyCode.LeftControl);
            yield return Point(City.Land(61f, 45f));
            Check(Mod.Holding.On, "the key works until something breaks");
            Expect("[CS1_BuildAssist] Angle steps stopped.");
            Stage.Set(Mod.Holding, "_closest", null);
            yield return Frames(3);
            Check(Mod.Holding == null && Mod.Problem == string.Format(Text.Broken, Text.AngleSteps), "the window tells: " + Mod.Problem);
            Check(City.Roads.m_snap == all, "the snapping is back: " + City.Roads.m_snap);
            City.Roads.m_snap = None;
            yield return Point(City.Land(61f, 45f));
            Check(Vector2.Distance(Flat(End.m_position), new Vector2(61f, 45f)) < 0.1f && Vector2.Distance(Flat(Shown.m_position), new Vector2(61f, 45f)) < 0.1f, "the end follows the mouse: " + End.m_position);
            Check(OnCard != "", "and it is still measured");
            yield return Hold();
            yield return Drop();
        }

        private IEnumerator Heights()
        {
            // On the hill, where every place has another height.
            City.Look(City.Land(0f, 330f), 420f, 50f, 0f);
            yield return Around("up a hill", City.Land(0f, 300f), 15, None, 20, 0);
            City.Look(City.Land(0f, 0f), 420f, 50f, 0f);

            // In the air, and on the ground below a bridge.
            Stage.Set(City.Roads, "m_elevation", 512);
            yield return Around("in the air", City.Land(20f, 60f), 15, None, 20, 0);
            Stage.Set(City.Roads, "m_elevation", 0);
            NetInfo raised = ((RoadAI)Road.m_netAI).m_elevatedInfo;
            Vector3 up = new Vector3(0f, 24f, 0f);
            City.Road(raised, City.Land(-60f, 40f) + up, City.Land(20f, 40f) + up, City.Land(100f, 40f) + up);
            for (int i = 1; i < NetManager.instance.m_nodes.m_buffer.Length; i++) if (NetManager.instance.m_nodes.m_buffer[i].m_flags != 0 && ReferenceEquals(NetManager.instance.m_nodes.m_buffer[i].Info, raised)) NetManager.instance.m_nodes.m_buffer[i].m_elevation = 24;
            City.Finish();
            yield return Steps(15);
            yield return Pick(Road, NetTool.Mode.Straight, None);
            yield return Click(City.Land(20f, 90f));
            yield return Hold(KeyCode.LeftControl);
            int below = 0, onto = 0;
            string bad = "";
            for (int i = 0; i < 24; i++)
            {
                Vector3 mouse = City.Land(20f + 40f * Mathf.Sin(i / 12f * Mathf.PI), 62f - 2f * i);
                yield return Point(mouse);
                if (End.m_node != 0) continue;
                double angle = Bearing(Place(0).m_position, End.m_position);
                if (Off(angle, 15) > Exact) bad += ", the end is at " + angle;
                bool bridge = End.m_segment != 0 && ReferenceEquals(NetManager.instance.m_segments.m_buffer[End.m_segment].Info, raised);
                if (End.m_segment == 0 && Mathf.Abs(End.m_position.y - City.Ground) > 0.3f) bad += ", it is at a height of " + End.m_position.y;
                if (bridge) onto++;
                else if (Mathf.Abs(End.m_position.z - 40f) < 8f) below++;
            }
            Check(bad == "", "around a bridge" + bad);
            Note("The end was on the bridge " + onto + " times and on the ground below it " + below + " times.");
            yield return Shoot("4-bridge");
            yield return Hold();
            yield return Drop();
        }

        /// <summary>What the player had chosen comes back, whatever happens while the key is down.</summary>
        private IEnumerator Keys()
        {
            yield return Steps(5);
            NetTool.Snapping all = Angle | Length | Grid | Lines;
            yield return Pick(Road, NetTool.Mode.Straight, all);
            yield return Hold(KeyCode.LeftControl);
            Check(City.Roads.m_snap == all, "the key does nothing before the first click: " + City.Roads.m_snap);
            yield return Click(City.Land(0f, 0f));
            yield return Point(City.Land(50f, 50f));
            Check(City.Roads.m_snap == Length && Mod.Holding.On && Held, "the game's snapping waits while the key is down: " + City.Roads.m_snap);
            yield return Hold();
            Check(City.Roads.m_snap == all && !Mod.Holding.On, "and it is back when the key is let go: " + City.Roads.m_snap);
            yield return Point(City.Land(51f, 40f));
            Check(OnChips != "" && !Held, "the angles are free again: " + OnChips);

            // Another key.
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.StepKey = "C"; });
            yield return Hold(KeyCode.LeftControl);
            Check(!Mod.Holding.On, "Ctrl does nothing when the key is C");
            yield return Hold(KeyCode.C);
            Check(Mod.Holding.On, "C holds the angle");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.StepKey = "Ctrl"; });
            yield return Hold();

            // Off.
            yield return Steps(0);
            yield return Hold(KeyCode.LeftControl);
            Check(!Mod.Holding.On && City.Roads.m_snap == all, "the key does nothing when the steps are off");
            yield return Steps(5);
            Check(Mod.Holding.On, "and works when they are on again");

            // Another tool, and the mod stops, with the key down.
            City.Tools.CurrentTool = City.Tools.GetComponent<DefaultTool>();
            yield return Frames(3);
            Check(!Mod.Holding.On && City.Roads.m_snap == all, "another tool ends it: " + City.Roads.m_snap);
            City.Tools.CurrentTool = City.Roads;
            City.Roads.Prefab = Road;
            yield return Click(City.Land(0f, 0f));
            yield return Point(City.Land(50f, 50f));
            Check(Mod.Holding.On, "it goes on with the road tool");
            yield return StopMod();
            Check(City.Roads.m_snap == all, "the snapping is back when the mod stops: " + City.Roads.m_snap);
            yield return Hold();
            yield return Drop();
            yield return StartMod();
        }

        /// <summary>The road that is built is the one that was shown.</summary>
        private IEnumerator Building()
        {
            yield return Steps(15);
            yield return Pick(Road, NetTool.Mode.Straight, None);
            yield return Click(City.Land(0f, 0f));
            yield return Hold(KeyCode.LeftControl);
            yield return Point(City.Land(-20f, -84f));
            Vector3 shown = End.m_position;
            int before = Segments;
            Check(City.Roads.GetErrors() == ToolBase.ToolErrors.None, "the road can be built: " + City.Roads.GetErrors());
            yield return Click(0);
            Check(Segments > before, "the road is built");
            Check(Clicked == 1 && Place(0).m_node != 0 && Vector3.Distance(Place(0).m_position, shown) < 0.01f, "it ends where it was shown: " + Place(0).m_position + " and " + shown);
            NetNode node = NetManager.instance.m_nodes.m_buffer[Place(0).m_node];
            Vector3 d = NetManager.instance.m_segments.m_buffer[node.GetSegment(0)].GetDirection(Place(0).m_node);
            Check(Off(Bearing(Vector3.zero, d), 15) < Exact, "its angle in the city is " + Bearing(Vector3.zero, d));
            // And on from there, counted from the road that was just built.
            City.Finish();
            yield return Point(City.Land(60f, -100f));
            double back = Bearing(Vector3.zero, d);
            Check(Off(Bearing(Place(0).m_position, End.m_position) - back, 15) < Exact, "the next one counts from it");
            yield return Shoot("5-built");
            yield return Hold();
            yield return Drop();

            // Into the side of a road, between two of the places where the game's tool stops.
            yield return Click(City.Land(100f, -90f));
            yield return Hold(KeyCode.LeftControl);
            yield return Point(City.Land(131f, 0f));
            shown = End.m_position;
            before = Segments;
            Check(End.m_segment != 0 && Vector3.Distance(shown, City.Land(100f + 90f * Mathf.Tan(15f * Mathf.Deg2Rad), 0f)) < 0.05f, "the end is on the road: " + shown);
            yield return Click(0);
            node = NetManager.instance.m_nodes.m_buffer[Place(0).m_node];
            // One piece of the old road has become two.
            Check(Segments == before + 2 && Clicked == 1 && node.CountSegments() == 3 && Vector3.Distance(node.m_position, shown) < 0.01f, "and the crossing is built there: " + node.m_position);
            for (int i = 0; i < 8; i++)
            {
                ushort s = node.GetSegment(i);
                if (s == 0) continue;
                d = NetManager.instance.m_segments.m_buffer[s].GetDirection(Place(0).m_node);
                Check(Off(Bearing(Vector3.zero, d), 15) < Exact, "one of its roads leaves it at " + Bearing(Vector3.zero, d));
            }
            City.Finish();
            yield return Hold();
            yield return Drop();
        }

        private static int Segments { get { return NetManager.instance.m_segments.ItemCount() > 0 ? (int)NetManager.instance.m_segments.ItemCount() : 0; } }

        /// <summary>
        /// In the game the simulation runs beside the interface. Here it runs as fast as it can, while the mouse jumps around. A click can
        /// come at any time, so every single step has to end at the right place.
        /// </summary>
        private IEnumerator Beside()
        {
            yield return Steps(5);
            yield return Pick(Road, NetTool.Mode.Straight, Length);
            yield return Click(City.Land(20f, 90f));
            Vector3 start = Place(0).m_position;
            Check(Clicked == 1 && Vector3.Distance(start, City.Land(20f, 90f)) < 0.1f, "the start is there");
            yield return Hold(KeyCode.LeftControl);
            yield return Point(City.Land(40f, 40f));
            // Many of its places cannot be met at a whole angle.
            ushort round = 0;
            for (int i = 1; i < NetManager.instance.m_segments.m_buffer.Length; i++) if (NetManager.instance.m_segments.m_buffer[i].m_flags != 0 && NetManager.instance.m_segments.m_buffer[i].m_startNode == NodeAt(City.Land(100f, 50f))) round = (ushort)i;
            AngleSteps steps = Mod.Holding;
            int seen = 0, wrong = 0, shownWrong = 0, frames = 0;
            string first = "";
            Action<NetTool.ControlPoint, Action> look = delegate(NetTool.ControlPoint end, Action fail)
            {
                if (end.m_node == 0 && end.m_segment != round && Vector2.Distance(Flat(start), Flat(end.m_position)) > 1f && Off(Bearing(start, end.m_position), 5) > Exact) fail();
            };
            yield return With(delegate
            {
                if (!steps.On || Clicked != 1) return;
                seen++;
                NetTool.ControlPoint end = End;
                look(end, delegate { wrong++; if (first == "") first = end.m_position + " at " + Bearing(start, end.m_position) + " on " + end.m_segment; });
            }, 6f, delegate
            {
                // After the mod's turn, and before the interface is drawn.
                look(Shown, delegate { shownWrong++; });
                Input.mousePosition = City.OnScreen(City.Land(Between(-90f, 130f), Between(-60f, 190f)));
                frames++;
            });
            Note("Beside the interface there were " + seen + " steps in " + frames + " frames.");
            Check(seen > 1000 && wrong == 0, wrong + " of " + seen + " steps ended at a wrong place, the first " + first);
            Check(frames > 50 && shownWrong == 0, shownWrong + " of " + frames + " frames showed a wrong place");

            // Above a straight road the tool's own place is another one, with another price.
            float x = 24f, whole = 0f;
            int price = 0;
            for (; x < 76f; x++)
            {
                double angle = Math.Round(Bearing(start, City.Land(x, 0f)) / 5) * 5;
                whole = start.x + start.z * (float)Math.Tan((180 - angle) * Math.PI / 180);
                float stop = Mathf.Round(whole / 8f) * 8f;
                price = Price(City.Land(whole, 0f));
                if (Mathf.Abs(whole - x) < 4f && Mathf.Abs(whole - stop) > 1.5f && price != Price(City.Land(stop, 0f))) break;
            }
            Check(x < 76f, "there is a place where the prices differ");
            yield return Point(City.Land(x, 0f));
            string text = ToolBase.cursorInfoLabel.text, chips = OnChips, card = OnCard, other = "";
            Vector3 at = Shown.m_position;
            Check(Vector2.Distance(Flat(at), new Vector2(whole, 0f)) < 0.05f && text.Contains(" " + (price / 100).ToString("N0")), "the end is on the road at " + at + " and costs " + price / 100 + ": " + text.Replace("\n", ", "));
            Stage.Set(City.Roads, "m_lengthChanging", false);
            int sounds = 0, own = 0;
            frames = 0;
            City.RestOfCity = 9;
            yield return With(delegate { }, 3f, delegate
            {
                frames++;
                // Between the game's step and the mod's turn, the tool holds its own place.
                if (Mathf.Abs(End.m_position.x - at.x) > 1f) own++;
                if (ToolBase.cursorInfoLabel.text != text && other == "") other = ToolBase.cursorInfoLabel.text.Replace("\n", ", ");
                if (Vector3.Distance(Shown.m_position, at) > 0.001f && other == "") other = "the end at " + Shown.m_position;
                if (OnChips != chips || OnCard != card) other = OnChips + ", " + OnCard;
                if (!(bool)Moving.GetValue(City.Roads)) return;
                sounds++;
                Moving.SetValue(City.Roads, false);
            });
            City.RestOfCity = 0;
            Check(own > frames / 2, "the tool has its own place in most of the frames: " + own + " of " + frames);
            Check(other == "", "while the mouse is still, nothing changes in " + frames + " frames: " + other);
            Check(sounds == 0, "and the game does not play the sound of a road that moves: " + sounds);
            Check(Mod.Problem == null, "the mod is still well");
            yield return Hold();
            yield return Drop();
        }

        /// <summary>What the game asks for a road from the start to a place on the straight road.</summary>
        private int Price(Vector3 to)
        {
            NetTool.ControlPoint start = Place(0), end = End, middle = new NetTool.ControlPoint();
            end.m_node = 0;
            end.m_position = to;
            for (int i = 1; i < NetManager.instance.m_segments.m_buffer.Length; i++)
            {
                NetSegment s = NetManager.instance.m_segments.m_buffer[i];
                if (s.m_flags != 0 && Vector2.Distance(Flat(s.GetClosestPosition(to)), Flat(to)) < 0.1f) end.m_segment = (ushort)i;
            }
            end.m_direction = middle.m_direction = (to - start.m_position).normalized;
            middle.m_position = (start.m_position + to) * 0.5f;
            ushort node, segment;
            int cost, rate;
            NetTool.CreateNode(Road, start, middle, end, NetTool.m_nodePositionsSimulation, 1000, true, false, true, true, false, false, 0, out node, out segment, out cost, out rate);
            return cost;
        }

        private static readonly System.Reflection.FieldInfo Moving = typeof(NetTool).GetField("m_lengthChanging", Hidden);

        /// <summary>Runs the simulation in a thread of its own for a while.</summary>
        private IEnumerator With(Action afterStep, float seconds, Action afterFrame)
        {
            City.StepsAlone = false;
            _stop = 0;
            Thread beside = new Thread(delegate() { while (Thread.VolatileRead(ref _stop) == 0) { City.Step(); afterStep(); } });
            beside.Start();
            for (float until = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < until;)
            {
                yield return null;
                afterFrame();
            }
            _stop = 1;
            beside.Join();
            City.StepsAlone = true;
        }

        private int _stop;

        /// <summary>What a frame and a step of the simulation cost while the key is down.</summary>
        private IEnumerator Cost()
        {
            yield return Pick(Road, NetTool.Mode.Straight, None);
            yield return Click(City.Land(20f, 90f));
            yield return Hold(KeyCode.LeftControl);
            yield return Point(City.Land(70f, 40f));
            AngleSteps steps = Mod.Holding;
            NetTool tool = City.Roads;
            const int times = 1000;
            double alone = Time1000(delegate { tool.SimulationStep(); }), with = Time1000(delegate { steps.Before(); tool.SimulationStep(); steps.After(); });
            GC.Collect();
            long before = GC.GetTotalMemory(false);
            for (int i = 0; i < times; i++) { steps.Before(); steps.After(); }
            long bytes = (GC.GetTotalMemory(false) - before) / times;
            Note("A step of the simulation takes " + alone.ToString("0.0") + " microseconds without the key and " + with.ToString("0.0") + " with it, and " + bytes + " bytes.");
            Check(with < alone * 2 + 200 && bytes < 16, "holding an angle costs next to nothing: " + (with - alone) + " microseconds and " + bytes + " bytes");
            double frame = Time1000(delegate { steps.Tick(true, 5); steps.LateTick(); });
            GC.Collect();
            before = GC.GetTotalMemory(false);
            for (int i = 0; i < times; i++) { steps.Tick(true, 5); steps.LateTick(); }
            bytes = (GC.GetTotalMemory(false) - before) / times;
            Note("In a frame it takes " + frame.ToString("0.0") + " microseconds and " + bytes + " bytes.");
            Check(frame < 60, "it costs next to nothing in a frame: " + frame + " microseconds");
            yield return Hold();
            yield return Drop();
        }

        private static double Time1000(Action what)
        {
            for (int i = 0; i < 50; i++) what();
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 1000; i++) what();
            return clock.Elapsed.TotalMilliseconds;
        }
    }
}
