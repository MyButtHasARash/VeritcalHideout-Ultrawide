using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using SPT.Reflection.Patching;
using UnityEngine;

namespace VerticalHideout.Ultrawide
{
    /// <summary>
    /// Add-on entry point.
    ///
    /// <para>
    /// The dependency on Vertical Hideout is a hard <see cref="BepInDependency"/> with a minimum
    /// version, which buys two guarantees for free: the parent mod is loaded and initialised
    /// <b>before</b> this assembly, and if it is missing or too old this plugin is skipped with a
    /// clear chainloader message instead of throwing at patch time.
    /// </para>
    /// </summary>
    [BepInPlugin(Guid, Name, Version)]
    [BepInDependency(VerticalHideoutGuid, VerticalHideoutMinimumVersion)]
    [BepInProcess("EscapeFromTarkov.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.verticalhideout.ultrawide";
        public const string Name = "Vertical Hideout - Ultrawide Support";
        public const string Version = "1.1.0";

        /// <summary>
        /// The GUID literal from tarkin's <c>[BepInPlugin]</c>. Note it is neither the assembly/file
        /// name (<c>tarkin.hideoutuirevamp.dll</c>) nor the generated <c>MyPluginInfo.PLUGIN_GUID</c>
        /// (<c>tarkin.hideoutuirevamp</c>). Verified against the shipped v1.1.0 DLL.
        /// </summary>
        public const string VerticalHideoutGuid = "com.tarkin.huir";

        /// <summary>First release with the SPT 4.1 signatures and the current layout constants.</summary>
        public const string VerticalHideoutMinimumVersion = "1.1.0";

        /// <summary>Version whose layout this add-on was actually verified against.</summary>
        private const string VerticalHideoutVerifiedVersion = "1.1.0";

        /// <summary>Frames to keep re-applying after a resolution change (see <see cref="Update"/>).</summary>
        private const int ReapplyFrames = 30;

        internal static UltrawideConfig Configuration { get; private set; }

        /// <summary>Null-safe accessor for the hierarchy-dump switch, used from the patches.</summary>
        internal static bool ShouldDumpHierarchy
        {
            get { return Configuration != null && Configuration.DumpHierarchy.Value; }
        }

        private int _lastScreenWidth;
        private int _lastScreenHeight;
        private int _reapplyCountdown;

        private void Awake()
        {
            Log.Init(Logger);
            Configuration = new UltrawideConfig(Config);
            Config.SettingChanged += OnSettingChanged;

            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;

            string parentVersion = ReportParentMod();
            EnablePatches();

            Log.Info(string.Format("{0} v{1} ready (Vertical Hideout {2}, screen {3}x{4}, aspect {5:0.0000})",
                Name, Version, parentVersion, Screen.width, Screen.height,
                Screen.height > 0 ? (float)Screen.width / Screen.height : 0f));
        }

        /// <summary>
        /// Logs which Vertical Hideout build is present and warns once if it is newer than the
        /// version this add-on's layout assumptions were verified against.
        /// </summary>
        private static string ReportParentMod()
        {
            try
            {
                if (Chainloader.PluginInfos.TryGetValue(VerticalHideoutGuid, out PluginInfo info)
                    && info != null && info.Metadata != null)
                {
                    Version present = info.Metadata.Version;
                    Version verified = new Version(VerticalHideoutVerifiedVersion);

                    if (present > verified)
                    {
                        Log.Warning(string.Format(
                            "Vertical Hideout {0} is newer than the {1} this add-on was verified against. " +
                            "If the hideout layout looks wrong, check for an updated version of this add-on; " +
                            "the correction stands down automatically if the layout no longer matches.",
                            present, verified));
                    }

                    return present.ToString();
                }

                // Unreachable in practice: a hard BepInDependency means we are not loaded without it.
                Log.Warning("Vertical Hideout was not found in the BepInEx plugin list.");
                return "not found";
            }
            catch (Exception e)
            {
                Log.Exception("Could not query the Vertical Hideout plugin info", e);
                return "unknown";
            }
        }

        /// <summary>
        /// Patches are enabled individually so one failing target cannot take the others down with
        /// it - a partially corrected hideout beats a crash on the hideout screen.
        /// </summary>
        private static void EnablePatches()
        {
            List<ModulePatch> patches = new List<ModulePatch>
            {
                new AreasPanelUltrawidePatch(),
                new HideoutScreenOverlayUltrawidePatch(),
                new ChangeLightPanelUltrawidePatch()
            };

            foreach (ModulePatch patch in patches)
            {
                try
                {
                    patch.Enable();
                }
                catch (Exception e)
                {
                    Log.Exception("Failed to enable " + patch.GetType().Name, e);
                }
            }
        }

        private static void OnSettingChanged(object sender, EventArgs e)
        {
            try
            {
                // The override string is cached and the clamp warning is one-shot; both are re-armed
                // here so live edits are picked up and re-reported.
                ResolutionOverride.Invalidate();
                UltrawideLayout.ResetWarnings();
                UltrawideShift.ApplyAll();
            }
            catch (Exception exception)
            {
                Log.Exception("Failed to re-apply after a config change", exception);
            }
        }

        /// <summary>
        /// Watches for resolution changes so an in-game resolution switch is corrected without a
        /// restart. EFT rescales its canvases asynchronously (<c>EFT.UI.UICanvasScalerController</c>
        /// yields before updating them), so the correction is re-applied over a short window rather
        /// than only on the frame the change is noticed. Re-applying is idempotent by construction.
        /// </summary>
        private void Update()
        {
            if (Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight)
            {
                _lastScreenWidth = Screen.width;
                _lastScreenHeight = Screen.height;
                _reapplyCountdown = ReapplyFrames;

                Log.Debug(() => string.Format("resolution changed to {0}x{1}",
                    _lastScreenWidth, _lastScreenHeight));
            }

            if (_reapplyCountdown <= 0)
            {
                return;
            }

            _reapplyCountdown--;

            try
            {
                UltrawideShift.ApplyAll();
            }
            catch (Exception e)
            {
                _reapplyCountdown = 0;
                Log.Exception("Failed to re-apply after a resolution change", e);
            }
        }
    }

    /// <summary>
    /// Logging front-end. Debug output is gated behind the config switch <i>and</i> takes a lazy
    /// factory, so nothing is formatted - let alone written - during normal play.
    /// </summary>
    internal static class Log
    {
        private static ManualLogSource _source;

        public static void Init(ManualLogSource source)
        {
            _source = source;
        }

        public static void Info(string message)
        {
            if (_source != null)
            {
                _source.LogInfo(message);
            }
        }

        public static void Warning(string message)
        {
            if (_source != null)
            {
                _source.LogWarning(message);
            }
        }

        public static void Exception(string context, Exception exception)
        {
            if (_source != null)
            {
                _source.LogError(context + ": " + exception);
            }
        }

        /// <summary>Emitted only when "Debug logging" is enabled.</summary>
        public static void Debug(Func<string> message)
        {
            UltrawideConfig config = Plugin.Configuration;
            if (_source == null || message == null || config == null || !config.DebugLogging.Value)
            {
                return;
            }

            _source.LogInfo(message());
        }
    }
}
