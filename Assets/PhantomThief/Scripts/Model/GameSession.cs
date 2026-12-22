using System;
using System.Collections.Generic;

namespace PhantomThief
{
    public enum GamePhase { Intro, Training, Playing, Unlocked, Failed, Ending }

    public sealed class GameSession
    {
        private readonly List<string> notes = new List<string>();
        private readonly HashSet<string> observations = new HashSet<string>();
        private readonly HashSet<int> failedStages = new HashSet<int>();
        private readonly int[] selected = new int[3];
        private readonly bool[,] crossed = new bool[3, 2];
        private readonly bool[,,] marked = new bool[3, 4, 4];
        private readonly string[] digits = new string[4];
        private readonly bool[] rotated = new bool[2];
        private readonly StageBook template;
        private readonly LockGenerator locks;
        private int stageIndex;

        public StageBook Book { get; private set; }
        public EscapeEvaluation Evaluation { get; private set; }
        public TrainingSession Training { get; } = new TrainingSession();
        public Stage Current => Book.stages[stageIndex];
        public Stage Viewed { get; private set; }
        public bool IsAway => Viewed != Current;
        public IReadOnlyList<string> Notes { get; }
        public GamePhase Phase { get; private set; }
        public int Attempts { get; private set; }
        public bool IsTimed => Current.id == 5;
        public double RemainingSeconds { get; private set; }
        public string Input => string.Concat(digits);
        public int Position { get; private set; }
        public string Feedback { get; private set; }
        public bool HasRuby { get; private set; }
        public bool ManualRead { get; private set; }
        public bool Decoding { get; private set; }
        public bool Retried => failedStages.Contains(Current.id);

        private bool Investigating => Phase == GamePhase.Playing && !IsTimed && !Decoding;
        public bool PreparingEscape => IsTimed && Phase == GamePhase.Playing && !Decoding;
        public bool ClockRunning => IsTimed && Decoding;
        public bool CanExplore => Investigating && !string.IsNullOrEmpty(Viewed.exploreArt) &&
            (!IsAway || Array.IndexOf(Book.exploration.availableOnRevisit, Viewed.id) >= 0);
        public bool CanDecode => PreparingEscape || (Investigating && !IsAway && Array.IndexOf(selected, -1) < 0);
        public bool CanSubmit => Decoding && Array.IndexOf(digits, string.Empty) < 0;

        // Each hint adds to the previous one's requirements. No hint gates a submission.
        public int AvailableHints
        {
            get
            {
                if (!Investigating || IsAway) return 0;
                for (int i = 1; i < Current.hints.Length; ++i)
                {
                    if (i == 2 && !Retried) return i;
                    foreach (string id in Current.hints[i].requires)
                        if (!notes.Contains(id) && !observations.Contains(id)) return i;
                }
                return Current.hints.Length;
            }
        }

        public GameSession(StageBook book) : this(book, Guid.NewGuid().GetHashCode()) { }

        public GameSession(StageBook book, int seed)
        {
            template = book ?? throw new ArgumentNullException(nameof(book));
            locks = new LockGenerator(seed);
            Notes = notes.AsReadOnly();
            ResetGame();
        }

        public int Selected(int row) => selected[row];
        public RecordCardData DecodeRecord(int row) =>
            IsTimed ? Current.cards[row] : Current.Card(row, selected[row]);
        public bool IsCrossed(int row, int column) => crossed[row, column];
        public bool IsMarked(int row, int digit, int column) => marked[row, digit, column];
        public string Digit(int index) => digits[index];

        // Rows are read from the top left with the reference facet pointing up.
        public static string Appraisal(int column) => column == 0 ? "●━●●" : "━━●●";
        public bool IsRotated(int column) => rotated[column];
        public void RotateAppraisal(int column)
        {
            if (Investigating && !IsAway && Current.id == 4 && column >= 0 && column < rotated.Length)
                rotated[column] = !rotated[column];
        }

        public void StartTraining()
        {
            if (Phase != GamePhase.Intro) return;
            Training.Begin(Book.guide);
            Phase = GamePhase.Training;
        }

        public void StartGame()
        {
            if (Phase != GamePhase.Intro && Phase != GamePhase.Training) return;
            Training.Clear();
            Phase = GamePhase.Playing;
        }

        // Earlier locations expose their objects only. The active lock owns all progress.
        public void Visit(int stageId)
        {
            if (Investigating && stageId > 0 && stageId < Current.id)
                Viewed = Book.stages[stageId - 1];
        }

        public void ReturnToLock()
        {
            if (Investigating)
                Viewed = Current;
        }

        public void Inspect(string id)
        {
            if (!CanExplore) return;
            if (Array.IndexOf(Viewed.visible, id) >= 0)
                observations.Add(id);
            else if (Array.IndexOf(Viewed.inspect, id) >= 0 && !notes.Contains(id))
                notes.Add(id);
        }

        private bool CanEditCard(int row, int column) =>
            Investigating && !IsAway && row >= 0 && row < selected.Length && column >= 0 && column < 2;

        public void Toggle(int row, int column)
        {
            if (!CanEditCard(row, column)) return;
            selected[row] = selected[row] == column ? -1 : column;
            Feedback = string.Empty;
            Position = 0;
            Array.Clear(marked, 0, marked.Length);
        }

        public void ToggleCross(int row, int column)
        {
            if (CanEditCard(row, column))
                crossed[row, column] = !crossed[row, column];
        }

        public void ReadManual()
        {
            if (Phase == GamePhase.Playing && !IsTimed)
                ManualRead = true;
        }

        public void ReadHint(int index)
        {
            if (index >= 0 && index < AvailableHints)
                Evaluation.ReadHint(Current.id, index);
        }

        public bool StartDecode()
        {
            if (!CanDecode) return false;
            Decoding = true;
            return true;
        }

        public void BackToInvestigation()
        {
            if (!IsTimed) Decoding = false;
        }

        public void ToggleMark(int row, int digit, int column)
        {
            if (!Decoding || digit != Position || row < 0 || row >= selected.Length ||
                column < 0 || column >= Book.weights.Length ||
                !DecodeRecord(row).HasDot(digit, column)) return;

            marked[row, digit, column] = !marked[row, digit, column];
        }

        public void ClearMarks()
        {
            if (!Decoding) return;
            for (int row = 0; row < selected.Length; row++)
            for (int column = 0; column < Book.weights.Length; column++)
                marked[row, Position, column] = false;
        }

        public void SelectDigit(int index)
        {
            if (Decoding && index >= 0 && index < digits.Length)
                Position = index;
        }

        public void Type(char digit)
        {
            if (!Decoding || !HexDigit.IsInput(digit)) return;
            Feedback = string.Empty;
            digits[Position] = HexDigit.Normalize(digit).ToString();
            SelectDigit(Position + 1);
        }

        public void Backspace()
        {
            if (!Decoding) return;
            if (digits[Position] == string.Empty)
                SelectDigit(Position - 1);
            digits[Position] = string.Empty;
        }

        public void Submit()
        {
            if (!CanSubmit) return;

            if (Input == Current.answer && (IsTimed || RecordsMatch()))
            {
                Decoding = false;
                Phase = GamePhase.Unlocked;
                Feedback = string.Empty;
                return;
            }

            ClearInput();
            Evaluation.RecordMiss();
            Attempts--;
            // A hatch penalty consumes countdown time, never extra play time.
            if (IsTimed && ReduceCountdown(Book.submit.penaltySeconds)) return;
            if (Attempts == 0)
            {
                Decoding = false;
                Phase = GamePhase.Failed;
                Feedback = IsTimed ? "탈출 실패" : Current.id == 2 ? "잠입 실패" : "잠금 해제 실패";
            }
            else if (IsTimed)
            {
                Feedback = "잠금이 풀리지 않습니다.";
            }
            else
            {
                Feedback = Current.id == 2
                    ? $"아니군. 이 위치에는 다른 전시품이 보관되어 있어.\n남은 기회 {Attempts}회"
                    : $"잠금이 풀리지 않습니다. 남은 기회 {Attempts}회";
            }
        }

        // Waiting between stages, reading and retrying all count toward the newspaper rank.
        public bool Elapse(double seconds)
        {
            if (!(seconds > 0)) return false;
            if (Phase == GamePhase.Playing || Phase == GamePhase.Failed ||
                (Phase == GamePhase.Unlocked && !IsTimed))
                Evaluation.Advance(seconds);
            return ClockRunning && ReduceCountdown(seconds);
        }

        private bool ReduceCountdown(double seconds)
        {
            RemainingSeconds = Math.Max(0, RemainingSeconds - seconds);
            if (RemainingSeconds > 0) return false;

            Viewed = Current;
            Decoding = false;
            ClearInput();
            Phase = GamePhase.Failed;
            Feedback = "탈출 실패";
            return true;
        }

        private bool RecordsMatch()
        {
            for (int row = 0; row < selected.Length; row++)
                if (Current.Card(row, selected[row]).id != Current.correctCards[row])
                    return false;
            return true;
        }

        public void Next()
        {
            if (Phase != GamePhase.Unlocked || stageIndex == Book.stages.Length - 1)
                return;

            // The open case first exposes the hidden inclusion. Taking the ruby starts the alarm.
            if (Current.id == 4) HasRuby = true;
            stageIndex++;
            Array.Clear(crossed, 0, crossed.Length);
            ResetPuzzle(GamePhase.Playing);
        }

        public void Retry()
        {
            if (Phase != GamePhase.Failed) return;
            if (Attempts == 0)
            {
                // Unlock the third hint when this investigation is reached again.
                if (!IsTimed) failedStages.Add(Current.id);
                ResetMission(GamePhase.Playing);
                return;
            }

            // Only a timeout with attempts remaining retries the hatch directly.
            var hatch = template.stages[stageIndex].CopyForPlay();
            locks.Generate(hatch, template.stages[stageIndex], Current.answer);
            Book.stages[stageIndex] = hatch;
            failedStages.Add(Current.id);
            ResetPuzzle(GamePhase.Playing);
        }

        public void FinishEscape()
        {
            if (Phase == GamePhase.Unlocked && stageIndex == Book.stages.Length - 1)
                Phase = GamePhase.Ending;
        }

        public void Restart()
        {
            if (Phase == GamePhase.Ending)
                ResetGame();
        }

        private void ResetGame()
        {
            var next = template.CopyForPlay();
            for (int i = 0; i < next.stages.Length; ++i)
            {
                // The exhibition code is a physical storage address, not a lock.
                if (next.stages[i].id != 2)
                    locks.Generate(next.stages[i], template.stages[i], Book?.stages[i].answer);
            }
            Book = next;
            Evaluation = new EscapeEvaluation();
            failedStages.Clear();
            ResetMission(GamePhase.Intro);
        }

        private void ResetMission(GamePhase phase)
        {
            stageIndex = 0;
            Attempts = Book.submit.attempts;
            HasRuby = false;
            failedStages.Remove(5);
            ManualRead = false;
            notes.Clear();
            observations.Clear();
            Array.Clear(crossed, 0, crossed.Length);
            ResetPuzzle(phase);
        }

        private void ClearInput()
        {
            Position = 0;
            Array.Fill(digits, string.Empty);
        }

        private void ResetPuzzle(GamePhase phase)
        {
            Phase = phase;
            Viewed = Current;
            Decoding = false;
            RemainingSeconds = IsTimed ? Book.submit.escapeSeconds : 0;
            Array.Fill(selected, -1);
            Array.Clear(rotated, 0, rotated.Length);
            Array.Clear(marked, 0, marked.Length);
            ClearInput();
            Feedback = string.Empty;
        }
    }
}
