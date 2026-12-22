using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using static PhantomThief.MuseumUI;
using static UnityEngine.TextAnchor;

namespace PhantomThief
{
    // The two stolen papers and the panel are a briefing, with no selectable records.
    internal sealed class HatchView
    {
        private readonly GameObject root;
        private readonly CanvasGroup emptyCase;
        private readonly RectTransform[] slips = new RectTransform[3];
        private readonly Text alarm;
        private readonly GameSession game;

        public HatchView(MuseumUI ui, Transform field, GameSession game)
        {
            this.game = game;
            Transform page = Rect(field, "HatchReady", 0, 0, 1280, 720);
            root = page.gameObject;
            var nameplate = Box(page, 181, 429, 294, 49, Night, 7, Hex(0x9e8962), 1.5f).transform;
            Diamond(nameplate, 21, 24, 6, Gold);
            Diamond(nameplate, 273, 24, 6, Gold);
            ui.Label(nameplate, "옥상 점검구  K-27", 35, 0, 224, 49, 21, Gold, MiddleCenter, true);

            var empty = Rect(page, "EmptyCase", 48, 107, 560, 396);
            emptyCase = empty.gameObject.AddComponent<CanvasGroup>();
            Art(empty, 0, 0, 560, 396, 4).Show(4, true, true);

            ui.Label(page, "해독 준비", 646, 98, 214, 44, 24, Gold, MiddleLeft, true);
            ui.Label(page, "“마지막 조각은 여기 있었군.”", 860, 98, 372, 44, 18, Paper, MiddleRight);
            Stage stage = game.Book.stages[4];
            for (int row = 0; row < slips.Length; row++)
            {
                bool panel = row == 2;
                var outline = panel ? Hex(0x508683) : Hex(0xc29d66);
                Color tint = panel ? Green : Hex(0x684a2b);
                var sheet = Rect(page, "HatchSource-" + stage.cards[row].id, 646, 158 + row * 122, 586, 105);
                slips[row] = sheet;
                Box(sheet, 0, 4, 586, 105, Hex(0x091122), 10);
                Box(sheet, 0, 0, 586, 105, panel ? Hex(0x102c35) : Hex(0xf6ebd3),
                    10, outline, 1.5f, .09f);
                if (panel)
                {
                    Box(sheet, 6, 6, 574, 93, Color.clear, 7, Hex(0x2f585c), 1);
                    Box(sheet, 493, 58, 63, 5, Hex(0x235454), 2);
                    for (int i = 0; i < 5; i++)
                        Box(sheet, 493 + i * 14, 58, 7, 5, Green, 1);
                }
                else
                {
                    for (int i = 0; i < 3; i++)
                        Box(sheet, 490, 51 + i * 8, i == 2 ? 36 : 64, 2, outline);
                }
                Box(sheet, 25, 26, 52, 52, panel ? Night : Hex(0xead6af), panel ? 8 : 26, outline, 1.5f);
                ui.Label(sheet, stage.cards[row].id, 25, 25, 52, 52, 27, tint, MiddleCenter, true, ui.Mono);
                Box(sheet, 99, 18, 1, 69, outline);
                ui.Label(sheet, game.Book.roles[row] + (panel ? "   ·   실내 조작반" : "   ·   잠입 전 확보"),
                    125, 12, 355, 33, 17, tint, MiddleLeft, true);
                ui.Label(sheet, stage.cards[row].info, 124, 43, 350, 48, 24, panel ? Paper : Ink, MiddleLeft, true);
            }

            alarm = ui.Label(page, "", 646, 512, 586, 52, 18, Coral, MiddleCenter, true);
            var rules = game.Book.submit;
            ui.Label(page, $"제한 시간 {rules.escapeSeconds}초   ·   오답 시 공용 기회 1회와 {rules.penaltySeconds}초 차감",
                48, 597, 750, 44, 22, Gold, MiddleLeft, true);
            ui.Label(page, "해독 시작을 누르면 첫 자리의 표식이 펼쳐지고 시간이 흐릅니다.",
                48, 641, 844, 42, 18, Muted);
        }

        public void Refresh()
        {
            root.SetActive(game.PreparingEscape);
            if (!game.PreparingEscape) return;
            emptyCase.alpha = game.Retried ? 0 : 1;
            alarm.text = game.Retried ? "“표식이 바뀌었군. 새 암호를 풀어야겠어.”" :
                "경보 발생   ·   “……뭐야? 분명 제대로 열었는데?”";
        }

        // Presentation never gates the Start button or touches the clock.
        public IEnumerator Reveal()
        {
            for (float t = 0; game.PreparingEscape; t += Time.unscaledDeltaTime)
            {
                emptyCase.alpha = game.Retried ? 0 : 1 - Mathf.SmoothStep(0, 1, t / .34f);
                for (int i = 0; i < slips.Length; i++)
                {
                    float offset = Mathf.SmoothStep(34, 0, (t - .07f * i) / .20f);
                    slips[i].anchoredPosition = new Vector2(939 + offset, -210.5f - 122 * i);
                }
                if (t >= .34f) yield break;
                yield return null;
            }
        }
    }
}
