using System;
using UnityEngine;

namespace CutNFold
{
    internal sealed class PaperTask
    {
        private const float RequiredPercent = 80f;
        public readonly string Name;
        public readonly string Hint;
        public readonly int RequiredFolds;
        public readonly int RequiredCuts;
        public readonly PaperLayer Target;

        public PaperTask(string name, string hint, int folds, int cuts, params Vector2[] outline)
        {
            Name = name;
            Hint = hint;
            RequiredFolds = folds;
            RequiredCuts = cuts;
            Target = new PaperLayer();
            Target.Faces.Add(Array.ConvertAll(outline, point => new PaperVertex(point, point)));
        }

        public float CalculateSolutionPercent(PaperLayer sheet) =>
            Mathf.Clamp01(GeometryCalculator.SilhouetteOverlap(sheet, Target.Faces[0])) * 100f;

        public bool IsSolved(float solutionPercent, int fragmentCount) =>
            fragmentCount == 1 && solutionPercent > RequiredPercent;
    }
}
