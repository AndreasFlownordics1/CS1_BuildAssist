using System;
using System.Collections.Generic;
using ColossalFramework.Math;
using ColossalFramework.UI;
using UnityEngine;

namespace CS1BuildAssist
{
    /// <summary>
    /// Measures between places the player clicks on the map: how long the line through them is, how much it climbs, and its angles. It only
    /// reads the map, so it changes nothing in the city. The tool the player used before comes back when the ruler is put away.
    /// </summary>
    public class Ruler
    {
        public const string KeysName = "CS1_BuildAssist_Keys";
        /// <summary>In metres. Two clicks closer than this are one.</summary>
        private const float Shortest = 0.9f;
        /// <summary>In metres. A road this far behind the ground can still be pointed at, as with the game's own road tool.</summary>
        private const float Behind = 100f;
        // In units on the screen, so the ruler feels and looks the same from any distance.
        private const float NearNode = 14, NearRoad = 10, LineWidth = 2, DotSize = 9, CatchSize = 22, RoomForAngle = 40;

        private readonly ToolController _tools;
        private readonly RulerTool _tool;
        private readonly UIComponent _bar, _keys;
        private readonly Readouts _numbers;
        private readonly Corners _corners;
        private readonly List<NetTool.ControlPoint> _points = new List<NetTool.ControlPoint>();
        private ToolBase _before;
        /// <summary>What the player was painting on districts. That tool forgets it when it is put away, and then its clicks do nothing.</summary>
        private DistrictPolicies.Policies _painting;
        /// <summary>The place under the mouse.</summary>
        private NetTool.ControlPoint _end;
        /// <summary>The direction the whole steps are counted from, while the player holds the angle. Otherwise zero.</summary>
        private Vector3 _basis;
        private bool _hasEnd;
        private int _step, _count;

        /// <param name="safely">Runs what a click starts, so that an error never reaches the game.</param>
        public Ruler(Readouts numbers, Action<Action> safely)
        {
            _tools = ToolsModifierControl.toolController;
            _bar = UIView.Find("TSBar");
            if (_bar == null) throw new InvalidOperationException("The game's toolbar was not found.");
            _numbers = numbers;
            _corners = new Corners(numbers, ToolsModifierControl.GetTool<NetTool>());
            _tool = _tools.gameObject.AddComponent<RulerTool>();
            _tool.Clicked = delegate(int button) { safely(delegate { Click(button); }); };
            // The game gives a key to the part of the interface that has the focus before its own shortcuts. This one is only there for Esc,
            // which would close the toolbar. The mouse cannot reach it, because it has no size.
            _keys = UIView.GetAView().AddUIComponent(typeof(UIPanel));
            _keys.name = KeysName;
            _keys.size = Vector2.zero;
            _keys.canFocus = true;
            _keys.isVisible = false;
            _keys.eventKeyDown += delegate(UIComponent c, UIKeyEventParameter e)
            {
                if (e.keycode != KeyCode.Escape || !On) return;
                e.Use();
                safely(Close);
            };
        }

        /// <summary>The game can put the ruler away at any time, and it can also bring it back after its bulldozer.</summary>
        public bool On { get { return _tool != null && _tools.CurrentTool == _tool; } }

        /// <summary>With the free camera there is no interface to show numbers in.</summary>
        public void Toggle() { if (On) Close(); else if (!(_tools.CurrentTool is CameraTool)) Open(); }

        private void Open()
        {
            _points.Clear();
            _hasEnd = false;
            _before = _tools.CurrentTool;
            DistrictTool districts = _before as DistrictTool;
            if (districts != null) _painting = districts.m_specialization;
            // What the game does when the player picks one of its own tools.
            WorldInfoPanel.HideAllWorldInfoPanels();
            GameAreaInfoPanel.Hide();
            // While a building is being moved there is a panel with a button to stop that, and it only works with the game's tool in use. The
            // game shows the panel again when its tool is back.
            UIComponent moving = UIView.Find("MovingPanel");
            if (moving != null) moving.Hide();
            Use(_tool);
        }

        /// <summary>Goes back to what the player was doing.</summary>
        public void Close()
        {
            _keys.isVisible = false;
            if (!On) return;
            Use(_before != null ? _before : ToolsModifierControl.GetTool<DefaultTool>());
            DistrictTool districts = _before as DistrictTool;
            if (districts != null) districts.m_specialization = _painting;
        }

        /// <summary>Takes the keys from nothing at all or from a button on the toolbar, but never from something the player is using.</summary>
        private void TakeKeys()
        {
            if (!_keys.isVisible) _keys.isVisible = true;
            UIComponent now = UIView.activeComponent;
            if (now == null || (now is UIButton && now.transform.IsChildOf(_bar.transform))) _keys.Focus();
        }

        /// <summary>The game turns off its information view with every change of tool. Here the player should keep it.</summary>
        private void Use(ToolBase tool)
        {
            InfoManager info = InfoManager.instance;
            InfoManager.InfoMode mode = info.NextMode;
            InfoManager.SubInfoMode sub = info.NextSubMode;
            _tools.CurrentTool = tool;
            info.SetCurrentMode(mode, sub);
        }

        public void Destroy()
        {
            Close();
            UnityEngine.Object.Destroy(_keys.gameObject);
            UnityEngine.Object.Destroy(_tool);
        }

        private void Click(int button)
        {
            if (button == 1)
            {
                // The last place, and with none left the ruler itself.
                if (_points.Count == 0) Close();
                else _points.RemoveAt(_points.Count - 1);
            }
            else if (button == 0 && Camera.main != null && Find(Camera.main, out _end) && Loose) _points.Add(_end);
        }

        /// <summary>True when the mouse is away from the last place, or there is none yet.</summary>
        private bool Loose { get { return _points.Count == 0 || Between(_points[_points.Count - 1], _end).magnitude >= Shortest; } }

        /// <summary>Called every frame. False while the ruler is not in use.</summary>
        /// <param name="step">What the angle is held to, in degrees. 0 for any angle.</param>
        public bool Tick(Settings s, bool more, int step)
        {
            Camera camera = Camera.main;
            if (!On || camera == null)
            {
                if (_keys.isVisible) _keys.isVisible = false;
                return false;
            }
            TakeKeys();
            _corners.Begin(camera.transform.position);
            _step = step;
            // The game hides the mouse while the player turns the camera. The line stays where it was, so it can be seen from all sides.
            if (Cursor.visible) _hasEnd = !_tools.IsInsideUI && Find(camera, out _end);
            _count = _points.Count + (_hasEnd && Loose ? 1 : 0);

            _numbers.Begin(camera, s.TextSize, s.Feet);
            if (s.Angles) ShowAngles(more);
            if (_count > 0) ShowLine(s);
            _numbers.End();
            return true;
        }

        /// <summary>The places that were clicked, and then the one under the mouse.</summary>
        private NetTool.ControlPoint At(int i) { return i < _points.Count ? _points[i] : _end; }

        private static Vector3 Between(NetTool.ControlPoint a, NetTool.ControlPoint b) { return Measuring.Flat(b.m_position - a.m_position); }

        private void ShowAngles(bool more)
        {
            if (_count < 2) return;
            bool held = _count > _points.Count && _basis != Vector3.zero;
            for (int i = 1; i < _count - 1; i++)
            {
                Vector3 corner = At(i).m_position, back = Between(At(i), At(i - 1)), on = Between(At(i), At(i + 1));
                if (_numbers.Between(corner, At(i - 1).m_position) < RoomForAngle || _numbers.Between(corner, At(i + 1).m_position) < RoomForAngle) continue;
                float shortest = Mathf.Min(back.magnitude, on.magnitude);
                _corners.Add(corner, back.normalized, on.normalized, Mathf.Min(Corners.Size, shortest * 0.6f), held && i == _count - 2, false);
            }
            _corners.AtRoad(At(0), Between(At(0), At(1)).normalized, held && _count == 2 ? _basis : Vector3.zero, false, more);
            _corners.AtRoad(At(_count - 1), Between(At(_count - 1), At(_count - 2)).normalized, Vector3.zero, false, more);
        }

        private void ShowLine(Settings s)
        {
            NetTool.ControlPoint first = At(0), last = At(_count - 1);
            float length = 0f, rise = last.m_position.y - first.m_position.y;
            for (int i = 1; i < _count; i++)
            {
                float leg = Between(At(i - 1), At(i)).magnitude;
                length += leg;
                // One leg has its length on the card.
                if (_count > 2) _numbers.Leg(At(i - 1).m_position, At(i).m_position, leg);
            }
            if (_count > 1)
            {
                Vector3 straight = Between(first, last);
                _numbers.Head(length, s.Squares);
                if (_count > 2) _numbers.Line(Text.StraightLine, Unit.Length, straight.magnitude, true);
                _numbers.Line(Text.Slope, Unit.Slope, Geometry.Slope(length, rise), true);
                _numbers.Line(Text.Rise, Unit.Rise, rise, true);
                if (_count == 2) _numbers.Line(Text.Direction, Unit.Compass, Geometry.Compass(straight.x, straight.z), true);
            }
            _numbers.Line(Text.AboveSea, Unit.Height, Measuring.AboveSea(last.m_position), true);
            if (_points.Count == 0) _numbers.Say(Text.ClickToMeasure);
            _numbers.Card(last.m_position, ToolBase.cursorInfoLabel);
        }

        // On the map

        public void Draw(RenderManager.CameraInfo camera)
        {
            if (!On || _count == 0) return;
            Color color = Overlay.ToolColor(false);
            for (int i = 1; i < _count; i++)
            {
                Vector3 a = At(i - 1).m_position, b = At(i).m_position;
                Overlay.Line(camera, color, a, b, Overlay.Metres(camera, (a + b) / 2f, LineWidth));
            }
            for (int i = 0; i < _count; i++) Overlay.Dot(camera, color, At(i).m_position, Overlay.Metres(camera, At(i).m_position, DotSize));
            // The player should see that the ruler holds on to a road.
            if (_count > _points.Count && (_end.m_node != 0 || _end.m_segment != 0)) Overlay.Arc(camera, color, _end.m_position, Vector3.forward, 360f, Overlay.Metres(camera, _end.m_position, CatchSize / 2f));
            _corners.Draw(camera, color);
        }

        /// <summary>The place under the mouse. The middle of a road and the places where roads meet or end hold on to it.</summary>
        private bool Find(Camera camera, out NetTool.ControlPoint found)
        {
            found = new NetTool.ControlPoint();
            _basis = Vector3.zero;
            Vector3 mouse = Input.mousePosition, ground, hit;
            Ray ray = camera.ScreenPointToRay(mouse);
            float reach = camera.farClipPlane;
            bool any = TerrainManager.instance.RayCast(new Segment3(ray.origin, ray.origin + ray.direction * reach), out ground);
            if (any)
            {
                reach = Mathf.Min(reach, Vector3.Distance(ray.origin, ground) + Behind);
                found.m_position = OnGround(ground);
            }
            ushort node, road;
            // The first place has nothing to hold an angle to.
            bool held = _step != 0 && _points.Count > 0;
            ItemClass.Layer layers = ItemClass.Layer.Default;
            if (AngleSteps.Underground) layers |= ItemClass.Layer.MetroTunnels;
            NetManager nets = NetManager.instance;
            if (nets.RayCast(null, new Segment3(ray.origin, ray.origin + ray.direction * reach), 0f, false, ItemClass.Service.None, ItemClass.Service.None, ItemClass.SubService.None, ItemClass.SubService.None,
                layers, layers, NetNode.Flags.Untouchable, NetSegment.Flags.Untouchable, out hit, out node, out road))
            {
                if (!held && node != 0 && Near(camera, mouse, nets.m_nodes.m_buffer[node].m_position, NearNode))
                {
                    found.m_position = nets.m_nodes.m_buffer[node].m_position;
                    found.m_node = node;
                    return true;
                }
                if (road != 0 && Carries(nets.m_segments.m_buffer[road].Info))
                {
                    // Where the line of sight meets the road depends on the height of the road there.
                    Vector3 at = hit;
                    for (int i = 0; i < 3; i++) at = AngleSteps.AtLevel(ray, nets.m_segments.m_buffer[road].GetClosestPosition(at).y);
                    Vector3 middle = nets.m_segments.m_buffer[road].GetClosestPosition(at);
                    if (!held && Near(camera, mouse, middle, NearRoad))
                    {
                        found.m_position = middle;
                        found.m_segment = road;
                        return true;
                    }
                    // The road can be high above the ground.
                    if (Upon(road, ref at)) { found.m_position = at; any = true; }
                }
                else road = 0;
            }
            if (any && held) Hold(ref found, road);
            return any;
        }

        /// <summary>Turns the end to the nearest whole step, and leaves it as far out as the mouse is.</summary>
        /// <param name="road">The one under the mouse, or 0.</param>
        private void Hold(ref NetTool.ControlPoint end, ushort road)
        {
            NetTool.ControlPoint start = _points[_points.Count - 1];
            Vector3 to = Between(start, end), basis;
            if (to.magnitude < Shortest) return;
            if (_points.Count > 1) basis = Between(_points[_points.Count - 2], start).normalized;
            else if (!_corners.Road(start, to.normalized, out basis)) basis = Vector3.forward;
            Vector3 along = Overlay.Turned(basis, Geometry.Nearest(Geometry.Turn(basis.x, basis.z, to.x, to.z), _step)).normalized, at = start.m_position + along * Vector3.Dot(to, along);
            _basis = basis;
            end.m_position = road != 0 && Upon(road, ref at) ? at : OnGround(at);
        }

        /// <summary>False for wires and walls. They have no surface to stand on.</summary>
        private static bool Carries(NetInfo net) { return net.m_hasPedestrianLanes || net.m_vehicleTypes != VehicleInfo.VehicleType.None; }

        /// <summary>Lifts a place to the surface of a road. False when it is beside the road.</summary>
        private static bool Upon(ushort road, ref Vector3 place)
        {
            NetSegment[] roads = NetManager.instance.m_segments.m_buffer;
            Vector3 middle = roads[road].GetClosestPosition(place);
            if (Measuring.Flat(place - middle).magnitude > roads[road].Info.m_halfWidth) return false;
            place.y = middle.y;
            return true;
        }

        private static Vector3 OnGround(Vector3 place)
        {
            place.y = TerrainManager.instance.SampleDetailHeightSmooth(place);
            return place;
        }

        private static bool Near(Camera camera, Vector3 mouse, Vector3 place, float units)
        {
            Vector3 p = camera.WorldToScreenPoint(place);
            return p.z > camera.nearClipPlane && new Vector2(p.x - mouse.x, p.y - mouse.y).magnitude <= units * UiKit.ScreenScale;
        }
    }
}
