using System.Collections.Generic;
using UnityEngine;

namespace VerticalHideout.Ultrawide
{
    /// <summary>
    /// Attached to each RectTransform that Vertical Hideout pins to the canvas' left edge.
    ///
    /// <para>
    /// It captures the values Vertical Hideout assigned <b>once</b>, then always re-derives the final
    /// position as <c>base + shift</c>. Nothing is ever incremented, so re-entrant patches
    /// (<c>ChangeLightPanel.Show</c> runs on every open), resolution changes and live config edits
    /// cannot accumulate drift. <see cref="Attach"/> is idempotent for the same reason.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    internal sealed class UltrawideShift : MonoBehaviour
    {
        internal enum ShiftMode
        {
            /// <summary>Rect is stretched or offset-driven: shift <c>offsetMin.x</c> and <c>offsetMax.x</c>.</summary>
            Offsets,

            /// <summary>Rect is point-anchored: shift <c>anchoredPosition.x</c>.</summary>
            AnchoredPosition
        }

        private static readonly List<UltrawideShift> Live = new List<UltrawideShift>();

        private RectTransform _rect;
        private ShiftMode _mode;
        private string _label;
        private bool _ready;

        private Vector2 _baseOffsetMin;
        private Vector2 _baseOffsetMax;
        private Vector2 _baseAnchoredPosition;

        /// <summary>
        /// Attaches (or reuses) a tracker on <paramref name="rect"/> and applies the correction. The
        /// first call captures Vertical Hideout's own values as the immutable baseline.
        /// </summary>
        public static UltrawideShift Attach(RectTransform rect, ShiftMode mode, string label)
        {
            if (rect == null)
            {
                return null;
            }

            UltrawideShift tracker = rect.GetComponent<UltrawideShift>();
            if (tracker == null)
            {
                tracker = rect.gameObject.AddComponent<UltrawideShift>();
                tracker._rect = rect;
                tracker._mode = mode;
                tracker._label = label;
                tracker._baseOffsetMin = rect.offsetMin;
                tracker._baseOffsetMax = rect.offsetMax;
                tracker._baseAnchoredPosition = rect.anchoredPosition;
                tracker._ready = true;

                Live.Add(tracker);

                Log.Debug(() => string.Format(
                    "tracking '{0}' mode={1} baseOffsetMin={2} baseOffsetMax={3} baseAnchoredPos={4}",
                    label, mode, tracker._baseOffsetMin, tracker._baseOffsetMax,
                    tracker._baseAnchoredPosition));
            }

            tracker.Apply();
            return tracker;
        }

        /// <summary>Re-applies the correction to every live tracker. Safe to call at any time.</summary>
        public static void ApplyAll()
        {
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                UltrawideShift tracker = Live[i];
                if (tracker == null)
                {
                    Live.RemoveAt(i);
                    continue;
                }

                tracker.Apply();
            }
        }

        public void Apply()
        {
            if (!_ready || _rect == null)
            {
                return;
            }

            UltrawideLayout.Metrics metrics = UltrawideLayout.GetMetrics(_rect);
            float shift = metrics.ShiftLocalUnits;

            Vector2 before = _mode == ShiftMode.Offsets ? _rect.offsetMin : _rect.anchoredPosition;

            if (_mode == ShiftMode.Offsets)
            {
                _rect.offsetMin = new Vector2(_baseOffsetMin.x + shift, _baseOffsetMin.y);
                _rect.offsetMax = new Vector2(_baseOffsetMax.x + shift, _baseOffsetMax.y);
            }
            else
            {
                _rect.anchoredPosition = new Vector2(_baseAnchoredPosition.x + shift, _baseAnchoredPosition.y);
            }

            Vector2 after = _mode == ShiftMode.Offsets ? _rect.offsetMin : _rect.anchoredPosition;

            Log.Debug(() => string.Format(
                "'{0}' {1} -> {2} | shift={3:0.##} | {4}", _label, before, after, shift, metrics));
        }

        private void OnDestroy()
        {
            Live.Remove(this);
        }
    }
}
