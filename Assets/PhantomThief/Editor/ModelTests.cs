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
        public static void Run() => RunChecks();

        internal static StageBook RunChecks()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/PhantomThief/Data/Stages-v0.23.json");
            Require(asset != null, "Missing v0.23 stage data");
            var book = StageBook.Parse(asset.text);
            Require(book.submit.escapeSeconds == 50 && book.submit.penaltySeconds == 10, "Escape timer settings");
            CheckTraining(book);
            CheckHexInput(book);
            CheckRecords(book);
            CheckHatchRecords(book);
            CheckEvidence(book);
            CheckExploration(book);
            CheckNoteRoutes(book);
            CheckHints(book);
            CheckEmptyNotebook(book);
            CheckGuideAndEditing(new GameSession(book));
            CheckProgression(new GameSession(book));
            CheckEscapeClock(book);
            Debug.Log("Phantom Thief model passed: optional training, 32 combinations, 1 fixed hatch set, 512 inspection paths, 15 exploration targets, 5 stages, travel, guide, input, retries, escape timer, ending and restart.");
            return book;
        }

        private static GameSession AtStage(StageBook book, int id)
        {
            var game = new GameSession(book);
            Require(game.AvailableHints == 0, "Hint outside the investigation");
            game.StartGame();
            for (int step = 1; step < id; ++step)
            {
                SelectCorrect(game);
                game.StartDecode();
                Submit(game, game.Current.answer);
                game.Next();
                CheckReset(game, step + 1);
            }
            return game;
        }

        private static void CheckHints(StageBook book)
        {
            // Each run omits a single source to exercise both sides of every hint gate.
            foreach (var stage in book.stages.Take(4))
            {
                var second = stage.hints[1].requires;
                var last = stage.hints[2].requires;
                var required = second.Concat(last).Distinct().ToArray();
                Require(second.Length > 0 && last.Length > 0, "Missing hint conditions");
                foreach (var hint in stage.hints)
                    Require(!hint.line.Contains(stage.answer) && !stage.cards.Any(c => hint.line.Contains(c.id)),
                        $"Hint reveals an answer at {stage.id}");
                foreach (var omitted in required.Append(null))
                {
                    var game = AtStage(book, stage.id);
                    Require(game.AvailableHints == 1 && !game.Retried, "Unexpected initial hint level");
                    foreach (string id in required)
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
                    game.Next();
                    Require(!game.Retried, "Retry carried to the next lock");
                }
            }
        }

        private static void CheckTraining(StageBook book)
        {
            Require(book.guide.result == 14, "Practice must teach 14 as E");
            string[] rows = { "1101", "1010", "1001" };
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
                    practice.Type(route == "marked" ? 'e' : 'E');
                    practice.Submit();
                    practice.Type('9');
                    practice.ToggleMark(0, 1);
                    practice.Submit();
                    Require(practice.Solved && practice.Input == "E" && !practice.IsMarked(0, 1) &&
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

        private static void CheckHexInput(StageBook book)
        {
            var game = new GameSession(book);
            game.StartTraining();
            var practice = game.Training;
            var lockGame = AtStage(book, 1);
            SelectCorrect(lockGame);
            Require(lockGame.StartDecode(), "Cannot open gate to test hex input");

            foreach (char key in "0123456789AaBbCcDdEeFf")
            {
                string expected = char.ToUpperInvariant(key).ToString();
                practice.Type(key);
                lockGame.Type(key);
                Require(practice.Input == expected && lockGame.Input == expected && lockGame.Position == 1,
                    $"Hex input {key} was not normalized to {expected}");
                lockGame.Backspace();
            }
            foreach (char key in "GgZz/:@' ")
            {
                practice.Type(key);
                lockGame.Type(key);
                Require(practice.Input == "F" && lockGame.Input == "" && lockGame.Position == 0,
                    $"Invalid hex input {key} altered a slot");
            }
        }

        private static void CheckRecords(StageBook book)
        {
            string[] answers = { "47A2", "2067", "5C7F", "7DB3" };
            string[] solutions = { "A1B1C1", "A2B1C2", "A2B2C1", "A1B2C2" };
            // Each hex digit represents one group of 8/4/2/1 marks.
            string[] marks =
            {
                "6953 5CC2 3CCD 7DEB 123C 736D",
                "48D2 59E3 AA5C 9838 C6EE D3D8",
                "7C84 65BF 8529 A36A 9AAA C9CB",
                "94B6 85E7 582B 3489 EE99 DD8C"
            };
            int[][] remaining =
            {
                new[] { 4, 2, 1 }, new[] { 4, 2, 1 }, new[] { 4, 1 }, new[] { 4, 2, 1 }
            };
            string[] firstGroup = { "0110", "0011", "0001" };
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < 4; col++)
                Require(book.stages[0].Card(row, 0).HasDot(0, col) == (firstGroup[row][col] == '1'), "First mark order");

            foreach (var stage in book.stages.Take(4))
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
                    var clues = CheckClues(stage.id, Fields(a), Fields(b), Fields(c));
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

        private static void CheckHatchRecords(StageBook book)
        {
            var hatch = book.stages[4];
            Require(hatch.cards.Length == 3 && hatch.correctCards.Length == 0 && hatch.hints.Length == 0 &&
                hatch.cards.Select(c => c.id).SequenceEqual(new[] { "A", "B", "C" }), "Unexpected hatch candidates");
            string[] origins = { "야간 보안 보고서", "전자 잠금 기록", "현장 인증 표식" };
            int[][] expected =
            {
                new[] { 8, 5, 9, 7 }, new[] { 14, 7, 1, 13 }, new[] { 6, 12, 11, 2 }
            };
            for (int row = 0; row < 3; ++row)
            {
                var card = hatch.cards[row];
                Require(card.info == "K-27 " + origins[row] && hatch.recordLabels[row] == origins[row] &&
                    card.marks.SequenceEqual(expected[row]), $"Hatch source or marks in row {row}");
            }
            Require(ReadMarks(book, hatch.cards[0], hatch.cards[1], hatch.cards[2]) == "0E38" &&
                hatch.answer == "0E38", "Hatch marks must yield the four-digit code including the leading zero");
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
                Require(digit <= 15 && digit == (a.marks[g] ^ b.marks[g] ^ c.marks[g]),
                    $"Invalid digit {g + 1} of {a.id}, {b.id}, {c.id}");
                code += digit.ToString("X");
            }
            return code;
        }

        private static string[] Fields(RecordCardData card) => card.info.Split('·').Select(part => part.Trim()).ToArray();

        private static int Minutes(string value)
        {
            var time = value.Split(':');
            return int.Parse(time[0]) * 60 + int.Parse(time[1]);
        }

        // Apply the clues in order, using the visible card fields rather than the solution IDs.
        private static bool[] CheckClues(int stage, string[] a, string[] b, string[] c)
        {
            switch (stage)
            {
                case 1:
                    return new[] { a[1] == b[1], Minutes(c[0]) - Minutes(b[0]) == 2, Minutes(a[0]) > Minutes(c[0]) };
                case 2:
                    // Position four from the left exits third through the right-hand rail.
                    int position = a[0].Last() - '①' + 1;
                    int offset = 6 - position;
                    string slot = new[] { "안쪽", "가운데", "입구 쪽" }[offset % 3];
                    return new[] { position == 4, b[0].StartsWith($"{offset / 3 + 1}차"), c[0].EndsWith(slot) };
                case 3:
                    var stamps = new[] { a[0], b[0], c[0] };
                    return new[] { stamps.Contains("△ 삼각형") && stamps.Contains("□ 사각형"),
                        stamps.Count(s => s == b[0]) == 2 };
                case 4:
                    string diagram = GameSession.Appraisal(c[0] == "R-17" ? 0 : 1);
                    if (a[0].Contains("↓")) diagram = new string(diagram.Reverse().ToArray());
                    return new[] { c[0] == (a[0].Contains("황혼") ? "R-24" : "R-17"),
                        diagram.StartsWith("●●━"), b[0][0] == diagram[3] };
                default: throw new ArgumentOutOfRangeException(nameof(stage));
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
            Expect("keyRule", "제3조", "인계 서명란", "정문 열쇠");
            Expect("ledger", "보안 책임자", "내 것과 같은 모양", "하나 더");
            Expect("plaques", "③ 사파이어", "④ 붉은 루비", "⑥ 다이아몬드");
            Expect("rail", "왼쪽", "마개", "오른쪽", "이송구");
            Expect("loading", "안쪽", "모든 고정 홈");
            Expect("locationRule", "구역", "보관실", "금고", "0");
            Expect("vaultPolicy", "본인", "한 번씩", "인장 관리대장");
            Expect("seal", "삼각형 하나", "사각형 하나", "떨어져");
            Expect("handling", "기준면", "오른쪽 아래", "광학 센서");
            Expect("index", "여명", "R-17", "황혼", "R-24");
            Expect("caseRule", "전시 배치 지시서", "광학 센서 검사 기록", "감정서 등록 사본");
            foreach (string id in new[] { "plaques", "handling", "ruby" })
                Require(!new[] { "여명", "황혼", "R-17", "R-24" }.Any(book.Source(id).text.Contains),
                    $"Premature identification of the ruby in {id}");
            Require(GameSession.Appraisal(0) == "●━●●" && GameSession.Appraisal(1) == "━━●●",
                "Appraisal diagrams in reference orientation");
            var records = book.stages[3].cards;
            Require(records[0].info.Contains("황혼") && records[0].info.Contains("↓") &&
                records[1].info.Contains("여명") && records[1].info.Contains("↑") &&
                records[2].info.Contains("점 검출") && records[3].info.Contains("바늘 검출") &&
                records[4].info == "R-17" && records[5].info == "R-24", "Case directions, sensors and reports");
            Expect("hatchRule", "야간 보안 보고서", "전자 잠금 기록", "실내 조작반", "현장 인증 표식");
            Require(!book.sources.Any(source => source.id == "hatch" || source.text.Contains("0E38")),
                "The hatch is not a collectible clue");
        }

        private static void CheckExploration(StageBook book)
        {
            var rules = book.exploration;
            Require(rules.objects.Length == 15 && rules.objects.Count(o => o.save) == 9 &&
                    rules.availableOnRevisit.SequenceEqual(new[] { 1, 2 }), "Exploration mapping");
            Require(book.stages.Select(s => s.exploreArt ?? "").SequenceEqual(
                new[] { "booth.svg", "hall.svg", "vault.svg", "case.svg", "" }), "Exploration art");
            var targets = rules.objects.ToDictionary(o => o.id);
            foreach (var item in rules.objects)
            {
                var expectedParent = item.id switch
                {
                    "loading" or "handling" => "cart",
                    "index" or "report1" or "report2" => "folder",
                    _ => ""
                };
                Require((item.parent ?? "") == expectedParent, $"Wrong parent for {item.id}");
                var r = item.rect;
                Require(item.Contains(r[0] + r[2] / 2f, r[1] + r[3] / 2f) &&
                        !item.Contains(r[0] - .1f, r[1]) && !item.Contains(r[0], r[1] + r[3]) &&
                        !item.Contains(0, 0), $"Bounds of {item.id}");
            }
            // Child panels have their own 416 x 294 coordinate space.
            foreach (var group in rules.objects.GroupBy(item => (item.stage, item.parent ?? "")))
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
            Require(targets["ledger"].Contains(208, 172) && targets["plaques"].Contains(208, 125) &&
                    targets["rail"].Contains(208, 185) && targets["cart"].Contains(302, 248) &&
                    targets["loading"].Contains(114, 182) && targets["handling"].Contains(295, 182) &&
                    targets["vaultPolicy"].Contains(80, 152) && !targets["seal"].Contains(241, 88) &&
                    targets["seal"].Contains(312, 92) && targets["ruby"].Contains(150, 140) &&
                    targets["folder"].Contains(330, 188) && targets["index"].Contains(207, 59) &&
                    targets["report1"].Contains(117, 178) && targets["report2"].Contains(298, 178),
                "Illustration hit regions");
        }

        private static void CheckNoteRoutes(StageBook book)
        {
            Require(book.sources.Length == 20 && book.briefing.SequenceEqual(
                    new[] { "gateNote", "manual", "locationRule", "caseRule", "hatchRule" }) &&
                book.stages.Select(s => string.Join(",", s.inspect.OrderBy(id => id))).SequenceEqual(
                    new[] { "keyRule,ledger,shift", "handling,loading,plaques,rail", "vaultPolicy", "index", "" }) &&
                book.stages.Select(s => string.Join(",", s.visible.OrderBy(id => id))).SequenceEqual(
                    new[] { "", "cart", "seal", "folder,report1,report2,ruby", "" }) &&
                book.stages.Select(s => string.Join(",", s.references.OrderBy(id => id))).SequenceEqual(
                    new[] { "gateNote", "locationRule", "ledger", "caseRule,handling", "" }),
                "Source placement");

            var sources = book.stages.SelectMany(s => s.inspect).ToArray();
            for (int path = 0; path < (1 << sources.Length); path++)
            {
                var game = new GameSession(book);
                game.StartGame();
                var opened = sources.Where((id, bit) => (path & (1 << bit)) != 0).ToArray();
                foreach (var stage in book.stages.Take(4))
                {
                    Require(game.Current == stage && game.Notes.SequenceEqual(opened.Where(id => book.Source(id).stage < stage.id)),
                        $"Unexpected notes entering stage {stage.id} on path {path}");
                    Require(game.CanExplore, $"Explore stage {stage.id}");
                    foreach (string id in stage.visible) game.Inspect(id);
                    Require(game.Notes.Count == opened.Count(id => book.Source(id).stage < stage.id),
                        $"An observation added a note at stage {stage.id}");
                    foreach (string id in stage.inspect.Where(opened.Contains))
                    {
                        game.Inspect(id);
                        game.Inspect(id);
                    }
                    Require(game.Notes.SequenceEqual(opened.Where(id => book.Source(id).stage <= stage.id)),
                        $"Unexpected inspection notes at stage {stage.id} on path {path}");

                    // The case is the last place where missed material can be recovered.
                    if (stage.id == 4)
                    {
                        int recovered = 0;
                        foreach (string id in sources.Except(opened).Where(id => book.Source(id).stage < stage.id))
                        {
                            game.Visit(book.Source(id).stage);
                            Require(game.IsAway && game.Viewed.id == book.Source(id).stage, $"Visit {id}");
                            int oldCount = game.Notes.Count;
                            game.Inspect(id);
                            game.Inspect(id);
                            if (game.Viewed.id <= 2)
                            {
                                Require(game.CanExplore && game.Notes.Count == oldCount + 1 && game.Notes.Last() == id,
                                    $"Revisit {id}");
                                recovered++;
                            }
                            else Require(!game.CanExplore && game.Notes.Count == oldCount, $"Reopened {id}");
                        }
                        game.ReturnToLock();
                        Require(game.Notes.Count == opened.Length + recovered && opened.All(game.Notes.Contains),
                            $"Missing note on path {path}");
                    }
                    SelectCorrect(game);
                    Require(game.StartDecode() && !game.ManualRead, "Decoding must not open the manual");
                    Submit(game, stage.answer);
                    Require(game.Phase == GamePhase.Unlocked, $"Stage {stage.id} path {path}");
                    game.Next();
                }
                CheckReset(game, 5);
                var notes = game.Notes.ToArray();
                game.Visit(1);
                game.Inspect("shift");
                Require(!game.IsAway && game.StartDecode(), $"Hatch entry on path {path}");
                Submit(game, "0E38");
                Require(game.Phase == GamePhase.Unlocked && game.Notes.SequenceEqual(notes),
                    $"Hatch changed notebook or failed on path {path}");
            }
        }

        // The first four stages accept all six orders. The hatch requires no card selection.
        private static void CheckEmptyNotebook(StageBook book)
        {
            foreach (string order in new[] { "ABC", "ACB", "BAC", "BCA", "CAB", "CBA" })
            {
                var game = new GameSession(book);
                game.StartGame();
                foreach (var stage in book.stages.Take(4))
                {
                    foreach (char role in order)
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
                Require(game.StartDecode(), "Hatch should not require any investigation or selection");
                Submit(game, "0E38");
                game.FinishEscape();
                Require(game.Phase == GamePhase.Ending && game.HasRuby && !game.CanExplore && game.Notes.Count == 0,
                    "Unassisted ending");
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
            Type(game, "7a2");
            game.SelectDigit(1);
            game.Backspace();
            Require(game.Position == 1 && game.Digit(1) == "" && game.Digit(2) == "A" &&
                    game.Digit(3) == "2" && !game.CanSubmit, "Keep nonadjacent digits");
            game.Backspace();
            Require(game.Position == 0 && game.Digit(0) == "", "Backspace from blank slot");
            Type(game, "47");
            game.BackToInvestigation();
            Require(!game.CanSubmit && game.StartDecode() && game.CanSubmit && game.Position == 2 &&
                    game.Input == "47A2" && game.IsMarked(0, 1, 0), "Same selection must resume");
            game.BackToInvestigation();
            game.Toggle(2, 0);
            Require(game.Selected(2) == -1 && !game.CanDecode && game.Input == "47A2" &&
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
            game.Inspect("rail");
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
            Type(game, "47A2");
            Require(game.CanSubmit && game.IsCrossed(0, 0) && game.Notes.Count == 1, "Crossed candidate");
            game.Submit();
            game.Submit();
            Require(game.Decoding && game.Attempts == 2 && game.Position == 0 && game.Input == "" &&
                game.Selected(2) == 1 && game.IsMarked(1, 0, 2) &&
                game.Feedback == "잠금이 풀리지 않습니다. 남은 기회 2회", "Wrong card or duplicate submit");
            Type(game, "47A3");
            game.BackToInvestigation();
            game.Toggle(2, 0);
            Require(game.Input == "47A3" && !game.IsMarked(1, 0, 2) && game.IsCrossed(0, 0) && game.Position == 0,
                "Combo change");
            Require(game.StartDecode() && game.CanSubmit && !game.ManualRead, "Automatic manual after change");
            game.ReadManual();
            game.Submit();
            Require(game.Attempts == 1 && game.Feedback == "잠금이 풀리지 않습니다. 남은 기회 1회", "Wrong digits");
            Submit(game, "47A2");
            game.Backspace();
            game.Toggle(0, 0);
            game.FinishEscape();
            Require(game.Phase == GamePhase.Unlocked && game.Selected(0) == 0 && game.Input == "47A2", "Unlocked input");
            game.Next();
            game.Next();
            CheckReset(game, 2);
            Require(!game.IsCrossed(0, 0) && game.Notes.SequenceEqual(new[] { "shift" }), "Unexpected record on clear");

            CheckShipment(game);
            game.Next();
            CheckReset(game, 3);
            game.Inspect("vaultPolicy");
            game.Inspect("seal");
            game.Visit(1);
            game.Inspect("ledger");
            game.ReturnToLock();
            Require(game.Current.id == 3 && game.Notes.SequenceEqual(new[] { "shift", "plaques", "vaultPolicy", "ledger" }),
                "Seal and ledger revisit");
            SelectCorrect(game);
            game.StartDecode();
            Submit(game, "5C7F");
            Require(!game.HasRuby, "Ruby acquired before opening case");
            game.Next();
            CheckCase(game);
            game.Next();
            CheckReset(game, 5);
            Require(!game.Elapse(125) && game.RemainingSeconds == 50, "The alarm started the clock before decoding");
            game.Next();
            game.Retry();
            game.Visit(4);
            Require(!game.IsAway && !game.CanExplore && game.HasRuby && game.StartDecode(),
                "Hatch preparation allowed revisiting the case or blocked decoding");
            Require(!game.Elapse(0.25) && !game.StartDecode() && game.RemainingSeconds == 49.75,
                "Repeated start restarted the timer");
            Submit(game, "E38");
            Require(!game.CanSubmit && game.Input == "E38" && game.RemainingSeconds == 49.75, "Short code");
            for (int i = 0; i < 4; i++) game.Backspace();
            Type(game, "0E38");
            game.Backspace();
            Require(!game.CanSubmit && game.Input == "0E3", "Backspace and leading zero");
            Submit(game, "8");
            game.Submit();
            game.Next();
            game.Visit(1);
            Require(game.Phase == GamePhase.Unlocked && !game.CanSubmit && !game.IsAway &&
                !game.Elapse(100) && game.RemainingSeconds == 49.75, "Duplicate hatch submit or ticking after success");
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
            Require(!game.IsAway && !game.IsCrossed(1, 0) && game.Notes.Count == 0 && !game.ManualRead &&
                game.AvailableHints == 1 && !game.Retried, "New game carry-over");
            SelectCorrect(game);
            Require(game.StartDecode() && !game.ManualRead, "Automatic manual in new game");
        }

        private static void CheckShipment(GameSession game)
        {
            game.Inspect("plaques");
            game.Inspect("cart");
            Require(!game.Elapse(120) && game.Attempts == 3 && game.Notes.SequenceEqual(new[] { "shift", "plaques" }),
                "Cart must not collect its notices or start a clock");

            // A valid trip for the sapphire must not unlock the ruby's storage location.
            var stage = game.Current;
            Require(ReadMarks(game.Book, stage.Card(0, 0), stage.Card(1, 1), stage.Card(2, 0)) == "1604",
                "Sapphire marks");
            game.Toggle(0, 0);
            game.Toggle(1, 1);
            game.Toggle(2, 0);
            game.ToggleCross(0, 0);
            game.StartDecode();
            Submit(game, "1604");
            game.Submit();
            Require(game.Attempts == 2 && game.Feedback.Contains("다른 전시품"), "Wrong shipment or duplicate submission");
            Submit(game, "2067");
            Require(game.Attempts == 1 && game.Decoding, "Correct location with wrong cards");
            game.BackToInvestigation();
            SelectCorrect(game);
            game.StartDecode();
            Submit(game, "2068");
            Require(game.Phase == GamePhase.Failed && game.Feedback == "잠입 실패" && game.Attempts == 0,
                "Patrol failure on third miss");
            game.Retry();
            CheckReset(game, 2);
            Require(game.IsCrossed(0, 0) && game.Notes.SequenceEqual(new[] { "shift", "plaques" }),
                "Patrol retry lost notes or crosses");
            SelectCorrect(game);
            game.StartDecode();
            Submit(game, "0000");
            Submit(game, "0000");
            Submit(game, "2067");
            Require(game.Phase == GamePhase.Unlocked && game.Attempts == 1 && game.Input == "2067",
                "Correct last attempt and room 06");
        }

        private static void CheckCase(GameSession game)
        {
            CheckReset(game, 4);
            game.Toggle(0, 0);
            game.Toggle(1, 0);
            game.Toggle(2, 1);
            game.StartDecode();
            Submit(game, "7DB3");
            Require(game.Decoding && game.Attempts == 2 && !game.HasRuby, "Wrong sensor with correct code");
            game.BackToInvestigation();
            game.Toggle(1, 1);
            game.ToggleCross(1, 0);
            game.StartDecode();
            game.ToggleMark(1, 0, 2);
            Type(game, "7D");
            string feedback = game.Feedback;
            game.Visit(2);
            game.RotateAppraisal(0);
            Require(!game.IsAway && !game.IsRotated(0), "Travel or rotation while decoding");
            game.BackToInvestigation();

            int before = game.Notes.Count;
            game.Inspect("folder");
            for (int column = 0; column < 2; column++)
            {
                game.Inspect(column == 0 ? "report1" : "report2");
                game.RotateAppraisal(column);
                Require(game.IsRotated(column) && !game.IsRotated(1 - column) &&
                    new string(GameSession.Appraisal(column).Reverse().ToArray()).StartsWith("●●━"),
                    "Each rotated diagram must match all three visible inclusions");
                game.RotateAppraisal(column);
                Require(!game.IsRotated(column), "Second rotation did not restore the diagram");
            }
            Require(game.Notes.Count == before, "Reports must not register the shared index");
            game.RotateAppraisal(1);
            game.Inspect("index");
            game.Inspect("index");
            Require(game.IsRotated(1) && game.Notes.Count == before + 1 && game.Notes.Last() == "index",
                "Reading the index changed rotation or added duplicate notes");

            game.Visit(1);
            game.Visit(5);
            Require(game.Viewed.id == 1 && game.IsAway && game.CanExplore && !game.CanDecode, "Cannot visit future lock");
            game.Inspect("handling");
            game.Visit(3);
            Require(!game.CanExplore && !game.HasRuby, "Revisit open vault");
            game.Visit(2);
            game.Inspect("cart");
            Require(game.Notes.Count == before + 1, "Wrong location or cart registered a notice");
            game.Inspect("handling");
            game.Toggle(1, 0);
            game.ToggleCross(1, 0);
            game.RotateAppraisal(1);
            game.StartDecode();
            Submit(game, "0000");
            Require(!game.Decoding && game.Notes.Count == before + 2 && game.Notes.Last() == "handling",
                "Only the opened handling notice should be recorded");
            game.ReturnToLock();
            game.StartDecode();
            Require(!game.IsAway && game.Current.id == 4 && game.Attempts == 2 && game.IsRotated(1) &&
                game.Position == 2 && game.Input == "7D" && game.IsCrossed(1, 0) && game.IsMarked(1, 0, 2) &&
                game.Selected(1) == 1 && game.Feedback == feedback, "Return from cart after rotation");
            Submit(game, "00");
            Submit(game, "0000");
            game.Visit(1);
            game.Toggle(1, 0);
            game.ToggleCross(1, 0);
            game.ToggleMark(1, 0, 2);
            Submit(game, "7DB3");
            game.Next();
            game.FinishEscape();
            game.Restart();
            Require(game.Phase == GamePhase.Failed && game.Attempts == 0 && game.Feedback == "잠금 해제 실패" &&
                game.Selected(1) == 1 && game.Input == "" && game.IsMarked(1, 0, 2) && !game.HasRuby &&
                !game.IsAway, "Failed case must remain locked");
            game.Retry();
            CheckReset(game, 4);
            Require(game.IsCrossed(1, 0) && game.Notes.Count == before + 2 && game.ManualRead, "Retry preservation");
            SelectCorrect(game);
            game.StartDecode();
            Submit(game, "7DB3");
            game.Submit();
            Require(game.Phase == GamePhase.Unlocked && !game.HasRuby && !game.Elapse(60) && !game.IsTimed,
                "The case must reveal the needle before taking the ruby");
        }

        private static void CheckEscapeClock(StageBook book)
        {
            var game = AtStage(book, 5);
            CheckHatchPreparation(game);
            Require(game.StartDecode() && game.ClockRunning && !game.PreparingEscape &&
                game.Position == 0 && game.RemainingSeconds == 50, "Timer must start with the first digit");
            game.ToggleMark(0, 0, 0);
            game.ToggleMark(0, 0, 1); // Blank on the first row.
            game.ToggleMark(1, 0, 2);
            game.ToggleMark(2, 0, 1);
            Type(game, "0E");
            game.ToggleMark(0, 2, 3);
            CheckHatchRestrictions(game);
            Require(game.Decoding && game.Input == "0E" && game.Position == 2 && game.IsMarked(0, 2, 3) &&
                !game.IsMarked(0, 0, 1), "Hatch navigation changed input or annotations");
            game.ClearMarks();
            Require(!game.IsMarked(0, 2, 3) && game.IsMarked(0, 0, 0) && game.IsMarked(1, 0, 2) &&
                game.IsMarked(2, 0, 1), "Clearing one digit changed the first digit");
            Submit(game, "39");
            game.Submit();
            Require(game.RemainingSeconds == 40 && game.Input == "" && game.Position == 0 &&
                game.IsMarked(0, 0, 0) && !game.StartDecode(), "Duplicate penalty or lost scratch marks");
            Submit(game, "1E38");
            Require(game.RemainingSeconds == 30, "Second penalty");
            Submit(game, "0E37");
            Require(game.RemainingSeconds == 20 && game.Attempts == 0 && game.ClockRunning,
                "Third miss must deduct ten seconds without ending the run");
            Submit(game, "0000");
            Require(game.RemainingSeconds == 10 && game.Decoding, "Fourth miss");
            Submit(game, "0000");
            CheckExpired(game);

            foreach (double remaining in new[] { 10.0, 9.5 })
            {
                Require(game.StartDecode() && !game.Elapse(50 - remaining), "Clock before penalty");
                game.ToggleMark(1, 0, 2);
                Submit(game, "0000");
                CheckExpired(game);
            }

            Require(game.StartDecode() && !game.Elapse(39), "Clock before 11s penalty");
            Submit(game, "0000");
            Require(game.Decoding && game.RemainingSeconds == 1, "11s penalty boundary");
            Type(game, "0E38");
            Require(game.CanSubmit && game.Elapse(1) && !game.Elapse(1), "Expiry must trigger exactly once");
            CheckExpired(game);

            Require(game.StartDecode() && game.Elapse(51), "Natural expiry without submission");
            CheckExpired(game);
            Require(game.StartDecode() && !game.Elapse(49.875), "Last fraction of a second");
            Submit(game, "0E38");
            Require(game.Phase == GamePhase.Unlocked && !game.ClockRunning && !game.Elapse(1) &&
                game.RemainingSeconds == 0.125, "A correct code with time left must stop the clock");
        }

        private static void CheckHatchRestrictions(GameSession game)
        {
            for (int id = 1; id < 5; ++id) game.Visit(id);
            game.BackToInvestigation();
            game.Inspect("ledger");
            game.ReadManual();
            for (int row = 0; row < 3; ++row)
            {
                game.Toggle(row, 0);
                game.ToggleCross(row, 1);
                Require(game.Selected(row) == -1 && !game.IsCrossed(row, 1) &&
                    game.DecodeRecord(row) == game.Current.cards[row], "Hatch records cannot be replaced");
            }
            Require(!game.IsAway && !game.CanExplore && !game.ManualRead && game.Notes.Count == 0 &&
                game.AvailableHints == 0, "Investigation controls accessible at hatch");
        }

        private static void CheckHatchPreparation(GameSession game)
        {
            CheckHatchRestrictions(game);
            game.ToggleMark(0, 0, 0);
            game.SelectDigit(3);
            Submit(game, "0E38");
            Require(!game.Elapse(120) && !game.IsMarked(0, 0, 0) && !game.IsMarked(1, 0, 2),
                "Preparation allowed input, retained marks or consumed time");
            CheckReset(game, 5);
        }

        private static void CheckExpired(GameSession game)
        {
            game.Submit();
            game.Visit(1);
            game.FinishEscape();
            Require(game.Phase == GamePhase.Failed && game.RemainingSeconds == 0 && game.Feedback == "탈출 실패" &&
                !game.IsAway && !game.ClockRunning && !game.Decoding && !game.CanSubmit && !game.StartDecode() &&
                game.Input == "" && game.HasRuby, "Hatch timeout must block further actions");
            game.Retry();
            CheckHatchPreparation(game);
        }

        internal static void CheckReset(GameSession game, int id, GamePhase phase = GamePhase.Playing)
        {
            Require(game.Phase == phase && game.Current.id == id && game.Attempts == (id == 5 ? 0 : 3) &&
                game.IsTimed == (id == 5) && game.RemainingSeconds == (id == 5 ? 50 : 0) &&
                !game.ClockRunning && game.PreparingEscape == (id == 5) && game.CanDecode == (id == 5) &&
                (id != 5 || game.AvailableHints == 0 && !game.CanExplore) &&
                !game.IsRotated(0) && !game.IsRotated(1) &&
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
