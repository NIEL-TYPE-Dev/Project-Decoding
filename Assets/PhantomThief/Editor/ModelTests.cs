using System;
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
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/PhantomThief/Data/Stages-v0.9.json");
            Require(asset != null, "Missing v0.9 stage data");
            var book = StageBook.Parse(asset.text);
            CheckRecords(book);
            CheckNoteRoutes(book);
            CheckProgression(new GameSession(book));
            Debug.Log("Phantom Thief model passed: 40 combinations, 8 inspection paths, 5 locks, notes, retries, ending and restart.");
        }

        private static void CheckRecords(StageBook book)
        {
            string[] answers = { "4752", "2067", "5475", "7503", "0917" };
            string[] firstGroup = { "0110", "0011", "0001" };
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < 4; col++)
                Require(book.stages[0].Card(row, 0).HasDot(0, col) == (firstGroup[row][col] == '1'), "First mark order");

            // Spec counts for each clue alone, each pair, then all three.
            int[][] counts =
            {
                new[] { 4, 4, 6, 2, 3, 3, 1 },
                new[] { 4, 4, 6, 2, 3, 3, 1 },
                new[] { 3, 6, 6, 2, 2, 4, 1 },
                new[] { 4, 4, 6, 2, 3, 3, 1 },
                new[] { 4, 3, 4, 2, 2, 2, 1 }
            };
            foreach (var stage in book.stages)
            {
                int[] actual = new int[7];
                for (int i = 0; i < 8; i++)
                {
                    var a = stage.Card(0, i / 4);
                    var b = stage.Card(1, i / 2 % 2);
                    var c = stage.Card(2, i % 2);
                    string code = ReadMarks(book, a, b, c);
                    var (x, y, z) = Clues(stage.id, Fields(a), Fields(b), Fields(c));
                    bool[] matches = { x, y, z, x && y, x && z, y && z, x && y && z };
                    for (int k = 0; k < matches.Length; k++)
                        if (matches[k]) actual[k]++;
                    if (!x || !y || !z) continue;

                    Require(stage.correctCards.SequenceEqual(new[] { a.id, b.id, c.id }) &&
                            code == stage.answer && code == answers[stage.id - 1], $"Stage {stage.id} solution mismatch");
                }
                Require(actual.SequenceEqual(counts[stage.id - 1]), $"Stage {stage.id} clue intersections");
            }
        }

        // The answer calculation only runs in the editor. Check the visible dots against the stored mark values.
        private static string ReadMarks(StageBook book, RecordCardData a, RecordCardData b, RecordCardData c)
        {
            string code = "";
            for (int g = 0; g < 4; g++)
            {
                int digit = 0;
                for (int j = 0; j < 4; j++)
                {
                    int dots = (a.HasDot(g, j) ? 1 : 0) + (b.HasDot(g, j) ? 1 : 0) + (c.HasDot(g, j) ? 1 : 0);
                    if (dots == 1 || dots == 3) digit += book.weights[j];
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

        // Recreate the clues using only player-visible card data, never the solution IDs.
        private static (bool, bool, bool) Clues(int id, string[] a, string[] b, string[] c)
        {
            if (id == 4)
                return (b[1] == c[0], a[0] == b[0], Minutes(c[1]) < Minutes(a[1]));

            int ta = Minutes(a[0]), tb = Minutes(b[0]), tc = Minutes(c[0]);
            switch (id)
            {
                case 1: return (a[1] == b[1], tc - tb == 2, ta > tc);
                case 2: return (ta - tb == 2, Math.Abs(ta - tc) == 4, tb < tc);
                case 3: return (new[] { a, b, c }.Count(card => card[2] == "삼각") == 2,
                    a[1] != b[1], Math.Abs(tb - tc) <= 5);
                case 5: return (tc < tb && tb < ta, new[] { a, b, c }.Count(card => card[1] == "별") == 1, a[2] == c[2]);
                default: throw new ArgumentOutOfRangeException(nameof(id));
            }
        }

        private static void CheckNoteRoutes(StageBook book)
        {
            Require(book.startingNotes.SequenceEqual(new[] { "gateNote", "route" }) &&
                book.stages.Select(s => string.Join(",", s.inspect)).SequenceEqual(new[] { "shift,keyRule", "desk", "", "", "" }) &&
                book.stages.Select(s => string.Join(",", s.visible)).SequenceEqual(new[] { "", "", "seal", "", "circuit" }) &&
                book.stages.Select(s => string.Join(",", s.notes)).SequenceEqual(
                    new[] { "gateNote", "", "vaultPolicy", "keyRule,caseLedger", "route" }), "Source placement");
            for (int path = 0; path < 8; path++)
            {
                var game = new GameSession(book);
                game.StartGame();
                int bit = 0;
                foreach (var stage in book.stages)
                {
                    Require(stage.notes.All(game.Notes.Contains), $"Missing notes at stage {stage.id} on path {path}");
                    foreach (var id in stage.inspect)
                    {
                        if ((path & (1 << bit++)) == 0) continue;
                        game.Inspect(id);
                        game.Inspect(id);
                        Require(game.Notes.Count(saved => saved == id) == 1, "Inspect must save a note once");
                    }
                    SelectCorrect(game);
                    Submit(game, stage.answer);
                    Require(game.Phase == GamePhase.Unlocked && stage.saveOnExit.All(game.Notes.Contains), "Automatic notes");
                    game.Next();
                }
                Require(game.Notes.Distinct().Count() == game.Notes.Count &&
                    game.Notes.Count == 5 + (path & 1) + (path >> 2), $"Unexpected notes on path {path}");
            }
        }

        private static void CheckProgression(GameSession game)
        {
            game.Type('1');
            game.Toggle(1, 0);
            game.Inspect("shift");
            CheckReset(game, 1, GamePhase.Intro);
            game.StartGame();
            game.Inspect("desk");
            game.Inspect("seal");
            game.ToggleMark(0, 0, 0);
            Require(game.Notes.SequenceEqual(game.Book.startingNotes) && !game.IsMarked(0, 0, 0), "Invalid interaction");
            game.Inspect("shift");
            game.ToggleCross(0, 0);
            Type(game, "4x7529");
            game.Submit();
            Require(game.Input == "4752" && game.Attempts == 3 && !game.CanSubmit, "Need records and four digits");
            game.Toggle(2, 1);
            game.Toggle(0, 0);
            game.Toggle(1, 0);
            game.ToggleMark(1, 0, 2);
            Require(game.CanSubmit && game.IsCrossed(0, 0), "Crossed candidate must remain selectable");
            game.Submit();
            game.Submit();
            Require(game.Attempts == 2 && game.Input == "" && game.Selected(2) == 1 && game.IsMarked(1, 0, 2) &&
                game.Feedback == "잠금이 풀리지 않습니다. 남은 기회 2회", "Wrong card or duplicate submit");
            Type(game, "4753");
            game.Toggle(2, 0);
            Require(game.Input == "4753" && !game.IsMarked(1, 0, 2) && game.IsCrossed(0, 0), "Combo change");
            game.Toggle(2, 0);
            Require(!game.CanSubmit && game.Selected(2) == -1, "Deselect");
            game.Toggle(2, 0);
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
            Require(!game.IsCrossed(0, 0) && game.Notes.Contains("shift"), "Carry only records across stages");

            game.Inspect("desk");
            SelectCorrect(game);
            Submit(game, "0000");
            Submit(game, "0000");
            Submit(game, "2067");
            Require(game.Phase == GamePhase.Unlocked && game.Attempts == 1, "Correct last attempt");
            game.Next();
            CheckReset(game, 3);
            SelectCorrect(game);
            Submit(game, "5475");
            Require(!game.HasRuby, "Ruby acquired before opening case");
            game.Next();
            CheckRetry(game, 4);
            SelectCorrect(game);
            Submit(game, "7503");
            Require(game.HasRuby && game.Phase == GamePhase.Unlocked, "Ruby acquisition");
            game.Next();
            CheckRetry(game, 5);
            SelectCorrect(game);
            Submit(game, "917");
            Require(!game.CanSubmit && game.Input == "917" && game.Attempts == 3, "Short code");
            for (int i = 0; i < 4; i++) game.Backspace();
            Type(game, "0917");
            game.Backspace();
            Require(!game.CanSubmit && game.Input == "091", "Backspace and leading zero");
            Submit(game, "7");
            game.Submit();
            game.Next();
            Require(game.Phase == GamePhase.Unlocked && !game.CanSubmit, "Duplicate skylight submit");
            game.FinishEscape();
            game.FinishEscape();
            Require(game.Phase == GamePhase.Ending && game.HasRuby, "Escape");
            game.Restart();
            CheckReset(game, 1, GamePhase.Intro);
            game.StartGame();
            CheckReset(game, 1);
            Require(!game.IsCrossed(1, 0) && game.Notes.SequenceEqual(game.Book.startingNotes), "New game carry-over");
        }

        private static void CheckRetry(GameSession game, int id)
        {
            CheckReset(game, id);
            var notes = game.Notes.ToArray();
            Stage original = game.Current;
            SelectCorrect(game);
            game.ToggleCross(1, 0);
            game.ToggleMark(2, 3, 3);
            for (int i = 0; i < 3; i++) Submit(game, "0000");
            game.Toggle(1, 0);
            game.ToggleCross(1, 0);
            game.ToggleMark(2, 3, 3);
            Submit(game, original.answer);
            game.Next();
            game.FinishEscape();
            game.Restart();
            Require(game.Phase == GamePhase.Failed && game.Attempts == 0 && game.Feedback == "잠금 해제 실패" &&
                game.Selected(1) == 1 && game.Input == "" && game.IsMarked(2, 3, 3) && game.HasRuby == (id == 5),
                $"Stage {id} failure");
            game.Retry();
            CheckReset(game, id);
            Require(game.Current == original && game.IsCrossed(1, 0) && game.Notes.SequenceEqual(notes), "Retry preservation");
        }

        private static void CheckReset(GameSession game, int id, GamePhase phase = GamePhase.Playing)
        {
            Require(game.Phase == phase && game.Current.id == id && game.Attempts == 3 &&
                game.Input == "" && game.Feedback == "" && !game.CanSubmit && !game.IsMarked(2, 3, 3) &&
                game.Selected(0) == -1 && game.Selected(1) == -1 && game.Selected(2) == -1 &&
                game.HasRuby == (id == 5), $"Expected clean {phase} at stage {id}");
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
