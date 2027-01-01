using System;
using System.Collections;
using ColossalFramework.UI;
using CS1BuildAssist;
using UnityEngine;
using Input = CS1BuildAssist.Input;

namespace Bench
{
    /// <summary>Draws roads with the game's own tool, and compares the numbers on the map with what is really there.</summary>
    public class MeasureTest : MapTest
    {
        private const NetTool.Snapping All4 = NetTool.Snapping.Angle | NetTool.Snapping.Length | NetTool.Snapping.Grid | NetTool.Snapping.HelperLine;

        protected override IEnumerator Play()
        {
            MakeRoad();
            City.Raise(Road);
            yield return StartMod();
            Check(Numbers != null && !Numbers.isVisible, "there are no numbers before anything is built");
            yield return Straight();
            yield return Curves();
            yield return Heights();
            yield return Errors();
            yield return Edges();
            yield return Settings();
            yield return Hiding();
            yield return Cost();
            yield return Stopping();
        }

        private float Opacity { get { return ToolBase.extraInfoLabel.opacity; } }

        private IEnumerator Straight()
        {
            yield return Pick(Road, NetTool.Mode.Straight, All4);
            yield return Point(City.Land(-20f, 40f));
            Shows("before the first click", "", "");

            // The game makes the road 88 m long, and the mouse is at 84.9 m.
            yield return Click(City.Land(0f, 0f));
            Check(Place(0).m_segment != 0 && Vector3.Distance(Place(0).m_position, City.Land(0f, 0f)) < 0.01f, "the first click is on the road");
            Shows("after the first click", "", "");
            yield return Point(City.Land(60f, 60f));
            Shows("with all the game's snapping", "88 m 11 cells, Slope 0%", "45\u00b0");
            Check(Opacity == 0f && ToolBase.extraInfoLabel.isVisible && ToolBase.extraInfoLabel.text == "45\u00b0", "the game's own angle is there, but not seen: " + ToolBase.extraInfoLabel.text);
            Check(Near(Place(Card).yMin, Place(ToolBase.cursorInfoLabel).yMax, 1080f / Stage.Camera.pixelHeight) && Near(Place(Card).xMin, Place(ToolBase.cursorInfoLabel).xMin, 0.6f), "the card is right below the price: " + Place(Card) + " and " + Place(ToolBase.cursorInfoLabel));
            CheckSharp("a number on the map", Numbers);
            yield return Shoot("1-straight");

            City.Roads.m_snap = NetTool.Snapping.None;
            yield return Point(City.Land(60f, 60f));
            Shows("without snapping", "84.9 m 10.6 cells, Slope 0%", "45\u00b0");
            yield return Point(City.Land(60f, 80f));
            Shows("at another angle", "100 m 12.5 cells, Slope 0%", "53.1\u00b0");
            yield return Hold(KeyCode.LeftShift);
            Shows("with Shift", "100 m 12.5 cells, Slope 0%, Rise 0 m, Direction 37\u00b0 NE, Above sea 20 m", "53.1\u00b0 | 126.9\u00b0");
            yield return Shoot("2-shift");
            yield return Hold();
            yield return Point(City.Land(104f, 0.4f));
            Shows("along the road", "104 m 13 cells, Slope 0%", "");
            yield return Point(City.Land(0f, -90f));
            Shows("at a right angle", "90 m 11.3 cells, Slope 0%", "90\u00b0");
            yield return Hold(KeyCode.RightShift);
            Shows("at a right angle with Shift", "90 m 11.3 cells, Slope 0%, Rise 0 m, Direction 180\u00b0 S, Above sea 20 m", "90\u00b0 | 90\u00b0");
            yield return Hold();
            yield return Drop();

            // From nowhere to the road, and from the middle of a road.
            yield return Click(City.Land(60f, 120f));
            yield return Point(City.Land(30f, 50f));
            Shows("away from every road", "76.2 m 9.5 cells, Slope 0%", "");
            yield return Point(City.Land(160f, 0f));
            Check(End.m_node != 0, "the mouse is on the node at the end of the road");
            Shows("to the end of a road", "156 m 19.5 cells, Slope 0%", "50.2\u00b0");
            yield return Point(City.Land(0f, 0f));
            Shows("to the middle of a road", "134 m 16.8 cells, Slope 0%", "63.4\u00b0");
            yield return Shoot("3-end");
            yield return Point(City.Land(24f, 1f));
            Check(End.m_segment != 0 && End.m_node == 0, "the mouse is on the road");
            double turn = Bearing(End.m_position, City.Land(60f, 120f));
            Shows("to the road", Whole(Vector3.Distance(End.m_position, City.Land(60f, 120f))) + ", Slope 0%", Angle(90.0 - turn));
            yield return Drop();
            yield return Click(City.Land(24f, 1f));
            Check(Place(0).m_segment != 0 && Vector3.Distance(Place(0).m_position, City.Land(24f, 0f)) < 0.01f, "the road starts in the middle of another");
            yield return Point(City.Land(56f, 60f));
            yield return Hold(KeyCode.LeftShift);
            Shows("both sides of a road", "68 m 8.5 cells, Slope 0%, Rise 0 m, Direction 28\u00b0 NE, Above sea 20 m", "61.9\u00b0 | 118.1\u00b0");
            yield return Hold();
            yield return Drop();

            // Where three roads meet: to the west, the south and the east.
            yield return Click(City.Land(-80f, 0f));
            Check(Place(0).m_node != 0, "the road starts at the crossing");
            yield return Point(City.Land(-140f, -80f));
            Shows("between two roads", "100 m 12.5 cells, Slope 0%", "36.9\u00b0");
            yield return Hold(KeyCode.LeftShift);
            Check(OnChips == "36.9\u00b0 | 53.1\u00b0", "both sides between two roads: " + OnChips);
            CheckPlaces("both sides between two roads");
            yield return Point(City.Land(-20f, 80f));
            Check(OnChips == "53.1\u00b0 | 126.9\u00b0", "both sides across from the third road: " + OnChips);
            CheckPlaces("both sides across from the third road");
            yield return Hold();
            yield return Drop();
        }

        private static bool Near(double a, double b, double apart) { return Math.Abs(a - b) <= apart; }
        private static string Angle(double degrees) { return Math.Round(degrees, 1).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "\u00b0"; }
        private static string Whole(double metres) { return Math.Round(metres).ToString("0") + " m " + Math.Round(metres / 8.0, 1).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " cells"; }

        private IEnumerator Curves()
        {
            yield return Pick(Road, NetTool.Mode.Curved, NetTool.Snapping.None);
            yield return Click(City.Land(0f, 0f));
            yield return Point(City.Land(0f, 100f));
            Shows("the first leg of a curve", "100 m 12.5 cells", "90\u00b0");
            yield return Shoot("4-leg");
            yield return Click(0);
            Check(Clicked == 2, "the corner is clicked");
            yield return Point(City.Land(100f, 100f));
            // The game's curve goes a little outside a true circle, which would be 157 m.
            Shows("a quarter of a circle", "159 m 19.9 cells, Radius 100 m, Slope 0%", "90\u00b0 | 100 m | 100 m | 90\u00b0");
            yield return Shoot("5-curve");
            yield return Hold(KeyCode.LeftShift);
            Check(OnCard.IndexOf("Rise 0 m, Above sea 20 m") > 0 && OnCard.IndexOf("Direction") < 0, "a curve with Shift: " + OnCard);
            CheckPlaces("a curve with Shift");
            yield return Hold();
            yield return Point(City.Land(100f, 200f));
            Check(OnChips.StartsWith("135\u00b0 | 100 m | 141 m"), "a gentle curve: " + OnChips);
            Check(OnCard.IndexOf("Radius 241 m") > 0, "a gentle curve: " + OnCard);
            // The curve that the game really builds, in small steps along it.
            NetTool.ControlPoint a = Place(0), m = Place(1), b = Place(2);
            Vector3 p, q;
            NetSegment.CalculateMiddlePoints(a.m_position, m.m_direction, b.m_position, -b.m_direction, true, true, out p, out q);
            double length = 0;
            Vector3 last = a.m_position;
            for (int i = 1; i <= 2000; i++)
            {
                Vector3 next = ColossalFramework.Math.Bezier3.Position(a.m_position, p, q, b.m_position, i / 2000f);
                length += Vector3.Distance(last, next);
                last = next;
            }
            Check(OnCard.StartsWith(Whole(length)), "the length of a curve: " + OnCard + " and " + length);
            yield return Point(City.Land(8f, 100f));
            CheckPlaces("a curve that turns back on itself");
            yield return Drop();

            yield return Pick(Road, NetTool.Mode.Freeform, NetTool.Snapping.None);
            yield return Click(City.Land(-40f, 60f));
            yield return Point(City.Land(-40f, 120f));
            Shows("the first leg of a free curve", "60 m 7.5 cells", "");
            yield return Drop();
        }

        private IEnumerator Heights()
        {
            yield return Pick(Road, NetTool.Mode.Straight, NetTool.Snapping.None);
            City.Look(City.Land(0f, 300f), 500f, 50f, 0f);
            yield return Click(City.Land(-60f, 200f));
            yield return Point(City.Land(-60f, 400f));
            double rise = End.m_position.y - Place(0).m_position.y, length = 200;
            Check(rise > 14.3 && rise < 16, "the road goes up the hill: " + rise);
            Shows("up the hill", "200 m 25 cells, Slope +" + Math.Round(rise / length * 100, 1).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%", "");
            yield return Hold(KeyCode.LeftShift);
            Check(OnCard.IndexOf("Rise +" + Math.Round(rise, 1).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " m") > 0, "the rise up the hill: " + OnCard + " and " + rise);
            yield return Hold();
            yield return Shoot("6-hill");
            yield return Drop();
            yield return Click(City.Land(-60f, 400f));
            yield return Point(City.Land(-60f, 200f));
            Check(OnCard.IndexOf("Slope \u2212") > 0, "down the hill: " + OnCard);
            yield return Drop();

            // Two steps up, as with Page Up.
            City.Look(City.Land(0f, 0f), 420f, 50f, 0f);
            Stage.Set(City.Roads, "m_elevation", 512);
            yield return Point(City.Land(-40f, 60f));
            Shows("in the air before the first click", "Height 24 m", "");
            yield return Click(0);
            yield return Point(City.Land(40f, 60f));
            Shows("in the air", "80 m 10 cells, Slope 0%, Height 24 m", "");
            yield return Shoot("7-air");
            yield return Drop();
            Stage.Set(City.Roads, "m_elevation", 0);
        }

        private IEnumerator Errors()
        {
            yield return Pick(Road, NetTool.Mode.Straight, NetTool.Snapping.None);
            yield return Click(City.Land(40f, 60f));
            yield return Point(City.Land(43f, 64f));
            Check((City.Roads.GetErrors() & ToolBase.ToolErrors.TooShort) != 0, "the road is too short: " + City.Roads.GetErrors());
            Shows("too short", "5 m 0.6 cells, Slope 0%", "");
            yield return Shoot("8-short");
            yield return Drop();
            yield return Click(City.Land(0f, 0f));
            yield return Point(City.Land(104f, 1f));
            Check((City.Roads.GetErrors() & ToolBase.ToolErrors.ObjectCollision) != 0, "the road is on top of another: " + City.Roads.GetErrors());
            Shows("on top of another road", "104 m 13 cells, Slope 0%", "");
            // Five steps up at once.
            Stage.Set(City.Roads, "m_elevation", 1280);
            yield return Point(City.Land(60f, 60f));
            Check((City.Roads.GetErrors() & ToolBase.ToolErrors.SlopeTooSteep) != 0, "the road is too steep: " + City.Roads.GetErrors());
            Shows("too steep", "84.9 m 10.6 cells, Slope +70.7%, Height 60 m", "45\u00b0");
            yield return Shoot("8-error");
            Stage.Set(City.Roads, "m_elevation", 0);
            yield return Drop();
        }

        /// <summary>The card and the chips stay out of each other's way everywhere on the screen.</summary>
        private IEnumerator Edges()
        {
            yield return Pick(Road, NetTool.Mode.Curved, NetTool.Snapping.None);
            yield return Hold(KeyCode.LeftShift);
            yield return Click(City.Land(0f, 0f));
            yield return Click(City.Land(20f, 60f));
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
            yield return Shoot("9-corner");
            // Close to the corner of the curve, where everything wants to be in the same place.
            for (int i = 0; i < 12; i++)
            {
                yield return Point(City.Land(20f + 14f * Mathf.Sin(i / 6f * Mathf.PI), 60f + 14f * Mathf.Cos(i / 6f * Mathf.PI)));
                CheckPlaces("close to the corner, " + i * 30 + " degrees");
            }
            yield return Shoot("10-crowded");
            yield return Hold();
            yield return Drop();
        }

        private IEnumerator Settings()
        {
            yield return Pick(Road, NetTool.Mode.Straight, NetTool.Snapping.None);
            yield return Click(City.Land(0f, 0f));
            yield return Point(City.Land(60f, 80f));
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Feet = true; });
            Shows("in feet", "328 ft 12.5 cells, Slope 0%", "53.1\u00b0");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Feet = false; s.Squares = false; });
            Shows("without cells", "100 m, Slope 0%", "53.1\u00b0");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Squares = true; s.AllNumbers = true; });
            Shows("with every number", "100 m 12.5 cells, Slope 0%, Rise 0 m, Direction 37\u00b0 NE, Above sea 20 m", "53.1\u00b0 | 126.9\u00b0");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.AllNumbers = false; s.Angles = false; });
            Shows("without angles", "100 m 12.5 cells, Slope 0%", "");
            City.Roads.m_snap = NetTool.Snapping.Angle;
            yield return Frames(4);
            Check(Opacity == 1f && ToolBase.extraInfoLabel.isVisible, "the game shows its own angle again");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Angles = true; });
            Check(Opacity == 0f, "the game's own angle is gone again");
            City.Roads.m_snap = NetTool.Snapping.None;
            float small = Place(Card).height;
            foreach (int size in new int[] { 80, 130, 160 })
            {
                int now = size;
                yield return Change(delegate(CS1BuildAssist.Settings s) { s.TextSize = now; });
                Shows("at " + size + " percent", "100 m 12.5 cells, Slope 0%", "53.1\u00b0");
                Check(Near(Place(Card).height, small * size / 100f, 1.5), "the card at " + size + " percent is " + Place(Card).height + " high, and " + small + " at 100");
                yield return Shoot("11-size-" + size);
            }
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.TextSize = 100; });
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Measure = false; });
            Check(!Numbers.isVisible && Opacity == 1f, "nothing is measured when it is turned off");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Measure = true; });
            Shows("when it is turned on again", "100 m 12.5 cells, Slope 0%", "53.1\u00b0");
        }

        private IEnumerator Hiding()
        {
            // The mouse on the toolbar, and back.
            Vector3 was = Input.mousePosition;
            yield return Point(MainTabs.components[0]);
            yield return Frames(3);
            Check(City.Tools.IsInsideUI && !Numbers.isVisible, "there are no numbers while the mouse is on the toolbar");
            Input.mousePosition = was;
            yield return Frames(4);
            Check(OnCard.StartsWith("100 m"), "the numbers come back with the mouse: " + OnCard);
            City.Roads.m_mode = NetTool.Mode.Upgrade;
            yield return Frames(4);
            Check(!Numbers.isVisible, "there are no numbers while a road is upgraded");
            City.Roads.m_mode = NetTool.Mode.Straight;
            City.Tools.CurrentTool = City.Tools.GetComponent<DefaultTool>();
            yield return Frames(4);
            Check(!Numbers.isVisible, "there are no numbers without the road tool");
            City.Tools.CurrentTool = City.Roads;
            yield return Click(City.Land(0f, 0f));
            yield return Point(City.Land(60f, 80f));
            Shows("after another tool", "100 m 12.5 cells, Slope 0%", "53.1\u00b0");
        }

        /// <summary>What the numbers cost in a frame, while the mouse stands still and while it moves.</summary>
        private IEnumerator Cost()
        {
            Action update = (Action)Delegate.CreateDelegate(typeof(Action), Mod, typeof(Controller).GetMethod("Update", Hidden));
            yield return Hold(KeyCode.LeftShift);
            const int times = 2000;
            for (int i = 0; i < 100; i++) update();
            GC.Collect();
            long before = GC.GetTotalMemory(false);
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < times; i++) update();
            clock.Stop();
            long bytes = GC.GetTotalMemory(false) - before;
            double each = clock.Elapsed.TotalMilliseconds * 1000.0 / times;
            Note("The numbers take " + each.ToString("0.0") + " microseconds in a frame, and " + bytes / times + " bytes.");
            Check(each < 150 && bytes / times < 16, "the numbers cost next to nothing: " + each + " microseconds and " + bytes / times + " bytes");
            yield return Hold();
        }

        private IEnumerator Stopping()
        {
            yield return StopMod();
            Check(Numbers == null && Opacity == 1f, "nothing is left on the map, and the game's own angle is back");
        }
    }
}
