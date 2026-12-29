using System.Collections.Generic;
using ColossalFramework;
using ColossalFramework.Globalization;
using ColossalFramework.UI;
using UnityEngine;

namespace CS1BuildAssist
{
    /// <summary>
    /// Hides the icons above buildings with a problem, all of them or some kinds. Only the icons go away. The buildings keep their problems,
    /// and their windows still tell about them.
    /// </summary>
    public class ProblemIcons
    {
        /// <summary>One kind of problem in the window.</summary>
        public struct Kind
        {
            public int Index;
            public string Icon, Title;
        }

        /// <summary>The one kind the game has a picture for but no name.</summary>
        private const int LongLine = 40;

        private Settings _s;
        private bool _held;
        private Notification.ProblemStruct _was;

        /// <param name="s">Null leaves everything to the game.</param>
        public void Use(Settings s) { Release(); _s = s; }

        /// <summary>
        /// Before the game goes through the buildings. It has a list of its own of kinds to leave out, which depends on the info view, and
        /// ours are added to it. A building with more problems then shows the ones that are left.
        /// </summary>
        public void BeforeRendering()
        {
            Release();
            if (_s == null || !_s.HideSerious || (_s.HiddenProblems | _s.HiddenProblems2) == 0) return;
            _held = true;
            NotificationManager icons = NotificationManager.instance;
            _was = icons.NotificationsHidden;
            icons.NotificationsHidden = new Notification.ProblemStruct(_was.m_Problems1 | (Notification.Problem1)(ulong)_s.HiddenProblems, _was.m_Problems2 | (Notification.Problem2)(ulong)_s.HiddenProblems2);
        }

        /// <summary>Puts the game's own list back.</summary>
        public void Release()
        {
            if (!_held) return;
            _held = false;
            NotificationManager.instance.NotificationsHidden = _was;
        }

        /// <summary>The icons for this frame have been chosen but not drawn. The game's list does not know which of them are serious, so those are kept here.</summary>
        public void BeforeDrawing()
        {
            if (_s == null || _s.ProblemIcons && (_s.HideSerious || (_s.HiddenProblems | _s.HiddenProblems2) == 0)) return;
            FastList<NotificationManager.BufferedItem> all = NotificationManager.instance.m_bufferedItems;
            if (!_s.ProblemIcons) { all.Clear(); return; }
            int kept = 0;
            for (int i = 0; i < all.m_size; i++)
            {
                // The serious ones and all else come after the ordinary kinds.
                int kind = all.m_buffer[i].m_regionIndex;
                if (kind < Problems.Count && Problems.Has(_s.HiddenProblems, _s.HiddenProblems2, kind)) continue;
                all.m_buffer[kept++] = all.m_buffer[i];
            }
            all.m_size = kept;
        }

        /// <summary>The game's own pictures, or null when there are none.</summary>
        public static UITextureAtlas Atlas
        {
            get
            {
                NotificationProperties p = NotificationManager.instance.m_properties;
                return p == null ? null : p.m_notificationAtlas;
            }
        }

        /// <summary>Every kind that has a picture and a name, in the game's own order.</summary>
        public static List<Kind> All()
        {
            List<Kind> all = new List<Kind>();
            UITextureAtlas atlas = Atlas;
            if (atlas == null) return all;
            for (int i = 0; i < Problems.Count; i++)
            {
                Kind k = new Kind();
                k.Index = i;
                string title;
                // Collapsed buildings only have a picture of their own as a fatal problem. In the others it is a fire.
                bool fatal = i == 34 || i == 35 || i == 38;
                if (i < Problems.First)
                {
                    Notification.Problem1 p = (Notification.Problem1)(1UL << i);
                    k.Icon = p.Name(fatal ? "Fatal" : "Normal");
                    title = p.Name("Text");
                }
                else
                {
                    Notification.Problem2 p = (Notification.Problem2)(1UL << (i - Problems.First));
                    k.Icon = p.Name("Normal");
                    title = p.Name("Text");
                }
                if (string.IsNullOrEmpty(k.Icon) || atlas[k.Icon] == null) continue;
                if (string.IsNullOrEmpty(title) || !Locale.GetUnchecked("NOTIFICATION_TITLE", title, out k.Title)) k.Title = i == LongLine ? Text.LongLine : Text.UnknownProblem;
                k.Title = k.Title.TrimEnd('.', ' ');
                all.Add(k);
            }
            return all;
        }
    }
}
