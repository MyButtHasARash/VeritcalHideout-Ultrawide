using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace VerticalHideout.Ultrawide
{
    /// <summary>
    /// Diagnostic dump of the hideout canvas and the RectTransform chain around the patched
    /// elements. Enabled with the "Dump UI hierarchy" config switch; runs once per hideout open so it
    /// stays readable. Exists so future layout problems can be diagnosed from a user's log without
    /// guessing at the scene graph.
    /// </summary>
    internal static class HierarchyDumper
    {
        private const int MaxDepth = 24;

        public static void DumpAround(RectTransform rect, string label)
        {
            if (rect == null)
            {
                return;
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("---- hierarchy dump: " + label + " ----");

            Canvas canvas = rect.GetComponentInParent<Canvas>(true);
            Canvas root = canvas != null ? canvas.rootCanvas : null;
            RectTransform canvasRect = (root != null ? root.transform : null) as RectTransform;

            if (root != null && canvasRect != null)
            {
                sb.AppendFormat("canvas '{0}' renderMode={1} scaleFactor={2:0.####} rect={3}\n",
                    root.name, root.renderMode, root.scaleFactor, canvasRect.rect);

                CanvasScaler scaler = root.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    sb.AppendFormat(
                        "canvasScaler mode={0} scaleFactor={1:0.####} referenceResolution={2} " +
                        "screenMatchMode={3} matchWidthOrHeight={4:0.##} referencePixelsPerUnit={5:0.##}\n",
                        scaler.uiScaleMode, scaler.scaleFactor, scaler.referenceResolution,
                        scaler.screenMatchMode, scaler.matchWidthOrHeight, scaler.referencePixelsPerUnit);
                }
                else
                {
                    sb.AppendLine("canvasScaler: none on root canvas");
                }
            }
            else
            {
                sb.AppendLine("canvas: not found above target");
            }

            sb.AppendLine(UltrawideLayout.GetMetrics(rect).ToString());
            sb.AppendLine("chain (target first, root canvas last):");

            Transform current = rect;
            int depth = 0;
            while (current != null && depth < MaxDepth)
            {
                sb.Append("  ").Append(depth).Append(": ").Append(Describe(current)).Append('\n');

                if (canvasRect != null && current == canvasRect)
                {
                    break;
                }

                current = current.parent;
                depth++;
            }

            sb.Append("---- end dump: ").Append(label).Append(" ----");
            Log.Info(sb.ToString());
        }

        private static string Describe(Transform transform)
        {
            RectTransform rect = transform as RectTransform;
            if (rect == null)
            {
                return string.Format("{0} [not a RectTransform] active={1}",
                    transform.name, transform.gameObject.activeInHierarchy);
            }

            return string.Format(
                "{0} active={1} anchorMin={2} anchorMax={3} pivot={4} anchoredPos={5} " +
                "sizeDelta={6} offsetMin={7} offsetMax={8} rect={9} lossyScale={10:0.####}",
                rect.name, rect.gameObject.activeInHierarchy, rect.anchorMin, rect.anchorMax,
                rect.pivot, rect.anchoredPosition, rect.sizeDelta, rect.offsetMin, rect.offsetMax,
                rect.rect, rect.lossyScale.x);
        }
    }
}
