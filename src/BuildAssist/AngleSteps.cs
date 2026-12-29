using System;
using ColossalFramework;
using ColossalFramework.Globalization;
using UnityEngine;

namespace CS1BuildAssist
{
    /// <summary>
    /// Holds what is being built to whole steps of an angle while a key is down.
    ///
    /// In every step of the simulation the game's road tool looks along a line through the mouse for a place on the map. Just before that,
    /// the right end for the road is found here, and the tool gets a line straight down on it instead. All the rest is still the game's work.
    ///
    /// That is not enough on its own. Along a straight road the tool only stops at every eighth metre, and now and then it looks at the mouse
    /// after all, because the interface runs beside the simulation and writes that line too. So the right end is put in place when the step
    /// is over, before a click can use it, and in every frame the interface gets the end, the price and the errors that belong together.
    /// </summary>
    public class AngleSteps
    {
        /// <summary>In metres. Closer to the start there is no direction to speak of.</summary>
        private const float Shortest = 1f;
        /// <summary>In degrees. Places are kept in small fractions of a metre, so no angle is ever exact.</summary>
        private const float Loose = 0.03f;
        /// <summary>In metres above the place. High enough to be above the ground, and too low to hit a bridge over it.</summary>
        private const float Above = 6f;
        /// <summary>In metres. A line straight down between two squares of the ground could miss both.</summary>
        private const float Aside = 0.0007f;
        /// <summary>In metres. How far along a road the end may always move away from the mouse to be on a whole angle.</summary>
        private const float Reach = 40f;

        private struct Plan
        {
            /// <summary>False when the road should end where the game puts it.</summary>
            public bool On;
            /// <summary>How many places had been clicked, and the last of them.</summary>
            public int Clicked;
            public Vector3 Start;
            public NetTool.ControlPoint End;
            /// <summary>The direction the steps count from. Zero when the end is held by something else.</summary>
            public Vector3 Basis;
            public ToolBase.ToolErrors Errors;
            public int Cost, Rate;
        }

        private readonly NetTool _tool;
        private readonly Func<NetTool, NetTool.ControlPoint[]> _points, _shownPoints;
        private readonly Func<NetTool, int> _count, _shownCount;
        private readonly Func<NetTool, Ray> _ray;
        private readonly Func<NetTool, float> _rayLength;
        private readonly Func<NetTool, bool> _rayValid, _moves;
        private readonly Func<NetInfo, float> _elevation;
        private readonly ClosestRoad _closest;
        private readonly object _cache;
        private readonly Action<NetTool, Ray> _setRay;
        private readonly Action<NetTool, bool> _setMoves;
        private readonly Action<NetTool, ToolBase.ToolErrors> _setErrors, _setShownErrors;
        private readonly Action<NetTool, int> _setCost, _setRate;
        private readonly Action<bool, string, Vector3> _showText;

        // Used by both threads. The rest belongs to one of them.
        private readonly object _gate = new object();
        private volatile bool _on;
        private volatile int _step;
        private volatile Exception _failure;
        private bool _hasMouse;
        private Ray _mouse, _down;
        private Plan _plan;

        private NetTool.Snapping _was;
        private Vector3 _basis;
        private bool _quiet;

        public AngleSteps()
        {
            _tool = ToolsModifierControl.GetTool<NetTool>();
            if (_tool == null) throw new InvalidOperationException("The game's road tool was not found.");
            _points = Fields.Reader<NetTool, NetTool.ControlPoint[]>("m_controlPoints");
            _count = Fields.Reader<NetTool, int>("m_controlPointCount");
            _shownPoints = Fields.Reader<NetTool, NetTool.ControlPoint[]>("m_cachedControlPoints");
            _shownCount = Fields.Reader<NetTool, int>("m_cachedControlPointCount");
            _ray = Fields.Reader<NetTool, Ray>("m_mouseRay");
            _setRay = Fields.Writer<NetTool, Ray>("m_mouseRay");
            _rayLength = Fields.Reader<NetTool, float>("m_mouseRayLength");
            _rayValid = Fields.Reader<NetTool, bool>("m_mouseRayValid");
            _moves = Fields.Reader<NetTool, bool>("m_lengthChanging");
            _setMoves = Fields.Writer<NetTool, bool>("m_lengthChanging");
            _cache = Fields.Reader<NetTool, object>("m_cacheLock")(_tool);
            _setErrors = Fields.Writer<NetTool, ToolBase.ToolErrors>("m_buildErrors");
            _setShownErrors = Fields.Writer<NetTool, ToolBase.ToolErrors>("m_cachedErrors");
            _setCost = Fields.Writer<NetTool, int>("m_constructionCost");
            _setRate = Fields.Writer<NetTool, int>("m_productionRate");
            _closest = Fields.Method<ClosestRoad>(_tool, typeof(NetTool), "GetClosestDirection");
            _elevation = Fields.Method<Func<NetInfo, float>>(_tool, typeof(NetTool), "GetElevation");
            _showText = Fields.Method<Action<bool, string, Vector3>>(_tool, typeof(ToolBase), "ShowToolInfo");
        }

        /// <summary>True while the key is down and there is something to turn. The game's own snapping is out of the way until it is let go.</summary>
        public bool On { get { return _on; } }

        /// <summary>The direction the steps count from, or zero while what is shown is not on one of them.</summary>
        public Vector3 Basis { get { return _on ? _basis : Vector3.zero; } }

        // The interface

        /// <summary>Called every frame, after the game's tool has shown its price.</summary>
        /// <param name="step">In degrees.</param>
        public void Tick(bool wanted, int step)
        {
            Exception failure = _failure;
            if (failure != null) { _failure = null; throw new InvalidOperationException("In the simulation.", failure); }
            _step = step;
            if (!wanted || step <= 0 || ToolsModifierControl.toolController.CurrentTool != _tool || _tool.m_prefab == null || !Turns(_tool.m_mode, _shownCount(_tool))) { Release(); return; }
            if (!_on)
            {
                _was = NetTool.Snapping.None;
                lock (_gate) { _hasMouse = false; _plan = new Plan(); }
            }
            // Also when the player ticks something while the key is down.
            _was |= _tool.m_snap;
            _tool.m_snap &= NetTool.Snapping.Length;
            _on = true;
            Show();
        }

        /// <summary>Gives the game its own snapping back.</summary>
        public void Release()
        {
            if (!_on) return;
            _on = false;
            _tool.m_snap = _was;
        }

        /// <summary>Called every frame, after the game's tool has looked at the mouse.</summary>
        public void LateTick()
        {
            if (!_on) return;
            Ray mouse = _ray(_tool);
            lock (_gate)
            {
                _mouse = mouse;
                _hasMouse = true;
                if (_plan.On) _setRay(_tool, _down);
            }
        }

        /// <summary>Everything that is drawn and written in this frame, and whether a click may build, comes from the same end of the road.</summary>
        private void Show()
        {
            Plan plan;
            lock (_gate) plan = _plan;
            NetTool.ControlPoint[] points = _shownPoints(_tool);
            _basis = Vector3.zero;
            // Just after a click the two can be a step apart.
            if (!plan.On || plan.Clicked != _shownCount(_tool) || plan.Start != points[plan.Clicked - 1].m_position) return;
            _basis = plan.Basis;
            points[plan.Clicked] = plan.End;
            _setShownErrors(_tool, plan.Errors);
            // The game reads these again when it writes its text.
            lock (_cache)
            {
                _setErrors(_tool, plan.Errors);
                _setCost(_tool, plan.Cost);
                _setRate(_tool, plan.Rate);
            }
            if (ToolsModifierControl.toolController.IsInsideUI || !Cursor.visible) return;
            string price = null, more = plan.Cost == 0 ? null : _tool.m_prefab.m_netAI.GetConstructionInfo(plan.Rate);
            if (plan.Cost != 0) price = StringUtils.SafeFormat(Locale.Get("TOOL_CONSTRUCTION_COST"), plan.Cost / 100) + (more == null ? "" : "\n" + more);
            _showText(true, price, plan.End.m_position);
        }

        // The simulation

        /// <summary>Just before the tool looks for its place.</summary>
        public void Before()
        {
            if (!_on || _failure != null) return;
            try
            {
                Ray mouse, down;
                Plan last, plan;
                lock (_gate) { if (!_hasMouse) return; mouse = _mouse; last = _plan; }
                Vector3 found;
                plan = Make(mouse, out down, out found);
                bool still = plan.On && last.On && plan.Clicked == last.Clicked && plan.Start == last.Start && (plan.End.m_position - last.End.m_position).sqrMagnitude < 1f;
                // The game plays a sound while the end of the road moves. It must not hear the small step between its own place and the right one.
                if (still) _points(_tool)[plan.Clicked].m_position = found;
                _quiet = still && !_moves(_tool);
                lock (_gate)
                {
                    _plan = plan;
                    _down = down;
                    _setRay(_tool, down);
                }
            }
            catch (Exception e) { Fail(e); }
        }

        /// <summary>After the step, and before a click can use what it found.</summary>
        public void After()
        {
            if (!_on || _failure != null) return;
            try
            {
                Plan plan;
                lock (_gate) plan = _plan;
                if (!plan.On || plan.Clicked != _count(_tool)) return;
                _points(_tool)[plan.Clicked] = plan.End;
                if (_quiet) _setMoves(_tool, false);
            }
            catch (Exception e) { Fail(e); }
        }

        private void Fail(Exception e)
        {
            // The interface turns this part off, and puts the reason in the log.
            _failure = e;
            lock (_gate) _plan.On = false;
        }

        private static bool Turns(NetTool.Mode mode, int clicked) { return (clicked == 1 && mode != NetTool.Mode.Upgrade) || (clicked == 2 && mode == NetTool.Mode.Curved); }

        /// <summary>Finds the right end for the road.</summary>
        /// <param name="down">Where the tool should look. That is at the mouse as always when there is nothing to hold.</param>
        /// <param name="found">The place the tool will find there.</param>
        private Plan Make(Ray mouse, out Ray down, out Vector3 found)
        {
            Plan none = new Plan(), plan = none;
            down = mouse;
            found = Vector3.zero;
            NetInfo net = _tool.m_prefab;
            NetTool.Mode mode = _tool.m_mode;
            int clicked = _count(_tool), step = _step;
            if (ReferenceEquals(net, null) || step <= 0 || !_rayValid(_tool) || !Turns(mode, clicked)) return none;
            NetTool.ControlPoint[] points = _points(_tool);
            NetTool.ControlPoint end;
            Vector3 start = points[clicked - 1].m_position;
            // The corner of a curve is not a road, so it meets nothing.
            bool corner = clicked == 1 && mode != NetTool.Mode.Straight;
            float elevation = _elevation(net);
            if (!Look(mouse, net, elevation, corner, out end)) return none;
            // To end at a corner of another road or at the edge of the map, it has to go there at whatever angle that takes.
            if (end.m_node != 0 || end.m_outside) return none;
            // Along a road the game moves in steps. The mouse is where the line of sight crosses the level of the road.
            ushort road = end.m_segment, pointed = road;
            Vector3 at = road == 0 ? end.m_position : AtLevel(mouse, end.m_position.y), to = at - start;
            to.y = 0f;
            float length = to.magnitude;
            if (length < Shortest) return none;

            Vector3 basis = CountFrom(points, clicked, to / length);
            float angle = Geometry.Turn(basis.x, basis.z, to.x, to.z), nearest = Geometry.Nearest(angle, step);
            Vector3 direction = Overlay.Turned(basis, nearest).normalized;
            Ray look = mouse;
            if (road == 0)
            {
                at = start + direction * Vector3.Dot(to, direction);
                at.y = NetSegment.SampleTerrainHeight(net, at, false, elevation);
                look = Down(at, direction);
                if (!Look(look, net, elevation, corner, out end)) return none;
                road = end.m_segment;
            }
            plan.On = true;
            plan.Clicked = clicked;
            plan.Start = start;
            if (road != 0)
            {
                // The nearest whole angle can lead past the road. Then the one on the other side of the mouse may still meet it.
                Vector3 crossing;
                float reach = Mathf.Max(Reach, length * Mathf.Tan(step * Mathf.Deg2Rad));
                bool meets = Meets(road, start, direction, start + to, reach, out crossing);
                if (!meets)
                {
                    direction = Overlay.Turned(basis, angle < nearest ? nearest - step : nearest + step).normalized;
                    meets = Meets(road, start, direction, start + to, reach, out crossing);
                }
                if (meets)
                {
                    look = Down(crossing, direction);
                    if (!Look(look, net, elevation, corner, out end)) return none;
                    found = end.m_position;
                    if (end.m_segment != 0 && Crossing(end.m_segment, crossing, direction, start, out at))
                    {
                        end.m_position = at;
                        plan.Basis = basis;
                    }
                }
                // Without a whole angle the road is met where the player points at it.
                else if (pointed != 0) return none;
                else found = end.m_position;
            }
            else
            {
                if (end.m_node == 0 && !end.m_outside)
                {
                    plan.Basis = basis;
                    // As the game does it.
                    float cell = net.m_netAI.GetLengthSnap();
                    if ((_tool.m_snap & NetTool.Snapping.Length) != 0 && mode != NetTool.Mode.Freeform && cell != 0f)
                    {
                        float y = end.m_position.y;
                        end.m_position = start + direction * (Mathf.Max(1, Mathf.RoundToInt(Vector3.Dot(to, direction) / cell)) * cell);
                        end.m_position.y = net.m_useFixedHeight ? y : NetSegment.SampleTerrainHeight(net, end.m_position, false, elevation);
                    }
                }
                found = end.m_position;
            }
            end.m_direction = end.m_position - start;
            end.m_direction.y = 0f;
            end.m_direction.Normalize();
            plan.End = end;
            if (!corner) Test(net, points, ref plan);
            down = look;
            return plan;
        }

        /// <summary>What the game's tool finds when it looks along a line.</summary>
        private bool Look(Ray ray, NetInfo net, float elevation, bool corner, out NetTool.ControlPoint found)
        {
            return NetTool.MakeControlPoint(ray, _rayLength(_tool), net, false, corner ? NetNode.Flags.All : NetNode.Flags.ForbidLaneConnection, corner ? NetSegment.Flags.All : NetSegment.Flags.Untouchable,
                net.m_snapBuildingNodes ? Building.Flags.Untouchable : Building.Flags.All, elevation, Underground, out found);
        }

        /// <summary>The game looks for tunnels only while the map shows them.</summary>
        public static bool Underground
        {
            get
            {
                InfoManager.InfoMode mode = InfoManager.instance.CurrentMode;
                return mode == InfoManager.InfoMode.Transport || mode == InfoManager.InfoMode.Traffic || mode == InfoManager.InfoMode.TrafficRoutes || mode == InfoManager.InfoMode.Tours
                    || (mode == InfoManager.InfoMode.Underground && InfoManager.instance.CurrentSubMode == InfoManager.SubInfoMode.Default);
            }
        }

        private static Ray Down(Vector3 at, Vector3 direction)
        {
            at.y = Mathf.Max(at.y, TerrainManager.instance.SampleRawHeightSmooth(at)) + Above;
            return new Ray(at + new Vector3(direction.z, 0f, -direction.x) * Aside, Vector3.down);
        }

        /// <summary>Where a line of sight crosses a height.</summary>
        public static Vector3 AtLevel(Ray ray, float y)
        {
            float down = ray.direction.y;
            return Mathf.Abs(down) < 0.001f ? ray.origin : ray.origin + ray.direction * ((y - ray.origin.y) / down);
        }

        /// <summary>The first leg of a curve, the nearest road at the start, the building the start belongs to, or north.</summary>
        private Vector3 CountFrom(NetTool.ControlPoint[] points, int clicked, Vector3 toward)
        {
            Vector3 road;
            if (clicked == 2) return points[1].m_direction;
            if (_closest(points[0], toward, out road)) return road;
            ushort building = points[0].m_node == 0 ? (ushort)0 : NetNode.FindOwnerBuilding(points[0].m_node, 64f);
            if (building == 0) return Vector3.forward;
            float angle = BuildingManager.instance.m_buildings.m_buffer[building].m_angle;
            return new Vector3(Mathf.Sin(angle), 0f, -Mathf.Cos(angle));
        }

        /// <summary>Where a line from the start meets a road, in this piece of it or in the next ones.</summary>
        /// <param name="mouse">The place nearest to it is chosen.</param>
        private static bool Meets(ushort road, Vector3 start, Vector3 direction, Vector3 mouse, float reach, out Vector3 at)
        {
            NetSegment[] roads = NetManager.instance.m_segments.m_buffer;
            Vector3 near = start + direction * Vector3.Dot(mouse - start, direction), found;
            float best = reach * reach;
            bool any = false;
            at = near;
            for (int i = 0; i < 3; i++)
            {
                ushort piece = i == 0 ? road : Next(i == 1 ? roads[road].m_startNode : roads[road].m_endNode, road);
                if (piece == 0 || !Crossing(piece, near, direction, start, out found)) continue;
                float x = found.x - mouse.x, z = found.z - mouse.z, far = x * x + z * z;
                if (far >= best) continue;
                best = far;
                at = found;
                any = true;
            }
            return any;
        }

        /// <summary>The next piece of a road that just goes on. 0 where it ends or meets others.</summary>
        private static ushort Next(ushort node, ushort road)
        {
            ushort next = 0;
            for (int i = 0; i < 8; i++)
            {
                ushort other = NetManager.instance.m_nodes.m_buffer[node].GetSegment(i);
                if (other == 0 || other == road) continue;
                if (next != 0) return 0;
                next = other;
            }
            return next;
        }

        /// <summary>Where a line meets the middle of one piece of a road.</summary>
        /// <param name="near">A place on the line. The closest one to it is chosen.</param>
        private static bool Crossing(ushort piece, Vector3 near, Vector3 direction, Vector3 start, out Vector3 at)
        {
            // When a road is met twice, the game can miss the closest one in one of the two directions.
            NetSegment[] roads = NetManager.instance.m_segments.m_buffer;
            Vector3 other = roads[piece].GetClosestPosition(near, -direction);
            at = roads[piece].GetClosestPosition(near, direction);
            bool good = Along(start, at, direction);
            if (!Along(start, other, direction) || (good && (at - near).sqrMagnitude <= (other - near).sqrMagnitude)) return good;
            at = other;
            return true;
        }

        private static bool Along(Vector3 start, Vector3 end, Vector3 direction)
        {
            float x = end.x - start.x, z = end.z - start.z;
            return x * x + z * z >= Shortest * Shortest && Geometry.Angle(x, z, direction.x, direction.z) <= Loose;
        }

        /// <summary>Price and errors, found as the tool itself finds them.</summary>
        private static void Test(NetInfo net, NetTool.ControlPoint[] points, ref Plan plan)
        {
            NetTool.ControlPoint middle = plan.Clicked == 1 ? plan.End : points[1];
            if (plan.Clicked == 1)
            {
                middle.m_node = middle.m_segment = 0;
                middle.m_position = (points[0].m_position + plan.End.m_position) * 0.5f;
            }
            bool pays = (ToolManager.instance.m_properties.m_mode & ItemClass.Availability.Game) != 0;
            ushort node, segment;
            int cost;
            plan.Errors = NetTool.CreateNode(net, points[0], middle, plan.End, NetTool.m_nodePositionsSimulation, 1000, true, false, true, pays, false, false, 0, out node, out segment, out cost, out plan.Rate);
            if (plan.Clicked == 2)
            {
                for (int i = 0; i < 2; i++) if (points[i].m_segment != 0) plan.Errors |= net.m_netAI.CanUpgradeFrom(points[i].m_segment);
                if (plan.End.m_segment != 0) plan.Errors |= net.m_netAI.CanUpgradeFrom(plan.End.m_segment);
            }
            plan.Cost = pays ? cost : 0;
        }
    }
}
