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
        private static readonly Color Print = Hex(0x252531), Ruby = Hex(0x972735);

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

            Box(paper, 74, 204, 298, 277, Color.clear, 0, Print, 2);
            var portrait = Rect(paper, "WantedPortrait", 80, 210, 286, 265).gameObject.AddComponent<DeviceArt>();
            portrait.Show(19, false);
            Box(paper, 417, 204, 1, 277, Print);

            var notice = Rect(paper, "WantedNotice", 462, 204, 576, 277);
            ui.Label(notice, "WANTED", 0, -13, 576, 80, 61, Ruby, MiddleCenter, true, ui.Display);
            Box(notice, 0, 30, 105, 2, Ruby);
            Box(notice, 471, 30, 105, 2, Ruby);
            Diamond(notice, 105, 31, 9, Ruby);
            Diamond(notice, 471, 31, 9, Ruby);
            Box(notice, 66, 88, 142, 49, Ruby);
            rank = ui.Label(notice, "", 66, 87, 142, 49, 33, Paper, MiddleCenter, true, ui.Mono);
            title = ui.Label(notice, "", 230, 75, 312, 72, 49, Print, MiddleLeft, true, ui.Display);
            Box(notice, 0, 181, 222, 1, Print);
            Box(notice, 354, 181, 222, 1, Print);
            ui.Label(notice, "현 상 금", 222, 160, 132, 40, 23, Print, MiddleCenter, true);
            bounty = ui.Label(notice, "", 0, 193, 576, 84, 56, Ruby, MiddleCenter, true);
            rank.name = "NewspaperRank";
            title.name = "NewspaperTitle";
            bounty.name = "NewspaperBounty";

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
            Root.SetActive(true);
        }
    }
}
