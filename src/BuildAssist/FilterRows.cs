using System;
using ColossalFramework.UI;
using UnityEngine;

namespace CS1BuildAssist
{
    /// <summary>
    /// Every page with icons has a row of 80 small parts for its filters, and the game puts the whole row in order again for each one
    /// it adds, shows or hides. That is most of the time it takes to fill the toolbar when a city is opened, and a stutter the first
    /// time a page is shown. Here the row waits until the game has chosen what is in it, and is put in order once.
    /// </summary>
    public static class FilterRows
    {
        private const string Row = "FilterPanel";
        private static Component _template;
        private static float _since;

        /// <summary>Right before the game fills its toolbar with copies of its template.</summary>
        public static void BeforeFill()
        {
            _since = Time.realtimeSinceStartup;
            // An error in here would stop the game from opening the city.
            try
            {
                _template = null;
                if (ToolManager.instance.m_properties.m_mode != ItemClass.Availability.Game) return;
                if (!Settings.Load(Controller.FilePath, Mod.Log).OwnToolbar || OldMods.Find().Toolbar != null) return;
                Component template = UITemplateManager.Peek(GeneratedGroupPanel.kSubbarPanelTemplate);
                if (template == null) return;
                Order(template, false);
                _template = template;
            }
            catch (Exception e) { Mod.Log("The toolbar is filled at the game's own speed. " + e); }
        }

        /// <summary>Right after it. What the game makes later is its own business again.</summary>
        public static void AfterFill()
        {
            // Turn the toolbar off and open the city again to compare.
            Mod.Log("The game got its interface ready in " + (Time.realtimeSinceStartup - _since).ToString("0.0") + " seconds, " + (_template == null ? "at its own speed." : "with the filters put in order once."));
            if (_template == null) return;
            Order(_template, true);
            _template = null;
            foreach (GeneratedScrollPanel page in UIView.GetAView().GetComponentsInChildren<GeneratedScrollPanel>(true)) OrderWhenShown(page.component);
        }

        /// <summary>For a page of our own, before it is filled.</summary>
        public static GameObject Waiting(GameObject page)
        {
            Order(page.transform, false);
            OrderWhenShown(page.GetComponent<UIComponent>());
            return page;
        }

        private static void OrderWhenShown(UIComponent page)
        {
            PropertyChangedEventHandler<bool> shown = null;
            shown = delegate(UIComponent c, bool visible)
            {
                // The game has just chosen the filters.
                if (!visible || !page.isVisibleSelf) return;
                page.eventVisibilityChanged -= shown;
                Order(page, true);
            };
            page.eventVisibilityChanged += shown;
        }

        private static void Order(Component page, bool on)
        {
            foreach (UIPanel p in page.GetComponentsInChildren<UIPanel>(true)) if (p.gameObject.name == Row) p.autoLayout = on;
        }
    }
}
