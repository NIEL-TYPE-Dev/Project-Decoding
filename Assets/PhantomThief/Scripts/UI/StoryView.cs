using System;
using UnityEngine;
using static PhantomThief.MuseumUI;
using static UnityEngine.TextAnchor;

namespace PhantomThief
{
    internal sealed class StoryView
    {
        public readonly GameObject Root;

        public StoryView(MuseumUI ui, Transform parent, bool ending, Action advance, Action skip = null)
        {
            var page = Rect(parent, ending ? "Rooftop" : "Invitation", 0, 0, 1280, 720);
            Root = page.gameObject;
            Box(page, 0, 0, 1280, 720, Hex(0x13233b), 0, default, 0, .48f);

            // The illustration is framed like a print on the left leaf of a book.
            Box(page, 42, 44, 572, 632, Night, 19, Hex(0x927f5f), 1.5f);
            Art(page, 48, 50, 560, 620, ending ? 6 : 0);
            Diamond(page, 42, 360, 8, Gold);
            Diamond(page, 614, 360, 8, Gold);
            const int left = 678;
            const int top = 64;
            Diamond(page, left + 9, top + 13, 12, Gold, true);
            Diamond(page, left + 9, top + 13, 4, Gold);
            ui.Label(page, ending ? "에   필   로   그" : "예   고   장", left + 35, top - 4, 200, 34, 17, Gold, MiddleLeft, true);
            int bar = ending ? 860 : 820;
            Box(page, bar, top + 13, 1211 - bar, 1, Hex(0x71664e));
            Diamond(page, 1213, top + 13, 5, Gold);
            if (ending)
            {
                ui.Label(page, "루비 획득 · 탈출 성공", left - 3, top + 58, 560, 76, 48, Gold, MiddleLeft, true, ui.Display);
                Paragraph(ui, page, 221, "지붕 위를 달리던 괴도의 실루엣이 어둠 속으로 사라진다.");
                // Frame a close-up of the same plinth the player left in the vault.
                Box(page, left - 4, 277, 542, 221, Night, 17, Hex(0x927f5f), 1.5f);
                var plinth = Art(page, left, 281, 534, 213, 4);
                plinth.name = "MoonlitPlinth";
                plinth.rectTransform.sizeDelta = new Vector2(534, 534 * 294f / 416);
                plinth.Show(4, true, true);
                Paragraph(ui, page, 521, "조금 전까지 루비가 놓여 있던 자리에는 둥근 달빛만 남았다.");
            }
            else
            {
                ui.Label(page, "괴도는 엄청난 것을", left - 3, top + 50, 560, 70, 53, Paper, MiddleLeft, true, ui.Display);
                ui.Label(page, "훔쳐갔습니다", left - 3, top + 119, 560, 76, 59, Gold, MiddleLeft, true, ui.Display);
                Paragraph(ui, page, 271, "폐관 시간이 지났다. 박물관 유리 천장 너머로 달이 떠오른다.\n오늘 밤 내가 노리는 건 낮에 특별전에서 본 새빨간 루비 한 알이다.");
                Paragraph(ui, page, 348, "박물관은 잠금 암호와 전시품 보관 위치를 각각 세 조각으로 나눠\n관장, 보안 책임자, 소장품 관리자에게 한 조각씩 맡긴다.\n원본은 곧바로 지우고, 잠금 암호는 밤마다 바꾼다.");
                Paragraph(ui, page, 447, "정문에서 루비 케이스까지, 세 사람의 기록은 손에 넣었다.\n문제는 이 중 어느 세 장이 한 묶음이냐는 거지. 관장 수첩을\n베낀 쪽지는 여기. 보안 매뉴얼도 챙겼다. 혹시 몰라 옥상 점검구\n기록도 두 장 챙겼지. 마지막 한 조각은 안에 들어가야 볼 수 있어.\n정문으로 가기 전에 잠깐 손을 풀어 볼까.", 28);
                ui.Secondary(page, "Start", "바로 잠입", left + 246, 601, 202, 64, skip, 21);
                ui.Label(page, "v" + Application.version, left + 458, 601, 77, 64, 16, Muted, MiddleRight, false, ui.Mono);
            }

            var button = ui.ActionButton(page, ending ? "Restart" : "Train", ending ? "처음부터" : "해독 훈련",
                left, 601, 228, 64, advance, out var caption);
            caption.rectTransform.anchoredPosition += Vector2.left * 14;
            Stroke(button.transform, 183, 32, 24, 0, Ink, 2.5f);
            Stroke(button.transform, 190, 27.5f, 14, -43, Ink, 2.5f);
            Stroke(button.transform, 190, 36.5f, 14, 43, Ink, 2.5f);
        }

        private static void Paragraph(MuseumUI ui, Transform parent, float y, string text, int spacing = 31)
        {
            foreach (var line in text.Split('\n'))
            {
                ui.Label(parent, line, 678, y, 560, 30, 18, Hex(0xc9d6e7));
                y += spacing;
            }
        }
    }
}
