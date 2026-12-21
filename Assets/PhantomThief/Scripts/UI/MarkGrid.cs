using System;
using UnityEngine;
using UnityEngine.UI;
using static PhantomThief.MuseumUI;
using static UnityEngine.TextAnchor;

namespace PhantomThief
{
    internal sealed class MarkCell
    {
        private readonly Button number;
        private readonly GameObject strike, highlight;

        public MarkCell(MuseumUI ui, Transform strip, string name, int x, int weight, Action toggle,
            bool practice = false)
        {
            Box(strip, x, 7, 105, 76, Hex(0x112137), 9, Line, 1);
            var plate = Box(strip, x, 7, 105, 76, Hex(0x304864), 9, Hex(0x56728c), 1.4f, .15f);
            number = Clickable(plate, name, toggle);
            if (practice)
            {
                highlight = Box(plate.transform, 0, 0, 105, 76, Hex(0x5b4936), 9, Gold, 2.5f, .14f).gameObject;
                highlight.name = "Highlight";
            }
            ui.Label(plate.transform, weight.ToString(), 0, -2, 105, 76, 44, Paper,
                MiddleCenter, true, ui.Mono).name = "Value";
            strike = Rect(plate.transform, "Slash", 0, 0, 105, 76).gameObject;
            Stroke(strike.transform, 52, 38, 77, 37, Night, 8);
            Stroke(strike.transform, 52, 38, 77, 37, Coral, 4);
        }

        public void Show(bool printed, bool marked, bool emphasize = false, bool editable = true)
        {
            number.gameObject.SetActive(printed);
            number.interactable = editable;
            strike.SetActive(marked);
            if (highlight) highlight.SetActive(emphasize);
        }
    }

    // Each column has a fixed place on all three slips, including empty columns.
    internal sealed class MarkGrid
    {
        private static readonly string[] Positions = { "첫째", "둘째", "셋째", "넷째" };
        private readonly GameSession game;
        private readonly MarkCell[,] cells = new MarkCell[3, 4];
        private readonly Text[] records = new Text[3], values = new Text[4];
        private readonly Plate[] boxes = new Plate[4];
        private readonly Button clear, submit;
        private readonly Text heading, feedback;

        public MarkGrid(MuseumUI ui, Transform root, GameSession session, Action changed, Action back, Action send)
        {
            game = session;
            var panel = Box(root, 48, 105, 822, 460, Blue, 15, Line, 1.5f, .1f).transform;
            Diamond(panel, 36, 41, 13, Gold, true);
            heading = ui.Label(panel, "", 61, 13, 460, 54, 25, Gold, MiddleLeft, true);
            for (int row = 0; row < 3; row++)
            {
                var strip = Box(panel, 23, 85 + row * 107, 776, 90, Hex(0x20334d), 10, Line, 1).transform;
                records[row] = ui.Label(strip, "", 21, 0, 62, 90, 26, Gold, MiddleLeft, true, ui.Mono);
                Box(strip, 74, 24, 1, 42, Hex(0x52647e));
                ui.Label(strip, game.Book.roles[row], 93, -1, 179, 90, 21, Paper, MiddleLeft, true);
                for (int col = 0; col < 4; col++)
                {
                    int r = row, c = col;
                    cells[row, col] = new MarkCell(ui, strip, $"Mark-{row}-{col}", 263 + 132 * col, game.Book.weights[col], () =>
                    {
                        game.ToggleMark(r, game.Position, c);
                        changed();
                    });
                }
            }
            clear = ui.Secondary(panel, "ClearMarks", "빗금 지우기", 651, 17, 148, 47,
                () => { game.ClearMarks(); changed(); }, 17);
            Box(panel, 25, 420, 366, 1, Line);
            Diamond(panel, 412, 420, 12, Gold);
            Box(panel, 433, 420, 364, 1, Line);

            var entry = Box(root, 891, 105, 341, 460, Hex(0x192b44), 15, Line, 1.5f, .15f).transform;
            ui.Label(entry, "암호 입력", 25, 32, 291, 54, 24, Gold, MiddleCenter, true);
            Box(entry, 29, 103, 283, 1, Line);
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                boxes[i] = Box(entry, 24 + i * 76, 141, 65, 88, Night, 11);
                Clickable(boxes[i], "Digit-" + i, () => { game.SelectDigit(index); changed(); });
                values[i] = ui.Label(boxes[i].transform, "", 0, -2, 65, 88, 40, Paper, MiddleCenter, true, ui.Mono);
            }
            ui.Label(entry, "숫자 키로 입력   ·   ←  →  자리 이동\nBackspace로 지우기",
                12, 263, 317, 70, 17, Muted, MiddleCenter).lineSpacing = 1.35f;
            feedback = ui.Label(entry, "", 12, 342, 317, 91, 18, Coral, MiddleCenter, true);
            feedback.lineSpacing = 1.32f;
            ui.Secondary(root, "Back", game.Book.screenFlow.backLabel, 48, 606, 236, 68, back);
            submit = ui.ActionButton(root, "Submit", "기록과 암호 제출", 891, 606, 341, 68, send, out _);
        }

        public void Refresh()
        {
            int digit = game.Position;
            heading.text = "표식 해독   ·   " + Positions[digit] + " 자리";
            bool hasInk = false;
            for (int row = 0; row < 3; row++)
            {
                var card = game.Current.Card(row, game.Selected(row));
                records[row].text = card.id;
                for (int col = 0; col < 4; col++)
                {
                    bool marked = game.IsMarked(row, digit, col);
                    hasInk |= marked;
                    cells[row, col].Show(card.HasDot(digit, col), marked);
                }
            }
            clear.interactable = hasInk;
            clear.GetComponentInChildren<Text>(true).color = hasInk ? Paper : Muted;
            for (int i = 0; i < 4; i++)
            {
                bool active = i == digit;
                boxes[i].Style(active ? Hex(0x2b425b) : Night, 10, active ? Gold : Line, active ? 3 : 1.5f);
                values[i].text = game.Digit(i).Length == 0 ? "–" : game.Digit(i);
                values[i].color = active ? Gold : Paper;
            }
            feedback.text = game.Feedback.Replace(". ", ".\n");
            SetReady(submit, game.CanSubmit);
        }
    }
}
