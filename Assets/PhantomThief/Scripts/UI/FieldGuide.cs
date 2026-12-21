using System;
using UnityEngine;
using static PhantomThief.MuseumUI;
using static UnityEngine.TextAnchor;

namespace PhantomThief
{
    internal sealed class FieldGuide
    {
        private readonly GameObject overlay;
        private readonly CanvasGroup puzzle;
        public bool Visible => overlay.activeSelf;

        public FieldGuide(MuseumUI ui, Transform page, GameObject records, Action turn)
        {
            puzzle = records.AddComponent<CanvasGroup>();
            var shade = Box(page, 0, 0, 1280, 720, new Color32(4, 10, 23, 220));
            shade.raycastTarget = true;
            overlay = shade.gameObject;
            overlay.name = "Field guide";
            var sheet = Box(shade.transform, 260, 64, 760, 592, Blue, 18, Hex(0x9d825c), 1.5f, .13f);
            var panel = sheet.transform;
            Diamond(panel, 45, 48, 19, Gold, true);
            Diamond(panel, 45, 48, 7, Gold);
            ui.Label(panel, "기록과 표식 읽는 법", 77, 18, 600, 60, 28, Paper, MiddleLeft, true);
            Box(panel, 35, 90, 688, 1, Line);
            ui.Label(panel, "01   기록 대조", 36, 100, 250, 38, 19, Gold, MiddleLeft, true);
            ui.Label(panel, "수첩과 현장 단서를 대조해 세 사람의 기록을 한 장씩 고르세요.\n카드 오른쪽의 빗금은 의심 표시입니다. 표시한 카드도 고를 수 있습니다.",
                36, 141, 700, 58, 18, Paper).lineSpacing = 1.17f;
            ui.Label(panel, "02   표식 해독", 36, 212, 330, 36, 19, Gold, MiddleLeft, true);
            ui.Label(panel, "네 묶음을 왼쪽부터 한 자리씩 읽으세요. 각 묶음의 8, 4, 2, 1 아래에서\n채운 점이 한 개 또는 세 개인 열만 더합니다. 남는 열이 없으면 0입니다.",
                36, 250, 700, 60, 18, Paper).lineSpacing = 1.17f;

            // Fixed examples of odd and even counts, independent of the player's choice.
            var legend = Box(panel, 36, 326, 688, 89, Hex(0x0f1c30), 10, Line, 1).transform;
            for (int i = 0; i < 4; i++)
            {
                int x = 86 + i * 172;
                if (i > 0) Box(legend, x - 86, 15, 1, 59, Line);
                for (int row = 0; row < 3; row++)
                {
                    bool full = row < i;
                    Box(legend, x - 51, 15 + row * 21, 14, 14, full ? Gold : Night, 7, full ? Gold : Muted, 1.5f);
                }
                ui.Label(legend, i % 2 == 1 ? "더하기" : "건너뛰기", x - 17, 0, 98, 89,
                    17, i % 2 == 1 ? Gold : Muted, MiddleLeft, true);
            }
            ui.Label(panel, "점을 누르면 계산용 빗금을 긋거나 지울 수 있습니다. 기록을 바꾸면 지워집니다.",
                36, 417, 690, 40, 16, Muted);
            ui.Label(panel, "03   기록과 암호 제출", 36, 465, 350, 35, 19, Gold, MiddleLeft, true);
            ui.Label(panel, "숫자 네 자리를 직접 입력하세요. 기록 세 장과 암호가\n모두 맞아야 열립니다. 기회는 잠금마다 세 번입니다.",
                36, 504, 495, 60, 17, Paper).lineSpacing = 1.16f;
            ui.ActionButton(panel, "CloseRules", "닫기", 542, 494, 181, 62, () =>
            {
                overlay.SetActive(false);
                puzzle.blocksRaycasts = true;
                turn();
            }, out _);
            overlay.SetActive(false);
        }

        public void Open()
        {
            puzzle.blocksRaycasts = false;
            overlay.SetActive(true);
        }
    }
}
