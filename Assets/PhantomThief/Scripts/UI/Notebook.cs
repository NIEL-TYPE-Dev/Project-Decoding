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
        private readonly GameSession game;
        private readonly List<string> pages = new List<string>();
        private readonly Dictionary<string, GameObject> inspections = new Dictionary<string, GameObject>();
        private readonly Text source, body;
        private readonly Button[] tabs = new Button[3];
        private readonly Text[] tabLabels = new Text[3];
        private readonly Action turn;
        private int index, relevantCount, lastStage;

        public Notebook(MuseumUI ui, Transform parent, GameSession session, Action turn)
        {
            game = session;
            this.turn = turn;
            var book = Box(parent, 48, 513, 578, 179, Blue, 12, Hex(0x405677), 1.4f, .11f).transform;
            Box(book, 0, 17, 4, 145, Gold, 2);
            ui.Label(book, "괴도의 수첩", 20, 6, 129, 35, 18, Gold, MiddleLeft, true);
            Box(book, 140, 16, 1, 18, Line);
            source = ui.Label(book, "", 155, 6, 320, 35, 16, Muted);
            AddArrow(book, -1, 482);
            AddArrow(book, 1, 526);
            Box(book, 20, 47, 538, 1, Line);
            body = ui.Label(book, "", 20, 50, 538, 84, 18, Paper);
            body.name = "NoteText";

            for (int i = 0; i < tabs.Length; ++i)
            {
                int tab = i;
                var tabPlate = Box(book, 19, 136, 160, 33, Night, 6);
                tabs[i] = Clickable(tabPlate, "Bookmark-" + i, () => Open(tab));
                tabLabels[i] = ui.Label(tabPlate.transform, "", 0, 0, 160, 32, 15, Muted, MiddleCenter, true);
            }
            AddInspection(ui, parent, "shift", "마감 표시판", 12, 179, new Rect(88, 271, 96, 66));
            AddInspection(ui, parent, "keyRule", "열쇠 보관함", 225, 179, new Rect(328, 271, 98, 66));
            AddInspection(ui, parent, "desk", "보안 데스크", 113, 190, new Rect(98, 248, 316, 89));
        }

        private void AddArrow(Transform parent, int step, int x)
        {
            var arrow = Box(parent, x, 7, 37, 34, Hex(0x273b57), 7, Line, 1);
            Clickable(arrow, step < 0 ? "NotePrev" : "NoteNext",
                () => Open(index < 0 ? (step < 0 ? pages.Count - 1 : 0) : (index + step + pages.Count) % pages.Count));
            Stroke(arrow.transform, 18, 14, 10, -step * 43, Paper);
            Stroke(arrow.transform, 18, 20, 10, step * 43, Paper);
        }

        private void AddInspection(MuseumUI ui, Transform parent, string id, string label, int x, int width, Rect area)
        {
            var plate = Box(parent, 48 + x, 337, width, 40, Hex(0x101f36), 9, Gold, 1.4f);
            Clickable(plate, "Inspect-" + id, () =>
            {
                game.Inspect(id);
                OrderPages();
                Open(pages.IndexOf(id));
            });
            // Clicks on the illustrated object bubble up to its caption button.
            var hit = Box(plate.transform, area.x - 48 - x, area.y - 337, area.width, area.height, Color.clear);
            hit.raycastTarget = true;
            Box(plate.transform, 21, 11, 14, 14, Ink, 7, Gold, 2);
            Stroke(plate.transform, 36, 26, 10, -45, Gold, 2.5f);
            ui.Label(plate.transform, label, 38, -1, width - 47, 40, 17, Paper, MiddleCenter, true);
            inspections.Add(id, plate.gameObject);
        }

        // Current sources get direct bookmarks. The arrows also reach all earlier documents.
        private void OrderPages()
        {
            pages.Clear();
            pages.AddRange(game.Current.notes);
            foreach (var id in game.Current.inspect)
                if (HasNote(id)) pages.Add(id);
            relevantCount = pages.Count;
            foreach (string id in game.Notes)
                if (!pages.Contains(id)) pages.Add(id);
        }

        private bool HasNote(string id)
        {
            foreach (string note in game.Notes)
                if (note == id) return true;
            return false;
        }

        public void Refresh()
        {
            foreach (var pair in inspections)
                pair.Value.SetActive(Array.IndexOf(game.Current.inspect, pair.Key) >= 0);
            OrderPages();
            if (lastStage != game.Current.id)
            {
                lastStage = game.Current.id;
                index = relevantCount == 0 ? -1 : 0;
            }
            Show();
        }

        private void Open(int page)
        {
            index = page;
            Show();
            turn();
        }

        private void Show()
        {
            var note = index < 0 ? null : game.Book.Source(pages[index]);
            source.text = note == null ? "보물방 입구" : Origin(note) + "  ·  " +
                (note.id == "desk" ? Bookmark(note.id) : note.label);
            string text = note?.text ?? "보안 데스크를 눌러 출입 로그와 복도 영상을 살펴보자.";
            body.fontSize = 18;
            body.lineSpacing = 1.06f;
            SetWrapped(body, text);
            bool showTabs = relevantCount > 0 && body.preferredHeight <= 84;
            float height = showTabs ? 84 : 117;
            while (body.preferredHeight > height && body.fontSize > 15)
            {
                body.fontSize--;
                SetWrapped(body, text);
            }
            for (int i = 0; i < tabs.Length; i++)
            {
                bool display = i < relevantCount && showTabs;
                tabs[i].gameObject.SetActive(display);
                if (!display) continue;
                float width = relevantCount == 3 ? 174 : 265;
                var panel = (Plate)tabs[i].targetGraphic;
                panel.rectTransform.sizeDelta = new Vector2(width, 33);
                panel.rectTransform.anchoredPosition = new Vector2(19 + i * (width + 8) + width / 2, -152);
                tabLabels[i].rectTransform.anchoredPosition = new Vector2(width / 2, -16);
                tabLabels[i].text = Bookmark(pages[i]);
                tabLabels[i].color = index == i ? Gold : Muted;
                panel.Style(index == i ? Hex(0x334259) : Hex(0x122138), 6,
                    index == i ? Hex(0x937e5b) : Line, 1);
            }
            body.rectTransform.sizeDelta = new Vector2(538, height);
            body.rectTransform.anchoredPosition = new Vector2(289, -50 - height / 2);
        }

        private static string Origin(Evidence note) =>
            note.stage == 0 ? "잠입 전" : note.stage == 1 ? "정문" : "보안 데스크";

        private static string Bookmark(string id) => id switch
        {
            "gateNote" => "관장 수첩",
            "shift" => "마감 표시판",
            "keyRule" => "정문 · 인계 규정",
            "desk" => "야간 근무 화면",
            "vaultPolicy" => "금고 운용 지침",
            "caseLedger" => "보안 데스크 · 인계 대장",
            "route" => "정비도와 답사 사진",
            _ => id
        };
    }
}
