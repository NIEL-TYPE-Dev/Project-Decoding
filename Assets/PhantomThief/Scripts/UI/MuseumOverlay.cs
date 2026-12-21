using System;
using UnityEngine;
using UnityEngine.UI;
using static PhantomThief.MuseumUI;
using static UnityEngine.TextAnchor;

namespace PhantomThief
{
    // Exactly one front sheet receives clicks. Closing a detail returns to its owner.
    internal sealed class MuseumOverlay
    {
        private readonly GameSession game;
        private readonly GameObject shade, detail, travel;
        private readonly ExplorationView exploration;
        private readonly CanvasGroup behind;
        private readonly Notebook notebook;
        private readonly FieldGuide guide;
        private readonly Text source, title, body;
        private readonly Button[] places = new Button[4];
        private readonly Action turn;
        private GameObject parent;
        public bool Visible => shade.activeSelf;

        public MuseumOverlay(MuseumUI ui, Transform page, CanvasGroup behind, GameSession game, Action turn, Action refresh)
        {
            this.behind = behind;
            this.game = game;
            this.turn = turn;
            var cover = Box(page, 0, 0, 1280, 720, new Color32(3, 9, 20, 219));
            cover.raycastTarget = true;
            shade = cover.gameObject;
            shade.name = "Overlay";
            var root = cover.transform;
            guide = new FieldGuide(ui, root, game.Book, Close);
            notebook = new Notebook(ui, root, game, Close, () => Manual(false), turn);

            exploration = new ExplorationView(ui, root, game.Book, Close, Inspect);

            var paper = Box(root, 231, 136, 818, 448, Blue, 15, Hex(0x907855), 1.6f, .15f).transform;
            detail = paper.gameObject;
            detail.name = "Evidence";
            Diamond(paper, 50, 47, 15, Gold, true);
            source = ui.Label(paper, "", 78, 26, 665, 40, 18, Gold);
            title = ui.Label(paper, "", 42, 73, 724, 60, 29, Paper, MiddleLeft, true);
            Box(paper, 42, 151, 734, 1, Line);
            body = ui.Label(paper, "", 42, 180, 734, 155, 22, Paper, UpperLeft);
            body.name = "NoteText";
            body.lineSpacing = 1.28f;
            Box(paper, 42, 349, 734, 1, Line);
            ui.Label(paper, "조사 수첩", 42, 365, 334, 60, 18, Muted);
            ui.Secondary(paper, "CloseDetail", "닫기", 615, 369, 161, 54, Close);

            var map = Box(root, 340, 103, 600, 514, Blue, 15, Hex(0x907855), 1.5f, .1f).transform;
            travel = map.gameObject;
            travel.name = "Places";
            Diamond(map, 47, 51, 17, Gold, true);
            ui.Label(map, game.Book.travel.openLabel, 74, 18, 289, 64, 26, Gold, MiddleLeft, true);
            ui.Secondary(map, "CloseTravel", "닫기", 449, 27, 116, 48, Close);
            Box(map, 35, 98, 530, 1, Line);
            for (int i = 0; i < places.Length; i++)
            {
                var site = game.Book.stages[i];
                places[i] = ui.Secondary(map, "Visit-" + site.id, site.location, 35, 127 + i * 90, 530, 73,
                    () => { game.Visit(site.id); Close(); refresh(); }, 21);
                ui.Label(places[i].transform, "0" + site.id, 22, 0, 60, 73, 21, Gold, MiddleLeft, true, ui.Mono);
                Stroke(places[i].transform, 491, 32, 13, -44, Paper);
                Stroke(places[i].transform, 491, 41, 13, 44, Paper);
            }
            shade.SetActive(false);
            Show(null);
        }

        public void Explore()
        {
            if (!game.CanExplore || Visible) return;
            exploration.Prepare(game.Viewed);
            Show(exploration.Root);
        }

        public void CycleObject(bool reverse) => exploration.Cycle(reverse);
        public void ActivateObject() => exploration.Activate();

        private void Inspect(ExploreObject item)
        {
            if (!exploration.Root.activeInHierarchy || !game.CanExplore || game.Viewed.id != item.stage) return;
            var note = game.Book.Source(item.id);
            if (item.save)
            {
                game.Inspect(item.id);
                source.text = Notebook.Origin(note);
                title.text = note.label;
                SetWrapped(body, note.text);
                Show(detail, exploration.Root);
            }
            else
            {
                exploration.Observe(note);
                Show(exploration.Observation, exploration.Root);
            }
        }

        public void Book()
        {
            Show(notebook.Root);
            notebook.Show(false);
        }

        public void Travel()
        {
            var rect = (RectTransform)travel.transform;
            float height = 154 + 90 * (game.Current.id - 1);
            rect.sizeDelta = new Vector2(600, height);
            rect.anchoredPosition = new Vector2(640, -360);
            for (int i = 0; i < places.Length; i++) places[i].gameObject.SetActive(i + 1 < game.Current.id);
            Show(travel);
        }

        public void Manual(bool automatic)
        {
            if (!automatic) game.ReadManual();
            guide.Show(automatic);
            Show(guide.Root, automatic ? null : notebook.Root);
        }

        public void Close() => Show(parent);

        private void Show(GameObject sheet, GameObject previous = null)
        {
            parent = previous;
            bool wasOpen = Visible;
            behind.blocksRaycasts = behind.interactable = !sheet;
            shade.SetActive(sheet);
            notebook.Root.SetActive(sheet == notebook.Root);
            guide.Root.SetActive(sheet == guide.Root);
            exploration.Root.SetActive(sheet == exploration.Root);
            exploration.Observation.SetActive(sheet == exploration.Observation);
            detail.SetActive(sheet == detail);
            travel.SetActive(sheet == travel);
            if (sheet || wasOpen) turn();
        }
    }
}
