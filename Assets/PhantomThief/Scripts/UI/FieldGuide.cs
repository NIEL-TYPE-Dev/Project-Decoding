using System;
using UnityEngine;
using static PhantomThief.MuseumUI;
using static UnityEngine.TextAnchor;

namespace PhantomThief
{
    internal sealed class FieldGuide
    {
        public readonly GameObject Root;
        private readonly GameObject begin, back;

        public FieldGuide(MuseumUI ui, Transform page, StageBook book, Action close)
        {
            var source = book.Source(book.guide.source);
            var sheet = Box(page, 195, 47, 890, 626, Hex(0x192b43), 16, Hex(0x927953), 1.6f, .15f).transform;
            Root = sheet.gameObject;
            Root.name = "Manual";
            Diamond(sheet, 48, 47, 20, Gold, true);
            Diamond(sheet, 48, 47, 6, Gold);
            ui.Label(sheet, source.label, 77, 14, 460, 62, 29, Gold, MiddleLeft, true);
            ui.Label(sheet, "작전 자료     /     표식 판독", 522, 18, 327, 56, 18, Muted, MiddleRight);
            Box(sheet, 41, 88, 808, 1, Line);
            var rule = ui.Label(sheet, "", 43, 102, 800, 86, 21, Paper);
            rule.lineSpacing = 1.18f;
            SetWrapped(rule, source.text);
            var example = Box(sheet, 41, 207, 808, 196, Hex(0x0e1c30), 10, Line, 1).transform;
            ui.Label(example, "연습", 24, 14, 88, 46, 20, Gold, MiddleLeft, true);
            Box(example, 104, 23, 1, 150, Line);
            // A printed practice sheet, independent of the cards the player selected.
            int[] practice = { 8 + 4 + 1, 8 + 2, 1 };
            for (int r = 0; r < 3; r++)
            {
                float y = 20 + r * 54;
                ui.Label(example, ((char)('A' + r)).ToString(), 128, y, 40, 48, 24, Muted, MiddleCenter, true, ui.Mono);
                for (int c = 0; c < 4; c++)
                {
                    int w = book.weights[c];
                    if ((practice[r] & w) == 0) continue;
                    float x = 187 + 72 * c;
                    ui.Label(example, w.ToString(), x, y, 52, 48, 30, Paper, MiddleCenter, true, ui.Mono);
                    if (w == 8 || w == 1) Stroke(example, x + 26, y + 24, 48, 39, Coral, 3.5f);
                }
            }
            Box(example, 474, 23, 1, 150, Line);
            ui.Label(example, "8과 1을 한 쌍씩 지우면\n4와 2가 남는다.", 500, 27, 282, 78, 19, Paper,
                MiddleCenter).lineSpacing = 1.2f;
            ui.Label(example, "4  +  2  =  " + book.guide.result, 495, 107, 295, 57, 31, Gold, MiddleCenter, true, ui.Mono);
            ui.Label(sheet, "기록에 직접 빗금을 그어도 좋다. 왼쪽부터 한 자리씩 같은 방법으로 읽는다.",
                43, 413, 802, 82, 19, Paper);
            Box(sheet, 41, 499, 808, 1, Line);
            ui.Label(sheet, "수첩의 작전 자료에서 다시 볼 수 있습니다.", 43, 527, 510, 66, 17, Muted);
            begin = ui.ActionButton(sheet, "BeginDecoding", "직접 해독하기", 609, 529, 240, 66, close, out _).gameObject;
            back = ui.ActionButton(sheet, "CloseManual", "수첩으로", 609, 529, 240, 66, close, out _).gameObject;
        }

        public void Show(bool automatic)
        {
            begin.SetActive(automatic);
            back.SetActive(!automatic);
        }
    }
}
