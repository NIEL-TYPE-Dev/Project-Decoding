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
        private readonly GameObject shade, detail, travel, hints;
        private readonly ExplorationView exploration;
        private readonly CanvasGroup behind;
        private readonly Notebook notebook;
        private readonly FieldGuide guide;
        private readonly Text source, title, body;
        private readonly Text hintStep, thought, condition;
        private readonly Button previousHint, nextHint;
        private readonly Button[] places = new Button[3];
        private readonly Action turn;
        private GameObject parent;
        private int hintIndex;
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
            notebook = new Notebook(ui, root, game, Close, Manual, turn);

            exploration = new ExplorationView(ui, root, game, Close, Inspect, turn);

            var paper = Box(root, 231, 106, 818, 508, Blue, 15, Hex(0x907855), 1.6f, .15f).transform;
            detail = paper.gameObject;
            detail.name = "Evidence";
            Diamond(paper, 50, 47, 15, Gold, true);
            source = ui.Label(paper, "", 78, 26, 665, 40, 18, Gold);
            title = ui.Label(paper, "", 42, 73, 724, 60, 29, Paper, MiddleLeft, true);
            Box(paper, 42, 151, 734, 1, Line);
            body = ui.Label(paper, "", 42, 180, 734, 219, 22, Paper, UpperLeft);
            body.name = "NoteText";
            body.lineSpacing = 1.28f;
            Box(paper, 42, 409, 734, 1, Line);
            ui.Label(paper, "조사 수첩", 42, 425, 334, 60, 18, Muted);
            ui.Secondary(paper, "CloseDetail", "닫기", 615, 429, 161, 54, Close);

            var panel = Box(root, 256, 161, 768, 398, Blue, 15, Hex(0x907855), 1.6f, .15f).transform;
            hints = panel.gameObject;
            hints.name = "Hints";
            Diamond(panel, 45, 48, 15, Gold, true);
            hintStep = ui.Label(panel, "", 70, 20, 451, 56, 22, Gold, MiddleLeft, true);
            ui.Secondary(panel, "CloseHint", "닫기", 615, 23, 119, 48, Close);
            Box(panel, 34, 93, 700, 1, Line);
            thought = ui.Label(panel, "", 54, 112, 660, 112, 26, Paper, MiddleCenter, true, ui.Display);
            thought.lineSpacing = 1.24f;
            condition = ui.Label(panel, "", 34, 235, 700, 47, 17, Muted, MiddleCenter);
            previousHint = ui.Secondary(panel, "HintPrev", "이전 힌트", 185, 301, 188, 58, () => ShowHint(hintIndex - 1));
            nextHint = ui.ActionButton(panel, "HintNext", "다음 힌트", 395, 301, 188, 58,
                () => ShowHint(hintIndex + 1), out _);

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
            exploration.Prepare();
            Show(exploration.Root);
        }

        public void OpenFolder()
        {
            if (Visible || !game.CanExplore || game.Viewed.id != 4) return;
            exploration.Prepare("folder");
            Show(exploration.Root);
        }

        public void CycleObject(bool reverse) => exploration.Cycle(reverse);
        public void ActivateObject() => exploration.Activate();

        private void Inspect(ExploreObject item)
        {
            if (!exploration.Root.activeInHierarchy || !game.CanExplore || game.Viewed.id != item.stage) return;
            var note = game.Book.Source(item.id);
            game.Inspect(item.id);
            if (item.id == "cart" || item.id == "folder")
            {
                exploration.Prepare(item.id, true);
                turn();
            }
            else if (item.save && item.id != "plaques" && item.id != "rail" && item.id != "handling")
            {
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

        public void Hint()
        {
            if (Visible || game.AvailableHints == 0) return;
            hintIndex = 0;
            Show(hints);
            ShowHint(0);
        }

        private void ShowHint(int index)
        {
            int available = game.AvailableHints;
            if (!hints.activeInHierarchy || index < 0 || index >= available) return;
            if (hintIndex != index) turn();
            hintIndex = index;
            game.ReadHint(index);
            var lines = game.Current.hints;
            hintStep.text = $"추리 힌트    {index + 1} / {lines.Length}";
            SetWrapped(thought, lines[index].line);
            previousHint.interactable = index > 0;
            previousHint.GetComponentInChildren<Text>().color = index > 0 ? Paper : Muted;
            SetReady(nextHint, index + 1 < available);
            condition.text = index + 1 == lines.Length ? "마지막 힌트입니다."
                : index + 1 < available ? ""
                : index == 1 && !game.Retried ? "마지막 힌트는 관련 자료를 확인하고 이 단계에 재도전할 때 열립니다."
                : "관련 자료를 더 조사하면 다음 힌트가 열립니다.";
        }

        public void Book()
        {
            if (game.IsTimed || game.Phase != GamePhase.Playing || Visible) return;
            Show(notebook.Root);
            notebook.Show(false);
        }

        public void Travel()
        {
            if (game.IsTimed || game.Phase != GamePhase.Playing || game.Decoding || Visible) return;
            var rect = (RectTransform)travel.transform;
            float height = 154 + 90 * (game.Current.id - 1);
            rect.sizeDelta = new Vector2(600, height);
            rect.anchoredPosition = new Vector2(640, -360);
            for (int i = 0; i < places.Length; i++) places[i].gameObject.SetActive(i + 1 < game.Current.id);
            Show(travel);
        }

        private void Manual()
        {
            game.ReadManual();
            Show(guide.Root, notebook.Root);
        }

        public void Close()
        {
            if (exploration.BackToScene()) turn();
            else Show(parent);
        }

        public void Dismiss() => Show(null);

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
            hints.SetActive(sheet == hints);
            travel.SetActive(sheet == travel);
            if (sheet || wasOpen) turn();
        }
    }
}
