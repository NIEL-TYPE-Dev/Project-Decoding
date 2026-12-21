using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PhantomThief
{
    public static class ModelTests
    {
        [MenuItem("Phantom Thief/Run Model Tests")]
        public static void Run()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/PhantomThief/Data/Stages-v0.15.json");
            Require(asset != null, "Missing v0.15 stage data");
            var book = StageBook.Parse(asset.text);
            CheckTraining(book);
            CheckRecords(book);
            CheckEvidence(book);
            CheckExploration(book);
            CheckNoteRoutes(book);
            CheckHints(book);
            CheckEmptyNotebook(book);
            CheckGuideAndEditing(new GameSession(book));
            CheckProgression(new GameSession(book));
            Debug.Log("Phantom Thief model passed: optional training, 40 combinations, 1024 inspection paths, 12 exploration targets, 5 locks, travel, guide, input, retries, ending and restart.");
        }

        private static void CheckHints(StageBook book)
        {
            // Each run omits a single source to exercise both sides of every hint gate.
            foreach (var stage in book.stages)
            {
                var second = stage.hints[1].requires;
                var last = stage.hints[2].requires;
                Require(second.Length > 0 && last.Length > 0, "Missing hint conditions");
                foreach (var hint in stage.hints)
                    Require(!hint.line.Contains(stage.answer) && !stage.cards.Any(c => hint.line.Contains(c.id)),
                        $"Hint reveals an answer at {stage.id}");
                foreach (var omitted in second.Concat(last).Append(null))
                {
                    var game = new GameSession(book);
                    Require(game.AvailableHints == 0, "Hint outside the investigation");
                    game.StartGame();
                    while (game.Current != stage)
                    {
                        SelectCorrect(game);
                        game.StartDecode();
                        Submit(game, game.Current.answer);
                        game.Next();
                    }
                    Require(game.AvailableHints == 1 && !game.Retried, "Unexpected initial hint level");
                    foreach (string id in second.Concat(last))
                    {
                        if (id == omitted) continue;
                        game.Visit(book.Source(id).stage);
                        if (game.IsAway) Require(game.AvailableHints == 0, "Hint on a revisit");
                        game.Inspect(id);
                        game.ReturnToLock();
                    }
                    int expected = second.Contains(omitted) ? 1 : 2;
                    Require(game.AvailableHints == expected, $"Premature hint at {stage.id}");
                    SelectCorrect(game);
                    game.StartDecode();
                    Require(game.AvailableHints == 0, "Hint while decoding");
                    for (int i = 0; i < 3; ++i) Submit(game, "0000");
                    Require(game.Phase == GamePhase.Failed && game.AvailableHints == 0, "Hint while failed");
                    game.Retry();
                    Require(game.AvailableHints == (omitted == null ? 3 : expected),
                        $"Retry hint at {stage.id} without {omitted}");
                    SelectCorrect(game);
                    game.StartDecode();
                    Submit(game, stage.answer);
                    Require(game.AvailableHints == 0, "Hint on a cleared lock");
                    if (stage.id < 5)
                    {
                        game.Next();
                        Require(!game.Retried, "Retry carried to the next lock");
                    }
                    else
                    {
                        game.FinishEscape();
                        game.Restart();
                        game.StartGame();
                        Require(game.AvailableHints == 1 && !game.Retried, "Hints survived a new game");
                    }
                }
            }
        }

        private static void CheckTraining(StageBook book)
        {
            string[] rows = { "1101", "1010", "0001" };
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < 4; col++)
                Require(book.guide.HasMark(row, col) == (rows[row][col] == '1'), "Practice mark order");

            foreach (string route in new[] { "direct", "skip", "marked", "unmarked" })
            {
                var game = new GameSession(book);
                var practice = game.Training;
                if (route != "direct")
                {
                    game.StartTraining();
                    game.Toggle(0, 1);
                    game.ToggleCross(1, 0);
                    game.Inspect("shift");
                    game.ReadManual();
                    game.Type('5');
                    Require(!game.CanExplore && !game.StartDecode(), "Main game active during training");
                    CheckReset(game, 1, GamePhase.Training);
                }
                if (route == "marked" || route == "skip")
                {
                    practice.ToggleMark(0, 2);
                    practice.ToggleMark(1, 0);
                    Require(!practice.IsMarked(0, 2) && !practice.FirstPairDone, "Empty mark or premature hint");
                    practice.ToggleMark(0, 0);
                    practice.ToggleMark(1, 0);
                    Require(practice.FirstPairDone && !practice.IsMarked(1, 0) && !practice.IsMarked(2, 3),
                        "First pair should advance once without automatic marks");
                    practice.ToggleMark(1, 0);
                    practice.Type('9');
                    practice.Type('0');
                    practice.Type('x');
                    Require(practice.Input == "0", "Training input must be a single digit");
                    practice.Type('\b');
                    practice.Submit();
                    Require(practice.Input == "" && practice.Mistakes == 0, "Empty practice submission");
                    for (int i = 1; i <= 5; i++)
                    {
                        practice.Type('4');
                        practice.Submit();
                        practice.Submit();
                        Require(!practice.Solved && practice.Mistakes == i && practice.Input == "" &&
                            practice.IsMarked(0, 0) && practice.IsMarked(1, 0) && game.Attempts == 3 &&
                            game.Phase == GamePhase.Training, "Practice retry must preserve marks without penalty");
                    }
                    practice.ToggleMark(0, 3);
                    practice.ToggleMark(2, 3);
                    practice.Type('1');
                }
                if (route == "marked" || route == "unmarked")
                {
                    practice.Type('6');
                    practice.Submit();
                    practice.Type('9');
                    practice.ToggleMark(0, 1);
                    practice.Submit();
                    Require(practice.Solved && practice.Input == "6" && !practice.IsMarked(0, 1) &&
                        game.Phase == GamePhase.Training, "Practice success must wait for entry");
                }
                game.StartGame();
                game.StartTraining();
                practice.Type('5');
                CheckReset(game, 1);
                Require(!practice.Solved && practice.Mistakes == 0 && practice.Input == "" && !practice.FirstPairDone &&
                    !game.IsCrossed(1, 0) && !game.ManualRead && game.Notes.Count == 0, $"Training carried over on {route}");
                for (int row = 0; row < 3; row++)
                for (int col = 0; col < 4; col++)
                    Require(!practice.IsMarked(row, col) && !game.IsMarked(row, 0, col), "Practice marks carried over");
                SelectCorrect(game);
                Require(game.StartDecode() && game.Decoding && !game.ManualRead, $"Automatic guide on {route}");
            }
        }

        private static void CheckRecords(StageBook book)
        {
            string[] answers = { "4752", "2067", "5475", "7503", "0917" };
            string[] solutions = { "A1B1C1", "A2B1C2", "A2B2C1", "A1B2C2", "A1B2C1" };
            // Each hex digit preserves one group of 8/4/2/1 marks from the original six cards.
            string[] marks =
            {
                "69A3 5CC2 3CCD 7DEB 123C 736D",
                "48D2 59E3 AA5C 9838 C6EE D3D8",
                "7C84 6DB5 8529 A36A 9AAA C9CB",
                "94B6 85E7 582B 3C39 EE99 DD8C",
                "6C3A 5D5B AB4A B36C D641 B712"
            };
            int[][] remaining =
            {
                new[] { 4, 2, 1 }, new[] { 4, 2, 1 }, new[] { 4, 1 }, new[] { 4, 1 }, new[] { 3, 2, 1 }
            };
            string[] firstGroup = { "0110", "0011", "0001" };
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < 4; col++)
                Require(book.stages[0].Card(row, 0).HasDot(0, col) == (firstGroup[row][col] == '1'), "First mark order");

            foreach (var stage in book.stages)
            {
                int index = stage.id - 1;
                string printed = string.Join(" ", stage.cards.Select(card =>
                    string.Concat(card.marks.Select(value => value.ToString("X")))));
                Require(printed == marks[index], $"Changed marks in stage {stage.id}");
                var counts = new int[remaining[index].Length];
                var codes = new HashSet<string>();
                for (int i = 0; i < 8; i++)
                {
                    var a = stage.Card(0, i / 4);
                    var b = stage.Card(1, i / 2 % 2);
                    var c = stage.Card(2, i % 2);
                    string code = ReadMarks(book, a, b, c);
                    Require(codes.Add(code), $"Duplicate code in stage {stage.id}");
                    var clues = CheckClues(stage, Fields(a), Fields(b), Fields(c));
                    int passed = 0;
                    while (passed < clues.Length && clues[passed])
                    {
                        counts[passed]++;
                        passed++;
                    }
                    if (passed != clues.Length) continue;

                    Require(stage.correctCards.SequenceEqual(new[] { a.id, b.id, c.id }) &&
                            a.id + b.id + c.id == solutions[index] &&
                            code == stage.answer && code == answers[index], $"Stage {stage.id} solution mismatch");
                }
                Require(counts.SequenceEqual(remaining[index]),
                    $"Stage {stage.id} remaining candidates: 8 -> {string.Join(" -> ", counts)}");
            }
        }

        // The answer calculation only runs in the editor. Check the visible numerals against the stored mark values.
        private static string ReadMarks(StageBook book, RecordCardData a, RecordCardData b, RecordCardData c)
        {
            string code = "";
            for (int g = 0; g < 4; g++)
            {
                int digit = 0;
                for (int j = 0; j < 4; j++)
                {
                    int occurrences = (a.HasDot(g, j) ? 1 : 0) + (b.HasDot(g, j) ? 1 : 0) + (c.HasDot(g, j) ? 1 : 0);
                    if (occurrences == 1 || occurrences == 3) digit += book.weights[j];
                }
                Require(digit <= 9 && digit == (a.marks[g] ^ b.marks[g] ^ c.marks[g]),
                    $"Invalid digit {g + 1} of {a.id}, {b.id}, {c.id}");
                code += (char)('0' + digit);
            }
            return code;
        }

        private static string[] Fields(RecordCardData card) => card.info.Split('·').Select(part => part.Trim()).ToArray();

        private static int Minutes(string value)
        {
            var time = value.Split(':');
            return int.Parse(time[0]) * 60 + int.Parse(time[1]);
        }

        private static int Kilograms(string value)
        {
            Require(value.EndsWith(" kg", StringComparison.Ordinal), $"Missing kg unit: {value}");
            return int.Parse(value.Substring(0, value.Length - 3));
        }

        // Apply the clues in order, using the visible card fields rather than the solution IDs.
        private static bool[] CheckClues(Stage stage, string[] a, string[] b, string[] c)
        {
            switch (stage.id)
            {
                case 1:
                    return new[] { a[1] == b[1], Minutes(c[0]) - Minutes(b[0]) == 2, Minutes(a[0]) > Minutes(c[0]) };
                case 2:
                    return new[] { Minutes(a[0]) - Minutes(b[0]) == 2,
                        Math.Abs(Minutes(a[0]) - Minutes(c[0])) >= 3, Minutes(b[0]) < Minutes(c[0]) };
                case 3:
                    var stamps = new[] { a[0], b[0], c[0] };
                    return new[] { stamps.Contains("△ 삼각형") && stamps.Contains("□ 사각형"),
                        stamps.Count(s => s == b[0]) == 2 };
                case 4:
                    return new[] { b[0] == c[0], Minutes(c[1]) < Minutes(a[0]) };
                case 5:
                    int cargo = Kilograms(b[0]), crate = Kilograms(c[0]);
                    int lighter = Math.Min(Kilograms(stage.Card(2, 0).info), Kilograms(stage.Card(2, 1).info));
                    return new[] { Kilograms(a[0]) + crate == cargo, cargo >= 680, crate == lighter };
                default: throw new ArgumentOutOfRangeException(nameof(stage.id));
            }
        }

        private static void CheckEvidence(StageBook book)
        {
            void Expect(string id, params string[] phrases)
            {
                string text = book.Source(id).text;
                foreach (string phrase in phrases)
                    Require(text.Contains(phrase), $"Missing clue in {id}: {phrase}");
            }

            Expect("gateNote", "같은 창구");
            Expect("shift", "접수 서명", "인계 서명", "00:02:00");
            Expect("keyRule", "제3조", "인계 서명란", "정문 열쇠", "전시 케이스 열쇠");
            Expect("desk", "00:02:00", "3분 이상");
            Expect("video", "보안 책임자", "소장품 관리자", "비어 있다");
            Require(!book.Source("video").text.Any(char.IsDigit), "CCTV must not show a timestamp");
            Expect("seal", "삼각형 하나", "사각형 하나", "떨어져");
            Expect("vaultPolicy", "본인의 인장", "한 번씩");
            Expect("memo", "내 것과 같은 모양", "하나 더");
            Expect("caseLedger", "먹지", "일련번호", "위조본");
            Require(book.stages[3].line == "“루비 하나에 서류가 이렇게 많다니. 어디, 한 장씩 볼까?”",
                "Case dialogue must leave the forgery and approval order to the player");
            Expect("transport", "전시품 한 점", "빈 상자");
            Expect("night", "조각상", "보조 모터");
            Expect("packing", "무거운 쪽", "수리");
            Expect("procedure", "680 kg 미만", "680 kg 이상", "보조 모터");
            var roof = book.stages[4];
            Require(roof.cards.Select(card => Kilograms(card.info)).SequenceEqual(new[] { 620, 580, 660, 700, 80, 120 }) &&
                roof.recordLabels[0].Contains("전시품 등록 중량") && roof.recordLabels[1].Contains("화물 계측 중량") &&
                roof.recordLabels[2].Contains("빈 상자 중량"), "Shipment records and units");
        }

        private static void CheckExploration(StageBook book)
        {
            var rules = book.exploration;
            Require(rules.objects.Length == 12 && rules.objects.Count(o => o.save) == 10 &&
                    rules.availableOnRevisit.SequenceEqual(new[] { 1, 2 }), "Exploration mapping");
            Require(book.stages.Select(s => s.exploreArt ?? "").SequenceEqual(
                new[] { "booth.svg", "desk.svg", "vault.svg", "", "roof.svg" }), "Exploration art");
            var targets = rules.objects.ToDictionary(o => o.id);
            foreach (var item in rules.objects)
            {
                var r = item.rect;
                Require(item.Contains(r[0] + r[2] / 2f, r[1] + r[3] / 2f) &&
                        !item.Contains(r[0] - .1f, r[1]) && !item.Contains(r[0], r[1] + r[3]) &&
                        !item.Contains(0, 0), $"Bounds of {item.id}");
            }
            // Adjacent documents, including the slip in the policy book, must be independently clickable.
            foreach (var group in rules.objects.GroupBy(item => item.stage))
            {
                var items = group.ToArray();
                for (int y = 0; y < rules.viewBox[1]; y++)
                for (int x = 0; x < rules.viewBox[0]; x++)
                {
                    ExploreObject hit = null;
                    foreach (var item in items)
                    {
                        if (!item.Contains(x + .5f, y + .5f)) continue;
                        if (hit != null)
                            throw new InvalidOperationException($"Overlapping targets {hit.id}/{item.id} at {x},{y}");
                        hit = item;
                    }
                }
            }
            Require(targets["desk"].Contains(132.9f, 110) && !targets["desk"].Contains(133, 110) &&
                    !targets["video"].Contains(132.9f, 110) && targets["video"].Contains(133, 110),
                "Monitor halves must be separate");
            Require(!targets["vaultPolicy"].Contains(39, 180) && targets["vaultPolicy"].Contains(53, 180) &&
                    !targets["memo"].Contains(135, 196) && targets["memo"].Contains(143, 196) &&
                    !targets["caseLedger"].Contains(390, 180) && targets["caseLedger"].Contains(390, 270) &&
                    !targets["seal"].Contains(241, 88) && targets["seal"].Contains(312, 92),
                "Polygon outlines must clip their bounding boxes");
        }

        private static void CheckNoteRoutes(StageBook book)
        {
            Require(book.sources.Length == 14 && book.briefing.SequenceEqual(new[] { "gateNote", "manual" }) &&
                book.stages.Select(s => string.Join(",", s.inspect.OrderBy(id => id))).SequenceEqual(
                    new[] { "keyRule,shift,transport", "caseLedger,desk,memo,night,packing,vaultPolicy,video", "", "", "" }) &&
                book.stages.Select(s => string.Join(",", s.visible)).SequenceEqual(new[] { "", "", "seal", "", "procedure" }) &&
                book.stages.Select(s => string.Join(",", s.references.OrderBy(id => id))).SequenceEqual(
                    new[] { "gateNote", "", "memo,vaultPolicy", "caseLedger,keyRule", "night,packing,transport" }),
                "Source placement");

            var sources = book.stages.SelectMany(s => s.inspect).ToArray();
            for (int path = 0; path < (1 << sources.Length); path++)
            {
                var game = new GameSession(book);
                game.StartGame();
                var opened = sources.Where((id, bit) => (path & (1 << bit)) != 0).ToArray();
                foreach (var stage in book.stages)
                {
                    Require(game.Current == stage && game.Notes.SequenceEqual(opened.Where(id => book.Source(id).stage < stage.id)),
                        $"Unexpected notes entering stage {stage.id} on path {path}");
                    Require(game.CanExplore == (stage.id != 4), $"Explore stage {stage.id}");
                    foreach (string id in stage.visible) game.Inspect(id);
                    foreach (string id in stage.inspect.Where(opened.Contains))
                    {
                        game.Inspect(id);
                        game.Inspect(id);
                    }
                    Require(game.Notes.SequenceEqual(opened.Where(id => book.Source(id).stage <= stage.id)),
                        $"Unexpected inspection notes at stage {stage.id} on path {path}");

                    // On the last lock, recover every skipped item by visiting its original location.
                    if (stage.id == 5)
                    {
                        foreach (string id in sources.Except(opened))
                        {
                            game.Visit(book.Source(id).stage);
                            int oldCount = game.Notes.Count;
                            game.Inspect(id);
                            game.Inspect(id);
                            Require(game.Notes.Count == oldCount + 1 && game.Notes.Last() == id, $"Revisit {id}");
                        }
                        game.ReturnToLock();
                        Require(game.Notes.Count == sources.Length && sources.All(game.Notes.Contains), $"Missing note on path {path}");
                    }
                    SelectCorrect(game);
                    Require(game.StartDecode() && !game.ManualRead, "Decoding must not open the manual");
                    Submit(game, stage.answer);
                    Require(game.Phase == GamePhase.Unlocked, $"Stage {stage.id} path {path}");
                    game.Next();
                }
            }
        }

        // Select the last lock's cards in all six orders without revisiting or collecting evidence.
        private static void CheckEmptyNotebook(StageBook book)
        {
            foreach (string order in new[] { "ABC", "ACB", "BAC", "BCA", "CAB", "CBA" })
            {
                var game = new GameSession(book);
                game.StartGame();
                foreach (var stage in book.stages)
                {
                    foreach (var id in stage.visible) game.Inspect(id);
                    foreach (char role in stage.id == 5 ? order : "ABC")
                    {
                        int row = role - 'A';
                        game.Toggle(row, stage.correctCards[row][1] - '1');
                    }
                    game.StartDecode();
                    Require(!game.CanExplore && game.Decoding, "Exploring while decoding");
                    Submit(game, stage.answer);
                    Require(game.Phase == GamePhase.Unlocked && !game.CanExplore && game.Notes.Count == 0,
                        $"Unassisted clear of stage {stage.id} with order {order}");
                    game.Next();
                }
                game.FinishEscape();
                Require(game.Phase == GamePhase.Ending && game.HasRuby && !game.CanExplore, "Unassisted ending");
            }
        }

        private static void CheckGuideAndEditing(GameSession game)
        {
            game.StartGame();
            game.ReadManual();
            SelectCorrect(game);
            Require(game.StartDecode() && game.Decoding && game.ManualRead && game.Notes.Count == 0, "Already read guide");
            game.ToggleMark(0, 0, 0);
            game.ToggleMark(0, 0, 2);
            game.ToggleMark(0, 1, 0);
            Require(!game.IsMarked(0, 0, 0) && !game.IsMarked(1, 0, 2) && !game.IsMarked(0, 1, 0),
                "Only the clicked, printed number can be marked");
            Type(game, "4x");
            Require(game.Position == 1 && game.Digit(0) == "4" && game.Digit(1) == "", "Digit advance");
            game.ToggleMark(0, 1, 0);
            game.SelectDigit(0);
            game.ClearMarks();
            Require(!game.IsMarked(0, 0, 2) && game.IsMarked(0, 1, 0), "Clear only current digit");
            game.SelectDigit(1);
            Type(game, "752");
            game.SelectDigit(1);
            game.Backspace();
            Require(game.Position == 1 && game.Digit(1) == "" && game.Digit(2) == "5" &&
                    game.Digit(3) == "2" && !game.CanSubmit, "Keep nonadjacent digits");
            game.Backspace();
            Require(game.Position == 0 && game.Digit(0) == "", "Backspace from blank slot");
            Type(game, "47");
            game.BackToInvestigation();
            Require(!game.CanSubmit && game.StartDecode() && game.CanSubmit && game.Position == 2 &&
                    game.Input == "4752" && game.IsMarked(0, 1, 0), "Same selection must resume");
            game.BackToInvestigation();
            game.Toggle(2, 0);
            Require(game.Selected(2) == -1 && !game.CanDecode && game.Input == "4752" &&
                    game.Position == 0 && !game.IsMarked(0, 1, 0), "Deselect clears only scratch");
            game.Toggle(2, 1);
            game.StartDecode();
            for (int i = 0; i < 3; i++) Submit(game, "0000");
            game.Retry();
            CheckReset(game, 1);
            SelectCorrect(game);
            Require(game.ManualRead && game.StartDecode() && game.Decoding, "Manual after retry");
        }

        private static void CheckProgression(GameSession game)
        {
            game.Type('1');
            game.Toggle(1, 0);
            game.Inspect("shift");
            CheckReset(game, 1, GamePhase.Intro);
            game.StartGame();
            game.Visit(1);
            game.Visit(2);
            game.Inspect("desk");
            game.Inspect("seal");
            game.ToggleMark(0, 0, 0);
            game.Type('1');
            Require(!game.StartDecode() && game.Notes.Count == 0 && !game.IsMarked(0, 0, 0), "Invalid interaction");
            CheckReset(game, 1);
            game.Inspect("shift");
            game.ToggleCross(0, 0);
            game.Toggle(2, 1);
            game.Toggle(0, 0);
            game.Toggle(1, 0);
            Require(game.CanDecode && !game.Decoding && game.StartDecode() && !game.ManualRead, "Unexpected first manual");
            game.Inspect("keyRule");
            game.Toggle(2, 0);
            game.ToggleMark(1, 0, 2);
            Type(game, "4752");
            Require(game.CanSubmit && game.IsCrossed(0, 0) && game.Notes.Count == 1, "Crossed candidate");
            game.Submit();
            game.Submit();
            Require(game.Decoding && game.Attempts == 2 && game.Position == 0 && game.Input == "" &&
                game.Selected(2) == 1 && game.IsMarked(1, 0, 2) &&
                game.Feedback == "잠금이 풀리지 않습니다. 남은 기회 2회", "Wrong card or duplicate submit");
            Type(game, "4753");
            game.BackToInvestigation();
            game.Toggle(2, 0);
            Require(game.Input == "4753" && !game.IsMarked(1, 0, 2) && game.IsCrossed(0, 0) && game.Position == 0,
                "Combo change");
            Require(game.StartDecode() && game.CanSubmit && !game.ManualRead, "Automatic manual after change");
            game.ReadManual();
            game.Submit();
            Require(game.Attempts == 1 && game.Feedback == "잠금이 풀리지 않습니다. 남은 기회 1회", "Wrong digits");
            Submit(game, "4752");
            game.Backspace();
            game.Toggle(0, 0);
            game.FinishEscape();
            Require(game.Phase == GamePhase.Unlocked && game.Selected(0) == 0 && game.Input == "4752", "Unlocked input");
            game.Next();
            game.Next();
            CheckReset(game, 2);
            Require(!game.IsCrossed(0, 0) && game.Notes.SequenceEqual(new[] { "shift" }), "Unexpected record on clear");

            game.Inspect("desk");
            SelectCorrect(game);
            game.StartDecode();
            Submit(game, "0000");
            Submit(game, "0000");
            Submit(game, "2067");
            Require(game.Phase == GamePhase.Unlocked && game.Attempts == 1, "Correct last attempt");
            game.Next();
            CheckReset(game, 3);
            SelectCorrect(game);
            game.StartDecode();
            Submit(game, "5475");
            Require(!game.HasRuby, "Ruby acquired before opening case");
            game.Next();
            CheckRetry(game, 4);
            SelectCorrect(game);
            game.StartDecode();
            Submit(game, "7503");
            Require(game.HasRuby && game.Phase == GamePhase.Unlocked, "Ruby acquisition");
            game.Next();
            CheckRetry(game, 5);
            SelectCorrect(game);
            game.StartDecode();
            Submit(game, "917");
            Require(!game.CanSubmit && game.Input == "917" && game.Attempts == 3, "Short code");
            for (int i = 0; i < 4; i++) game.Backspace();
            Type(game, "0917");
            game.Backspace();
            Require(!game.CanSubmit && game.Input == "091", "Backspace and leading zero");
            Submit(game, "7");
            game.Submit();
            game.Next();
            game.Visit(1);
            Require(game.Phase == GamePhase.Unlocked && !game.CanSubmit && !game.IsAway, "Duplicate skylight submit");
            game.FinishEscape();
            game.FinishEscape();
            game.Visit(2);
            Require(game.Phase == GamePhase.Ending && game.HasRuby && !game.IsAway, "Escape");
            game.Restart();
            CheckReset(game, 1, GamePhase.Intro);
            game.StartTraining();
            CheckReset(game, 1, GamePhase.Training);
            game.StartGame();
            CheckReset(game, 1);
            game.Visit(4);
            Require(!game.IsAway && !game.IsCrossed(1, 0) && game.Notes.Count == 0 && !game.ManualRead, "New game carry-over");
            SelectCorrect(game);
            Require(game.StartDecode() && !game.ManualRead, "Automatic manual in new game");
        }

        private static void CheckRetry(GameSession game, int id)
        {
            CheckReset(game, id);
            Stage original = game.Current;
            SelectCorrect(game);
            game.ToggleCross(1, 0);
            game.StartDecode();
            game.ToggleMark(1, 0, 2);
            Submit(game, "0000");
            Type(game, "00");
            string feedback = game.Feedback;
            game.Visit(2);
            Require(!game.IsAway, "Travel while decoding");
            game.BackToInvestigation();
            game.Visit(1);
            game.Visit(id + 1);
            Require(game.Viewed.id == 1 && game.IsAway && game.CanExplore && !game.CanDecode, "Cannot visit future lock");
            game.Inspect("caseLedger");
            game.Visit(id - 1);
            Require(game.Viewed.id == id - 1 && !game.CanExplore && game.HasRuby == (id == 5), "Revisit previous device");
            game.Visit(2);
            if (id == 4)
            {
                Require(game.Notes.SequenceEqual(new[] { "shift", "desk" }), "Desk expansion must not add notes");
                game.Inspect("caseLedger");
            }
            game.Toggle(1, 0);
            game.ToggleCross(1, 0);
            game.StartDecode();
            Submit(game, "0000");
            Require(!game.Decoding && game.Notes.SequenceEqual(new[] { "shift", "desk", "caseLedger" }),
                "Read only the opened ledger");
            game.ReturnToLock();
            game.StartDecode();
            Require(game.Current == original && game.Viewed == original && game.Attempts == 2 &&
                game.Position == 2 && game.Input == "00" && game.IsCrossed(1, 0) && game.IsMarked(1, 0, 2) &&
                game.Selected(1) == 1 && game.Feedback == feedback, "Return to active lock");
            Submit(game, "00");
            Submit(game, "0000");
            game.Visit(1);
            game.Toggle(1, 0);
            game.ToggleCross(1, 0);
            game.ToggleMark(1, 0, 2);
            Submit(game, original.answer);
            game.Next();
            game.FinishEscape();
            game.Restart();
            Require(game.Phase == GamePhase.Failed && game.Attempts == 0 && game.Feedback == "잠금 해제 실패" &&
                game.Selected(1) == 1 && game.Input == "" && game.IsMarked(1, 0, 2) && game.HasRuby == (id == 5) &&
                !game.IsAway, $"Stage {id} failure");
            game.Retry();
            CheckReset(game, id);
            Require(game.Current == original && game.IsCrossed(1, 0) && game.Notes.Count == 3 && game.ManualRead,
                "Retry preservation");
        }

        private static void CheckReset(GameSession game, int id, GamePhase phase = GamePhase.Playing)
        {
            Require(game.Phase == phase && game.Current.id == id && game.Attempts == 3 &&
                game.Input == "" && game.Feedback == "" && !game.CanSubmit && !game.IsMarked(1, 0, 2) &&
                game.Selected(0) == -1 && game.Selected(1) == -1 && game.Selected(2) == -1 &&
                game.Position == 0 && !game.Decoding && !game.IsAway && game.HasRuby == (id == 5),
                $"Expected clean {phase} at stage {id}");
        }

        private static void SelectCorrect(GameSession game)
        {
            for (int row = 0; row < 3; row++)
                game.Toggle(row, game.Current.correctCards[row][1] - '1');
        }

        private static void Submit(GameSession game, string input)
        {
            Type(game, input);
            game.Submit();
        }

        private static void Type(GameSession game, string input)
        {
            foreach (char digit in input) game.Type(digit);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
