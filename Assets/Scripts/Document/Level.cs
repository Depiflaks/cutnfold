using System;
using UnityEngine;

namespace CutNFold
{
    internal sealed class Level
    {
        private const float RequiredPercent = 80f;
        public readonly string Name;
        public readonly string Hint;
        public readonly int MaxFolds;
        public readonly int MaxCuts;
        public readonly PaperLayer Target;

        private Level(string name, string hint, int folds, int cuts, params Vector2[] outline)
        {
            Name = name;
            Hint = hint;
            MaxFolds = folds;
            MaxCuts = cuts;
            Target = new PaperLayer();
            Target.Faces.Add(Array.ConvertAll(outline, point => new PaperVertex(point, point)));
        }

        public static Level[] CreateLevels()
        {
            return new[]
            {
                new Level("Равнобедренный треугольник",
                    "1. Сложите по центру снизу вверх.\n" +
                    "2. Разрежьте стопку от верхнего левого угла к нижнему правому.\n" +
                    "3. Оставьте нижнюю часть и разверните её.",
                    1, 3, new(-1, -1), new(1, -1), new(0, 1)),
                new Level("Ромб",
                    "1. Сложите по центру вверх, затем влево.\n" +
                    "2. Разрежьте от середины левого края к нижнему правому углу стопки.\n" +
                    "3. Оставьте нижнюю левую часть и разверните её.",
                    2, 3, new(-1, 0), new(0, -0.5f), new(1, 0), new(0, 0.5f))
            };
        }

        public float CalculateSolutionPercent(PaperLayer sheet) =>
            Mathf.Clamp01(GeometryCalculator.SilhouetteOverlap(sheet, Target.Faces[0])) * 100f;

        public bool IsSolved(float solutionPercent, int fragmentCount) =>
            fragmentCount == 1 && solutionPercent > RequiredPercent;
    }
}
