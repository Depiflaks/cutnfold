using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CutNFold
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class PaperGraphic : MaskableGraphic
    {
        private static readonly Color32 Front = new(255, 255, 255, 255);
        private static readonly Color32 FoldedFront = new(221, 234, 251, 255);
        private static readonly Color32 Back = new(186, 212, 247, 255);
        private static readonly Color32 Slit = new(89, 107, 130, 255);
        private static readonly Color32 TargetTint = new(28, 87, 161, 130);
        public static readonly Color32 FoldColor = new(28, 87, 161, 255);
        public static readonly Color32 CutColor = new(167, 55, 45, 255);

        private IReadOnlyList<PaperLayer> layers;
        private Rect paperBounds = Rect.MinMaxRect(-1.14f, -1.14f, 1.14f, 1.14f);
        private PaperLayer target;
        private bool showGuides;
        private bool previewVisible;
        private Vector2 previewStart;
        private Vector2 previewEnd;
        private PaperMode previewMode;

        public void SetPaper(IReadOnlyList<PaperLayer> currentLayers, bool showGuides)
        {
            layers = currentLayers;
            this.showGuides = showGuides;
            paperBounds = CalculatePaperBounds();
            SetVerticesDirty();
        }

        public void SetTarget(PaperLayer targetLayer)
        {
            if (target == targetLayer) return;
            target = targetLayer;
            SetVerticesDirty();
        }

        private Rect CalculatePaperBounds()
        {
            Vector2 min = -Vector2.one;
            Vector2 max = Vector2.one;
            foreach (PaperLayer layer in layers)
            {
                foreach (PaperVertex[] face in layer.Faces)
                    ExpandBounds(face, ref min, ref max);
            }

            float halfSize = Mathf.Max(max.x - min.x, max.y - min.y) / 2 + 0.26f;
            Vector2 center = (min + max) / 2;
            return new Rect(center - Vector2.one * halfSize, Vector2.one * (2 * halfSize));
        }

        private static void ExpandBounds(PaperVertex[] face, ref Vector2 min, ref Vector2 max)
        {
            foreach (PaperVertex vertex in face)
            {
                min = Vector2.Min(min, vertex.Position);
                max = Vector2.Max(max, vertex.Position);
            }
        }

        public Vector2 ToPaper(Vector2 screenPoint)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, null, out Vector2 local);
            return (local - rectTransform.rect.center) / Scale + paperBounds.center;
        }

        public void Preview(bool visible, Vector2 start = default, Vector2 end = default, PaperMode mode = default)
        {
            if (previewVisible == visible && (!visible ||
                (previewStart == start && previewEnd == end && previewMode == mode))) return;
            previewVisible = visible;
            previewStart = start;
            previewEnd = end;
            previewMode = mode;
            SetVerticesDirty();
        }

        private float Scale => rectTransform.rect.width / paperBounds.width;
        private Vector2 ToLocal(Vector2 point) => rectTransform.rect.center + (point - paperBounds.center) * Scale;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (layers == null) return;

            for (int i = 0; i < layers.Count; i++)
                DrawLayer(mesh, layers[i], i == 0);

            if (showGuides) DrawGuides(mesh);
            if (previewVisible) DrawPreview(mesh);
            if (target != null)
            {
                foreach (PaperVertex[] face in target.Faces)
                    DrawFace(mesh, face, TargetTint);
            }
        }

        private void DrawLayer(VertexHelper mesh, PaperLayer layer, bool bottom)
        {
            Color32 tint = LayerColor(layer, bottom);
            foreach (PaperVertex[] face in layer.Faces)
                DrawFace(mesh, face, tint);

            foreach (PaperCut cut in layer.Cuts)
                Stroke(mesh, ToLocal(cut.Start.Position), ToLocal(cut.End.Position), 2f, Slit);
        }

        private static Color32 LayerColor(PaperLayer layer, bool bottom)
        {
            if (layer.Back) return Back;
            return bottom ? Front : FoldedFront;
        }

        private void DrawFace(VertexHelper mesh, PaperVertex[] face, Color32 tint)
        {
            int first = mesh.currentVertCount;
            foreach (PaperVertex vertex in face)
                mesh.AddVert(ToLocal(vertex.Position), tint, Vector2.zero);
            for (int i = 1; i < face.Length - 1; i++)
                mesh.AddTriangle(first, first + i + 1, first + i);
        }

        private void DrawGuides(VertexHelper mesh)
        {
            var dotColor = new Color32(100, 123, 151, 145);
            for (int y = -2; y <= 2; y++)
            {
                for (int x = -2; x <= 2; x++)
                {
                    Vector2 center = ToLocal(new Vector2(x, y) * 0.5f);
                    float radius = x == 0 || y == 0 ? 2.5f : 1.5f;
                    Quad(mesh, center + Vector2.up * radius, center + Vector2.right * radius,
                        center + Vector2.down * radius, center + Vector2.left * radius, dotColor);
                }
            }
        }

        private void DrawPreview(VertexHelper mesh)
        {
            Vector2 direction = (previewEnd - previewStart).normalized;
            if (direction == Vector2.zero) return;
            Vector2 start = ToLocal(previewStart);
            Vector2 end = ToLocal(previewEnd);

            if (previewMode == PaperMode.Cut)
            {
                Stroke(mesh, start, end, 2f, CutColor);
                return;
            }

            DrawFoldPreview(mesh, start, end, direction);
        }

        private void DrawFoldPreview(VertexHelper mesh, Vector2 start, Vector2 end, Vector2 direction)
        {
            Rect rect = rectTransform.rect;
            rect = Rect.MinMaxRect(rect.xMin + 3, rect.yMin + 3, rect.xMax - 3, rect.yMax - 3);
            float first = float.NegativeInfinity;
            float last = float.PositiveInfinity;
            if (!GeometryCalculator.ClipLineToRect(rect, start, direction, ref first, ref last)) return;
            for (float distance = first; distance < last; distance += 14)
                Stroke(mesh, start + direction * distance,
                    start + direction * Mathf.Min(distance + 8, last), 2.5f, FoldColor);
            Vector2 normal = new(-direction.y, direction.x);
            Stroke(mesh, end - direction * 11 + normal * 5, end, 2.5f, FoldColor);
            Stroke(mesh, end - direction * 11 - normal * 5, end, 2.5f, FoldColor);
        }

        private static void Stroke(VertexHelper mesh, Vector2 a, Vector2 b, float width, Color32 tint)
        {
            Vector2 direction = (b - a).normalized;
            Vector2 edge = new Vector2(-direction.y, direction.x) * (width / 2);
            Quad(mesh, a + edge, b + edge, b - edge, a - edge, tint);
        }

        private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
        {
            int first = mesh.currentVertCount;
            mesh.AddVert(a, tint, Vector2.zero);
            mesh.AddVert(b, tint, Vector2.zero);
            mesh.AddVert(c, tint, Vector2.zero);
            mesh.AddVert(d, tint, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
