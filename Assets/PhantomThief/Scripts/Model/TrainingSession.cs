using System;

namespace PhantomThief
{
    // A practice lock has its own scratch marks and no attempt budget.
    public sealed class TrainingSession
    {
        private readonly bool[,] marked = new bool[3, 4];
        private GuideRules guide;
        public string Input { get; private set; } = string.Empty;
        public int Mistakes { get; private set; }
        public bool Solved { get; private set; }
        public bool FirstPairDone { get; private set; }

        internal void Begin(GuideRules rules) => guide = rules;

        internal void Clear()
        {
            guide = null;
            Input = string.Empty;
            Mistakes = 0;
            Solved = FirstPairDone = false;
            Array.Clear(marked, 0, marked.Length);
        }

        public bool IsMarked(int row, int column) => marked[row, column];

        public void ToggleMark(int row, int column)
        {
            if (guide == null || Solved || !guide.HasMark(row, column)) return;
            marked[row, column] = !marked[row, column];
            if (marked[0, 0] && marked[1, 0]) FirstPairDone = true;
        }

        public void Type(char key)
        {
            if (guide == null || Solved) return;
            if (key == '\b') Input = string.Empty;
            else if (HexDigit.IsInput(key)) Input = HexDigit.Normalize(key).ToString();
        }

        public void Submit()
        {
            if (guide == null || Solved || Input.Length == 0) return;
            Solved = Input[0] == HexDigit.Symbol(guide.result);
            if (Solved) return;
            Mistakes++;
            Input = string.Empty;
        }
    }
}
