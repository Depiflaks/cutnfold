using UnityEngine;
using UnityEngine.UI;

namespace CutNFold
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class FoldPreviewGraphic : MaskableGraphic
    {
        private Vector2 screenStart;
        private Vector2 screenEnd;

        public void SetLine(Vector2 start, Vector2 end)
        {
            if (screenStart == start && screenEnd == end) return;
            screenStart = start;
            screenEnd = end;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (screenStart == screenEnd) return;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenStart, null, out Vector2 start);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenEnd, null, out Vector2 end);
            Vector2 direction = (end - start).normalized;
            if (direction == Vector2.zero) return;

            float first = float.NegativeInfinity;
            float last = float.PositiveInfinity;
            if (!GeometryCalculator.ClipLineToRect(rectTransform.rect, start, direction, ref first, ref last)) return;
            for (float distance = first; distance < last; distance += 8)
                PaperGraphic.Stroke(mesh, start + direction * distance,
                    start + direction * Mathf.Min(distance + 4.5f, last), 1.5f, PaperGraphic.FoldColor);
        }
    }
}
