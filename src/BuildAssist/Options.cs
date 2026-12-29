using System;
using ICities;

namespace CS1BuildAssist
{
    /// <summary>The page in the game's own options. It works both in the main menu and in a city.</summary>
    public static class OptionsPage
    {
        public static void Build(UIHelperBase helper)
        {
            Settings now = Controller.Current != null ? Controller.Current.Settings : Settings.Load(Controller.FilePath, Mod.Log);
            UIHelperBase keys = helper.AddGroup(Text.OptionsKeys);
            keys.AddDropdown(Text.OptionsOpen, Shortcuts.Open, Math.Max(0, Array.IndexOf(Shortcuts.Open, now.OpenKey)), delegate(int i) { Edit(delegate(Settings s) { s.OpenKey = Shortcuts.Open[i]; }); });
            keys.AddDropdown(Text.OptionsFold, Shortcuts.Fold, Math.Max(0, Array.IndexOf(Shortcuts.Fold, now.FoldKey)), delegate(int i) { Edit(delegate(Settings s) { s.FoldKey = Shortcuts.Fold[i]; }); });
            keys.AddDropdown(Text.OptionsRuler, Shortcuts.Ruler, Math.Max(0, Array.IndexOf(Shortcuts.Ruler, now.RulerKey)), delegate(int i) { Edit(delegate(Settings s) { s.RulerKey = Shortcuts.Ruler[i]; }); });
            keys.AddDropdown(Text.OptionsIcons, Shortcuts.Icons, Math.Max(0, Array.IndexOf(Shortcuts.Icons, now.IconsKey)), delegate(int i) { Edit(delegate(Settings s) { s.IconsKey = Shortcuts.Icons[i]; }); });
            keys.AddDropdown(Text.OptionsSteps, Shortcuts.Steps, Math.Max(0, Array.IndexOf(Shortcuts.Steps, now.StepKey)), delegate(int i) { Edit(delegate(Settings s) { s.StepKey = Shortcuts.Steps[i]; }); });
            UIHelperBase reset = helper.AddGroup(Text.OptionsReset);
            reset.AddButton(Text.OptionsResetAll, delegate { Edit(delegate(Settings s) { s.Reset(); }); });
        }

        private static void Edit(Action<Settings> change)
        {
            if (Controller.Current != null) { Controller.Current.Change(change); return; }
            Settings s = Settings.Load(Controller.FilePath, Mod.Log);
            change(s);
            try { s.Save(Controller.FilePath); }
            catch (Exception e) { Mod.Log("Settings could not be saved. " + e); }
        }
    }
}
