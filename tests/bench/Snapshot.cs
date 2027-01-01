using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using ColossalFramework.UI;
using UnityEngine;

namespace Bench
{
    /// <summary>Everything that can be read from every part of the interface, to see what a change leaves behind.</summary>
    public class Snapshot
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        /// <summary>These follow from the others, or change by themselves.</summary>
        private static readonly string[] Skipped = { "absolutePosition", "position", "cachedName", "cursorIndex", "selectionStart", "selectionEnd", "transformPosition", "startSelectedIndex", "zOrder" };
        private static readonly Dictionary<Type, List<PropertyInfo>> Properties = new Dictionary<Type, List<PropertyInfo>>();
        private readonly List<string> _lines = new List<string>();

        /// <summary>
        /// What the mod itself has added is left out, and so are the tooltips, which keep what they showed last, and the results of a
        /// search, which the game makes the first time somebody searches.
        /// </summary>
        public Snapshot(Component inside)
        {
            Describe(inside.transform, "", 0);
            if (inside.transform.parent != null) return;
            Dictionary<string, IUITag> tags = (Dictionary<string, IUITag>)typeof(MonoTutorialTag).GetField("m_TutorialTags", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            List<string> names = new List<string>(tags.Keys);
            names.Sort(string.CompareOrdinal);
            foreach (string n in names)
            {
                MonoTutorialTag c = tags[n] as MonoTutorialTag;
                // The game leaves these behind when it makes a copy and gives the copy another tag.
                if (c != null && c.m_Tag != n) continue;
                string path = c == null ? "nothing" : Path(c.transform);
                // Many roads are both on the page with roads and on another one, and the page that was filled last gets the tag.
                _lines.Add("tag " + n + "\t" + (path.Contains("/TSContainer/") ? "an icon or a tab called " + c.name : path));
            }
            _lines.Add("snapping\t" + ToolsModifierControl.GetTool<NetTool>().m_snap);
        }

        public int Count { get { return _lines.Count; } }

        public void Save(string file) { File.WriteAllLines(file, _lines.ToArray()); }

        /// <summary>The first differences, or an empty text. The order of the objects in Unity does not matter, only that of the parts.</summary>
        public string Differences(Snapshot other)
        {
            Dictionary<string, List<string>> mine = ByPath(), theirs = other.ByPath();
            List<string> found = new List<string>(), none = new List<string>();
            foreach (KeyValuePair<string, List<string>> p in mine)
            {
                List<string> now = theirs.ContainsKey(p.Key) ? theirs[p.Key] : none;
                if (now.Count != p.Value.Count) { found.Add(p.Key + " is there " + now.Count + " times instead of " + p.Value.Count); continue; }
                for (int i = 0; i < now.Count; i++)
                {
                    if (now[i] == p.Value[i]) continue;
                    string[] a = p.Value[i].Split('\t'), b = now[i].Split('\t');
                    string line = p.Key;
                    for (int k = 1; k < Math.Max(a.Length, b.Length); k++)
                    {
                        string was = k < a.Length ? a[k] : "nothing", became = k < b.Length ? b[k] : "nothing";
                        if (was != became) line += " | " + was + " became " + became;
                    }
                    found.Add(line);
                }
            }
            foreach (string p in theirs.Keys) if (!mine.ContainsKey(p)) found.Add(p + " is new");
            if (found.Count > 12) found[12] = "and " + (found.Count - 12) + " more";
            return found.Count == 0 ? "" : "\n    " + string.Join("\n    ", found.GetRange(0, Math.Min(13, found.Count)).ToArray());
        }

        private Dictionary<string, List<string>> ByPath()
        {
            Dictionary<string, List<string>> all = new Dictionary<string, List<string>>();
            foreach (string l in _lines)
            {
                string path = l.Substring(0, l.IndexOf('\t'));
                List<string> same;
                if (!all.TryGetValue(path, out same)) all[path] = same = new List<string>();
                same.Add(l);
            }
            foreach (List<string> same in all.Values) same.Sort(string.CompareOrdinal);
            return all;
        }

        private static string Path(Transform t) { return t.parent == null ? t.name : Path(t.parent) + "/" + t.name; }

        private static bool Skips(Transform t) { return t.name.Contains("CS1") || t.name.Contains("Tooltip") || t.name == "SearchResultsPanel"; }

        /// <param name="order">The place among the parts around it. The numbers the game uses have gaps.</param>
        private void Describe(Transform t, string path, int order)
        {
            path += "/" + t.name;
            if (t.name == "FilterPanel" && !Shown(t.parent)) { _lines.Add(path + "\tnot shown yet"); return; }
            string s = path + "\torder=" + order + "\tactive=" + t.gameObject.activeSelf + "\tscale=" + t.localScale.x.ToString("0.###", CultureInfo.InvariantCulture);
            UIComponent c = t.GetComponent<UIComponent>();
            // Where a hidden filter is depends on which one was hidden first.
            if (c != null && t.parent != null && t.parent.name == "FilterPanel" && !c.isVisibleSelf) { _lines.Add(path + "\thidden"); return; }
            if (c != null)
            {
                // The search button looks chosen until something else is clicked, and arrows that lead nowhere are first turned off when something moves.
                bool own = c.name == "SearchButton" || c.name.StartsWith("Arrow");
                foreach (PropertyInfo p in Of(c.GetType())) if (!own || (p.Name != "state" && p.Name != "isEnabled")) s += "\t" + p.Name + "=" + Text(p.GetValue(c, null));
                s += Listeners(c);
            }
            _lines.Add(s.Replace('\n', ' '));
            List<UIComponent> parts = new List<UIComponent>();
            if (c != null) foreach (UIComponent part in c.components) if (!Skips(part.transform)) parts.Add(part);
            for (int i = 0; i < t.childCount; i++)
            {
                Transform child = t.GetChild(i);
                // The game moves its windows to the front when they are used.
                if (!Skips(child)) Describe(child, path, t.parent == null ? 0 : parts.IndexOf(child.GetComponent<UIComponent>()));
            }
        }

        /// <summary>Until a page is shown for the first time, the filters in it are in no order.</summary>
        private static bool Shown(Transform page)
        {
            GeneratedScrollPanel p = page.GetComponent<GeneratedScrollPanel>();
            return p == null || (bool)typeof(GeneratedScrollPanel).GetField("m_UIFilterInitialized", Any).GetValue(p);
        }

        private static List<PropertyInfo> Of(Type type)
        {
            List<PropertyInfo> found;
            if (Properties.TryGetValue(type, out found)) return found;
            found = new List<PropertyInfo>();
            foreach (PropertyInfo p in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                Type t = p.PropertyType;
                bool simple = t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(Vector2) || t == typeof(Vector3) || t == typeof(Color32) || t == typeof(RectOffset) || typeof(UIComponent).IsAssignableFrom(t);
                if (simple && p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0 && p.DeclaringType.Assembly == typeof(UIComponent).Assembly && Array.IndexOf(Skipped, p.Name) < 0) found.Add(p);
            }
            found.Sort(delegate(PropertyInfo a, PropertyInfo b) { return string.CompareOrdinal(a.Name, b.Name); });
            Properties[type] = found;
            return found;
        }

        private static string Text(object v)
        {
            if (v == null || v.Equals(null)) return "";
            if (v is float) return Text((float)v);
            if (v is Vector2) return Text(((Vector2)v).x) + "," + Text(((Vector2)v).y);
            if (v is Vector3) return Text(((Vector3)v).x) + "," + Text(((Vector3)v).y);
            UIComponent c = v as UIComponent;
            return c != null ? c.name : v.ToString();
        }

        private static string Text(float v) { return (Math.Round(v, 1) + 0.0).ToString("0.#", CultureInfo.InvariantCulture); }

        /// <summary>Parts of the mod that still listen to a part of the game. Only the rows of filters may do that, until they are shown.</summary>
        private static string Listeners(UIComponent c)
        {
            string found = "";
            for (Type t = c.GetType(); t != typeof(MonoBehaviour); t = t.BaseType)
                foreach (FieldInfo f in t.GetFields(Any | BindingFlags.DeclaredOnly))
                {
                    if (!typeof(Delegate).IsAssignableFrom(f.FieldType)) continue;
                    Delegate d = (Delegate)f.GetValue(c);
                    if (d == null) continue;
                    foreach (Delegate one in d.GetInvocationList())
                    {
                        string who = one.Method.DeclaringType.FullName;
                        if (who.StartsWith("CS1BuildAssist.") && !who.StartsWith("CS1BuildAssist.FilterRows")) found += "\t" + f.Name + "=" + who;
                    }
                }
            return found;
        }
    }
}
