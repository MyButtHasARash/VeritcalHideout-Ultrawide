using UnityEngine;

namespace VerticalHideout.Ultrawide
{
    /// <summary>
    /// The aspect-ratio maths.
    ///
    /// <para>
    /// Every EFT menu canvas is driven by <c>EFT.UI.UICanvasScalerController</c>, which configures
    /// each <c>CanvasScaler</c> through <c>Utils.SetCanvasRestriction</c> as
    /// <c>ConstantPixelSize</c> with <c>scaleFactor = min(Screen.width / 1920, Screen.height / 1080)</c>.
    /// </para>
    ///
    /// <para>
    /// Under <c>ConstantPixelSize</c> the root canvas' logical size is <c>screenSize / scaleFactor</c>.
    /// For any aspect at or wider than 16:9 the height term wins, so the canvas is <b>always 1080
    /// logical units tall</b> and <c>1080 * aspect</c> units wide - 1920 at 16:9, 2580 at 3440x1440,
    /// 3840 at 32:9.
    /// </para>
    ///
    /// <para>
    /// That is why Vertical Hideout only breaks horizontally: its vertical constants are
    /// aspect-independent, but everything it re-anchors is pinned to the canvas' <i>left edge</i>,
    /// which on a wider canvas sits <c>(canvasWidth - 1920) / 2</c> units further from screen centre.
    /// Compensating for that quantity restores the 16:9 relationship.
    /// </para>
    ///
    /// <para>
    /// The canvas rect is measured at runtime rather than recomputed from <c>Screen</c>, so the
    /// result stays correct even if BSG changes the scaler configuration.
    /// </para>
    /// </summary>
    internal static class UltrawideLayout
    {
        /// <summary>Extra width below this many canvas units is treated as "not ultrawide".</summary>
        private const float ExtraWidthEpsilon = 0.5f;

        private static bool _warnedAboutClamp;

        /// <summary>Re-arms the one-shot clamp warning after a config change.</summary>
        public static void ResetWarnings()
        {
            _warnedAboutClamp = false;
        }

        internal struct Metrics
        {
            public bool Valid;
            public bool IsUltrawide;
            /// <summary>True when the sizes below came from the config, not from the live canvas.</summary>
            public bool ResolutionOverridden;
            public float CanvasWidth;
            public float CanvasHeight;
            public float CanvasAspect;
            public float ReferenceWidth;
            public float ExtraWidth;
            public float ExtraWidthPerSide;
            /// <summary>Correction expressed in root-canvas units.</summary>
            public float ShiftCanvasUnits;
            /// <summary>Correction converted into the target's parent-local units.</summary>
            public float ShiftLocalUnits;

            public override string ToString()
            {
                if (!Valid)
                {
                    return "canvas metrics unavailable";
                }

                return string.Format(
                    "screen={0}x{1} canvas={2:0.#}x{3:0.#}{4} aspect={5:0.0000} referenceWidth={6:0.#} " +
                    "extraWidth={7:0.#} perSide={8:0.#} shift={9:0.##} (local {10:0.##}) ultrawide={11}",
                    Screen.width, Screen.height, CanvasWidth, CanvasHeight,
                    ResolutionOverridden ? " (overridden)" : string.Empty, CanvasAspect,
                    ReferenceWidth, ExtraWidth, ExtraWidthPerSide, ShiftCanvasUnits, ShiftLocalUnits,
                    IsUltrawide);
            }
        }

        /// <summary>
        /// Resolves the root canvas above <paramref name="rect"/> and computes the horizontal
        /// correction for it. Returns a zeroed-but-valid result at 16:9 and narrower.
        /// </summary>
        public static Metrics GetMetrics(RectTransform rect)
        {
            Metrics m = default;

            UltrawideConfig config = Plugin.Configuration;
            if (rect == null || config == null)
            {
                return m;
            }

            // Inactive parents are included: this runs from Awake, before the screen is shown.
            Canvas canvas = rect.GetComponentInParent<Canvas>(true);
            if (canvas == null)
            {
                return m;
            }

            Canvas root = canvas.rootCanvas;
            RectTransform canvasRect = (root != null ? root.transform : canvas.transform) as RectTransform;
            if (canvasRect == null)
            {
                return m;
            }

            float realWidth = canvasRect.rect.width;
            float realHeight = canvasRect.rect.height;
            if (realWidth <= 1f || realHeight <= 1f)
            {
                return m;
            }

            // The canvas is measured by default; an explicit override recomputes it the way EFT
            // would for that resolution.
            float width = realWidth;
            float height = realHeight;
            bool overridden = false;

            if (ResolutionOverride.TryGetOverride(out int forcedWidth, out int forcedHeight))
            {
                float forcedScale = Mathf.Min(forcedWidth / 1920f, forcedHeight / 1080f);
                if (forcedScale > 0.0001f)
                {
                    width = forcedWidth / forcedScale;
                    height = forcedHeight / forcedScale;
                    overridden = true;
                }
            }

            float referenceAspect = Mathf.Max(0.1f, config.ReferenceAspectRatio.Value);

            m.Valid = true;
            m.ResolutionOverridden = overridden;
            m.CanvasWidth = width;
            m.CanvasHeight = height;
            m.CanvasAspect = width / height;
            m.ReferenceWidth = height * referenceAspect;
            m.ExtraWidth = width - m.ReferenceWidth;
            m.ExtraWidthPerSide = m.ExtraWidth * 0.5f;

            if (!config.Enabled.Value || m.ExtraWidth <= ExtraWidthEpsilon)
            {
                // 16:9, narrower, or disabled: leave Vertical Hideout's own values in place.
                return m;
            }

            m.IsUltrawide = true;

            float shift = m.ExtraWidthPerSide * Mathf.Clamp01(config.SafeAreaBias.Value)
                          + config.AdditionalHorizontalOffset.Value;

            // Safety net against a mistyped override (e.g. forcing 32:9 on a 21:9 panel): never let
            // the correction move anything more than half the *real* canvas, which would put the UI
            // somewhere the user cannot find it. Sane values never reach this.
            float limit = realWidth * 0.5f;
            float clamped = Mathf.Clamp(shift, -limit, limit);
            if (!Mathf.Approximately(clamped, shift) && !_warnedAboutClamp)
            {
                _warnedAboutClamp = true;
                Log.Warning(string.Format(
                    "Horizontal correction of {0:0.#} units was clamped to {1:0.#} to keep the hideout UI on screen. " +
                    "Check 'Resolution override' and 'Additional horizontal offset' in the config.",
                    shift, clamped));
            }

            m.ShiftCanvasUnits = clamped;
            m.ShiftLocalUnits = m.ShiftCanvasUnits * CanvasToLocalScale(rect, canvasRect);

            return m;
        }

        /// <summary>
        /// Ratio converting a delta expressed in root-canvas units into the parent-local units the
        /// target's offsets/anchoredPosition are measured in. This is 1 for a normal UI hierarchy and
        /// only differs if something between the canvas and the target is scaled, so the correction
        /// survives unusual nesting without assuming the parent is full-width.
        /// </summary>
        private static float CanvasToLocalScale(RectTransform rect, RectTransform canvasRect)
        {
            RectTransform parent = rect.parent as RectTransform;
            if (parent == null)
            {
                return 1f;
            }

            float parentScale = parent.lossyScale.x;
            float canvasScale = canvasRect.lossyScale.x;
            if (Mathf.Abs(parentScale) < 0.0001f || Mathf.Abs(canvasScale) < 0.0001f)
            {
                return 1f;
            }

            return canvasScale / parentScale;
        }
    }
}
