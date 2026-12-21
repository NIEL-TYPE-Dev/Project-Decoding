using System;
using UnityEngine;
using UnityEngine.UI;
using static PhantomThief.MuseumUI;
using static UnityEngine.TextAnchor;

namespace PhantomThief
{
    internal sealed class ExplorationView
    {
        public readonly GameObject Root, Observation;
        private readonly GameSession game;
        private readonly Text heading, caption, summary;
        private readonly DeviceArt scene, detail;
        private readonly GameObject cart, folder, sensor, plaques, rail, reports;
        private readonly RectTransform[] copies = new RectTransform[2];
        private readonly RectTransform picture;
        private readonly ExploreRegion[] regions;
        private ExploreRegion current;
        private int report;
        private string group;
        private bool fromScene;

        public ExplorationView(MuseumUI ui, Transform parent, GameSession game, Action close,
            Action<ExploreObject> inspect, Action turn)
        {
            this.game = game;
            var book = game.Book;
            var panel = Box(parent, 225, 29, 830, 662, Blue, 15, Hex(0x907855), 1.6f).transform;
            Root = panel.gameObject;
            Root.name = "ExploreView";
            heading = ui.Label(panel, "", 28, 9, 288, 60, 24, Gold, MiddleLeft, true);
            ui.Label(panel, "물건을 클릭하거나 Tab으로 선택 후 Enter", 298, 10, 372, 58, 16, Muted, MiddleCenter);
            ui.Secondary(panel, "CloseExplore", "닫기", 687, 17, 116, 48, close);

            // One scaled parent for the illustration and all hit regions. Side margins have no targets.
            int w = book.exploration.viewBox[0], h = book.exploration.viewBox[1];
            var art = Scaled(panel, "ExploreArt", 22, 82, w, h, 786f / w);
            scene = Art(art, 0, 0, w, h, 8);
            cart = Rect(art, "Cart", 0, 0, w, h).gameObject;
            ui.Label(cart.transform, "적재 방법", 42, 149, 150, 35, 17, Gold, MiddleCenter, true);
            ui.Label(cart.transform, "케이스 주의사항", 224, 149, 150, 35, 16, Gold, MiddleCenter, true);
            folder = Rect(art, "Reports", 0, 0, w, h).gameObject;
            ui.Label(folder.transform, "공통 색인표", 88, 36, 270, 45, 18, Ink, MiddleCenter, true);
            for (int c = 0; c < 2; c++)
            {
                ui.Label(folder.transform, book.stages[3].Card(2, c).info, 49 + 175 * c, 120, 143, 36,
                    18, Ink, MiddleCenter, true);
                AppraisalDiagram.Draw(ui, folder.transform, c, 73 + 175 * c, 157, 95);
            }
            regions = new ExploreRegion[book.exploration.objects.Length];
            for (int i = 0; i < regions.Length; i++)
            {
                var item = book.exploration.objects[i];
                var r = item.rect;
                var node = Rect(art, item.id, r[0], r[1], r[2], r[3]);
                var region = node.gameObject.AddComponent<ExploreRegion>();
                region.Bind(item, Focus, () => inspect(item));
                regions[i] = region;
            }

            var paper = Box(parent, 216, 30, 848, 660, Blue, 15, Hex(0x907855), 1.6f, .1f).transform;
            Observation = paper.gameObject;
            Observation.name = "Observation";
            Diamond(paper, 43, 43, 17, Gold, true);
            caption = ui.Label(paper, "", 72, 12, 577, 60, 26, Gold, MiddleLeft, true);
            ui.Secondary(paper, "CloseDetail", "닫기", 699, 18, 116, 49, close);
            picture = Scaled(paper, "DetailArt", 112, 87, 416, 294, 1.5f);
            detail = Art(picture, 0, 0, 416, 294, 9);
            sensor = Rect(picture, "Sensor", 0, 0, 416, 294).gameObject;
            ui.Label(sensor.transform, "금속 고정 장치", 243, 85, 150, 36, 15, Gold, MiddleCenter, true);
            ui.Label(sensor.transform, "검사 영역", 243, 198, 150, 36, 15, Gold, MiddleCenter, true);
            plaques = Rect(picture, "Plaques", 0, 0, 416, 294).gameObject;
            string[] names = { "자수정", "에메랄드", "사파이어", "붉은 루비", "토파즈", "다이아몬드" };
            for (int i = 0; i < names.Length; i++)
            {
                ui.Label(plaques.transform, "①②③④⑤⑥"[i].ToString(), 10 + 66 * i, 110, 66, 40, 18, Gold, MiddleCenter, true);
                ui.Label(plaques.transform, names[i], 10 + 66 * i, 152, 66, 40, 11, Paper, MiddleCenter, true);
            }
            rail = Rect(picture, "Rail", 0, 0, 416, 294).gameObject;
            ui.Label(rail.transform, "고정 마개", 12, 54, 106, 36, 15, Gold, MiddleCenter, true);
            ui.Label(rail.transform, "이송구", 295, 54, 106, 36, 15, Gold, MiddleCenter, true);

            reports = Rect(paper, "AppraisalDetail", 0, 0, 848, 660).gameObject;
            Box(reports.transform, 55, 117, 390, 390, Night, 18, Line, 1);
            for (int c = 0; c < copies.Length; c++)
                copies[c] = AppraisalDiagram.Draw(ui, reports.transform, c, 75, 137, 350);
            ui.Label(reports.transform, "감정도", 503, 152, 250, 54, 25, Gold, MiddleLeft, true);
            ui.Label(reports.transform, "▲   기준면\n●   점 모양\n━   바늘 모양", 506, 213, 250, 140,
                21, Paper, MiddleLeft, true).lineSpacing = 1.45f;
            ui.Secondary(reports.transform, "Rotate", "180° 회전", 503, 385, 243, 64,
                () => { game.RotateAppraisal(report); ShowRotation(); turn(); }, 22);
            summary = ui.Label(paper, "", 48, 546, 752, 96, 20, Paper, MiddleCenter);
            summary.name = "NoteText";
            summary.lineSpacing = 1.16f;
        }

        public void Prepare(string parent = null, bool nested = false)
        {
            var location = game.Viewed;
            group = parent;
            fromScene = nested;
            Focus(null);
            cart.SetActive(group == "cart");
            folder.SetActive(group == "folder");
            heading.text = group != null ? game.Book.Source(group).label :
                location.id switch { 1 => "정문 당직 창구", 4 => "전시 케이스", _ => location.location };
            int art = group == "cart" ? 13 : group == "folder" ? 15 :
                location.id switch { 1 => 8, 2 => 7, _ => location.id };
            scene.Show(art, false);
            for (int i = 0; i < regions.Length; i++)
            {
                var item = game.Book.exploration.objects[i];
                regions[i].gameObject.SetActive(item.stage == location.id &&
                    (group == null ? string.IsNullOrEmpty(item.parent) : item.parent == group));
            }
        }

        public bool BackToScene()
        {
            if (!Root.activeInHierarchy || !fromScene) return false;
            Prepare();
            return true;
        }

        public void Observe(Evidence note)
        {
            int art = note.id switch
            {
                "seal" => 9, "ruby" => 14, "handling" => 16,
                "plaques" => 17, "rail" => 18, "report1" or "report2" => 0,
                _ => throw new InvalidOperationException("관찰 그림을 확인하세요.")
            };
            picture.gameObject.SetActive(art != 0);
            reports.SetActive(art == 0);
            if (art == 0)
            {
                report = note.id == "report1" ? 0 : 1;
                for (int c = 0; c < copies.Length; c++) copies[c].parent.gameObject.SetActive(c == report);
                ShowRotation();
            }
            else detail.Show(art, false);
            sensor.SetActive(note.id == "handling");
            plaques.SetActive(note.id == "plaques");
            rail.SetActive(note.id == "rail");
            caption.text = note.label;
            bool longText = note.id == "handling" || note.id == "plaques";
            float scale = longText ? 1.14f : 1.5f;
            picture.localScale = new Vector3(scale, scale, 1);
            picture.anchoredPosition = new Vector2(424 - 208 * scale, -87);
            summary.rectTransform.sizeDelta = new Vector2(752, longText ? 210 : 96);
            summary.rectTransform.anchoredPosition = new Vector2(424, longText ? -535 : -594);
            SetWrapped(summary, note.text);
        }

        private void ShowRotation()
        {
            copies[report].localRotation = Quaternion.Euler(0, 0, game.IsRotated(report) ? 180 : 0);
        }

        private void Focus(ExploreRegion region)
        {
            if (current != null) current.Highlight(false);
            current = region;
            if (current != null) current.Highlight(true);
        }

        public void Cycle(bool reverse)
        {
            if (!Root.activeInHierarchy) return;
            int start = current ? Array.IndexOf(regions, current) : (reverse ? 0 : -1);
            for (int n = 1; n <= regions.Length; n++)
            {
                int index = (start + (reverse ? -n : n) + regions.Length) % regions.Length;
                if (!regions[index].gameObject.activeInHierarchy) continue;
                Focus(regions[index]);
                break;
            }
        }

        public void Activate()
        {
            if (Root.activeInHierarchy && current && current.Button.IsInteractable())
                current.Button.onClick.Invoke();
        }
    }
}
