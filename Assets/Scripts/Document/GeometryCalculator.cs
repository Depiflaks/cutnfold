using System;
using System.Collections.Generic;
using UnityEngine;

namespace CutNFold
{
    internal sealed class PaperLayer
    {
        public readonly List<PaperVertex[]> Faces = new();
        public readonly List<PaperCut> Cuts = new();
        public readonly bool Back;

        public PaperLayer(bool back = false) => Back = back;
    }

    internal sealed class PaperFragment
    {
        public readonly HashSet<PaperVertex[]> Faces = new();
    }

    internal readonly struct PaperVertex
    {
        public readonly Vector2 Position;
        public readonly Vector2 Flat;

        public PaperVertex(Vector2 position, Vector2 flat)
        {
            Position = position;
            Flat = flat;
        }

        public static PaperVertex Lerp(PaperVertex a, PaperVertex b, float t) =>
            new(Vector2.LerpUnclamped(a.Position, b.Position, t), Vector2.LerpUnclamped(a.Flat, b.Flat, t));
    }

    internal readonly struct PaperCut
    {
        public readonly PaperVertex Start;
        public readonly PaperVertex End;

        public PaperCut(PaperVertex start, PaperVertex end)
        {
            Start = start;
            End = end;
        }
    }

    internal sealed class GeometryCalculator
    {
        private const float MinimumDoubleArea = 0.000002f;
        private const float EdgeTolerance = 0.0001f;
        private List<PaperLayer> layers = new();

        public IReadOnlyList<PaperLayer> CurrentLayers => layers;

        public GeometryCalculator() => Reset();

        public static bool ClipLineToRect(Rect bounds, Vector2 start, Vector2 direction, ref float first, ref float last)
        {
            return ClipLineToRange(start.x, direction.x, bounds.xMin, bounds.xMax, ref first, ref last) &&
                ClipLineToRange(start.y, direction.y, bounds.yMin, bounds.yMax, ref first, ref last);
        }

        private static bool ClipLineToRange(float start, float direction, float min, float max,
            ref float first, ref float last)
        {
            if (direction == 0) return start >= min && start <= max;
            float near = (min - start) / direction;
            float far = (max - start) / direction;
            first = Mathf.Max(first, Mathf.Min(near, far));
            last = Mathf.Min(last, Mathf.Max(near, far));
            return first < last;
        }

        public void Reset()
        {
            var sheet = new PaperLayer();
            sheet.Faces.Add(new[]
            {
                new PaperVertex(new(-1, -1), new(-1, -1)),
                new PaperVertex(new(1, -1), new(1, -1)),
                new PaperVertex(new(1, 1), new(1, 1)),
                new PaperVertex(new(-1, 1), new(-1, 1))
            });
            layers = new List<PaperLayer> { sheet };
        }

        public bool Fold(Vector2 start, Vector2 end)
        {
            Vector2 direction = (end - start).normalized;
            Vector2 left = new(-direction.y, direction.x);
            var stationary = new List<PaperLayer>();
            var folded = new List<PaperLayer>();

            foreach (PaperLayer layer in layers)
            {
                var right = new PaperLayer(layer.Back);
                var reflected = new PaperLayer(!layer.Back);
                FoldLayer(layer, start, left, right, reflected);

                if (right.Faces.Count > 0) stationary.Add(right);
                if (reflected.Faces.Count > 0) folded.Add(reflected);
            }

            if (folded.Count == 0) return false;
            folded.Reverse();
            stationary.AddRange(folded);
            layers = stationary;
            return true;
        }

        private static void FoldLayer(PaperLayer layer, Vector2 start, Vector2 left,
            PaperLayer right, PaperLayer reflected)
        {
            foreach (PaperVertex[] face in layer.Faces)
                FoldFace(face, start, left, right, reflected);

            foreach (PaperCut cut in layer.Cuts)
            {
                if (ClipCut(cut, start, -left, out PaperCut fixedCut)) right.Cuts.Add(fixedCut);
                if (!ClipCut(cut, start, left, out PaperCut movingCut)) continue;
                reflected.Cuts.Add(new PaperCut(Reflect(movingCut.Start, start, left),
                    Reflect(movingCut.End, start, left)));
            }
        }

        private static void FoldFace(PaperVertex[] face, Vector2 start, Vector2 left,
            PaperLayer right, PaperLayer reflected)
        {
            PaperVertex[] leftFace = Clip(face, start, left);
            if (leftFace == null)
            {
                right.Faces.Add(face);
                return;
            }

            PaperVertex[] rightFace = Clip(face, start, -left);
            if (rightFace != null) right.Faces.Add(rightFace);

            for (int i = 0; i < leftFace.Length; i++)
                leftFace[i] = Reflect(leftFace[i], start, left);

            Array.Reverse(leftFace);
            reflected.Faces.Add(leftFace);
        }

        public bool Cut(Vector2 start, Vector2 end)
        {
            bool changed = false;
            foreach (PaperLayer layer in layers)
                changed |= CutLayer(layer, start, end);

            return changed;
        }

        private static bool CutLayer(PaperLayer layer, Vector2 start, Vector2 end)
        {
            bool changed = false;
            for (int i = layer.Faces.Count - 1; i >= 0; i--)
            {
                if (!CutFace(layer.Faces[i], start, end, out PaperCut cut)) continue;
                Vector2 flatEdge = cut.End.Flat - cut.Start.Flat;
                float length = flatEdge.magnitude;
                if (!HasUncutSpan(cut.Start.Flat, flatEdge / length, 0, length, layer.Cuts)) continue;
                layer.Cuts.Add(cut);
                SplitFace(layer.Faces, i, cut);
                changed = true;
            }

            return changed;
        }

        private static void SplitFace(List<PaperVertex[]> faces, int index, PaperCut cut)
        {
            PaperVertex[] face = faces[index];
            Vector2 direction = (cut.End.Position - cut.Start.Position).normalized;
            Vector2 normal = new(-direction.y, direction.x);
            PaperVertex[] left = Clip(face, cut.Start.Position, normal);
            PaperVertex[] right = Clip(face, cut.Start.Position, -normal);
            if (left == null || right == null) return;
            faces[index] = left;
            faces.Add(right);
        }

        public List<PaperFragment> FindFragments()
        {
            var faces = new List<PaperVertex[]>();
            var cuts = new List<PaperCut>();
            foreach (PaperLayer layer in layers)
            {
                faces.AddRange(layer.Faces);
                cuts.AddRange(layer.Cuts);
            }

            var fragments = new List<PaperFragment>();
            var remaining = new HashSet<PaperVertex[]>(faces);
            foreach (PaperVertex[] face in faces)
            {
                if (!remaining.Remove(face)) continue;
                fragments.Add(CollectFragment(face, faces, remaining, cuts));
            }

            return fragments;
        }

        private static PaperFragment CollectFragment(PaperVertex[] first, List<PaperVertex[]> faces,
            HashSet<PaperVertex[]> remaining, List<PaperCut> cuts)
        {
            var fragment = new PaperFragment();
            var pending = new Queue<PaperVertex[]>();
            pending.Enqueue(first);
            while (pending.Count > 0)
            {
                PaperVertex[] current = pending.Dequeue();
                fragment.Faces.Add(current);
                foreach (PaperVertex[] other in faces)
                {
                    if (!remaining.Contains(other) || !ShareUncutEdge(current, other, cuts)) continue;
                    remaining.Remove(other);
                    pending.Enqueue(other);
                }
            }

            return fragment;
        }

        public void KeepFragment(PaperFragment fragment)
        {
            var keptLayers = new List<PaperLayer>();
            foreach (PaperLayer layer in layers)
            {
                PaperLayer kept = KeepLayerFaces(layer, fragment);
                if (kept.Faces.Count > 0) keptLayers.Add(kept);
            }

            layers = keptLayers;
        }

        private static PaperLayer KeepLayerFaces(PaperLayer layer, PaperFragment fragment)
        {
            var kept = new PaperLayer(layer.Back);
            foreach (PaperVertex[] face in layer.Faces)
            {
                if (!fragment.Faces.Contains(face)) continue;
                kept.Faces.Add(face);
                foreach (PaperCut cut in layer.Cuts)
                {
                    if (ClipCutToFace(cut, face, out PaperCut clipped, EdgeTolerance))
                        kept.Cuts.Add(clipped);
                }
            }

            return kept;
        }

        public PaperVertex[] FindVisibleFace(Vector2 point)
        {
            for (int i = layers.Count - 1; i >= 0; i--)
            {
                List<PaperVertex[]> faces = layers[i].Faces;
                for (int j = faces.Count - 1; j >= 0; j--)
                    if (ContainsPoint(faces[j], point)) return faces[j];
            }

            return null;
        }

        private static bool ContainsPoint(PaperVertex[] face, Vector2 point)
        {
            Vector2 previous = face[^1].Position;
            foreach (PaperVertex vertex in face)
            {
                if (Cross(vertex.Position - previous, point - previous) < 0) return false;
                previous = vertex.Position;
            }

            return true;
        }

        private static bool ShareUncutEdge(PaperVertex[] first, PaperVertex[] second, List<PaperCut> cuts)
        {
            Vector2 start = first[^1].Flat;
            foreach (PaperVertex vertex in first)
            {
                if (HasSharedUncutSpan(start, vertex.Flat, second, cuts)) return true;
                start = vertex.Flat;
            }

            return false;
        }

        private static bool HasSharedUncutSpan(Vector2 start, Vector2 end, PaperVertex[] face, List<PaperCut> cuts)
        {
            Vector2 edge = end - start;
            float length = edge.magnitude;
            if (length <= EdgeTolerance) return false;

            Vector2 axis = edge / length;
            Vector2 previous = face[^1].Flat;
            foreach (PaperVertex vertex in face)
            {
                Vector2 a = previous - start;
                Vector2 b = vertex.Flat - start;
                previous = vertex.Flat;
                if (Mathf.Abs(Cross(axis, a)) > EdgeTolerance ||
                    Mathf.Abs(Cross(axis, b)) > EdgeTolerance) continue;
                float from = Vector2.Dot(axis, a);
                float to = Vector2.Dot(axis, b);
                float min = Mathf.Max(0, Mathf.Min(from, to));
                float max = Mathf.Min(length, Mathf.Max(from, to));
                if (max - min > EdgeTolerance && HasUncutSpan(start, axis, min, max, cuts)) return true;
            }

            return false;
        }

        private static bool HasUncutSpan(Vector2 start, Vector2 axis, float min, float max, List<PaperCut> cuts)
        {
            while (max - min > EdgeTolerance)
            {
                float covered = min;
                foreach (PaperCut cut in cuts)
                {
                    Vector2 a = cut.Start.Flat - start;
                    Vector2 b = cut.End.Flat - start;
                    if (Mathf.Abs(Cross(axis, a)) > EdgeTolerance ||
                        Mathf.Abs(Cross(axis, b)) > EdgeTolerance) continue;
                    float from = Vector2.Dot(axis, a);
                    float to = Vector2.Dot(axis, b);
                    if (Mathf.Min(from, to) <= min + EdgeTolerance)
                        covered = Mathf.Max(covered, Mathf.Max(from, to));
                }

                if (covered <= min) return true;
                min = covered;
            }

            return false;
        }

        private static bool CutFace(PaperVertex[] face, Vector2 start, Vector2 end, out PaperCut cut)
        {
            var line = new PaperCut(new PaperVertex(start, start), new PaperVertex(end, end));
            if (!ClipCutToFace(line, face, out cut)) return false;

            PaperVertex origin = face[0];
            for (int i = 1; i < face.Length - 1; i++)
            {
                PaperVertex a = face[i];
                PaperVertex b = face[i + 1];
                float area = Cross(a.Position - origin.Position, b.Position - origin.Position);
                if (area <= MinimumDoubleArea) continue;

                cut = new PaperCut(MapToFlat(cut.Start.Position, origin, a, b, area),
                    MapToFlat(cut.End.Position, origin, a, b, area));
                return true;
            }

            return false;
        }

        private static PaperVertex MapToFlat(Vector2 point, PaperVertex origin, PaperVertex a, PaperVertex b, float area)
        {
            Vector2 offset = point - origin.Position;
            float weightA = Cross(offset, b.Position - origin.Position) / area;
            float weightB = Cross(a.Position - origin.Position, offset) / area;
            Vector2 flat = origin.Flat + (a.Flat - origin.Flat) * weightA + (b.Flat - origin.Flat) * weightB;
            return new PaperVertex(point, flat);
        }

        private static bool ClipCutToFace(PaperCut cut, PaperVertex[] face, out PaperCut clipped, float tolerance = 0)
        {
            clipped = cut;
            Vector2 previous = face[^1].Position;
            foreach (PaperVertex vertex in face)
            {
                Vector2 edge = vertex.Position - previous;
                Vector2 inward = new(-edge.y, edge.x);
                if (!ClipCut(clipped, previous, inward, out clipped, tolerance * edge.magnitude)) return false;
                previous = vertex.Position;
            }

            return true;
        }

        private static bool ClipCut(PaperCut cut, Vector2 point, Vector2 normal, out PaperCut clipped, float tolerance = 0)
        {
            PaperVertex start = cut.Start;
            PaperVertex end = cut.End;
            float startSide = Vector2.Dot(start.Position - point, normal);
            float endSide = Vector2.Dot(end.Position - point, normal);
            if (Mathf.Abs(startSide) < tolerance) startSide = 0;
            if (Mathf.Abs(endSide) < tolerance) endSide = 0;
            clipped = default;
            if (startSide < 0 && endSide < 0) return false;

            if (startSide < 0 || endSide < 0)
            {
                PaperVertex crossing = PaperVertex.Lerp(start, end, startSide / (startSide - endSide));
                if (startSide < 0) start = crossing;
                else end = crossing;
            }

            clipped = new PaperCut(start, end);
            return (end.Position - start.Position).sqrMagnitude > 0.000001f;
        }

        private static PaperVertex Reflect(PaperVertex vertex, Vector2 point, Vector2 normal) =>
            new(vertex.Position - 2 * Vector2.Dot(vertex.Position - point, normal) * normal, vertex.Flat);

        public PaperLayer UnfoldedShape()
        {
            var sheet = new PaperLayer();
            foreach (PaperLayer layer in layers)
            {
                foreach (PaperVertex[] face in layer.Faces)
                    sheet.Faces.Add(UnfoldFace(face));

                foreach (PaperCut cut in layer.Cuts)
                    sheet.Cuts.Add(new PaperCut(UnfoldVertex(cut.Start), UnfoldVertex(cut.End)));
            }

            return sheet;
        }

        private static PaperVertex[] UnfoldFace(PaperVertex[] face)
        {
            var flatFace = new PaperVertex[face.Length];
            for (int i = 0; i < face.Length; i++)
                flatFace[i] = UnfoldVertex(face[i]);
            if (SignedDoubleArea(flatFace) < 0) Array.Reverse(flatFace);
            return flatFace;
        }

        private static PaperVertex UnfoldVertex(PaperVertex vertex) => new(vertex.Flat, vertex.Flat);

        public void Unfold() => layers = new List<PaperLayer> { UnfoldedShape() };

        public static float SilhouetteOverlap(PaperLayer sheet, PaperVertex[] target)
        {
            float sheetArea = 0;
            float intersectionArea = 0;
            foreach (PaperVertex[] face in sheet.Faces)
            {
                sheetArea += SignedDoubleArea(face);
                intersectionArea += IntersectionDoubleArea(face, target);
            }

            return intersectionArea / (sheetArea + SignedDoubleArea(target) - intersectionArea);
        }

        private static float IntersectionDoubleArea(PaperVertex[] face, PaperVertex[] target)
        {
            Vector2 start = target[^1].Position;
            foreach (PaperVertex vertex in target)
            {
                Vector2 edge = vertex.Position - start;
                face = Clip(face, start, new Vector2(-edge.y, edge.x));
                if (face == null) return 0;
                start = vertex.Position;
            }

            return SignedDoubleArea(face);
        }

        private static PaperVertex[] Clip(PaperVertex[] face, Vector2 point, Vector2 normal)
        {
            var result = new List<PaperVertex>(face.Length + 1);
            PaperVertex previous = face[^1];
            float previousDistance = Vector2.Dot(previous.Position - point, normal);
            foreach (PaperVertex vertex in face)
            {
                float distance = Vector2.Dot(vertex.Position - point, normal);
                if ((distance > 0 && previousDistance < 0) || (distance < 0 && previousDistance > 0))
                {
                    float t = previousDistance / (previousDistance - distance);
                    result.Add(PaperVertex.Lerp(previous, vertex, t));
                }

                if (distance >= 0) result.Add(vertex);
                previous = vertex;
                previousDistance = distance;
            }

            return result.Count >= 3 && SignedDoubleArea(result) > MinimumDoubleArea ? result.ToArray() : null;
        }

        private static float SignedDoubleArea(IReadOnlyList<PaperVertex> face)
        {
            Vector2 origin = face[0].Position;
            float area = 0;
            for (int i = 1; i < face.Count - 1; i++)
                area += Cross(face[i].Position - origin, face[i + 1].Position - origin);
            return area;
        }

        public static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }
}
