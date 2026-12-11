using System.Collections.Generic;
using UnityEngine;

namespace CutNFold
{
    internal enum ActionType { Fold, Cut, Unfold, KeepFragment }

    internal readonly struct PaperAction
    {
        public readonly ActionType Type;
        public readonly Vector2 Start;
        public readonly Vector2 End;

        public PaperAction(ActionType type, Vector2 start = default, Vector2 end = default)
        {
            Type = type;
            Start = start;
            End = end;
        }
    }

    internal sealed class ActionHistory
    {
        private readonly List<PaperAction> actions = new();
        public IReadOnlyList<PaperAction> Actions => actions;
        public void Record(PaperAction action) => actions.Add(action);
        public void Clear() => actions.Clear();

        public bool Undo()
        {
            if (actions.Count == 0) return false;
            actions.RemoveAt(actions.Count - 1);
            return true;
        }
    }
}
