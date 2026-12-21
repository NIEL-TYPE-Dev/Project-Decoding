using System;
using System.Globalization;

namespace PhantomThief
{
    public enum GamePhase { Intro, Playing, Unlocked, Failed, Ending }

    public sealed class GameSession
    {
        private readonly Stage[] stages;
        private readonly int[] selected = new int[3];
        private int stageIndex;

        public Stage Current => stages[stageIndex];
        public GamePhase Phase { get; private set; }
        public int Attempts { get; private set; }
        public string Input { get; private set; }
        public string Result { get; private set; }
        public string Feedback { get; private set; }
        public bool HasRuby { get; private set; }
        public bool CanSubmit => Phase == GamePhase.Playing && Input.Length == 4;

        public GameSession(Stage[] stages)
        {
            if (stages == null || stages.Length == 0)
                throw new ArgumentException("단계가 비어 있습니다.", nameof(stages));

            this.stages = stages;
            ResetPuzzle(GamePhase.Intro);
        }

        public int Selected(int row) => selected[row];

        public void StartGame()
        {
            if (Phase == GamePhase.Intro)
                ResetPuzzle(GamePhase.Playing);
        }

        public void Toggle(int row, int column)
        {
            if (Phase != GamePhase.Playing || row < 0 || row >= selected.Length ||
                column < 0 || column > 1)
                return;

            selected[row] = selected[row] == column ? -1 : column;
            Result = selected[0] < 0 || selected[1] < 0 || selected[2] < 0
                ? string.Empty
                : Restore(Current.a[selected[0]], Current.b[selected[1]], Current.c[selected[2]]);
        }

        public static string Restore(string a, string b, string c)
        {
            var culture = CultureInfo.InvariantCulture;
            int value = int.Parse(a, culture) ^ int.Parse(b, culture) ^ int.Parse(c, culture);
            return value.ToString("D4", culture);
        }

        public void Type(char digit)
        {
            if (Phase == GamePhase.Playing && digit >= '0' && digit <= '9' && Input.Length < 4)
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

            if (Input == Current.answer)
            {
                Phase = GamePhase.Unlocked;
                Feedback = string.Empty;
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
                Feedback = $"암호가 일치하지 않습니다. 남은 기회 {Attempts}회";
            }
        }

        public void Next()
        {
            if (Phase != GamePhase.Unlocked || stageIndex == stages.Length - 1)
                return;

            stageIndex++;
            ResetPuzzle(GamePhase.Playing);
        }

        public void Retry()
        {
            if (Phase == GamePhase.Failed)
                ResetPuzzle(GamePhase.Playing);
        }

        public void FinishEscape()
        {
            if (Phase == GamePhase.Unlocked && stageIndex == stages.Length - 1)
                Phase = GamePhase.Ending;
        }

        public void Restart()
        {
            if (Phase != GamePhase.Ending)
                return;

            stageIndex = 0;
            HasRuby = false;
            ResetPuzzle(GamePhase.Intro);
        }

        private void ResetPuzzle(GamePhase phase)
        {
            Phase = phase;
            Attempts = 3;
            selected[0] = selected[1] = selected[2] = -1;
            Input = Result = Feedback = string.Empty;
        }
    }
}
