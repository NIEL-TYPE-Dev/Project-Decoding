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
        private readonly Text heading, caption, summary, plateTitle;
        private readonly DeviceArt scene;
        private readonly GameObject footage, seal, board;
        private readonly ExploreRegion[] regions;
        private ExploreRegion current;

        public ExplorationView(MuseumUI ui, Transform parent, StageBook book, Action close, Action<ExploreObject> inspect)
        {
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
            plateTitle = ui.Label(art, "크레인 사양", 250, 155, 136, 28, 16, Gold, MiddleCenter, true);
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
            var picture = Scaled(paper, "DetailArt", 112, 87, 416, 294, 1.5f);
            footage = Rect(picture, "CameraFrame", 0, 0, 416, 294).gameObject;
            Art(footage.transform, 0, 0, 416, 294, 12);
            ui.Label(footage.transform, "서명대 확대", 231, 33, 157, 40, 17, Hex(0xb5d6ed), MiddleCenter, true);
            ui.Label(footage.transform, book.roles[1], 231, 79, 157, 40, 16, Ink, MiddleCenter, true);
            ui.Label(footage.transform, book.roles[2], 231, 167, 157, 40, 16, Ink, MiddleCenter, true);
            seal = Art(picture, 0, 0, 416, 294, 9).transform.parent.gameObject;
            board = Rect(picture, "Procedure", 0, 0, 416, 294).gameObject;
            Art(board.transform, 0, 0, 416, 294, 10);
            var plate = book.Source("procedure");
            ui.Label(board.transform, plate.label, 30, 24, 356, 40, 21, Gold, MiddleCenter, true);
            ui.Label(board.transform, "주 모터", 235, 74, 76, 32, 14, Gold, MiddleCenter, true);
            ui.Label(board.transform, "보조 모터", 310, 74, 76, 32, 14, Hex(0xb5d6ed), MiddleCenter, true);
            string[] rows = plate.text.Split('\n');
            for (int i = 0; i < rows.Length; ++i)
                ui.Label(board.transform, rows[i].Split('　')[0], 27, 119 + i * 82, 205, 40,
                    17, Paper, MiddleCenter, true);
            Box(paper, 44, 548, 760, 1, Line);
            summary = ui.Label(paper, "", 48, 553, 752, 91, 20, Paper, MiddleCenter);
            summary.name = "NoteText";
            summary.lineSpacing = 1.16f;
        }

        public void Prepare(Stage location)
        {
            var (id, title) = location.exploreArt switch
            {
                "booth.svg" => (8, "정문 당직 창구"),
                "desk.svg" => (7, "보안 데스크"),
                "vault.svg" => (3, "보물 금고"),
                "roof.svg" => (5, "화물용 천창"),
                _ => throw new InvalidOperationException("탐색 그림을 확인하세요.")
            };
            Focus(null);
            heading.text = title;
            scene.Show(id, false);
            plateTitle.gameObject.SetActive(location.id == 5);
            foreach (var region in regions) region.gameObject.SetActive(region.Stage == location.id);
        }

        public void Observe(Evidence note)
        {
            footage.SetActive(note.id == "video");
            seal.SetActive(note.id == "seal");
            board.SetActive(note.id == "procedure");
            caption.text = note.label;
            SetWrapped(summary, note.text);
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
