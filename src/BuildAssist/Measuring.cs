using System;
using ColossalFramework.UI;
using UnityEngine;

namespace CS1BuildAssist
{
    /// <summary>
    /// Shows the length, slope, angles and height of what the player draws with the game's road tool. It only reads what the tool has
    /// already found, so it changes nothing in the city.
    /// </summary>
    public class Measuring
    {
        /// <summary>While the game has one of these, it does not know where the mouse is on the map.</summary>
        private const ToolBase.ToolErrors Lost = ToolBase.ToolErrors.RaycastFailed | ToolBase.ToolErrors.Pending;
        /// <summary>In metres. Anything shorter is only a click that has not moved yet.</summary>
        private const float Shortest = 0.9f;

        private readonly NetTool _tool;
        private readonly Func<NetTool, NetTool.ControlPoint[]> _points;
        private readonly Func<NetTool, int> _count;
        private readonly Func<NetTool, ToolBase.ToolErrors> _errors;
        private readonly Readouts _numbers;
        private readonly Corners _corners;
        /// <summary>The game's own number, while it is hidden.</summary>
        private UILabel _hidden;
        private bool _error;

        public Measuring(Readouts numbers)
        {
            _numbers = numbers;
            _tool = ToolsModifierControl.GetTool<NetTool>();
            if (_tool == null) throw new InvalidOperationException("The game's road tool was not found.");
            // The copies for the interface. The simulation has its own, and changes them at any time.
            _points = Fields.Reader<NetTool, NetTool.ControlPoint[]>("m_cachedControlPoints");
            _count = Fields.Reader<NetTool, int>("m_cachedControlPointCount");
            _errors = Fields.Reader<NetTool, ToolBase.ToolErrors>("m_cachedErrors");
            _corners = new Corners(numbers, _tool);
        }

        /// <summary>Called every frame, after the game's tool. False when there is nothing to measure.</summary>
        /// <param name="basis">Where the angle is counted from while the player holds it to whole steps. Otherwise zero.</param>
        public bool Tick(Settings s, bool more, Vector3 basis)
        {
            _corners.Clear();
            ToolController tools = ToolsModifierControl.toolController;
            bool used = tools.CurrentTool == _tool && _tool.isActiveAndEnabled;
            GameAngle(!used || !s.Angles);
            ToolBase.ToolErrors errors = _errors(_tool);
            NetTool.Mode mode = _tool.m_mode;
            Camera camera = Camera.main;
            if (!used || _tool.m_prefab == null || mode == NetTool.Mode.Upgrade || tools.IsInsideUI || !Cursor.visible || (errors & Lost) != 0 || camera == null) return false;

            _corners.Begin(camera.transform.position);
            _error = errors != ToolBase.ToolErrors.None;
            NetTool.ControlPoint[] points = _points(_tool);
            int count = _count(_tool);
            NetTool.ControlPoint start = points[0], end = points[count];
            // The first leg of a curve is only a guide. The curve itself comes with the last point.
            bool curve = count == 2, guide = count == 1 && mode != NetTool.Mode.Straight;

            _numbers.Begin(camera, s.TextSize, s.Feet);
            float length = count == 0 ? 0f : Flat(end.m_position - start.m_position).magnitude;
            if (length >= Shortest)
            {
                // The game's own directions, or a road at a right angle could end up on the other side than the game's arc.
                Vector3 first = points[1].m_direction, last = end.m_direction;
                if (curve) length = Curve(start.m_position, first, end.m_position, last);
                _numbers.Head(length, s.Squares);
                if (curve) Bend(start.m_position, points[1].m_position, end.m_position, first, last, s.Angles, mode == NetTool.Mode.Curved, basis != Vector3.zero);
                float rise = end.m_position.y - start.m_position.y;
                if (!guide) _numbers.Line(Text.Slope, Unit.Slope, Geometry.Slope(length, rise), true);
                if (!guide && more) _numbers.Line(Text.Rise, Unit.Rise, rise, true);
                if (!curve && more) _numbers.Line(Text.Direction, Unit.Compass, Geometry.Compass(first.x, first.z), true);
                if (s.Angles)
                {
                    bool drawn = !_error && count == 1 && (_tool.m_snap & NetTool.Snapping.Angle) != 0;
                    _corners.AtRoad(start, first, curve ? Vector3.zero : basis, drawn, more);
                    if (!guide) _corners.AtRoad(end, -last, Vector3.zero, false, more);
                }
            }
            _numbers.Line(Text.Height, Unit.Height, end.m_elevation, false);
            if (more) _numbers.Line(Text.AboveSea, Unit.Height, AboveSea(end.m_position), true);
            _numbers.Card(end.m_position, ToolBase.cursorInfoLabel);
            _numbers.End();
            return true;
        }

        public void Draw(RenderManager.CameraInfo camera) { _corners.Draw(camera, Overlay.ToolColor(_error)); }

        /// <summary>Shows nothing until the next tick, and gives the game its own number back.</summary>
        public void Stop() { _corners.Clear(); GameAngle(true); }

        /// <summary>The game writes the first angle itself, without decimals. The arc stays, but two numbers on top of each other cannot be read.</summary>
        private void GameAngle(bool shown)
        {
            if (shown)
            {
                if (_hidden != null) _hidden.opacity = 1f;
                _hidden = null;
                return;
            }
            // The game makes this text when somebody asks for it, so nobody does before the road tool is in use.
            if (_hidden == null) _hidden = ToolBase.extraInfoLabel;
            if (_hidden != null && _hidden.opacity != 0f) _hidden.opacity = 0f;
        }

        /// <summary>The length of the curve the game will build, along the ground.</summary>
        private static float Curve(Vector3 a, Vector3 first, Vector3 d, Vector3 last)
        {
            Vector3 b, c;
            NetSegment.CalculateMiddlePoints(a, first, d, -last, true, true, out b, out c);
            return Geometry.CurveLength(a.x, a.z, b.x, b.z, c.x, c.z, d.x, d.z);
        }

        /// <param name="picked">True when the player has picked the corner, and not only the ends.</param>
        private void Bend(Vector3 start, Vector3 middle, Vector3 end, Vector3 first, Vector3 last, bool angles, bool picked, bool held)
        {
            float turn = Geometry.Angle(first.x, first.z, last.x, last.z), a = Flat(middle - start).magnitude, b = Flat(end - middle).magnitude, shortest = Mathf.Min(a, b);
            if (turn > 1f && turn < 179f) _numbers.Line(Text.Radius, Unit.Length, Geometry.Radius(a, b, turn), true);
            if (!picked) return;
            if (angles && shortest > Shortest) _corners.Add(middle, -first, last, Mathf.Min(Corners.Size, shortest * 0.6f), held, false);
            _numbers.Leg(start, middle, a);
            _numbers.Leg(middle, end, b);
        }

        /// <summary>The height of a place, in metres above the sea.</summary>
        public static float AboveSea(Vector3 place) { return place.y - TerrainManager.instance.WaterSimulation.m_currentSeaLevel; }

        public static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
