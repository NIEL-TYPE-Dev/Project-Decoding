using System;
using UnityEngine;
using UnityEngine.UI;
using static PhantomThief.MuseumUI;
using static UnityEngine.TextAnchor;

namespace PhantomThief
{
    internal sealed class TrainingView
    {
        public readonly GameObject Root;
        private readonly TrainingSession practice;
        private readonly GuideRules guide;
        private readonly Action start;
        private readonly Chimes chimes;
        private readonly DeviceArt padlock;
        private readonly MarkCell[,] cells = new MarkCell[3, 4];
        private readonly Text dialogue, tip, input, heading, instruction, entryTitle;
        private readonly Plate slot;
        private readonly Button submit;
        private readonly GameObject skip, proceed, placeholder;
        private bool showError;

        public TrainingView(MuseumUI ui, Transform parent, GameSession session, Action start, Chimes chimes)
        {
            practice = session.Training;
            guide = session.Book.guide;
            this.start = start;
            this.chimes = chimes;
            var page = Rect(parent, "Training", 0, 0, 1280, 720);
            Root = page.gameObject;
            Box(page, 0, 0, 1280, 720, Hex(0x101e33), 0, default, 0, .36f);
            Diamond(page, 58, 45, 20, Gold, true);
            Diamond(page, 58, 45, 7, Gold);
            ui.Label(page, "해독 훈련", 86, 16, 250, 56, 30, Paper, MiddleLeft, true);
            dialogue = ui.Label(page, "", 400, 16, 832, 56, 21, Gold, MiddleRight, true, ui.Display);
            Box(page, 48, 87, 1184, 1, Line);
            Box(page, 48, 585, 1184, 1, Line);

            Box(page, 48, 107, 506, 457, Blue, 15, Line, 1.5f);
            padlock = Art(page, 48, 107, 506, 358, 11);
            tip = ui.Label(page, "", 58, 466, 486, 95, 20, Paper, MiddleCenter, true);
            tip.name = "PracticeHint";
            tip.lineSpacing = 1.18f;

            ui.Label(page, "연습 기록", 584, 99, 190, 44, 24, Gold, MiddleLeft, true);
            heading = ui.Label(page, "", 753, 99, 479, 44, 17, Muted, MiddleRight);
            for (int row = 0; row < 3; row++)
            {
                var strip = Box(page, 584, 155 + row * 102, 648, 90, Hex(0x20334d), 10, Line, 1).transform;
                ui.Label(strip, ((char)('A' + row)).ToString(), 0, 0, 77, 90, 30, Gold, MiddleCenter, true, ui.Mono);
                Box(strip, 77, 22, 1, 46, Hex(0x52647e));
                for (int col = 0; col < 4; col++)
                {
                    int r = row, c = col;
                    cells[r, c] = new MarkCell(ui, strip, $"PracticeMark-{r}-{c}", 105 + 139 * c,
                        session.Book.weights[c], () => Toggle(r, c), true);
                }
            }

            var entry = Box(page, 584, 466, 648, 98, Blue, 12, Line, 1.5f, .13f).transform;
            entryTitle = ui.Label(entry, "", 26, 8, 460, 42, 22, Paper, MiddleLeft, true);
            instruction = ui.Label(entry, "", 26, 47, 491, 38, 21, Gold, MiddleLeft, true, ui.Mono);
            slot = Box(entry, 528, 9, 98, 80, Night, 10, Gold, 2);
            input = ui.Label(slot.transform, "", 0, -2, 98, 80, 45, Gold, MiddleCenter, true, ui.Mono);
            input.name = "PracticeInput";
            placeholder = Box(slot.transform, 38, 52, 22, 3, Gold, 1.5f).gameObject;

            skip = Rect(page, "SkipOption", 48, 606, 820, 68).gameObject;
            ui.Secondary(skip.transform, "SkipTraining", "바로 잠입", 0, 0, 190, 68, start, 20);
            ui.Label(skip.transform, "해독법은 수첩의 보안 매뉴얼에서 다시 볼 수 있어.", 213, 0, 570, 68, 17, Muted);
            submit = ui.ActionButton(page, "PracticeSubmit", "열어 보기", 948, 606, 284, 68, Confirm, out _);
            proceed = ui.ActionButton(page, "StartMission", "잠입 시작", 948, 606, 284, 68, start, out _).gameObject;
        }

        public void Begin()
        {
            showError = false;
            Refresh();
        }

        private void Toggle(int row, int col)
        {
            practice.ToggleMark(row, col);
            showError = false;
            chimes.Key();
            Refresh();
        }

        public void Type(char key)
        {
            if (practice.Solved || (key != '\b' && !HexDigit.IsInput(key))) return;
            practice.Type(key);
            if (practice.Input.Length > 0) showError = false;
            chimes.Key();
            Refresh();
        }

        public void Confirm()
        {
            if (practice.Solved) { start(); return; }
            if (practice.Input.Length == 0) return;
            practice.Submit();
            showError = !practice.Solved;
            if (practice.Solved) chimes.Open();
            else chimes.Wrong();
            Refresh();
        }

        private string Hint()
        {
            if (practice.Solved) return "됐어. 실전에선 이렇게 한 자리씩 네 번이면 돼.";
            if (showError) return practice.Mistakes == 1
                ? "같은 숫자를 하나만 지우진 않았나?\n두 개가 한 쌍이야."
                : "A와 C에서 1을 한 쌍 지워 봐.\n8은 세 개니까 하나가 남아.";
            if (!practice.FirstPairDone)
                return "같은 숫자를 두 개씩 지우고 남은 수를 더해.\n금색 테두리의 8 두 개를 눌러 봐.";
            if (!practice.IsMarked(0, 0) || !practice.IsMarked(1, 0))
                return "8은 세 개니까 하나가 남아.\nA와 B의 8을 한 쌍 지워 봐.";
            if (!practice.IsMarked(0, 3) || !practice.IsMarked(2, 3))
                return "아직 한 쌍이 더 남았네.\n세 번째 8은 그대로 두고 다른 쌍을 찾아봐.";
            return "남은 수를 더해 봐. 합이 10 이상이면\n표에서 그 값에 맞는 글자를 찾아 입력해.";
        }

        private void Refresh()
        {
            bool open = practice.Solved;
            padlock.Show(11, open);
            dialogue.text = open ? "“이제 정문으로 가 볼까?”" : "“잠깐, 손이 기억하고 있나 볼까?”";
            tip.text = Hint();
            tip.color = open ? Green : showError ? Coral : Paper;
            heading.text = open ? "" : "숫자 클릭으로 빗금 표시   ·   Backspace로 입력 삭제";
            for (int r = 0; r < 3; r++)
            for (int c = 0; c < 4; c++)
                cells[r, c].Show(guide.HasMark(r, c), practice.IsMarked(r, c),
                    !open && !practice.FirstPairDone && c == 0 && r < 2, !open);

            entryTitle.text = open ? "자물쇠가 열렸습니다" : "16진수 한 자리   ·   0~9 또는 A~F 입력";
            entryTitle.color = open ? Green : Paper;
            instruction.text = open
                ? $"8 + 4 + 2 = {guide.result}   →   {HexDigit.Symbol(guide.result)}"
                : HexDigit.Legend;
            input.text = practice.Input;
            input.color = open ? Green : Gold;
            placeholder.SetActive(practice.Input.Length == 0);
            slot.Style(Night, 10, input.color, 2);
            SetReady(submit, practice.Input.Length == 1 && !open);
            submit.gameObject.SetActive(!open);
            skip.SetActive(!open);
            proceed.SetActive(open);
        }
    }
}
