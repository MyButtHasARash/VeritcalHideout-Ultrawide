using System;
using System.Reflection;
using EFT.Hideout;
using HarmonyLib;
using SPT.Reflection.Patching;
using UnityEngine;

namespace VerticalHideout.Ultrawide
{
    /// <summary>
    /// Cheap structural checks confirming Vertical Hideout actually applied its own layout before
    /// this add-on touches anything.
    ///
    /// <para>
    /// This guards two real failure modes rather than being defensive boilerplate:
    /// </para>
    /// <list type="bullet">
    /// <item><description>
    /// <c>Patch_AreasPanel_Awake.PatchPostfix</c> wraps its whole body in a try/catch whose very
    /// first statement resolves a <c>Tab</c> prefab out of <c>CommonUI</c>. If that throws, the panel
    /// is never made vertical - correcting a still-horizontal vanilla panel would make things worse,
    /// so this add-on stands down instead.
    /// </description></item>
    /// <item><description>
    /// A future Vertical Hideout release may re-anchor these elements differently. Detecting that
    /// here produces one actionable warning rather than a silently wrong layout.
    /// </description></item>
    /// </list>
    /// </summary>
    internal static class VerticalHideoutSignature
    {
        private const float Tolerance = 0.001f;

        /// <summary>
        /// Matches <c>Patch_AreasPanel_Awake.MakeVertical</c>: pivot (0,0), anchorMin (0,0),
        /// anchorMax (0,1) - pinned to the left edge and stretched vertically.
        /// </summary>
        public static bool IsAreasPanelVertical(RectTransform rect)
        {
            return rect != null
                   && Same(rect.pivot, new Vector2(0f, 0f))
                   && Same(rect.anchorMin, new Vector2(0f, 0f))
                   && Same(rect.anchorMax, new Vector2(0f, 1f));
        }

        /// <summary>
        /// Matches the bottom-left point anchoring Vertical Hideout applies to the hideout overlay
        /// buttons and to <c>ChangeLightPanel</c>: pivot / anchorMin / anchorMax all (0,0).
        /// </summary>
        public static bool IsBottomLeftPinned(RectTransform rect)
        {
            return rect != null
                   && Same(rect.pivot, Vector2.zero)
                   && Same(rect.anchorMin, Vector2.zero)
                   && Same(rect.anchorMax, Vector2.zero);
        }

        private static bool Same(Vector2 a, Vector2 b)
        {
            return Mathf.Abs(a.x - b.x) < Tolerance && Mathf.Abs(a.y - b.y) < Tolerance;
        }
    }

    /// <summary>
    /// Corrects the vertical module list.
    ///
    /// <para>
    /// Vertical Hideout's <c>Patch_AreasPanel_Awake</c> re-anchors this panel to the canvas' left
    /// edge with <c>offsetMin = (10, 30)</c> and <c>offsetMax = (360, -50)</c>. Those X values are
    /// measured from the canvas' left edge, which on a wider-than-16:9 canvas is further out than the
    /// layout was designed for, so the list drifts away from the rest of the hideout UI.
    /// </para>
    ///
    /// <para>
    /// This postfix targets the same <c>AreasPanel.Awake</c> that Vertical Hideout patches and runs at
    /// <see cref="Priority.Last"/> so it observes the parent mod's finished values. Everything nested
    /// inside the panel - the scroll view, the module rows and the category tabs Vertical Hideout
    /// injects - is a child of this RectTransform and follows it automatically, which is why no
    /// additional patches are needed for them.
    /// </para>
    /// </summary>
    internal sealed class AreasPanelUltrawidePatch : ModulePatch
    {
        private static bool _warned;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(AreasPanel), nameof(AreasPanel.Awake));
        }

        [PatchPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void PatchPostfix(AreasPanel __instance)
        {
            try
            {
                RectTransform rect = __instance == null ? null : __instance.transform as RectTransform;
                if (rect == null)
                {
                    return;
                }

                if (rect.GetComponent<UltrawideShift>() == null && Plugin.ShouldDumpHierarchy)
                {
                    HierarchyDumper.DumpAround(rect, "AreasPanel");
                }

                if (!VerticalHideoutSignature.IsAreasPanelVertical(rect))
                {
                    if (!_warned)
                    {
                        _warned = true;
                        Log.Warning(
                            "AreasPanel is not anchored the way Vertical Hideout anchors it " +
                            "(expected pivot (0,0), anchorMin (0,0), anchorMax (0,1)). " +
                            "Vertical Hideout may have failed to apply its layout, or changed it. " +
                            "Skipping the ultrawide correction for the module list.");
                    }

                    return;
                }

                UltrawideShift.Attach(rect, UltrawideShift.ShiftMode.Offsets, "AreasPanel");
            }
            catch (Exception e)
            {
                Log.Exception("AreasPanel ultrawide correction failed", e);
            }
        }
    }

    /// <summary>
    /// Corrects the four hideout overlay buttons (night vision, change light, customization,
    /// generator).
    ///
    /// <para>
    /// Vertical Hideout's <c>Patch_HideoutScreenOverlay_Awake</c> point-anchors them to the canvas'
    /// bottom-left corner at <c>anchoredPosition = (380 + 75 * i, 40)</c>. The X start of 380 is
    /// deliberately just past the module list's right edge at 360, so the buttons must move by the
    /// same amount as the list or the cluster comes apart.
    /// </para>
    /// </summary>
    internal sealed class HideoutScreenOverlayUltrawidePatch : ModulePatch
    {
        private static readonly string[] ButtonLabels =
        {
            "NightVisionButton", "ChangeLightButton", "CustomizationButton", "GeneratorButton"
        };

        private static bool _warned;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(HideoutScreenOverlay), nameof(HideoutScreenOverlay.Awake));
        }

        [PatchPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void PatchPostfix(HideoutScreenOverlay __instance)
        {
            try
            {
                if (__instance == null)
                {
                    return;
                }

                // Diagnostics only. The module detail window (AreaScreenSubstrate) is instantiated
                // into this container and keeps its prefab X - Vertical Hideout only changes its Y.
                // Nothing here is modified; dumping it means the detail-window region can be
                // diagnosed from a user's log without adding a patch for it.
                if (Plugin.ShouldDumpHierarchy && __instance._areaScreenContainer != null)
                {
                    HierarchyDumper.DumpAround(__instance._areaScreenContainer, "AreaScreenContainer (not modified)");
                }

                // Same fields, in the same order, that Vertical Hideout repositions.
                // ChangeLightButton derives from ComplementaryButton, so one array type covers all four.
                ComplementaryButton[] buttons =
                {
                    __instance._nightVisionButton,
                    __instance._changeLightButton,
                    __instance._customizationButton,
                    __instance._generatorButton
                };

                for (int i = 0; i < buttons.Length; i++)
                {
                    RectTransform rect = buttons[i] == null ? null : buttons[i].transform as RectTransform;
                    if (rect == null)
                    {
                        continue;
                    }

                    if (rect.GetComponent<UltrawideShift>() == null && Plugin.ShouldDumpHierarchy)
                    {
                        HierarchyDumper.DumpAround(rect, ButtonLabels[i]);
                    }

                    if (!VerticalHideoutSignature.IsBottomLeftPinned(rect))
                    {
                        if (!_warned)
                        {
                            _warned = true;
                            Log.Warning(
                                "Hideout overlay buttons are not anchored the way Vertical Hideout anchors them " +
                                "(expected pivot / anchorMin / anchorMax all (0,0)). " +
                                "Skipping the ultrawide correction for the overlay buttons.");
                        }

                        continue;
                    }

                    UltrawideShift.Attach(rect, UltrawideShift.ShiftMode.AnchoredPosition, ButtonLabels[i]);
                }
            }
            catch (Exception e)
            {
                Log.Exception("Hideout overlay button ultrawide correction failed", e);
            }
        }
    }

    /// <summary>
    /// Corrects the lighting-level picker.
    ///
    /// <para>
    /// Vertical Hideout's <c>Patch_ChangeLightPanel_Show</c> point-anchors this panel to the canvas'
    /// bottom-left corner at <c>anchoredPosition = (35, 60)</c> and replaces its layout group with a
    /// staircase one.
    /// </para>
    ///
    /// <para>
    /// Unlike the other two targets this hooks <c>Show</c>, not <c>Awake</c>, so it runs again every
    /// time the panel is opened on the same instance. Vertical Hideout guards its own body by
    /// destroying the <c>HorizontalLayoutGroup</c> it keys off, but this add-on has no such natural
    /// guard - which is exactly why <see cref="UltrawideShift"/> stores the baseline once and assigns
    /// <c>base + shift</c> absolutely instead of nudging the current value. Repeated opens therefore
    /// converge on the same position rather than walking the panel across the screen.
    /// </para>
    /// </summary>
    internal sealed class ChangeLightPanelUltrawidePatch : ModulePatch
    {
        private static bool _warned;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ChangeLightPanel), nameof(ChangeLightPanel.Show));
        }

        [PatchPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void PatchPostfix(ChangeLightPanel __instance)
        {
            try
            {
                RectTransform rect = __instance == null ? null : __instance.transform as RectTransform;
                if (rect == null)
                {
                    return;
                }

                if (rect.GetComponent<UltrawideShift>() == null && Plugin.ShouldDumpHierarchy)
                {
                    HierarchyDumper.DumpAround(rect, "ChangeLightPanel");
                }

                if (!VerticalHideoutSignature.IsBottomLeftPinned(rect))
                {
                    if (!_warned)
                    {
                        _warned = true;
                        Log.Warning(
                            "ChangeLightPanel is not anchored the way Vertical Hideout anchors it " +
                            "(expected pivot / anchorMin / anchorMax all (0,0)). " +
                            "Skipping the ultrawide correction for the lighting panel.");
                    }

                    return;
                }

                UltrawideShift.Attach(rect, UltrawideShift.ShiftMode.AnchoredPosition, "ChangeLightPanel");
            }
            catch (Exception e)
            {
                Log.Exception("ChangeLightPanel ultrawide correction failed", e);
            }
        }
    }
}
