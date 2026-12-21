using System;
using UnityEngine;
using UnityEngine.UI;
using static PhantomThief.MuseumUI;
using static UnityEngine.TextAnchor;

namespace PhantomThief
{
    internal sealed class PuzzleView
    {
        public readonly GameObject Root;
        private readonly GameSession game;
        private readonly Text location, position, chances, quote, sign, status, feedback;
        private readonly Text submitted, outcome, description, nextLabel;
        private readonly DeviceArt device;
        private readonly RecordCard[,] cards = new RecordCard[3, 2];
        private readonly Text[] digits = new Text[4];
        private readonly Notebook notebook;
        private readonly MarkGrid marks;
        private readonly FieldGuide guide;
        private readonly GameObject wiring;
        public bool ShowingGuide => guide.Visible;
        private readonly Plate[] bars = new Plate[5], underlines = new Plate[4];
        private readonly GameObject records, report, ruby;
        private readonly Button submit, next, retry;
        private readonly Plate submitPlate;

        public PuzzleView(MuseumUI ui, Transform parent, GameSession session, Action<int, int> select,
            Action submitCode, Action advance, Action retryStage, Action turn, Action tick)
        {
            game = session;
            var page = Rect(parent, "Puzzle", 0, 0, 1280, 720);
            Root = page.gameObject;
            Box(page, 0, 0, 1280, 720, Hex(0x101c31), 0, default, 0, .31f);

            // Top rail
            Diamond(page, 57, 48, 20, Gold, true);
            Diamond(page, 57, 48, 7, Gold);
            location = ui.Label(page, "", 86, 19, 350, 56, 30, Paper, MiddleLeft, true);
            position = ui.Label(page, "", 295, 27, 66, 42, 20, Muted, MiddleLeft, true, ui.Mono);
            for (int i = 0; i < 5; ++i)
                bars[i] = Box(page, 365 + i * 46, 46, 36, 5, Line, 2.5f);
            ruby = Rect(page, "Ruby", 800, 26, 151, 43).gameObject;
            Box(ruby.transform, 0, 0, 151, 43, Hex(0x381f36), 21, Hex(0x80445e), 1);
            Diamond(ruby.transform, 27, 22, 14, Hex(0xe82e58));
            Diamond(ruby.transform, 25, 19, 6, Hex(0xffb3b6));
            ui.Label(ruby.transform, "루비 보유", 49, 0, 100, 42, 18, Hex(0xffc2ce), MiddleLeft, true);
            ui.Label(page, "남은 제출 기회", 973, 24, 158, 46, 18, Muted, MiddleRight);
            chances = ui.Label(page, "", 1140, 24, 92, 46, 25, Paper, MiddleRight, true, ui.Mono);

            // Left plate and illustration
            Box(page, 48, 93, 416, 400, Blue, 16, Line, 1.5f);
            device = Art(page, 48, 93, 416, 294, 1);
            sign = ui.Label(page, "", 206, 226, 100, 24, 15, Gold, MiddleCenter, true);
            Box(page, 64, 109, 86, 35, Night, 17.5f);
            status = ui.Label(page, "", 64, 108, 86, 35, 17, Gold, MiddleCenter, true);
            quote = ui.Label(page, "", 63, 390, 386, 96, 20, Paper, MiddleCenter, true);
            quote.lineSpacing = 1.23f;

            wiring = Rect(page, "Circuit labels", 48, 93, 416, 294).gameObject;
            for (int i = 0; i < 4; i++)
            {
                bool west = i % 2 == 0;
                string name = (west ? "서쪽" : "동쪽") + (i < 2 ? " 점검" : " 승인");
                ui.Label(wiring.transform, name, (west ? 84 : 332) - 56, (i < 2 ? 76 : 234) - 17,
                    112, 32, 16, Paper, MiddleCenter, true);
            }

            records = Rect(page, "Records", 0, 0, 1280, 720).gameObject;
            var grid = records.transform;
            ui.Label(grid, "기록 대조", 504, 84, 190, 39, 23, Paper, MiddleLeft, true);
            ui.Label(grid, "각 행에서 한 장씩 선택   ·   오른쪽 빗금으로 의심 표시", 685, 85, 547, 36,
                16, Muted, MiddleRight);
            for (int row = 0; row < 3; row++)
            {
                float y = 131 + row * 75;
                ui.Label(grid, ((char)('A' + row)).ToString(), 504, y, 29, 62, 21, Gold, MiddleLeft, true, ui.Mono);
                ui.Label(grid, game.Book.roles[row], 532, y - 1, 148, 62, 19, Paper, MiddleLeft, true);
                for (int col = 0; col < 2; col++)
                    cards[row, col] = new RecordCard(ui, grid, game, row, col, select, tick);
            }
            marks = new MarkGrid(ui, grid, game, tick);
            notebook = new Notebook(ui, grid, game, turn);

            ui.Label(grid, "점이 1개 또는 3개인 열의 숫자만 더하세요.", 665, 515, 452, 43, 18, Paper, MiddleLeft, true);
            var help = Box(grid, 1114, 517, 118, 41, Hex(0x1e304b), 9, Hex(0x627796), 1);
            Clickable(help, "Rules", () => { guide.Open(); turn(); });
            ui.Label(help.transform, "해독법  ?", 0, -1, 118, 41, 17, Gold, MiddleCenter, true);
            for (int i = 0; i < 4; i++)
            {
                float x = 665 + i * 76;
                Box(grid, x, 573, 63, 72, Hex(0x14233a), 10, Hex(0x516985), 1.5f);
                digits[i] = ui.Label(grid, "", x, 572, 63, 63, 36, Paper, MiddleCenter, true, ui.Mono);
                underlines[i] = Box(grid, x + 14, 628, 35, 2.5f, Muted, 1);
            }
            submit = ui.ActionButton(grid, "Submit", "기록과 암호 제출", 980, 573, 252, 72, submitCode, out submitted);
            submitPlate = (Plate)submit.targetGraphic;
            feedback = ui.Label(grid, "", 665, 654, 567, 38, 16, Muted);

            // The outcome occupies the card area so advancing cannot double as submitting.
            report = Rect(page, "Outcome", 0, 0, 1280, 720).gameObject;
            var summary = report.transform;
            Box(summary, 504, 93, 728, 400, Blue, 16, Line, 1.5f, .14f);
            Diamond(summary, 868, 143, 12, Gold);
            Box(summary, 734, 143, 112, 1, Line);
            Box(summary, 890, 143, 112, 1, Line);
            outcome = ui.Label(summary, "", 528, 169, 680, 62, 34, Gold, MiddleCenter, true);
            description = ui.Label(summary, "", 536, 237, 664, 99, 20, Paper, MiddleCenter);
            description.lineSpacing = 1.27f;
            next = ui.ActionButton(summary, "Next", "", 743, 366, 250, 68, advance, out nextLabel);
            retry = ui.ActionButton(summary, "Retry", "다시 시도", 743, 366, 250, 68, retryStage, out _);
            Box(summary, 48, 521, 1184, 1.5f, Line);
            ui.Label(summary, "잠금 해제", 48, 564, 135, 46, 18, Gold, MiddleLeft, true);
            for (int i = 0; i < 5; ++i)
                ui.Label(summary, (i + 1).ToString("D2"), 256 + 204 * i, 564, 80, 46, 21, Muted, MiddleCenter, true, ui.Mono);
            Box(summary, 296, 640, 816, 2, Line);
            for (int i = 0; i < 5; ++i)
                Diamond(summary, 296 + i * 204, 641, 16, Line, true);
            progress = Box(summary, 296, 640, 1, 2, Gold);
            for (int i = 0; i < 5; ++i)
            {
                cleared[i] = Rect(summary, "Cleared", 296 + i * 204, 641, 0, 0).gameObject;
                Diamond(cleared[i].transform, 0, 0, 16, Gold);
            }
            guide = new FieldGuide(ui, page, records, turn);
        }

        private readonly Plate progress;
        private readonly GameObject[] cleared = new GameObject[5];

        public void Refresh()
        {
            var stage = game.Current;
            bool playing = game.Phase == GamePhase.Playing;
            bool open = game.Phase == GamePhase.Unlocked;
            location.text = stage.location;
            location.fontSize = stage.id == 4 ? 26 : 30;
            position.text = stage.id + " / 5";
            float shift = Mathf.Max(0, location.preferredWidth - 175);
            position.rectTransform.anchoredPosition = new Vector2(328 + shift, -48);
            for (int i = 0; i < 5; i++)
            {
                bars[i].rectTransform.anchoredPosition = new Vector2(383 + 46 * i + shift, -48.5f);
                bars[i].Style(i < stage.id ? Gold : Line, 2.5f);
            }
            ruby.SetActive(game.HasRuby);
            chances.text = game.Attempts + " / 3";
            chances.color = game.Attempts <= 1 ? Coral : Paper;
            device.Show(stage.id, open);
            status.text = open ? "열림" : "잠김";
            status.color = open ? Green : Gold;
            sign.text = stage.id == 1 ? "박물관" : stage.id == 2 ? "보물방" : "";
            quote.text = BalancedLines(stage.line, 20);
            records.SetActive(playing);
            wiring.SetActive(!open && Array.IndexOf(stage.visible, "circuit") >= 0);
            report.SetActive(!playing);
            if (playing)
            {
                notebook.Refresh();
                ShowSelection();
                return;
            }
            outcome.text = open ? (stage.id == 4 ? "루비 획득" : "잠금 해제 성공") : game.Feedback;
            outcome.color = open ? Gold : Coral;
            description.text = open ? stage.action.Replace(". ", ".\n") :
                "제출 기회를 모두 사용했습니다.\n이곳에서 다시 시도할 수 있습니다.";
            description.fontSize = 20;
            while (description.preferredWidth > 664 && description.fontSize > 16) description.fontSize--;
            next.gameObject.SetActive(open && stage.id < 5);
            nextLabel.text = stage.nextLabel;
            retry.gameObject.SetActive(!open);
            int count = open ? stage.id : stage.id - 1;
            progress.rectTransform.sizeDelta = new Vector2(Mathf.Max(0, count - 1) * 204, 2);
            progress.rectTransform.anchoredPosition = new Vector2(296 + progress.rectTransform.sizeDelta.x / 2, -641);
            for (int i = 0; i < 5; ++i) cleared[i].SetActive(i < count);
        }

        public void ShowSelection()
        {
            foreach (var card in cards) card.Refresh();
            marks.Refresh();
            ShowInput();
        }

        public void ShowInput()
        {
            string code = game.Input;
            for (int i = 0; i < 4; i++)
            {
                digits[i].text = i < code.Length ? code[i].ToString() : "";
                underlines[i].Style(i == code.Length ? Gold : Hex(0x8298b2), 1);
            }
            bool ready = game.CanSubmit;
            submit.interactable = ready;
            submitted.color = ready ? Ink : Hex(0x9cacc3);
            submitPlate.Style(ready ? Gold : Hex(0x293951), 11, ready ? Hex(0xffe7b9) : Line, 1, ready ? .09f : 0);
            bool wrong = game.Feedback.Length != 0 && code.Length == 0;
            feedback.text = wrong ? game.Feedback : "키보드로 네 자리 입력   ·   Backspace로 한 자리 삭제";
            feedback.color = wrong ? Coral : Muted;
        }

        private static string BalancedLines(string text, int threshold)
        {
            if (text.Length <= threshold) return text;
            int pause = text.IndexOf(". ", StringComparison.Ordinal);
            if (pause >= 0 && pause + 1 <= threshold && text.Length - pause - 2 <= threshold)
                return text.Replace(". ", ".\n");
            int middle = text.Length / 2;
            for (int i = 0; i < middle; i++)
            {
                int split = text[middle - i] == ' ' ? middle - i : middle + i;
                if (text[split] == ' ') return text.Remove(split, 1).Insert(split, "\n");
            }
            return text;
        }
    }
}
