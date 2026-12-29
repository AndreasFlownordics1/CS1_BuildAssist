using ColossalFramework.Math;
using UnityEngine;

namespace CS1BuildAssist
{
    /// <summary>
    /// Lets the mod draw on the map while one of the game's own tools is in use. The game can be told about something that draws, but not
    /// that it is gone again, so there is only ever one of these, and it does nothing while the mod is off.
    /// </summary>
    public class Overlay : IRenderableManager
    {
        // The height the game draws its own lines between, and what it uses for a line that is not cut off at the ends.
        private const float Lowest = -1f, Highest = 1280f, Uncut = -100000f;

        private static bool _made;

        public static void Make()
        {
            if (_made) return;
            _made = true;
            RenderManager.RegisterRenderableManager(new Overlay());
        }

        /// <summary>The first the game does when it draws, after its tools have had their turn.</summary>
        public void BeginRendering(RenderManager.CameraInfo camera)
        {
            Controller c = Controller.Current;
            if (c != null) c.BeforeRendering();
        }

        public void EndRendering(RenderManager.CameraInfo camera)
        {
            Controller c = Controller.Current;
            if (c != null) c.AfterRendering();
        }

        public void EndOverlay(RenderManager.CameraInfo camera)
        {
            Controller c = Controller.Current;
            if (c != null) c.Draw(camera);
        }

        // The color of the game's own tools. It is another one while the map shows water, traffic and so on.

        public static Color ToolColor(bool error)
        {
            ToolController t = ToolsModifierControl.toolController;
            bool map = InfoManager.instance.CurrentMode != InfoManager.InfoMode.None;
            return error ? (map ? t.m_errorColorInfo : t.m_errorColor) : map ? t.m_validColorInfo : t.m_validColor;
        }

        /// <summary>A part of a circle in the same thin line as the game's own angles.</summary>
        /// <param name="turn">Degrees clockwise from the first direction.</param>
        public static void Arc(RenderManager.CameraInfo camera, Color color, Vector3 center, Vector3 from, float turn, float radius)
        {
            // One curve is close enough to a circle for a quarter of it.
            int pieces = Mathf.CeilToInt(Mathf.Abs(turn) / 90.01f);
            float each = turn / pieces, pull = 4f / 3f * Mathf.Tan(Mathf.Abs(each) * Mathf.Deg2Rad / 4f) * radius, side = turn < 0f ? -90f : 90f;
            for (int i = 0; i < pieces; i++)
            {
                Vector3 to = Turned(from, each);
                Bezier3 b = new Bezier3();
                b.a = center + from * radius;
                b.d = center + to * radius;
                b.b = b.a + Turned(from, side) * pull;
                b.c = b.d - Turned(to, side) * pull;
                ToolManager.instance.m_drawCallData.m_overlayCalls++;
                RenderManager.instance.OverlayEffect.DrawBezier(camera, color, b, 0f, Uncut, Uncut, Lowest, Highest, false, true);
                from = to;
            }
        }

        /// <param name="width">In metres. 0 is a thin line at any distance.</param>
        public static void Line(RenderManager.CameraInfo camera, Color color, Vector3 a, Vector3 b, float width)
        {
            ToolManager.instance.m_drawCallData.m_overlayCalls++;
            RenderManager.instance.OverlayEffect.DrawSegment(camera, color, new Segment3(a, b), width, 0f, Lowest, Highest, false, true);
        }

        /// <summary>How wide something has to be on the map to look this wide on the screen, in units.</summary>
        public static float Metres(RenderManager.CameraInfo camera, Vector3 at, float units)
        {
            Camera c = camera.m_camera;
            return units * UiKit.ScreenScale * Vector3.Distance(camera.m_position, at) * 2f * Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad) / c.pixelHeight;
        }

        /// <param name="width">In metres.</param>
        public static void Dot(RenderManager.CameraInfo camera, Color color, Vector3 center, float width)
        {
            ToolManager.instance.m_drawCallData.m_overlayCalls++;
            RenderManager.instance.OverlayEffect.DrawCircle(camera, color, center, width, Lowest, Highest, false, true);
        }

        /// <summary>A flat direction turned clockwise.</summary>
        public static Vector3 Turned(Vector3 v, float degrees)
        {
            v.y = 0f;
            Geometry.Rotate(ref v.x, ref v.z, degrees);
            return v;
        }

        // The rest of what the game asks of everything that draws.

        public string GetName() { return "CS1_BuildAssist"; }
        public DrawCallData GetDrawCallData() { return new DrawCallData(); }
        public void BeginOverlay(RenderManager.CameraInfo camera) { }
        public void UndergroundOverlay(RenderManager.CameraInfo camera) { }
        public void CheckReferences() { }
        public void InitRenderData() { }
        public bool CalculateGroupData(int groupX, int groupZ, int layer, ref int vertexCount, ref int triangleCount, ref int objectCount, ref RenderGroup.VertexArrays vertexArrays) { return false; }
        public void PopulateGroupData(int groupX, int groupZ, int layer, ref int vertexIndex, ref int triangleIndex, Vector3 groupPosition, RenderGroup.MeshData data, ref Vector3 min, ref Vector3 max, ref float maxRenderDistance, ref float maxInstanceDistance, ref bool requireSurfaceMaps) { }
    }
}
