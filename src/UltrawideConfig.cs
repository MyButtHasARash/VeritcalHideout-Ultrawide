using System;
using System.Globalization;
using BepInEx.Configuration;

namespace VerticalHideout.Ultrawide
{
    /// <summary>
    /// BepInEx-backed configuration, written to
    /// <c>BepInEx/config/com.verticalhideout.ultrawide.cfg</c> on first run and editable live
    /// through ConfigurationManager (F12) - changes re-apply immediately.
    /// </summary>
    internal sealed class UltrawideConfig
    {
        private const string SectionGeneral = "1. General";
        private const string SectionLayout = "2. Layout";
        private const string SectionDebug = "3. Debugging";

        public ConfigEntry<bool> Enabled { get; }
        public ConfigEntry<string> ResolutionOverrideValue { get; }
        public ConfigEntry<float> SafeAreaBias { get; }
        public ConfigEntry<float> ReferenceAspectRatio { get; }
        public ConfigEntry<float> AdditionalHorizontalOffset { get; }
        public ConfigEntry<bool> DebugLogging { get; }
        public ConfigEntry<bool> DumpHierarchy { get; }

        public UltrawideConfig(ConfigFile config)
        {
            Enabled = config.Bind(
                SectionGeneral, "Enable ultrawide support", true,
                "Master switch. When off, Vertical Hideout is left exactly as its author wrote it.\n" +
                "Has no effect at 16:9 or narrower, where this add-on already does nothing.");

            ResolutionOverrideValue = config.Bind(
                SectionGeneral, "Resolution override", ResolutionOverride.AutoKeyword,
                "Resolution used to work out the layout. \"Auto\" measures the live canvas and is correct for\n" +
                "almost everyone. Set an explicit value like \"3440x1440\" only if detection is wrong for your\n" +
                "setup (borderless windowed, DSR/DLDSR, monitor spanning) or you want to force a specific layout.\n" +
                "An unreadable value falls back to Auto.");

            SafeAreaBias = config.Bind(
                SectionLayout, "Safe area bias", 0.5f,
                new ConfigDescription(
                    "How far the hideout UI is pulled in from the physical screen edge on displays wider than the reference aspect.\n" +
                    "1.0 = dock the UI to the edge of a centred 16:9 safe area (furthest in).\n" +
                    "0.5 = halfway (default) - clearly corrected, but still close to the screen edge.\n" +
                    "0.0 = leave it against the physical screen edge (original Vertical Hideout behaviour).\n" +
                    "At 3440x1440 this moves the module list between x=10 (0.0) and x=340 (1.0); the default lands it at x=175.",
                    new AcceptableValueRange<float>(0f, 1f)));

            ReferenceAspectRatio = config.Bind(
                SectionLayout, "Reference aspect ratio", 16f / 9f,
                new ConfigDescription(
                    "The aspect ratio Vertical Hideout's layout was authored for. Anything wider than this is treated\n" +
                    "as extra horizontal space to compensate for. Only change this if you want the UI to sit in a\n" +
                    "wider or narrower band than 16:9 (1.7778).",
                    new AcceptableValueRange<float>(1.2f, 4f)));

            AdditionalHorizontalOffset = config.Bind(
                SectionLayout, "Additional horizontal offset", 0f,
                new ConfigDescription(
                    "Manual nudge in canvas units (positive = further right), applied on top of the automatic\n" +
                    "correction. Only applied on wider-than-reference displays, so 16:9 stays untouched.\n" +
                    "The canvas is always 1080 units tall, so 1 unit = 1 pixel at 1920x1080.",
                    new AcceptableValueRange<float>(-960f, 960f)));

            DebugLogging = config.Bind(
                SectionDebug, "Debug logging", false,
                "Log resolution, aspect ratio, computed offsets and every RectTransform this add-on touches.\n" +
                "Leave off for normal play - nothing is logged beyond a single startup line.");

            DumpHierarchy = config.Bind(
                SectionDebug, "Dump UI hierarchy", false,
                "Diagnostic aid. Dumps the hideout canvas, its scaler, and the RectTransform chain around the\n" +
                "patched elements to the BepInEx log the next time the hideout screen opens. One dump per open.");
        }
    }

    /// <summary>
    /// Reads the optional manual resolution override.
    ///
    /// <para>
    /// Normally the add-on measures the live root canvas, which is correct in every ordinary case.
    /// This exists for setups where that measurement is wrong or undesired - borderless windowed,
    /// DSR/DLDSR, monitor spanning - or to force a particular layout. The canvas size is recomputed
    /// from the supplied resolution exactly the way EFT would:
    /// <c>scaleFactor = min(W/1920, H/1080)</c>, canvas = <c>screen / scaleFactor</c>.
    /// </para>
    ///
    /// <para>
    /// Parsing is cached and only redone when the string actually changes, so it costs nothing on
    /// the hot path. An unparseable value falls back to automatic detection with a single warning
    /// rather than disabling the add-on.
    /// </para>
    /// </summary>
    internal static class ResolutionOverride
    {
        /// <summary>Value (case-insensitive) meaning "measure the canvas normally".</summary>
        public const string AutoKeyword = "Auto";

        private const int MinDimension = 320;
        private const int MaxDimension = 32768;

        private static string _parsedFrom;
        private static bool _valid;
        private static int _width;
        private static int _height;

        /// <summary>Forces a re-parse. Called when the config changes.</summary>
        public static void Invalidate()
        {
            _parsedFrom = null;
        }

        /// <summary>Returns the user-forced resolution, or false when detection should be used.</summary>
        public static bool TryGetOverride(out int width, out int height)
        {
            width = 0;
            height = 0;

            UltrawideConfig config = Plugin.Configuration;
            if (config == null)
            {
                return false;
            }

            string raw = config.ResolutionOverrideValue.Value ?? string.Empty;
            if (!string.Equals(raw, _parsedFrom, StringComparison.Ordinal))
            {
                Parse(raw);
                _parsedFrom = raw;
            }

            width = _width;
            height = _height;
            return _valid;
        }

        private static void Parse(string raw)
        {
            _valid = false;
            _width = 0;
            _height = 0;

            string value = (raw ?? string.Empty).Trim();
            if (value.Length == 0 || string.Equals(value, AutoKeyword, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string[] parts = value.Split(new[] { 'x', 'X', '*', '×' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2
                && int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int w)
                && int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int h)
                && w >= MinDimension && w <= MaxDimension
                && h >= MinDimension && h <= MaxDimension)
            {
                _valid = true;
                _width = w;
                _height = h;
                Log.Info(string.Format(
                    "Resolution override active: layout computed for {0}x{1} instead of the detected canvas.", w, h));
                return;
            }

            Log.Warning(string.Format(
                "Could not read the resolution override '{0}'. Expected \"{1}\" or a value like \"3440x1440\" " +
                "(dimensions between {2} and {3}). Falling back to automatic detection.",
                value, AutoKeyword, MinDimension, MaxDimension));
        }
    }
}
