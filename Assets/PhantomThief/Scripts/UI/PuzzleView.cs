using System;
using UnityEngine;
using UnityEngine.UI;
using static PhantomThief.MuseumUI;
using static UnityEngine.TextAnchor;

namespace PhantomThief
{
    internal sealed class PuzzleView
    {
        public readonly GameObject Root;
        private readonly GameSession game;
        private readonly Text location, position, chances, quote, sign, status, visited, active;
        private readonly Text incident, outcome, description, nextLabel;
        private readonly DeviceArt device;
        private readonly Text[] labels = new Text[3];
        private readonly Plate[] rules = new Plate[3];
        private readonly Text budget, clock, clockLabel;
        private readonly HatchView hatch;
        private readonly GameObject timer, penalty, mapLabel;
        private double penaltyUntil;
        private int lastSecond = -1;
        private readonly RecordCard[,] cards = new RecordCard[3, 2];
        private readonly Plate[] bars = new Plate[5];
        private readonly MarkGrid marks;
        private readonly MuseumOverlay overlay;
        private readonly GameObject investigation, records, revisit, decoding, report, ruby;
        private readonly Button book, explore, travel, hint, folder, decode, next, retry;

        public bool Reading => overlay.Visible;
        public void CloseSheet() => overlay.Close();
        public void CycleObject(bool reverse) => overlay.CycleObject(reverse);
        public void ActivateObject() => overlay.ActivateObject();
        public System.Collections.IEnumerator RevealHatch() => hatch.Reveal();

        public PuzzleView(MuseumUI ui, Transform parent, GameSession session, Action<int, int> select,
            Action startDecode, Action submitCode, Action advance, Action retryStage, Action turn, Action tick)
        {
            game = session;
            var container = Rect(parent, "Puzzle", 0, 0, 1280, 720);
            Root = container.gameObject;
            var page = Rect(container, "Lock", 0, 0, 1280, 720);
            var controls = page.gameObject.AddComponent<CanvasGroup>();
            overlay = new MuseumOverlay(ui, container, controls, game, turn, Refresh);
            Box(page, 0, 0, 1280, 720, Hex(0x101e33), 0, default, 0, .36f);
            Box(page, 48, 87, 1184, 1, Line);
            Box(page, 48, 585, 1184, 1, Line);
            Diamond(page, 58, 45, 20, Gold, true);
            Diamond(page, 58, 45, 7, Gold);
            location = ui.Label(page, "", 86, 16, 350, 56, 30, Paper, MiddleLeft, true);
            position = ui.Label(page, "", 295, 24, 66, 42, 20, Muted, MiddleLeft, true, ui.Mono);
            for (int i = 0; i < 5; ++i)
                bars[i] = Box(page, 365 + i * 46, 42, 36, 5, Line, 2.5f);
            book = ui.Secondary(page, "Book", "수첩", 732, 21, 126, 49, overlay.Book);
            book.GetComponentInChildren<Text>().rectTransform.anchoredPosition += Vector2.right * 14;
            var icon = Box(book.transform, 23, 14, 19, 22, Night, 3, Gold, 1.5f);
            Box(icon.transform, 4, 1, 1.5f, 20, Gold);
            Box(icon.transform, 9, 6, 6, 2, Gold);
            ruby = Rect(page, "Ruby", 613, 22, 138, 46).gameObject;
            Box(ruby.transform, 0, 0, 138, 46, Hex(0x381f36), 22, Hex(0x80445e), 1);
            Art(ruby.transform, 6, 1, 44, 44, 12);
            ui.Label(ruby.transform, "루비 보유", 52, -1, 85, 46, 17, Hex(0xffc2ce), MiddleLeft, true);
            budget = ui.Label(page, "공용 기회", 965, 21, 160, 46, 18, Muted, MiddleRight);
            chances = ui.Label(page, "", 1140, 21, 92, 46, 25, Paper, MiddleRight, true, ui.Mono);
            timer = Box(page, 1044, 19, 188, 51, Hex(0x361f31), 10, Hex(0x9c525b), 1.4f).gameObject;
            timer.name = "EscapeTimer";
            penalty = ui.Label(timer.transform, $"-{game.Book.submit.penaltySeconds}초", -100, 0, 84, 51,
                23, Coral, MiddleCenter, true).gameObject;
            penalty.name = "EscapePenalty";
            penalty.SetActive(false);
            clockLabel = ui.Label(timer.transform, "", 8, 0, 80, 51, 17, Coral, MiddleCenter, true);
            clock = ui.Label(timer.transform, "", 90, 0, 89, 51, 27, Paper, MiddleCenter, true, ui.Mono);

            investigation = Rect(page, "Investigation", 0, 0, 1280, 720).gameObject;
            var field = investigation.transform;
            Box(field, 48, 107, 560, 457, Blue, 15, Line, 1.5f);
            var picture = Scaled(field, "Location", 48, 107, 416, 294, 560f / 416);
            device = Art(picture, 0, 0, 416, 294, 1);
            sign = ui.Label(picture, "", 158, 133, 100, 24, 15, Gold, MiddleCenter, true);
            Box(picture, 16, 16, 98, 31, Night, 16);
            status = ui.Label(picture, "", 16, 15, 98, 31, 15, Gold, MiddleCenter, true);
            quote = ui.Label(field, "", 62, 498, 532, 66, 19, Paper, MiddleCenter, true);
            quote.lineSpacing = 1.12f;
            mapLabel = ui.Label(picture, "2구역 · 06번 보관실 · 7번 금고", 40, 224, 336, 33, 16, Gold, MiddleCenter, true).gameObject;
            hatch = new HatchView(ui, field, game);

            records = Rect(field, "Records", 0, 0, 1280, 720).gameObject;
            var grid = records.transform;
            ui.Label(grid, "기록 대조", 646, 98, 183, 38, 23, Gold, MiddleLeft, true);
            ui.Label(grid, "한 사람당 한 장 선택   ·   빗금으로 소거 표시", 827, 99, 405, 39, 16, Muted, MiddleRight);
            for (int row = 0; row < 3; row++)
            {
                float y = 142 + row * 146;
                ui.Label(grid, ((char)('A' + row)).ToString(), 646, y, 30, 35, 22, Gold, MiddleLeft, true, ui.Mono);
                labels[row] = ui.Label(grid, "", 675, y - 1, 510, 35, 19, Paper, MiddleLeft, true);
                labels[row].name = "RecordLabel-" + row;
                rules[row] = Box(grid, 1032, y + 18, 200, 1, Line);
                for (int col = 0; col < 2; col++)
                    cards[row, col] = new RecordCard(ui, grid, game, row, col, select, tick);
            }
            decode = ui.ActionButton(field, "Decode", game.Book.screenFlow.startLabel, 948, 606, 284, 68,
                startDecode, out _);
            explore = ui.Secondary(field, "Explore", game.Book.exploration.button, 48, 606, 192, 68, overlay.Explore, 22);
            ((Plate)explore.targetGraphic).Style(Hex(0x21364e), 11, Hex(0xb69f70), 1.5f, .16f);
            var search = explore.GetComponentInChildren<Text>();
            search.color = Gold;
            search.rectTransform.anchoredPosition += Vector2.right * 17;
            Box(explore.transform, 52, 21, 20, 20, Night, 10, Gold, 2.5f);
            Stroke(explore.transform, 72, 41, 14, -45, Gold, 3);
            travel = ui.Secondary(field, "Travel", game.Book.travel.openLabel, 48, 606, 192, 68, overlay.Travel);
            hint = ui.Secondary(field, "Hint", "추리 힌트", 472, 606, 168, 68, overlay.Hint);
            folder = ui.Secondary(field, "Folder", "감정서 서류철", 660, 606, 226, 68, overlay.OpenFolder);
            revisit = Rect(field, "Revisit", 0, 0, 1280, 720).gameObject;
            var away = revisit.transform;
            Box(away, 646, 107, 586, 457, Blue, 15, Line, 1.5f, .15f);
            Diamond(away, 704, 169, 17, Gold, true);
            ui.Label(away, "이전 장소", 731, 144, 350, 49, 20, Gold, MiddleLeft, true);
            visited = ui.Label(away, "", 693, 207, 513, 79, 34, Paper, MiddleLeft, true);
            Box(away, 693, 312, 492, 1, Line);
            ui.Label(away, "진행 중인 단계", 693, 355, 438, 53, 19, Muted);
            active = ui.Label(away, "", 693, 413, 510, 67, 25, Paper, MiddleLeft, true);
            ui.ActionButton(away, "Return", game.Book.travel.returnLabel, 948, 606, 284, 68,
                () => { game.ReturnToLock(); turn(); Refresh(); }, out _);

            decoding = Rect(page, "Decoding", 0, 0, 1280, 720).gameObject;
            marks = new MarkGrid(ui, decoding.transform, game, () => { tick(); ShowInput(); },
                () => { game.BackToInvestigation(); turn(); Refresh(); }, submitCode);

            report = Rect(field, "Outcome", 0, 0, 1280, 720).gameObject;
            var summary = report.transform;
            Box(summary, 646, 107, 586, 457, Blue, 15, Line, 1.5f, .14f);
            incident = ui.Label(summary, "", 802, 151, 274, 44, 19, Muted, MiddleCenter, true);
            Box(summary, 731, 173, 80, 1, Line);
            Box(summary, 1067, 173, 80, 1, Line);
            outcome = ui.Label(summary, "", 661, 205, 556, 65, 34, Gold, MiddleCenter, true);
            description = ui.Label(summary, "", 675, 290, 528, 117, 20, Paper, MiddleCenter);
            description.lineSpacing = 1.27f;
            next = ui.ActionButton(summary, "Next", "", 814, 435, 250, 68, advance, out nextLabel);
            retry = ui.ActionButton(summary, "Retry", "다시 시도", 814, 435, 250, 68, retryStage, out _);
        }

        public void Refresh()
        {
            var stage = game.Current;
            var scene = game.Viewed;
            bool playing = game.Phase == GamePhase.Playing;
            bool open = game.Phase == GamePhase.Unlocked;
            bool away = game.IsAway;
            bool choosing = playing && !away && !game.Decoding && !game.IsTimed;
            location.text = stage.location;
            location.fontSize = stage.id == 4 ? 26 : 30;
            position.text = stage.id + " / 5";
            float shift = Mathf.Max(0, location.preferredWidth - 175);
            position.rectTransform.anchoredPosition = new Vector2(328 + shift, -45);
            for (int i = 0; i < 5; i++)
            {
                bars[i].rectTransform.anchoredPosition = new Vector2(383 + 46 * i + shift, -45);
                bars[i].Style(i < stage.id ? Gold : Line, 2.5f);
            }
            ruby.SetActive(game.HasRuby);
            if (!playing && overlay.Visible) overlay.Dismiss();
            budget.text = game.IsTimed ? "공용 기회" : "전 단계 공용 기회";
            budget.rectTransform.anchoredPosition = new Vector2(game.IsTimed ? 768 : 1045, -44);
            chances.rectTransform.anchoredPosition = new Vector2(game.IsTimed ? 895 : 1186, -44);
            timer.SetActive(game.IsTimed);
            clockLabel.text = game.PreparingEscape ? "제한 시간" : "남은 시간";
            if (game.IsTimed) ShowTime();
            chances.text = $"{game.Attempts} / {game.Book.submit.attempts}";
            chances.color = game.Attempts <= 1 ? Coral : Paper;
            book.gameObject.SetActive(playing && !game.IsTimed);
            investigation.SetActive(!game.Decoding);
            decoding.SetActive(game.Decoding);
            if (game.Decoding)
            {
                marks.ShowSources();
                ShowInput();
                return;
            }

            hatch.Refresh();
            records.SetActive(choosing);
            decode.gameObject.SetActive(choosing || game.PreparingEscape);
            report.SetActive(!playing);
            revisit.SetActive(away);
            travel.gameObject.SetActive(playing && stage.id > 1 && !game.IsTimed);
            explore.gameObject.SetActive(game.CanExplore);
            ((RectTransform)travel.transform).anchoredPosition = new Vector2(game.CanExplore ? 356 : 144, -640);
            hint.gameObject.SetActive(choosing);
            ((RectTransform)hint.transform).anchoredPosition = new Vector2(stage.id > 1 && game.CanExplore ? 556 : 344, -640);
            folder.gameObject.SetActive(choosing && stage.id == 4);
            mapLabel.SetActive(open && scene.id == 2);
            device.Show(scene.id, open || (away && scene.id != 2));
            status.text = scene.id == 2 ? (open || away ? "위치 확인" : "위치 추적") :
                open || away ? "열림" : "잠김";
            status.color = open || away ? Green : Gold;
            sign.text = scene.id == 1 ? "박물관" : "";
            string line = away ? scene.id switch
            {
                2 => "루비가 옮겨진 곳은 2구역 06번 보관실 7번 금고다.",
                _ => "이미 잠금을 풀어 둔 곳이다."
            } : open ? scene.afterUnlock : scene.line;
            SetWrapped(quote, line);
            if (game.PreparingEscape)
            {
                SetReady(decode, game.CanDecode);
                return;
            }
            if (away)
            {
                visited.text = scene.location;
                active.text = stage.location;
                return;
            }
            if (playing)
            {
                for (int row = 0; row < labels.Length; row++)
                {
                    labels[row].text = stage.recordLabels[row];
                    float left = 695 + labels[row].preferredWidth;
                    rules[row].rectTransform.sizeDelta = new Vector2(1232 - left, 1);
                    rules[row].rectTransform.anchoredPosition = new Vector2((1232 + left) / 2, -160 - row * 146);
                }
                ShowSelection();
                return;
            }
            incident.text = open ? stage.incident : stage.location;
            outcome.text = open ? stage.id switch
            {
                2 => "보관 위치 확인",
                4 => "케이스 개방",
                5 => "천장문 개방",
                _ => "잠금 해제 성공"
            } : game.Feedback;
            outcome.color = open ? Gold : Coral;
            SetWrapped(description, open ? stage.action : stage.id switch
            {
                2 => "순찰 경비원의 발소리가 코앞까지 다가왔다.\n기회를 모두 썼습니다. 정문부터 다시 시작합니다.",
                5 when game.Attempts > 0 => "천장문이 열리기 전에 경비원이 들이닥쳤다.\n루비와 남은 기회는 유지되고 암호는 바뀝니다.",
                _ => "공용 기회를 모두 썼습니다.\n정문부터 다시 시작합니다. 탈출 평가는 이어집니다."
            });
            next.gameObject.SetActive(open && stage.id < 5);
            nextLabel.text = stage.nextLabel;
            retry.gameObject.SetActive(!open);
        }

        public void ShowPenalty()
        {
            penaltyUntil = Time.unscaledTimeAsDouble + 1;
            penalty.SetActive(true);
        }

        public void ShowTime()
        {
            if (penalty.activeSelf && (!game.ClockRunning || Time.unscaledTimeAsDouble >= penaltyUntil))
                penalty.SetActive(false);
            int seconds = (int)Math.Ceiling(game.RemainingSeconds);
            if (lastSecond == seconds) return;
            lastSecond = seconds;
            clock.text = $"{seconds / 60:00}:{seconds % 60:00}";
            clock.color = seconds <= 15 ? Coral : Paper;
        }

        public void ShowSelection()
        {
            foreach (var card in cards) card.Refresh();
            SetReady(decode, game.CanDecode);
        }

        public void ShowInput() => marks.Refresh();
    }
}
