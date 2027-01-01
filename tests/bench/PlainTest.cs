using System.Collections;

namespace Bench
{
    /// <summary>The game without the mod. What it looks like is kept, to compare with the game after the mod has been there.</summary>
    public class PlainTest : BenchTest
    {
        protected override bool WithMod { get { return false; } }

        protected override IEnumerator Play()
        {
            yield return Tour();
            Snapshot s = new Snapshot(Stage.View);
            Check(s.Count > 1000, "the game's toolbar is there");
            s.Save("snapshot.txt");
            yield return Shoot("1 the game's own");
        }
    }
}
