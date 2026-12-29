using System.Collections.Generic;
using UnityEngine;

namespace CS1BuildAssist
{
    /// <summary>The game's own way to find the road at a place that points most in a direction.</summary>
    public delegate bool ClosestRoad(NetTool.ControlPoint point, Vector3 direction, out Vector3 road);

    /// <summary>The angles on the map: a thin arc between two directions, and the number just outside it.</summary>
    public class Corners
    {
        /// <summary>From the corner to the arc in metres, as for the game's own angles.</summary>
        public const float Size = 32f;
        /// <summary>From the arc to the middle of the number, for each metre to the camera. It looks the same from far away.</summary>
        private const float Outside = 0.018f;
        /// <summary>Two directions closer than this are the same.</summary>
        private const float Smallest = 1f;

        private struct Arc
        {
            public Vector3 At, From;
            public float Turn, Size;
        }

        private readonly Readouts _numbers;
        private readonly ClosestRoad _closest;
        private readonly List<Arc> _arcs = new List<Arc>();
        private Vector3 _eye;

        /// <param name="tool">Its own choice of road is used, so the number always belongs to the arc the game draws.</param>
        public Corners(Readouts numbers, NetTool tool)
        {
            _numbers = numbers;
            _closest = Fields.Method<ClosestRoad>(tool, typeof(NetTool), "GetClosestDirection");
        }

        public void Clear() { _arcs.Clear(); }

        public void Begin(Vector3 eye) { _arcs.Clear(); _eye = eye; }

        /// <param name="from">Flat, and 1 long, like the other direction. The game starts with the road that is already there.</param>
        /// <param name="held">True while the player holds the angle to whole steps.</param>
        /// <param name="drawn">True when the game draws this arc itself.</param>
        public void Add(Vector3 at, Vector3 from, Vector3 to, float size, bool held, bool drawn)
        {
            float angle = Geometry.Angle(from.x, from.z, to.x, to.z);
            if (angle < Smallest) return;
            // Straight on has no side of its own. The game picks one in this way, and its arc and this number must be on the same one.
            Arc a = new Arc();
            a.At = at;
            a.From = from;
            a.Turn = Vector3.Dot(new Vector3(from.z, 0f, -from.x), to) < 0f ? -angle : angle;
            a.Size = size;
            if (!drawn) _arcs.Add(a);
            _numbers.Mark(at + Overlay.Turned(from, a.Turn / 2f) * (size + Vector3.Distance(_eye, at) * Outside), Unit.Angle, angle, held);
        }

        /// <summary>The road at a place that points most in a direction. False when the place is not on a road.</summary>
        public bool Road(NetTool.ControlPoint point, Vector3 toward, out Vector3 road) { return _closest(point, toward, out road); }

        /// <summary>The angle to the nearest road where a line starts or ends, and to the one on its other side when asked for more.</summary>
        /// <param name="away">Along the line, away from the point.</param>
        /// <param name="basis">Where the player counts whole steps from, also when that is not a road. Otherwise zero.</param>
        public void AtRoad(NetTool.ControlPoint point, Vector3 away, Vector3 basis, bool drawn, bool more)
        {
            Vector3 road;
            bool held = basis != Vector3.zero, any = _closest(point, away, out road);
            if (held) road = basis;
            else if (!any) return;
            Add(point.m_position, road, away, Size, held, drawn);
            if (!any || !more) return;
            float near = Geometry.Turn(away.x, away.z, road.x, road.z), best = 180f;
            Vector3 other = Vector3.zero;
            if (point.m_node == 0) { other = -road; best = 0f; }
            else
            {
                for (int i = 0; i < 8; i++)
                {
                    ushort segment = NetManager.instance.m_nodes.m_buffer[point.m_node].GetSegment(i);
                    if (segment == 0) continue;
                    Vector3 d = NetManager.instance.m_segments.m_buffer[segment].GetDirection(point.m_node);
                    float turn = Geometry.Turn(away.x, away.z, d.x, d.z);
                    if (near > 0f == turn > 0f || Mathf.Abs(turn) >= best) continue;
                    best = Mathf.Abs(turn);
                    other = d;
                }
            }
            if (other != Vector3.zero) Add(point.m_position, other, away, Size, false, false);
        }

        public void Draw(RenderManager.CameraInfo camera, Color color)
        {
            for (int i = 0; i < _arcs.Count; i++) Overlay.Arc(camera, color, _arcs[i].At, _arcs[i].From, _arcs[i].Turn, _arcs[i].Size);
        }
    }
}
