using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PhantomThief
{
    public static class ModelTests
    {
        private const int FixedSeed = 42;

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
            CheckMissFeedback(book);
            CheckTemplate(book);
            CheckGeneratedRuns(book);
            CheckRepeatedAnswers(book);
            CheckEvidence(book);
            CheckExploration(book);
            CheckNoteRoutes(book);
            CheckHints(book);
            CheckEmptyNotebook(book);
            CheckGuideAndEditing(new GameSession(book, FixedSeed));
            CheckProgression(new GameSession(book, FixedSeed));
            CheckEscapeClock(book);
            CheckEvaluation(book);
            Debug.Log("Phantom Thief model passed: optional training, 32 combinations and hatch across seeded runs, 512 inspection paths, 15 exploration targets, 5 stages, travel, guide, input, shared attempts, retries, escape timer, ranks S-D, ending and restart.");
            return book;
        }

        private static GameSession AtStage(StageBook book, int id)
        {
            var game = new GameSession(book, FixedSeed);
            Require(game.AvailableHints == 0, "Hint outside the investigation");
            game.StartGame();
            AdvanceTo(game, id);
            return game;
        }

        private static void AdvanceTo(GameSession game, int id)
        {
            int attempts = game.Attempts;
            for (int step = game.Current.id; step < id; ++step)
            {
                SelectCorrect(game);
                game.StartDecode();
                Submit(game, game.Current.answer);
                game.Next();
                CheckReset(game, step + 1, attempts: attempts);
            }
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
                    void InspectClues()
                    {
                        foreach (string id in required)
                        {
                            if (id == omitted) continue;
                            game.Visit(book.Source(id).stage);
                            if (game.IsAway) Require(game.AvailableHints == 0, "Hint on a revisit");
                            game.Inspect(id);
                            game.ReturnToLock();
                        }
                    }
                    InspectClues();
                    int expected = second.Contains(omitted) ? 1 : 2;
                    Require(game.AvailableHints == expected, $"Premature hint at {stage.id}");
                    game.ReadHint(-1);
                    game.ReadHint(expected);
                    Require(game.Evaluation.HintsRead == 0, "A locked or invalid hint counted");
                    for (int index = 0; index < expected; index++) game.ReadHint(index);
                    Require(game.Evaluation.HintsRead == expected && game.Attempts == 3, "Initial hint cost");
                    SelectCorrect(game);
                    game.StartDecode();
                    Require(game.AvailableHints == 0, "Hint while decoding");
                    var before = Snapshot(game.Current);
                    for (int i = 0; i < 3; ++i) Submit(game, WrongCode(game.Current));
                    Require(game.Phase == GamePhase.Failed && game.AvailableHints == 0, "Hint while failed");
                    game.Retry();
                    CheckReset(game, 1);
                    Require(game.Notes.Count == 0 && game.Retried == (stage.id == 1), "Retry progress carried over");
                    AdvanceTo(game, stage.id);
                    Require(game.Retried && game.AvailableHints == 1 && Snapshot(game.Current) == before,
                        $"Retry changed stage {stage.id} marks, answer or initial hint availability");
                    InspectClues();
                    int unlocked = omitted == null ? 3 : expected;
                    Require(game.AvailableHints == unlocked,
                        $"Retry hint at {stage.id} without {omitted}");
                    for (int index = 0; index < unlocked; index++) game.ReadHint(index);
                    Require(game.Evaluation.HintsRead == unlocked && game.Attempts == 3,
                        $"Re-reading hints charged twice on retry at {stage.id}");
                    SelectCorrect(game);
                    game.StartDecode();
                    Submit(game, game.Current.answer);
                    Require(game.Phase == GamePhase.Unlocked && game.AvailableHints == 0, "Hint on a cleared lock");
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
                var game = new GameSession(book, FixedSeed);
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
                    practice.Type('G');
                    Require(practice.Input == "" && practice.Mistakes == 5, "Invalid practice correction");
                    practice.Type('e');
                    Require(practice.Input == "E" && !practice.Solved && practice.Mistakes == 5 &&
                        practice.FirstPairDone && practice.IsMarked(0, 0) && practice.IsMarked(1, 0),
                        "Practice correction lost guidance progress or counted as a submission");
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
            var game = new GameSession(book, FixedSeed);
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

        private static void CheckMissFeedback(StageBook book)
        {
            for (int id = 1; id <= 5; ++id)
            {
                var game = AtStage(book, id);
                if (!game.IsTimed) SelectCorrect(game);
                Require(game.StartDecode(), $"Cannot test miss feedback at stage {id}");
                if (game.IsTimed) game.Elapse(2);
                Submit(game, WrongCode(game.Current));
                string miss = game.Feedback;
                if (game.IsTimed)
                    Require(miss == "잠금이 풀리지 않습니다." && game.RemainingSeconds == 38,
                        "Hatch feedback must be separate from the time deduction");
                else Require(!string.IsNullOrEmpty(miss) && game.Attempts == 2, $"Missing miss feedback or penalty at stage {id}");

                game.Type('G');
                game.Backspace();
                game.SelectDigit(1);
                game.Toggle(0, 0);
                int col = MarkPrinted(game, 0);
                Require(game.Feedback == miss && game.Input == "" && game.Position == 1,
                    $"Invalid input, navigation, blocked selection or scratch mark dismissed feedback at stage {id}");
                game.ClearMarks();
                Require(!game.IsMarked(0, 1, col) && game.Feedback == miss, $"Clearing marks dismissed feedback at stage {id}");

                char key = id == 2 ? '0' : 'f';
                game.Type(key);
                Require(game.Feedback == "" && game.Digit(1) == char.ToUpperInvariant(key).ToString() &&
                    (game.IsTimed ? game.ClockRunning && game.RemainingSeconds == 38 : game.Attempts == 2),
                    $"First new digit must dismiss feedback and keep the penalty at stage {id}");
                if (game.IsTimed) continue;

                game.SelectDigit(0);
                Submit(game, WrongCode(game.Current));
                miss = game.Feedback;
                game.BackToInvestigation();
                int selected = game.Selected(0);
                game.ToggleCross(0, 1 - selected);
                game.Toggle(-1, 0);
                game.Type('A');
                Require(!string.IsNullOrEmpty(miss) && game.Feedback == miss && game.IsCrossed(0, 1 - selected) &&
                    game.Selected(0) == selected && game.Attempts == 1,
                    $"Cross or ignored edit changed miss feedback at stage {id}");
                game.Toggle(0, selected);
                Require(game.Selected(0) == -1 && game.Feedback == "" && game.Attempts == 1,
                    $"Deselecting a record must dismiss feedback and keep the penalty at stage {id}");
            }
        }

        internal static (string answer, string marks) Snapshot(Stage stage)
        {
            var chars = new char[stage.cards.Length * 5 - 1];
            int index = 0;
            foreach (var card in stage.cards)
            {
                if (index > 0) chars[index++] = ' ';
                foreach (int mark in card.marks) chars[index++] = "0123456789ABCDEF"[mark];
            }
            return (stage.answer, new string(chars));
        }

        private static void CheckTemplate(StageBook book)
        {
            string[] answers = { "47A2", "2067", "5C7F", "7DB3", "0E38" };
            // Each hex digit represents one group of 8/4/2/1 marks.
            string[] marks =
            {
                "6953 5CC2 3CCD 7DEB 123C 736D",
                "48D2 59E3 AA5C 9838 C6EE D3D8",
                "7C84 65BF 8529 A36A 9AAA C9CB",
                "94B6 85E7 582B 3489 EE99 DD8C",
                "8597 E71D 6CB2"
            };
            for (int i = 0; i < book.stages.Length; i++)
                Require(Snapshot(book.stages[i]) == (answers[i], marks[i]), $"Changed stage {i + 1} template");
            string[] firstGroup = { "0110", "0011", "0001" };
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < 4; col++)
                Require(book.stages[0].Card(row, 0).HasDot(0, col) == (firstGroup[row][col] == '1'), "First mark order");

            CheckRecords(book);
        }

        private static void CheckGeneratedRuns(StageBook template)
        {
            var original = template.stages.Select(Snapshot).ToArray();
            var seen = template.stages.Select(_ => new HashSet<string>()).ToArray();
            for (int seed = 0; seed < 64; seed++)
            {
                var game = new GameSession(template, seed);
                var replay = new GameSession(template, seed);
                var stages = game.Book.stages;
                Require(stages.Select(Snapshot).SequenceEqual(replay.Book.stages.Select(Snapshot)),
                    $"Generated locks differ on replay of seed {seed}");
                CheckRecords(game.Book);
                for (int i = 0; i < stages.Length; i++)
                {
                    var stage = stages[i];
                    var source = template.stages[i];
                    seen[i].Add(stage.answer);
                    Require(stage.cards.All(c => c.marks.Length == 4 && c.marks.All(v => v >= 1 && v <= 15)),
                        $"Blank or invalid mark in stage {stage.id}, seed {seed}");
                    Require(stage.cards.Select(c => (c.id, c.info)).SequenceEqual(source.cards.Select(c => (c.id, c.info))),
                        $"Clues changed in stage {stage.id}, seed {seed}");
                    if (stage.id == 2)
                        Require(Snapshot(stage) == original[i], "Storage location changed");
                    else
                        Require(stage.answer != source.answer && Difficulty(stage) == Difficulty(source),
                            $"Template answer reused or difficulty changed in stage {stage.id}, seed {seed}");
                }
            }
            Require(seen.Where((codes, i) => i != 1).All(codes => codes.Count > 1), "Seed did not vary every generated lock");
            Require(original.SequenceEqual(template.stages.Select(Snapshot)), "A run mutated the shared stage data");
        }

        // The replay route never reads a new answer. A matching lock is allowed;
        // only reaching the ending with the first game's answers is a failure.
        private static void CheckRepeatedAnswers(StageBook template)
        {
            const int seeds = 64, games = 8;
            var blocked = new int[template.stages.Length];
            for (int seed = 0; seed < seeds; seed++)
            {
                var game = new GameSession(template, seed);
                var first = new string[template.stages.Length];
                game.StartGame();
                FinishFromMarks(game, first);
                for (int run = 2; run <= games; run++)
                {
                    game.Restart();
                    game.StartGame();
                    int stoppedAt = ReplayUntilBlocked(game, first, seed, run);
                    blocked[stoppedAt - 1]++;
                    if (stoppedAt > 1)
                        Debug.Log($"[AnswerReplayModel] seed={seed} game={run} blockedAt={stoppedAt}");
                    // Only after recording a failed run, solve normally to enable Restart().
                    game.Retry();
                    FinishFromMarks(game, null);
                }
            }
            Require(blocked.Sum() == seeds * (games - 1) && blocked[1] == 0, "Incomplete answer replay coverage");
            Debug.Log($"[AnswerReplayModel] PASS seeds={seeds} gamesPerSeed={games} oldOnly={blocked.Sum()} " +
                $"endings=0 blockedByStage={string.Join(",", blocked)}");
        }

        private static int ReplayUntilBlocked(GameSession game, string[] first, int seed, int run)
        {
            for (int i = 0; i < first.Length; i++)
            {
                string context = $"Answer replay seed={seed} game={run} stage={i + 1}";
                if (!game.IsTimed) SelectCorrect(game);
                Require(game.Current.id == i + 1 && game.StartDecode(), context + " cannot decode");
                int limit = game.Attempts;
                for (int attempt = 1; attempt <= limit; attempt++)
                {
                    Type(game, first[i]);
                    Require(game.CanSubmit && game.Input == first[i], context + " wrong replay input");
                    game.Submit();
                    if (game.Phase == GamePhase.Unlocked)
                    {
                        Require(attempt == 1 && first[i] == game.Current.answer, context + " invalid unlock");
                        break;
                    }
                    Require(i != 1 && game.Attempts == limit - attempt && (!game.IsTimed ||
                        game.RemainingSeconds == game.Book.submit.escapeSeconds - attempt * game.Book.submit.penaltySeconds),
                        context + " wrong penalty or rejected storage address");
                }
                if (game.Phase == GamePhase.Failed)
                {
                    game.Next();
                    game.FinishEscape();
                    Require(game.Phase == GamePhase.Failed && !game.CanSubmit, context + " escaped after failure");
                    return game.Current.id;
                }
                Require(game.Phase == GamePhase.Unlocked, context + " missing result");
                if (game.IsTimed) game.FinishEscape();
                else game.Next();
            }
            throw new InvalidOperationException($"First game's answers cleared every stage at seed={seed} game={run} phase={game.Phase}");
        }

        private static void FinishFromMarks(GameSession game, string[] save)
        {
            foreach (var stage in game.Book.stages.Skip(game.Current.id - 1))
            {
                if (!game.IsTimed) SelectCorrect(game);
                Require(game.Current == stage && game.StartDecode(), $"Cannot decode stage {stage.id}");
                var code = ReadMarks(game.Book, game.DecodeRecord(0), game.DecodeRecord(1), game.DecodeRecord(2));
                Submit(game, code);
                Require(game.Phase == GamePhase.Unlocked && game.Input == code, $"Correct solution failed at stage {stage.id}");
                if (save != null) save[stage.id - 1] = code;
                if (!game.IsTimed) game.Next();
            }
            game.FinishEscape();
            Require(game.Phase == GamePhase.Ending, "Current answers did not reach the ending");
        }

        private static (int marks, int pairs, int letters) Difficulty(Stage stage)
        {
            var records = stage.id == 5 ? stage.cards : stage.cards.Where(c => stage.correctCards.Contains(c.id)).ToArray();
            int marks = 0, pairs = 0;
            for (int digit = 0; digit < 4; digit++)
            for (int col = 0; col < 4; col++)
            {
                int count = records.Count(c => c.HasDot(digit, col));
                marks += count;
                pairs += count / 2;
            }
            return (marks, pairs, stage.answer.Count(c => c >= 'A'));
        }

        private static void CheckRecords(StageBook book)
        {
            string[] solutions = { "A1B1C1", "A2B1C2", "A2B2C1", "A1B2C2" };
            int[][] remaining =
            {
                new[] { 4, 2, 1 }, new[] { 4, 2, 1 }, new[] { 4, 1 }, new[] { 4, 2, 1 }
            };
            foreach (var stage in book.stages.Take(4))
            {
                int index = stage.id - 1;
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
                            code == stage.answer, $"Stage {stage.id} solution mismatch");
                }
                Require(counts.SequenceEqual(remaining[index]),
                    $"Stage {stage.id} remaining candidates: 8 -> {string.Join(" -> ", counts)}");
            }
            var hatch = book.stages[4];
            Require(hatch.cards.Length == 3 && hatch.correctCards.Length == 0 && hatch.hints.Length == 0 &&
                hatch.cards.Select(c => c.id).SequenceEqual(new[] { "A", "B", "C" }), "Unexpected hatch candidates");
            string[] origins = { "야간 보안 보고서", "전자 잠금 기록", "현장 인증 표식" };
            for (int row = 0; row < 3; ++row)
            {
                var card = hatch.cards[row];
                Require(card.info == "K-27 " + origins[row] && hatch.recordLabels[row] == origins[row],
                    $"Hatch source in row {row}");
            }
            Require(ReadMarks(book, hatch.cards[0], hatch.cards[1], hatch.cards[2]) == hatch.answer,
                "Hatch marks must yield the four-digit code including any leading zero");
        }

        // Derive each digit from visible numerals independently of the generator.
        internal static string ReadMarks(StageBook book, RecordCardData a, RecordCardData b, RecordCardData c)
        {
            var code = new char[4];
            for (int g = 0; g < 4; g++)
            {
                int digit = 0;
                for (int j = 0; j < 4; j++)
                {
                    int occurrences = (a.HasDot(g, j) ? 1 : 0) + (b.HasDot(g, j) ? 1 : 0) + (c.HasDot(g, j) ? 1 : 0);
                    if (occurrences == 1 || occurrences == 3) digit += book.weights[j];
                }
                if (digit > 15 || digit != (a.marks[g] ^ b.marks[g] ^ c.marks[g]))
                    throw new InvalidOperationException($"Invalid digit {g + 1} of {a.id}, {b.id}, {c.id}");
                code[g] = "0123456789ABCDEF"[digit];
            }
            return new string(code);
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
                var game = new GameSession(book, FixedSeed);
                game.StartGame();
                var opened = sources.Where((id, bit) => (path & (1 << bit)) != 0).ToArray();
                foreach (var stage in game.Book.stages.Take(4))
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
                Submit(game, game.Current.answer);
                Require(game.Phase == GamePhase.Unlocked && game.Notes.SequenceEqual(notes),
                    $"Hatch changed notebook or failed on path {path}");
            }
        }

        // The first four stages accept all six orders. The hatch requires no card selection.
        private static void CheckEmptyNotebook(StageBook book)
        {
            foreach (string order in new[] { "ABC", "ACB", "BAC", "BCA", "CAB", "CBA" })
            {
                var game = new GameSession(book, FixedSeed);
                game.StartGame();
                foreach (var stage in game.Book.stages.Take(4))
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
                Submit(game, game.Current.answer);
                game.FinishEscape();
                Require(game.Phase == GamePhase.Ending && game.HasRuby && !game.CanExplore && game.Notes.Count == 0,
                    "Unassisted ending");
            }
        }

        private static string WrongCode(Stage stage) =>
            stage.answer.Substring(0, 3) + (stage.answer[3] == '0' ? '1' : '0');

        // The generated grid can place the first printed numeral in any column.
        private static int MarkPrinted(GameSession game, int row)
        {
            int digit = game.Position;
            var record = game.DecodeRecord(row);
            for (int col = 0; col < 4; col++)
            {
                if (!record.HasDot(digit, col)) continue;
                game.ToggleMark(row, digit, col);
                Require(game.IsMarked(row, digit, col), "Printed numeral did not accept a mark");
                return col;
            }
            throw new InvalidOperationException($"Blank row {row} in digit {digit} of stage {game.Current.id}");
        }

        private static void CheckGuideAndEditing(GameSession game)
        {
            game.StartGame();
            game.ReadManual();
            SelectCorrect(game);
            Require(game.StartDecode() && game.Decoding && game.ManualRead && game.Notes.Count == 0, "Already read guide");
            int first = MarkPrinted(game, 0);
            for (int col = 0; col < 4; col++)
            {
                if (!game.DecodeRecord(0).HasDot(0, col)) game.ToggleMark(0, 0, col);
                game.ToggleMark(0, 1, col);
                Require(game.IsMarked(0, 0, col) == (col == first) && !game.IsMarked(1, 0, col) && !game.IsMarked(0, 1, col),
                    "Only the clicked, printed number can be marked");
            }
            Type(game, "4x");
            Require(game.Position == 1 && game.Digit(0) == "4" && game.Digit(1) == "", "Digit advance");
            int second = MarkPrinted(game, 0);
            game.SelectDigit(0);
            game.ClearMarks();
            Require(!game.IsMarked(0, 0, first) && game.IsMarked(0, 1, second), "Clear only current digit");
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
                    game.Input == "47A2" && game.IsMarked(0, 1, second), "Same selection must resume");
            game.BackToInvestigation();
            game.Toggle(2, 0);
            Require(game.Selected(2) == -1 && !game.CanDecode && game.Input == "47A2" &&
                    game.Position == 0 && !game.IsMarked(0, 1, second), "Deselect clears only scratch");
            game.Toggle(2, 1);
            game.StartDecode();
            for (int i = 0; i < 3; i++) Submit(game, WrongCode(game.Current));
            game.Retry();
            CheckReset(game, 1);
            SelectCorrect(game);
            Require(!game.ManualRead && game.StartDecode() && game.Decoding, "Manual after retry");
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
            int marked = MarkPrinted(game, 1);
            string gateCode = game.Current.answer;
            Type(game, gateCode);
            Require(game.CanSubmit && game.IsCrossed(0, 0) && game.Notes.Count == 1, "Crossed candidate");
            game.Submit();
            game.Submit();
            Require(game.Decoding && game.Attempts == 2 && game.Position == 0 && game.Input == "" &&
                game.Selected(2) == 1 && game.IsMarked(1, 0, marked) &&
                game.Feedback == "잠금이 풀리지 않습니다. 남은 기회 2회", "Wrong card or duplicate submit");
            Type(game, "47A2"); // A memorized template code must fail even with the correct records.
            game.BackToInvestigation();
            game.Toggle(2, 0);
            Require(game.Input == "47A2" && !game.IsMarked(1, 0, marked) && game.IsCrossed(0, 0) && game.Position == 0,
                "Combo change");
            Require(game.StartDecode() && game.CanSubmit && !game.ManualRead, "Automatic manual after change");
            game.ReadManual();
            game.Submit();
            Require(game.Attempts == 1 && game.Feedback == "잠금이 풀리지 않습니다. 남은 기회 1회", "Wrong digits");
            Submit(game, gateCode.ToLowerInvariant());
            game.Backspace();
            game.Toggle(0, 0);
            game.FinishEscape();
            Require(game.Phase == GamePhase.Unlocked && game.Selected(0) == 0 && game.Input == gateCode, "Unlocked input");
            game.Next();
            game.Next();
            CheckReset(game, 2, attempts: 1);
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
            Require(game.Decoding && game.Attempts == 2, "Memorized template code opened the vault");
            Submit(game, game.Current.answer);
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
            for (int i = 0; i < 3; i++) game.Backspace();
            Submit(game, game.Current.answer);
            game.Submit();
            game.Next();
            game.Visit(1);
            Require(game.Phase == GamePhase.Unlocked && !game.CanSubmit && !game.IsAway &&
                !game.Elapse(100) && game.RemainingSeconds == 49.75, "Duplicate hatch submit or ticking after success");
            game.FinishEscape();
            game.FinishEscape();
            game.Visit(2);
            Require(game.Phase == GamePhase.Ending && game.HasRuby && !game.IsAway, "Escape");
            var previous = game.Book.stages.Select(Snapshot).ToArray();
            game.Restart();
            CheckReset(game, 1, GamePhase.Intro);
            CheckRecords(game.Book);
            foreach (var stage in game.Book.stages)
            {
                var old = previous[stage.id - 1];
                var current = Snapshot(stage);
                Require(stage.id == 2 ? current == old : current.answer != old.answer && current.marks != old.marks,
                    $"Unexpected lock after restart at stage {stage.id}");
            }
            game.StartTraining();
            CheckReset(game, 1, GamePhase.Training);
            game.StartGame();
            CheckReset(game, 1);
            game.Visit(4);
            Require(!game.IsAway && !game.IsCrossed(1, 0) && game.Notes.Count == 0 && !game.ManualRead &&
                game.AvailableHints == 1 && !game.Retried, "New game carry-over");
            SelectCorrect(game);
            Require(game.StartDecode() && !game.ManualRead, "Automatic manual in new game");
            Submit(game, gateCode);
            Require(game.Decoding && game.Attempts == 2, "The previous game's gate code still worked");
        }

        private static void CheckShipment(GameSession game)
        {
            game.Inspect("plaques");
            game.Inspect("cart");
            Require(!game.Elapse(120) && game.Attempts == 1 && game.Notes.SequenceEqual(new[] { "shift", "plaques" }),
                "Cart must not collect its notices or start a clock");

            // Two gate errors leave only one chance in the exhibition.
            SelectCorrect(game);
            game.StartDecode();
            Submit(game, "2068");
            Require(game.Phase == GamePhase.Failed && game.Feedback == "잠입 실패" && game.Attempts == 0,
                "Patrol missed a cumulative third error");
            game.Retry();
            CheckReset(game, 1);
            Require(!game.Retried && !game.ManualRead && game.Notes.Count == 0, "Stale investigation after patrol");
            AdvanceTo(game, 2);
            Require(game.Retried, "Patrol retry flag absent in the exhibition");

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
            CheckReset(game, 1);
            Require(!game.IsCrossed(0, 0) && game.Notes.Count == 0 && game.Evaluation.WrongSubmissions == 6,
                "Patrol retry must clear clues and keep six wrong submissions");
            game.ReadManual();
            game.Inspect("shift");
            AdvanceTo(game, 2);
            game.Inspect("plaques");
            SelectCorrect(game);
            game.StartDecode();
            Submit(game, "2067");
            Require(game.Phase == GamePhase.Unlocked && game.Attempts == 3 && game.Input == "2067",
                "Correct location with room 06 must preserve attempts");
        }

        private static void CheckCase(GameSession game)
        {
            CheckReset(game, 4, attempts: 2);
            game.Toggle(0, 0);
            game.Toggle(1, 0);
            game.Toggle(2, 1);
            game.StartDecode();
            var puzzle = Snapshot(game.Current);
            Submit(game, puzzle.answer);
            Require(game.Decoding && game.Attempts == 1 && !game.HasRuby, "Wrong sensor with correct code");
            game.BackToInvestigation();
            Require(!string.IsNullOrEmpty(game.Feedback), "Returning to the records dismissed the wrong sensor message");
            game.Toggle(1, 1);
            Require(game.Feedback == "" && game.Attempts == 1, "Replacing a sensor must dismiss feedback and keep the penalty");
            game.ToggleCross(1, 0);
            game.StartDecode();
            int marked = MarkPrinted(game, 1);
            string prefix = puzzle.answer.Substring(0, 2);
            Type(game, prefix);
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
            Require(!game.IsAway && game.Current.id == 4 && game.Attempts == 1 && game.IsRotated(1) &&
                game.Position == 2 && game.Input == prefix && game.IsCrossed(1, 0) && game.IsMarked(1, 0, marked) &&
                game.Selected(1) == 1 && game.Feedback == "", "Return from cart after rotation");
            Require(Snapshot(game.Current) == puzzle, "Revisiting the cart changed the case lock");
            Submit(game, WrongCode(game.Current).Substring(2));
            game.Visit(1);
            game.Toggle(1, 0);
            game.ToggleCross(1, 0);
            game.ToggleMark(1, 0, marked);
            Submit(game, puzzle.answer);
            game.Next();
            game.FinishEscape();
            game.Restart();
            Require(game.Phase == GamePhase.Failed && game.Attempts == 0 && game.Feedback == "잠금 해제 실패" &&
                game.Selected(1) == 1 && game.Input == "" && game.IsMarked(1, 0, marked) && !game.HasRuby &&
                !game.IsAway, "Failed case must remain locked");
            game.Retry();
            CheckReset(game, 1);
            Require(!game.IsCrossed(1, 0) && game.Notes.Count == 0 && !game.ManualRead &&
                game.Evaluation.WrongSubmissions == 9, "Case retry must clear progress and preserve evaluation");
            AdvanceTo(game, 4);
            Require(Snapshot(game.Current) == puzzle && game.Retried, "Case changed on retry");
            SelectCorrect(game);
            game.StartDecode();
            Submit(game, puzzle.answer);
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
            var hatch = Snapshot(game.Current);
            int a = MarkPrinted(game, 0);
            int b = MarkPrinted(game, 1);
            int c = MarkPrinted(game, 2);
            Type(game, "0E");
            int third = MarkPrinted(game, 0);
            CheckHatchRestrictions(game);
            Require(game.Decoding && game.Input == "0E" && game.Position == 2 && game.IsMarked(0, 2, third),
                "Hatch navigation changed input or annotations");
            game.ClearMarks();
            Require(!game.IsMarked(0, 2, third) && game.IsMarked(0, 0, a) && game.IsMarked(1, 0, b) &&
                game.IsMarked(2, 0, c), "Clearing one digit changed the first digit");
            Submit(game, "38"); // Complete the old hatch code.
            game.Submit();
            Require(game.RemainingSeconds == 40 && game.Attempts == 2 && game.Input == "" && game.Position == 0 &&
                game.IsMarked(0, 0, a) && !game.StartDecode(), "Duplicate penalty or lost scratch marks");
            Submit(game, WrongCode(game.Current));
            Require(game.RemainingSeconds == 30 && game.Attempts == 1, "Second penalty");
            Submit(game, WrongCode(game.Current));
            Submit(game, hatch.answer);
            Require(game.RemainingSeconds == 20 && game.Attempts == 0 && !game.ClockRunning &&
                game.Phase == GamePhase.Failed && Snapshot(game.Current) == hatch && game.Evaluation.WrongSubmissions == 3,
                "Third miss must block further submissions despite time remaining");
            game.Retry();
            CheckReset(game, 1);
            Require(!game.HasRuby && game.Evaluation.WrongSubmissions == 3, "Hatch exhaustion did not restart at gate");

            foreach (double remaining in new[] { 10.0, 9.5 })
            {
                game = AtStage(book, 5);
                Require(game.StartDecode() && !game.Elapse(50 - remaining), "Clock before penalty");
                MarkPrinted(game, 1);
                Submit(game, WrongCode(game.Current));
                CheckExpired(game, 2);
            }

            game = AtStage(book, 5);
            Require(game.StartDecode() && !game.Elapse(39), "Clock before 11s penalty");
            Submit(game, WrongCode(game.Current));
            Require(game.Decoding && game.RemainingSeconds == 1 && game.Attempts == 2, "11s penalty boundary");
            Type(game, game.Current.answer);
            Require(game.CanSubmit && game.Elapse(1) && !game.Elapse(1), "Expiry must trigger exactly once");
            CheckExpired(game, 2);

            string expired = game.Current.answer;
            Require(game.StartDecode() && game.Elapse(51), "Natural expiry without submission");
            CheckExpired(game, 2);
            Require(game.StartDecode(), "Hatch retry did not start");
            Submit(game, expired);
            Require(game.RemainingSeconds == 40 && game.Attempts == 1 && !game.Elapse(39.875),
                "The expired code unlocked the hatch");
            Submit(game, game.Current.answer);
            Require(game.Phase == GamePhase.Unlocked && !game.ClockRunning && !game.Elapse(1) &&
                game.RemainingSeconds == 0.125 && game.Attempts == 1 && game.Evaluation.WrongSubmissions == 2,
                "A correct code with time left must stop the clock without taking the final attempt");
        }

        private static void CheckEvaluation(StageBook book)
        {
            // Each adjusted-time boundary is inclusive. Verify payouts after an actual escape.
            var awards = new[]
            {
                ("S", "전설의 괴도", 100_000_000),
                ("A", "세기의 괴도", 70_000_000),
                ("B", "숙련된 괴도", 50_000_000),
                ("C", "신참 괴도", 30_000_000),
                ("D", "어설픈 괴도", 10_000_000)
            };
            void CheckRank(double seconds, int misses, int hints, int award)
            {
                var run = AtStage(book, 1);
                run.Elapse(seconds);
                if (hints > 1) run.Inspect("shift");
                for (int index = 0; index < hints; ++index)
                {
                    run.ReadHint(index);
                    run.ReadHint(index);
                }
                SelectCorrect(run);
                run.StartDecode();
                for (int i = 0; i < misses; i++) Submit(run, WrongCode(run.Current));
                Submit(run, run.Current.answer);
                run.Next();
                FinishFromMarks(run, null);
                var result = run.Evaluation;
                Require(result.PlaySeconds == seconds && result.WrongSubmissions == misses && result.HintsRead == hints &&
                    result.AdjustedSeconds == seconds + 20 * (misses + hints) && run.Attempts == 3 - misses &&
                    (result.Rank, result.Title, result.Bounty) == awards[award],
                    $"Incorrect rank or bounty at {seconds}s + {misses} misses + {hints} hints");
            }
            for (int i = 0; i < 4; ++i)
            {
                int limit = 480 + 60 * i;
                CheckRank(limit - 1, 0, 0, i);
                CheckRank(limit, 0, 0, i);
                CheckRank(limit + 0.125, 0, 0, i + 1);
                CheckRank(limit + 1, 0, 0, i + 1);
            }
            // Seven-minute target with three penalties, then all seven v0.25 examples.
            CheckRank(420, 1, 2, 0);
            CheckRank(421, 1, 2, 1);
            CheckRank(440, 1, 1, 0);
            CheckRank(470, 0, 1, 1);
            CheckRank(510, 1, 0, 1);
            CheckRank(510, 1, 1, 2);
            CheckRank(590, 0, 0, 2);
            CheckRank(620, 1, 1, 3);
            CheckRank(630, 2, 1, 4);

            // A single evaluation spans an expired countdown and a complete return to the gate.
            var game = new GameSession(book, FixedSeed);
            game.Elapse(90);
            game.StartTraining();
            game.Training.Type('0');
            game.Training.Submit();
            game.Elapse(90);
            game.StartGame();
            Require(game.Evaluation.AdjustedSeconds == 0, "Invitation or practice affected rank");
            game.ReadManual();
            game.Inspect("shift");
            game.Elapse(100);
            for (int stage = 1; stage <= 2; ++stage)
            {
                game.ReadHint(0);
                game.ReadHint(0);
                SelectCorrect(game);
                game.StartDecode();
                Submit(game, WrongCode(game.Current));
                Submit(game, game.Current.answer);
                game.Elapse(2);
                game.Next();
                CheckReset(game, stage + 1, attempts: 3 - stage);
            }
            AdvanceTo(game, 5);
            game.ReadHint(0);
            game.Elapse(15);
            Require(game.Evaluation.PlaySeconds == 119 && game.Evaluation.HintsRead == 2 &&
                game.Evaluation.WrongSubmissions == 2 && game.Evaluation.AdjustedSeconds == 199 &&
                game.Attempts == 1 && game.RemainingSeconds == 50, "Shared attempts or hint identities");
            Require(game.StartDecode() && game.Elapse(50), "Hatch timeout with one attempt left");
            game.Retry();
            CheckReset(game, 5, attempts: 1);
            Require(game.Evaluation.AdjustedSeconds == 249, "Timeout charged a miss or reset the evaluation");
            Require(game.StartDecode() && !game.Elapse(40), "Final ten seconds");
            Submit(game, WrongCode(game.Current));
            Require(game.Phase == GamePhase.Failed && game.Attempts == 0 && game.RemainingSeconds == 0 &&
                game.Evaluation.PlaySeconds == 209 && game.Evaluation.AdjustedSeconds == 309,
                "Simultaneous exhaustion must cost one miss and no additional evaluation time");
            game.Elapse(6);
            game.Retry();
            CheckReset(game, 1);
            game.ReadHint(0);
            game.Elapse(165);
            AdvanceTo(game, 5);
            game.StartDecode();
            Submit(game, game.Current.answer);
            game.Elapse(12);
            game.FinishEscape();
            game.Elapse(15);
            Require(game.Phase == GamePhase.Ending && game.Evaluation.PlaySeconds == 380 &&
                game.Evaluation.WrongSubmissions == 3 && game.Evaluation.HintsRead == 2 &&
                game.Evaluation.AdjustedSeconds == 480 && game.Evaluation.Rank == "S",
                "Retry history lost, hint charged twice, or time continued after escape");
            game.Restart();
            CheckReset(game, 1, GamePhase.Intro);
            Require(game.Evaluation.PlaySeconds == 0 && game.Evaluation.HintsRead == 0 &&
                game.Evaluation.WrongSubmissions == 0, "New game retained evaluation history");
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

        private static void CheckHatchPreparation(GameSession game, int attempts = 3)
        {
            CheckHatchRestrictions(game);
            game.ToggleMark(0, 0, 0);
            game.SelectDigit(3);
            Submit(game, game.Current.answer);
            double previous = game.Evaluation.PlaySeconds;
            Require(!game.Elapse(120) && !game.IsMarked(0, 0, 0) && !game.IsMarked(1, 0, 2) &&
                game.Evaluation.PlaySeconds == previous + 120,
                "Preparation must count towards evaluation while the hatch timer waits");
            CheckReset(game, 5, attempts: attempts);
        }

        private static void CheckExpired(GameSession game, int attempts)
        {
            game.Submit();
            game.Visit(1);
            game.FinishEscape();
            Require(game.Phase == GamePhase.Failed && game.RemainingSeconds == 0 && game.Feedback == "탈출 실패" &&
                !game.IsAway && !game.ClockRunning && !game.Decoding && !game.CanSubmit && !game.StartDecode() &&
                game.Input == "" && game.HasRuby && game.Attempts == attempts,
                "Hatch timeout must block further actions without charging a miss");
            var previous = game.Book.stages.Select(Snapshot).ToArray();
            double score = game.Evaluation.AdjustedSeconds;
            game.Retry();
            var next = Snapshot(game.Current);
            Require(game.Retried && game.Evaluation.AdjustedSeconds == score && game.Attempts == attempts,
                "Timeout retry must preserve attempts and evaluation");
            Require(next.answer != previous[4].answer && next.answer != "0E38" && next.marks != previous[4].marks &&
                game.Book.stages.Take(4).Select(Snapshot).SequenceEqual(previous.Take(4)), "Retry must reroll only the hatch");
            CheckRecords(game.Book);
            CheckHatchPreparation(game, attempts);
        }

        internal static void CheckReset(GameSession game, int id, GamePhase phase = GamePhase.Playing, int attempts = 3)
        {
            Require(game.Phase == phase && game.Current.id == id && game.Attempts == attempts &&
                game.IsTimed == (id == 5) && game.RemainingSeconds == (id == 5 ? 50 : 0) &&
                !game.ClockRunning && game.PreparingEscape == (id == 5) && game.CanDecode == (id == 5) &&
                (id != 5 || game.AvailableHints == 0 && !game.CanExplore) &&
                !game.IsRotated(0) && !game.IsRotated(1) &&
                game.Input == "" && game.Feedback == "" && !game.CanSubmit && !game.IsMarked(1, 0, 2) &&
                game.Selected(0) == -1 && game.Selected(1) == -1 && game.Selected(2) == -1 &&
                game.Position == 0 && !game.Decoding && !game.IsAway && game.HasRuby == (id == 5),
                $"Expected clean {phase} at stage {id}");
            for (int row = 0; row < 3; ++row)
            for (int digit = 0; digit < 4; ++digit)
            for (int col = 0; col < 4; ++col)
                if (game.IsMarked(row, digit, col))
                    throw new InvalidOperationException($"Stale scratch mark at stage {id}, row {row}, digit {digit}, col {col}");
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
