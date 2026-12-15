using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CutNFold
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class PaperGraphic : MaskableGraphic
    {
        private static readonly Color32 Front = new(252, 250, 244, 255);
        private static readonly Color32 FoldedFront = new(255, 240, 230, 255);
        private static readonly Color32 Back = new(247, 173, 202, 255);
        private static readonly Color32 Pink = new(244, 142, 183, 255);
        private static readonly Color32 TargetTint = new(242, 120, 171, 106);
        private static readonly Color32 PaperShadow = new(150, 95, 57, 78);
        private static readonly Color32 FoldColor = new(159, 53, 98, 255);
        private static readonly Color32 CutColor = new(130, 49, 79, 255);

        private IReadOnlyList<PaperLayer> layers;
        private Rect paperBounds = Rect.MinMaxRect(-1.14f, -1.14f, 1.14f, 1.14f);
        private PaperLayer target;
        private bool targetOnly;
        private bool comparing;
        private bool solved;
        private bool thumbnail;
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

        public void SetComparison(PaperLayer targetLayer, bool goal, bool hasResult, bool isSolved)
        {
            target = targetLayer;
            targetOnly = goal;
            comparing = hasResult;
            solved = isSolved;
            SetVerticesDirty();
        }

        public void SetThumbnail(PaperLayer shape)
        {
            thumbnail = true;
            target = shape;
            Vector2 min = new(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new(float.NegativeInfinity, float.NegativeInfinity);
            ExpandBounds(shape.Faces[0], ref min, ref max);
            Vector2 padding = (max - min) * 0.02f;
            paperBounds = new Rect(min - padding, max - min + 2 * padding);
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

            float halfSize = Mathf.Max(max.x - min.x, max.y - min.y) / 2 + 0.33f;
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
            return Vector2.Scale(local - rectTransform.rect.center,
                new Vector2(paperBounds.width / rectTransform.rect.width,
                    paperBounds.height / rectTransform.rect.height)) + paperBounds.center;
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

        private Vector2 ToLocal(Vector2 point) => rectTransform.rect.center +
            Vector2.Scale(point - paperBounds.center, new Vector2(rectTransform.rect.width / paperBounds.width,
                rectTransform.rect.height / paperBounds.height));

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (thumbnail || targetOnly)
            {
                DrawTarget(mesh, Pink);
                return;
            }
            if (layers == null) return;

            DrawPaperEdge(mesh);
            for (int i = 0; i < layers.Count; i++)
                DrawLayer(mesh, layers[i], i == 0);

            if (showGuides) DrawGuides(mesh);
            if (previewVisible) DrawPreview(mesh);
            if (comparing) DrawTarget(mesh, TargetTint);
        }

        private void DrawPaperEdge(VertexHelper mesh)
        {
            if (solved) return;
            foreach (PaperVertex[] face in layers[0].Faces)
            {
                if (comparing) DrawOutline(mesh, face, 2.4f);
                else DrawFace(mesh, face, PaperShadow, new Vector2(1.5f, -2));
            }
        }

        private void DrawTarget(VertexHelper mesh, Color32 fill)
        {
            if (target == null) return;
            foreach (PaperVertex[] face in target.Faces)
            {
                DrawFace(mesh, face, fill);
                DrawOutline(mesh, face, 1.6f);
            }
        }

        private void DrawOutline(VertexHelper mesh, PaperVertex[] face, float width)
        {
            for (int i = 0; i < face.Length; i++)
                Stroke(mesh, ToLocal(face[i].Position), ToLocal(face[(i + 1) % face.Length].Position), width, FoldColor);
        }

        private void DrawLayer(VertexHelper mesh, PaperLayer layer, bool bottom)
        {
            Color32 tint = solved ? Pink : LayerColor(layer, bottom);
            foreach (PaperVertex[] face in layer.Faces)
                DrawFace(mesh, face, tint);

            foreach (PaperCut cut in layer.Cuts)
                Stroke(mesh, ToLocal(cut.Start.Position), ToLocal(cut.End.Position), 1.3f, CutColor);
        }

        private static Color32 LayerColor(PaperLayer layer, bool bottom)
        {
            if (layer.Back) return Back;
            return bottom ? Front : FoldedFront;
        }

        private void DrawFace(VertexHelper mesh, PaperVertex[] face, Color32 tint, Vector2 offset = default)
        {
            int first = mesh.currentVertCount;
            foreach (PaperVertex vertex in face)
                mesh.AddVert(ToLocal(vertex.Position) + offset, tint, Vector2.zero);
            for (int i = 1; i < face.Length - 1; i++)
                mesh.AddTriangle(first, first + i + 1, first + i);
        }

        private void DrawGuides(VertexHelper mesh)
        {
            var dotColor = new Color32(155, 136, 114, 132);
            for (int y = -2; y <= 2; y++)
            {
                for (int x = -2; x <= 2; x++)
                {
                    Vector2 center = ToLocal(new Vector2(x, y) * 0.5f);
                    const float radius = 1.35f;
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

            DrawFoldPreview(mesh, start, direction);
        }

        private void DrawFoldPreview(VertexHelper mesh, Vector2 start, Vector2 direction)
        {
            Vector2 min = ToLocal(-Vector2.one);
            Vector2 max = ToLocal(Vector2.one);
            Rect rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            float first = float.NegativeInfinity;
            float last = float.PositiveInfinity;
            if (!GeometryCalculator.ClipLineToRect(rect, start, direction, ref first, ref last)) return;
            for (float distance = first; distance < last; distance += 8)
                Stroke(mesh, start + direction * distance,
                    start + direction * Mathf.Min(distance + 4.5f, last), 1.5f, FoldColor);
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
