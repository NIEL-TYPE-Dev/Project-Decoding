using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using static PhantomThief.MuseumUI;
using static UnityEngine.TextAnchor;

namespace PhantomThief
{
    internal sealed class NewspaperView
    {
        public readonly GameObject Root;
        private readonly Text rank, title, bounty;
        private readonly RectTransform highlight;
        private static readonly Color Print = Hex(0x252531), Ruby = Hex(0x972735);
        private const int RowHeight = 46;

        public NewspaperView(MuseumUI ui, Transform parent, Action restart)
        {
            var page = Rect(parent, "Newspaper", 0, 0, 1280, 720);
            Root = page.gameObject;
            Box(page, 0, 0, 1280, 720, Hex(0x182a41), 0, default, 0, .45f);
            // Folded sheets, double rules and a red special-edition imprint.
            Box(page, 90, 39, 1100, 568, Night);
            Box(page, 95, 37, 1090, 563, Hex(0xb5a889));
            Box(page, 89, 33, 1102, 563, Hex(0xd6c9ad));
            var paper = Box(page, 84, 26, 1112, 566, Hex(0xf9efd6), 0, default, 0, .055f).transform;
            Box(paper, 35, 30, 106, 42, Ruby);
            ui.Label(paper, "호   외", 35, 29, 106, 42, 24, Paper, MiddleCenter, true, ui.Display);
            ui.Label(paper, "DAILY NEWS", 164, 4, 784, 86, 64, Print, MiddleCenter, true, ui.Display);
            ui.Label(paper, "다음 날 아침", 828, 29, 249, 43, 19, Print, MiddleRight, true, ui.Display);
            Box(paper, 34, 92, 1044, 4, Print);
            Box(paper, 34, 100, 1044, 1, Print);
            ui.Label(paper, "박물관의 붉은 루비, 또다시 괴도의 손에!", 34, 101, 1044, 83,
                43, Print, MiddleCenter, true, ui.Display);
            Box(paper, 34, 186, 1044, 2, Print);

            Box(paper, 35, 204, 298, 277, Color.clear, 0, Print, 2);
            var portrait = Rect(paper, "WantedPortrait", 41, 210, 286, 265).gameObject.AddComponent<DeviceArt>();
            portrait.Show(19, false);
            Box(paper, 351, 204, 1, 277, Print);
            Box(paper, 749, 204, 1, 277, Print);
            ui.Label(paper, "WANTED", 357, 196, 386, 68, 48, Ruby, MiddleCenter, true, ui.Display);
            Box(paper, 402, 267, 296, 1.5f, Ruby);
            rank = ui.Label(paper, "", 357, 273, 386, 50, 35, Ruby, MiddleCenter, true, ui.Mono);
            title = ui.Label(paper, "", 357, 317, 386, 63, 42, Print, MiddleCenter, true, ui.Display);
            Box(paper, 402, 398, 94, 1, Print);
            Box(paper, 604, 398, 94, 1, Print);
            ui.Label(paper, "현 상 금", 497, 379, 106, 36, 20, Print, MiddleCenter, true);
            bounty = ui.Label(paper, "", 357, 411, 386, 67, 43, Ruby, MiddleCenter, true);
            rank.name = "NewspaperRank";
            title.name = "NewspaperTitle";
            bounty.name = "NewspaperBounty";

            var table = Rect(paper, "GradeTable", 769, 204, 308, 277);
            Box(table, 0, 0, 308, 41, Print);
            ui.Label(table, "지명수배 등급표", 0, -1, 308, 41, 20, Paper, MiddleCenter, true);
            highlight = Box(table, 0, 42, 308, RowHeight, Hex(0xefd2ac)).rectTransform;
            Box(highlight, 0, 0, 4, RowHeight, Ruby);
            for (int i = 0; i < EscapeEvaluation.Grades.Count; i++)
            {
                var grade = EscapeEvaluation.Grades[i];
                float y = 42 + i * RowHeight;
                string amount = grade.bounty == 100_000_000 ? "1억 원" :
                    (grade.bounty / 10_000).ToString("N0", CultureInfo.InvariantCulture) + "만 원";
                ui.Label(table, grade.rank, 4, y, 42, RowHeight, 25, Ruby, MiddleCenter, true, ui.Mono);
                ui.Label(table, grade.title, 50, y, 134, RowHeight, 17, Print, MiddleLeft, true);
                ui.Label(table, amount, 174, y, 122, RowHeight, 17, Print, MiddleRight);
                Box(table, 0, y + RowHeight, 308, 1, Hex(0xb8a98d));
            }
            Box(paper, 34, 497, 1044, 2, Print);
            ui.Label(paper, "경찰은 괴도의 행방을 파악하는 데 또다시 실패했다고 밝혔다.",
                34, 500, 1044, 60, 21, Print, MiddleCenter, true, ui.Display);
            ui.ActionButton(page, "Restart", "처음부터", 515, 624, 250, 64, restart, out _);
        }

        public void Publish(EscapeEvaluation result)
        {
            rank.text = result.Rank + " RANK";
            title.text = result.Title;
            bounty.text = "₩" + result.Bounty.ToString("N0", CultureInfo.InvariantCulture);
            highlight.anchoredPosition = new Vector2(154, -42 - RowHeight * (result.GradeIndex + .5f));
            Root.SetActive(true);
        }
    }
}
