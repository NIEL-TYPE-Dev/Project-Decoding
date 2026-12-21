using System;
using System.Collections.Generic;

namespace PhantomThief
{
    public enum GamePhase { Intro, Training, Playing, Unlocked, Failed, Ending }

    public sealed class GameSession
    {
        private readonly List<string> notes = new List<string>();
        private readonly HashSet<string> observations = new HashSet<string>();
        private readonly int[] selected = new int[3];
        private readonly bool[,] crossed = new bool[3, 2];
        private readonly bool[,,] marked = new bool[3, 4, 4];
        private readonly string[] digits = new string[4];
        private int stageIndex;

        public StageBook Book { get; }
        public TrainingSession Training { get; } = new TrainingSession();
        public Stage Current => Book.stages[stageIndex];
        public Stage Viewed { get; private set; }
        public bool IsAway => Viewed != Current;
        public IReadOnlyList<string> Notes { get; }
        public GamePhase Phase { get; private set; }
        public int Attempts { get; private set; }
        public string Input => string.Concat(digits);
        public int Position { get; private set; }
        public string Feedback { get; private set; }
        public bool HasRuby { get; private set; }
        public bool ManualRead { get; private set; }
        public bool Decoding { get; private set; }
        public bool Retried { get; private set; }

        private bool Investigating => Phase == GamePhase.Playing && !Decoding;
        public bool CanExplore => Investigating && !string.IsNullOrEmpty(Viewed.exploreArt) &&
            (!IsAway || Array.IndexOf(Book.exploration.availableOnRevisit, Viewed.id) >= 0);
        public bool CanDecode => Investigating && !IsAway && Array.IndexOf(selected, -1) < 0;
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

        public GameSession(StageBook book)
        {
            Book = book ?? throw new ArgumentNullException(nameof(book));
            Notes = notes.AsReadOnly();
            ResetGame();
        }

        public int Selected(int row) => selected[row];
        public bool IsCrossed(int row, int column) => crossed[row, column];
        public bool IsMarked(int row, int digit, int column) => marked[row, digit, column];
        public string Digit(int index) => digits[index];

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
            if (Phase == GamePhase.Playing)
                ManualRead = true;
        }

        // The manual is opened explicitly from the notebook, even on the first lock.
        public bool StartDecode()
        {
            if (!CanDecode) return false;
            Decoding = true;
            return true;
        }

        public void BackToInvestigation() => Decoding = false;

        public void ToggleMark(int row, int digit, int column)
        {
            if (!Decoding || digit != Position || row < 0 || row >= selected.Length ||
                column < 0 || column >= Book.weights.Length ||
                !Current.Card(row, selected[row]).HasDot(digit, column)) return;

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
            if (!Decoding || digit < '0' || digit > '9') return;
            digits[Position] = digit.ToString();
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

            if (Input == Current.answer && RecordsMatch())
            {
                Decoding = false;
                Phase = GamePhase.Unlocked;
                Feedback = string.Empty;
                if (Current.id == 4)
                    HasRuby = true;
                return;
            }

            ClearInput();
            Attempts--;
            if (Attempts == 0)
            {
                Decoding = false;
                Phase = GamePhase.Failed;
                Feedback = "잠금 해제 실패";
            }
            else
            {
                Feedback = $"잠금이 풀리지 않습니다. 남은 기회 {Attempts}회";
            }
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

            stageIndex++;
            Retried = false;
            Array.Clear(crossed, 0, crossed.Length);
            ResetPuzzle(GamePhase.Playing);
        }

        public void Retry()
        {
            if (Phase != GamePhase.Failed) return;
            Retried = true;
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
            stageIndex = 0;
            HasRuby = false;
            Retried = false;
            ManualRead = false;
            notes.Clear();
            observations.Clear();
            Array.Clear(crossed, 0, crossed.Length);
            ResetPuzzle(GamePhase.Intro);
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
            Attempts = Book.submit.attempts;
            Array.Fill(selected, -1);
            Array.Clear(marked, 0, marked.Length);
            ClearInput();
            Feedback = string.Empty;
        }
    }
}
