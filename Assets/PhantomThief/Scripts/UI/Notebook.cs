using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static PhantomThief.MuseumUI;
using static UnityEngine.TextAnchor;

namespace PhantomThief
{
    internal sealed class Notebook
    {
        private const int PageSize = 5;
        public readonly GameObject Root;
        private readonly GameSession game;
        private readonly Text origin, title, body, pageNumber;
        private readonly Button briefing, journal, previous, next;
        private readonly Dictionary<string, Button> entries = new Dictionary<string, Button>();
        private readonly Action turn, readManual;
        private int currentPage;

        public Notebook(MuseumUI ui, Transform page, GameSession session, Action close, Action manual, Action turn)
        {
            game = session;
            this.turn = turn;
            readManual = manual;
            var sheet = Box(page, 124, 80, 1032, 560, Blue, 16, Hex(0x78674b), 1.5f, .12f).transform;
            Root = sheet.gameObject;
            Root.name = "Notebook";
            Diamond(sheet, 43, 47, 17, Gold, true);
            ui.Label(sheet, "괴도의 수첩", 71, 17, 315, 55, 28, Paper, MiddleLeft, true);
            ui.Secondary(sheet, "CloseBook", "닫기", 882, 22, 116, 48, close);
            Box(sheet, 34, 90, 964, 1, Line);
            briefing = ui.Secondary(sheet, "Briefing", "작전 자료", 34, 121, 160, 50, () => { Show(false); turn(); });
            journal = ui.Secondary(sheet, "Journal", "조사 수첩", 205, 121, 160, 50, () => { Show(true); turn(); });

            foreach (var source in game.Book.sources)
            {
                if (source.kind == "visible") continue;
                string id = source.id;
                var button = ui.Secondary(sheet, "Note-" + id, source.label, 34, 187, 331, 49,
                    () => Select(source), 17);
                entries.Add(id, button);
            }
            previous = ui.Secondary(sheet, "NotePrev", "이전", 34, 476, 108, 48, () => TurnPage(-1), 17);
            next = ui.Secondary(sheet, "NoteNext", "다음", 257, 476, 108, 48, () => TurnPage(1), 17);
            pageNumber = ui.Label(sheet, "", 142, 476, 115, 48, 17, Gold, MiddleCenter, true);
            var paper = Box(sheet, 395, 121, 603, 403, Hex(0x102037), 12, Line, 1.4f).transform;
            Box(paper, 0, 21, 4, 361, Gold, 2);
            origin = ui.Label(paper, "", 36, 19, 535, 35, 17, Gold, MiddleLeft, true);
            title = ui.Label(paper, "", 36, 54, 535, 53, 25, Paper, MiddleLeft, true);
            Box(paper, 36, 117, 531, 1, Line);
            body = ui.Label(paper, "", 36, 137, 531, 245, 20, Hex(0xd6e0ed), UpperLeft);
            body.name = "NoteText";
            body.lineSpacing = 1.2f;
        }

        public static string Origin(Evidence source) => source.stage switch
        {
            0 => source.id == "gateNote" ? "잠입 전   /   작전 자료" : "작전 자료   /   박물관 보안 매뉴얼",
            1 => "박물관 입구   /   당직 창구",
            2 => "특별전 전시실   /   " + (source.id == "loading" || source.id == "handling" ? "운반대" : "빈 전시대"),
            3 => "보물 금고   /   금고 문",
            _ => "전시 케이스   /   감정서 서류철"
        };

        private static void Highlight(Button button, bool active)
        {
            ((Plate)button.targetGraphic).Style(active ? Hex(0x374559) : Hex(0x192b43), 8,
                active ? Gold : Line, active ? 1.5f : 1);
            button.GetComponentInChildren<Text>(true).color = active ? Gold : Paper;
        }

        public void Show(bool fieldNotes)
        {
            Highlight(briefing, !fieldNotes);
            Highlight(journal, fieldNotes);
            ShowPage(fieldNotes ? game.Notes : game.Book.briefing, 0);
        }

        private void TurnPage(int direction)
        {
            ShowPage(game.Notes, currentPage + direction);
            turn();
        }

        private static void SetPageButton(Button button, bool visible, bool enabled)
        {
            button.gameObject.SetActive(visible);
            button.interactable = enabled;
            button.GetComponentInChildren<Text>(true).color = enabled ? Paper : Muted;
        }

        private void ShowPage(IReadOnlyList<string> list, int page)
        {
            currentPage = Mathf.Clamp(page, 0, (list.Count - 1) / PageSize);
            int start = currentPage * PageSize;
            int end = Math.Min(start + PageSize, list.Count);
            bool paged = list.Count > PageSize;
            SetPageButton(previous, paged, start > 0);
            SetPageButton(next, paged, end < list.Count);
            pageNumber.text = paged ? $"{currentPage + 1}쪽" : "";
            foreach (var button in entries.Values) button.gameObject.SetActive(false);
            for (int i = start; i < end; i++)
            {
                var button = entries[list[i]];
                ((RectTransform)button.transform).anchoredPosition = new Vector2(199.5f, -212 - 57 * (i - start));
                button.gameObject.SetActive(true);
            }
            if (list.Count > 0) Display(game.Book.Source(list[start]));
            else
            {
                origin.text = "현장 기록";
                title.text = "조사 수첩";
                body.text = "아직 기록한 내용이 없다.";
            }
        }

        private void Select(Evidence source)
        {
            if (source.id == game.Book.guide.source) readManual();
            else { Display(source); turn(); }
        }

        private void Display(Evidence source)
        {
            foreach (var pair in entries) Highlight(pair.Value, source.id == pair.Key);
            origin.text = Origin(source);
            title.text = source.label;
            body.fontSize = 20;
            SetWrapped(body, source.text);
            while (body.fontSize > 16 && body.preferredHeight > 246)
            {
                body.fontSize--;
                SetWrapped(body, source.text);
            }
        }
    }
}
