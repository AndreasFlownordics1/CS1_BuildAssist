using System;
using System.Collections;
using System.Reflection;
using ColossalFramework.UI;

namespace Bench
{
    /// <summary>Ploppable RICO by algernon and others. Its page is an empty panel with its own row of tabs and one list.</summary>
    public class RicoTest : GuestTest
    {
        protected override ulong Number { get { return 2016920607; } }
        protected override string Button { get { return "PloppableButton"; } }
        protected override UIComponent Around { get { return Page; } }
        protected override UIScrollablePanel Guest { get { return Page.Find<UIScrollablePanel>("RICOScrollPanel"); } }
        protected override bool HasScrollbar { get { return false; } }
        // Its last tab opens its own settings.
        protected override int Kinds { get { return Page.GetComponentsInChildren<UITabstrip>()[0].childCount - 1; } }
        protected override int None { get { return 4; } }
        protected override void Choose(int kind) { Page.GetComponentsInChildren<UITabstrip>()[0].components[kind].SimulateClick(); }

        protected override void Begin()
        {
            Assembly mod = Assembly.Load("ploppablerico");
            Type all = mod.GetType("PloppableRICO.PrefabManager"), one = mod.GetType("PloppableRICO.BuildingData"), choice = mod.GetType("PloppableRICO.RICOBuilding");
            all.GetMethod("Init", Hidden).Invoke(null, null);
            IDictionary buildings = (IDictionary)all.GetProperty("PrefabDictionary", Hidden).GetValue(null, null);
            foreach (BuildingInfo b in Stage.Buildings)
            {
                object setting = Activator.CreateInstance(choice), data = Activator.CreateInstance(one, new object[] { b });
                choice.GetProperty("UiCategory").SetValue(setting, "reslow", null);
                one.GetField("Author").SetValue(data, setting);
                one.GetField("HasAuthor").SetValue(data, true);
                // It would photograph the buildings, and they have no walls here.
                one.GetField("ThumbnailAtlas").SetValue(data, b.m_Atlas);
                buildings[b] = data;
            }
            mod.GetType("PloppableRICO.PloppableTool").GetMethod("Initialize", Hidden).Invoke(null, null);
        }
    }
}
