using System.Collections.Generic;

namespace PhantomThief
{
    // A single evaluation spans all retries between entering the gate and escaping.
    public sealed class EscapeEvaluation
    {
        private readonly HashSet<(int stage, int hint)> hints = new HashSet<(int, int)>();
        public double PlaySeconds { get; private set; }
        public int WrongSubmissions { get; private set; }
        public int HintsRead => hints.Count;
        public double AdjustedSeconds => PlaySeconds + 20d * (WrongSubmissions + HintsRead);

        // The newspaper prints this same table, omitting the internal time limits.
        internal static readonly IReadOnlyList<(double limit, string rank, string title, int bounty)> Grades =
            System.Array.AsReadOnly(new[]
            {
                (360d, "S", "전설의 괴도", 100_000_000),
                (420d, "A", "세기의 괴도", 70_000_000),
                (480d, "B", "숙련된 괴도", 50_000_000),
                (540d, "C", "신참 괴도", 30_000_000),
                (double.PositiveInfinity, "D", "어설픈 괴도", 10_000_000)
            });

        internal int GradeIndex
        {
            get
            {
                int index = 0;
                while (AdjustedSeconds > Grades[index].limit) ++index;
                return index;
            }
        }

        public string Rank => Grades[GradeIndex].rank;
        public string Title => Grades[GradeIndex].title;
        public int Bounty => Grades[GradeIndex].bounty;

        internal void Advance(double seconds) => PlaySeconds += seconds;
        internal void RecordMiss() => WrongSubmissions++;
        internal void ReadHint(int stage, int hint) => hints.Add((stage, hint));
    }
}
