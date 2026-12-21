using System;
using System.Collections.Generic;

namespace PhantomThief
{
    public enum GamePhase { Intro, Playing, Unlocked, Failed, Ending }

    public sealed class GameSession
    {
        private readonly List<string> notes = new List<string>();
        private readonly int[] selected = new int[3];
        private readonly bool[,] crossed = new bool[3, 2];
        private readonly bool[,,] marked = new bool[3, 4, 4];
        private int stageIndex;

        public StageBook Book { get; }
        public Stage Current => Book.stages[stageIndex];
        public IReadOnlyList<string> Notes { get; }
        public GamePhase Phase { get; private set; }
        public int Attempts { get; private set; }
        public string Input { get; private set; }
        public string Feedback { get; private set; }
        public bool HasRuby { get; private set; }
        public bool CanSubmit => Phase == GamePhase.Playing &&
            Input.Length == Book.submit.requiredDigits && Array.IndexOf(selected, -1) < 0;

        public GameSession(StageBook book)
        {
            Book = book ?? throw new ArgumentNullException(nameof(book));
            Notes = notes.AsReadOnly();
            ResetGame();
        }

        public int Selected(int row) => selected[row];
        public bool IsCrossed(int row, int column) => crossed[row, column];
        public bool IsMarked(int row, int group, int column) => marked[row, group, column];

        public void StartGame()
        {
            if (Phase == GamePhase.Intro)
                ResetPuzzle(GamePhase.Playing);
        }

        public void Inspect(string id)
        {
            if (Phase == GamePhase.Playing && Array.IndexOf(Current.inspect, id) >= 0)
                Keep(id);
        }

        private void Keep(string id)
        {
            if (!notes.Contains(id)) notes.Add(id);
        }

        private bool CanEditCard(int row, int column) =>
            Phase == GamePhase.Playing && row >= 0 && row < selected.Length && column >= 0 && column < 2;

        public void Toggle(int row, int column)
        {
            if (!CanEditCard(row, column)) return;
            selected[row] = selected[row] == column ? -1 : column;
            // Scratch marks belong to this combination, unlike crossed-out candidates.
            Array.Clear(marked, 0, marked.Length);
        }

        public void ToggleCross(int row, int column)
        {
            if (CanEditCard(row, column))
                crossed[row, column] = !crossed[row, column];
        }

        public void ToggleMark(int row, int group, int column)
        {
            if (Phase != GamePhase.Playing || row < 0 || row >= selected.Length || selected[row] < 0 ||
                group < 0 || group >= 4 || column < 0 || column >= 4)
                return;

            marked[row, group, column] = !marked[row, group, column];
        }

        public void Type(char digit)
        {
            if (Phase == GamePhase.Playing && digit >= '0' && digit <= '9' && Input.Length < Book.submit.requiredDigits)
                Input += digit;
        }

        public void Backspace()
        {
            if (Phase == GamePhase.Playing && Input.Length > 0)
                Input = Input.Substring(0, Input.Length - 1);
        }

        public void Submit()
        {
            if (!CanSubmit)
                return;

            if (Input == Current.answer && RecordsMatch())
            {
                Phase = GamePhase.Unlocked;
                Feedback = string.Empty;
                foreach (string id in Current.saveOnExit) Keep(id);
                if (Current.id == 4)
                    HasRuby = true;
                return;
            }

            Input = string.Empty;
            Attempts--;
            if (Attempts == 0)
            {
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
            Array.Clear(crossed, 0, crossed.Length);
            ResetPuzzle(GamePhase.Playing);
        }

        public void Retry()
        {
            if (Phase == GamePhase.Failed)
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
            notes.Clear();
            notes.AddRange(Book.startingNotes);
            Array.Clear(crossed, 0, crossed.Length);
            ResetPuzzle(GamePhase.Intro);
        }

        private void ResetPuzzle(GamePhase phase)
        {
            Phase = phase;
            Attempts = Book.submit.attempts;
            selected[0] = selected[1] = selected[2] = -1;
            Array.Clear(marked, 0, marked.Length);
            Input = Feedback = string.Empty;
        }
    }
}
