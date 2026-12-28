#if DOCME_NDMF && DOCME_VRCSDK3A
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DocMe.AvatarDoctor.Editor
{
    /// <summary>
    /// Measures a view's real layout for the alignment tests. An element that is not attached to a window is never laid
    /// out inside a test, so this attaches the view to a window of the inspector's size and runs the layout through the
    /// panel's internal ValidateLayout.
    /// </summary>
    public static class LayoutProbe
    {
        class ProbeHostWindow : EditorWindow { }

        /// <summary>
        /// Lays the view out at width points, runs measure, then closes the window and detaches the view. A fixed frame
        /// around the view holds the width, because Unity opens an EditorWindow type again at the size it last had.
        /// </summary>
        public static void Measure(VisualElement view, Action measure, float width = 360f, float height = 900f)
        {
            var window = ScriptableObject.CreateInstance<ProbeHostWindow>();
            var frame = new VisualElement { name = "layout-probe-frame" };
            frame.style.position = Position.Absolute;
            frame.style.left = 0f;
            frame.style.top = 0f;
            frame.style.width = width;
            frame.style.minHeight = height;
            try
            {
                window.position = new Rect(0, 0, width, height);
                window.Show();
                frame.Add(view);
                window.rootVisualElement.Add(frame);
                Validate(view);
                if (Mathf.Abs(frame.worldBound.width - width) > 0.5f)
                    throw new InvalidOperationException("LayoutProbe.Measure: asked for " + width + " points but the frame laid out at " + frame.worldBound.width + ".");
                measure();
            }
            finally
            {
                view.RemoveFromHierarchy();
                frame.RemoveFromHierarchy();
                window.Close();
            }
        }

        /// <summary>
        /// Forces the element's panel to run its style and layout pass right now, through the panel's own internal
        /// ValidateLayout (UI Toolkit's BaseVisualElementPanel/Panel), reached by reflection since it sits outside
        /// the public IPanel surface. Fails with a clear message, rather than silently measuring stale zeros, if
        /// this Unity version does not expose the method under this name.
        /// </summary>
        public static void Validate(VisualElement element)
        {
            var panel = element.panel;
            if (panel == null)
                throw new InvalidOperationException("LayoutProbe.Validate: the element has no panel; add it to a window's rootVisualElement first.");
            var method = panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (method == null)
                throw new InvalidOperationException("LayoutProbe.Validate: no ValidateLayout method found on " + panel.GetType()
                    + " in this Unity version; Part B and Part D cannot measure a real layout this way.");
            // One pass can measure text before its font has the glyphs it needs, and settle a row a couple of
            // points short; the next pass then measures the real text. Repeat until nothing moves, so a test never
            // reads a half settled layout.
            string previous = null;
            for (int pass = 0; pass < 6; pass++)
            {
                method.Invoke(panel, null);
                var current = Signature(panel.visualTree);
                if (current == previous) return;
                previous = current;
            }
            throw new InvalidOperationException("LayoutProbe.Validate: the layout was still moving after 6 passes.");
        }

        const int MaxSettleFrames = 30;

        /// <summary>
        /// Runs the view's panel the way the editor does between frames, until every list has drawn its rows and the
        /// layout stops changing. A test never reaches those frames, so a bound ListView would stay empty. The panel's
        /// scheduler and bindings are internal, so they are reached by reflection. A shown list that drew too few rows
        /// stops the run (CheckRowsDrawn).
        /// </summary>
        public static void SettleLists(VisualElement view)
        {
            var panel = view.panel ?? throw new InvalidOperationException("LayoutProbe.SettleLists: the view is not in a window; add it to a window's rootVisualElement first.");
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var updateBindings = panel.GetType().GetMethod("UpdateBindings", Flags, null, Type.EmptyTypes, null);
            var scheduler = panel.GetType().GetProperty("timerEventScheduler", Flags)?.GetValue(panel);
            var updateScheduled = scheduler?.GetType().GetMethod("UpdateScheduledEvents", Flags, null, Type.EmptyTypes, null);
            if (updateBindings == null || updateScheduled == null)
                throw new InvalidOperationException("LayoutProbe.SettleLists: " + panel.GetType() + " has no UpdateBindings or timerEventScheduler.UpdateScheduledEvents in this Unity version, so list rows cannot be drawn.");

            void Frame()
            {
                updateScheduled.Invoke(scheduler, null);
                updateBindings.Invoke(panel, null);
                Validate(view);
            }

            Frame();
            foreach (var list in view.Query<ListView>().ToList()) list.Rebuild();
            string previous = null;
            for (int frame = 0; frame < MaxSettleFrames; frame++)
            {
                Frame();
                var current = Signature(view);
                if (current == previous)
                {
                    CheckRowsDrawn(view);
                    return;
                }
                previous = current;
            }
            throw new InvalidOperationException("LayoutProbe.SettleLists: the view was still changing after " + MaxSettleFrames + " frames.");
        }

        /// <summary>
        /// Stops the run when a shown list did not draw what it should: every row when the list fits without its
        /// vertical scroller, or at least one row when it scrolls.
        /// </summary>
        public static void CheckRowsDrawn(VisualElement view)
        {
            foreach (var list in view.Query<ListView>().ToList())
            {
                int count = list.itemsSource?.Count ?? 0;
                if (count == 0 || !IsShown(list)) continue;
                int shown = list.Query(className: BaseVerticalCollectionView.itemUssClassName).ToList()
                    .Count(row => row.GetFirstAncestorOfType<BaseVerticalCollectionView>() == list && row.resolvedStyle.display != DisplayStyle.None);
                var scroller = list.Q<ScrollView>()?.verticalScroller;
                bool scrolls = scroller != null && IsShown(scroller);
                if (scrolls ? shown > 0 : shown == count) continue;
                string where = !string.IsNullOrEmpty(list.name) ? " \"" + list.name + "\""
                    : list.parent != null && !string.IsNullOrEmpty(list.parent.name) ? " in \"" + list.parent.name + "\"" : "";
                throw new InvalidOperationException("LayoutProbe.SettleLists: a list" + where + " holds " + count + (count == 1 ? " item" : " items")
                    + " but drew " + shown + (shown == 1 ? " row" : " rows") + ", so a picture or a layout audit would see it " + (shown == 0 ? "empty." : "short."));
            }
        }

        static bool IsShown(VisualElement element)
        {
            for (var e = element; e != null; e = e.hierarchy.parent)
                if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        /// <summary>Every element's laid out rectangle in one string, for telling whether another pass changed anything.</summary>
        internal static string Signature(VisualElement root)
        {
            var text = new System.Text.StringBuilder();
            root.Query<VisualElement>().ForEach(e =>
            {
                var r = e.worldBound;
                text.Append(r.x.ToString("0.0")).Append(',').Append(r.y.ToString("0.0")).Append(',')
                    .Append(r.width.ToString("0.0")).Append(',').Append(r.height.ToString("0.0")).Append(';');
            });
            return text.ToString();
        }
    }
}
#endif
