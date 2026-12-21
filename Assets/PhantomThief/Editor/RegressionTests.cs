using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace PhantomThief
{
    // Each seed drives one independent game. Always reach the last lock, even on paths with retries.
    public sealed class RegressionTests
    {
        private const int MaxSeed = 2000000000;
        private readonly Random random;
        private readonly GameSession game;
        private readonly List<string> notes = new List<string>();
        private int crosses;
        private string action;

        [MenuItem("Phantom Thief/Run Regression Tests")]
        public static void Run()
        {
            int count = Option("-museumCases", 1000, 1, 100000);
            int first = Option("-museumSeed", Environment.TickCount & 0x3fffffff, 0, MaxSeed);
            Debug.Log($"[MuseumRegression] START cases={count} seed={first} version={Application.version}");
            var book = ModelTests.RunChecks();
            for (int i = 0; i < count; i++)
            {
                int seed = (first + i) % (MaxSeed + 1);
                RegressionTests test = null;
                try
                {
                    test = new RegressionTests(book, seed);
                    test.Play();
                }
                catch (Exception error)
                {
                    var state = test?.game;
                    Debug.LogError($"[MuseumRegression] FAIL case={i + 1}/{count} seed={seed} stage={state?.Current?.id ?? 0} " +
                        $"phase={state?.Phase} attempts={state?.Attempts} seconds={state?.RemainingSeconds} action={test?.action ?? "generate game"} — {error.Message}\n" +
                        $"Replay: .\\Tools\\Run-Regression.ps1 -Cases 1 -Seed {seed}");
                    throw;
                }
            }
            Debug.Log($"[MuseumRegression] PASS cases={count} seed={first}");
        }

        private static int Option(string name, int fallback, int min, int max)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, name);
            if (index < 0) return fallback;
            if (++index >= args.Length || !int.TryParse(args[index], out int value) || value < min || value > max)
                throw new ArgumentException($"{name} must be in {min}..{max}");
            return value;
        }

        private RegressionTests(StageBook book, int seed)
        {
            random = new Random(seed);
            game = new GameSession(book, seed);
        }

        private string ReadSelected() => ModelTests.ReadMarks(game.Book,
            game.DecodeRecord(0), game.DecodeRecord(1), game.DecodeRecord(2));

        private void Play()
        {
            var puzzles = game.Book.stages.Select(ModelTests.Snapshot).ToArray();
            game.StartGame();
            bool manual = false;
            foreach (var stage in game.Book.stages.Take(4))
            {
                action = "enter lock";
                crosses = 0;
                CheckReset(stage.id, manual);
                if (!manual && random.Next(2) == 0)
                {
                    game.ReadManual();
                    manual = true;
                }
                Inspect();

                int misses = random.Next(6);
                for (int attempt = 0; attempt <= misses; attempt++)
                {
                    bool win = attempt == misses;
                    int wrongRows = win || random.Next(2) == 0 ? 0 : random.Next(1, 8);
                    int chances = 3 - attempt % 3;
                    if (stage.id == 4) game.RotateAppraisal(random.Next(2));
                    Choose(stage, wrongRows);
                    // ModelTests checks the version's guide trigger. Here we test its persistence.
                    Check(!manual || game.ManualRead, "Lost manual history");
                    manual = game.ManualRead;
                    string decoded = ReadSelected();
                    Check((decoded == stage.answer) == (wrongRows == 0), "Unexpected code for selected records");
                    // Wrong records can be submitted with their own code, the correct code or a typo.
                    if (wrongRows == 0) EditCode(decoded, !win);
                    else if (random.Next(3) == 0) EditCode(decoded, false);
                    else EditCode(stage.answer, random.Next(2) == 0);
                    Check(game.Attempts == chances && !game.Elapse(60), "Unexpected cost before submission");
                    action = $"submit (wrong rows mask {wrongRows}, expected win {win})";
                    long marks = Marks();
                    if (!win) chances--;
                    game.Submit();
                    game.Submit();
                    Check(ModelTests.Snapshot(game.Current) == puzzles[stage.id - 1], "Lock changed during an attempt");
                    Check(game.Attempts == chances && game.RemainingSeconds == 0 && !game.CanSubmit,
                        "Duplicate submission or wrong cost");
                    Check(!game.HasRuby, "Ruby ownership before advancing");
                    Check(Marks() == marks && Crosses() == crosses && game.Notes.SequenceEqual(notes), "Lost annotations");
                    if (win)
                    {
                        Check(game.Phase == GamePhase.Unlocked && game.Input == stage.answer && !game.Decoding, "Unlock");
                        game.Next();
                        game.Next();
                    }
                    else if (chances == 0)
                    {
                        Check(game.Phase == GamePhase.Failed && !game.Decoding && game.Input == "", "Failed lock");
                        action = "retry";
                        game.Retry();
                        CheckReset(stage.id, manual);
                        Check(ModelTests.Snapshot(game.Current) == puzzles[stage.id - 1], "Retry changed the lock");
                    }
                    else
                    {
                        Check(game.Phase == GamePhase.Playing && game.Decoding && game.Input == "" &&
                            game.Position == 0 && game.Feedback.Length > 0, "Incorrect answer handling");
                        game.BackToInvestigation();
                    }
                }
            }
            PlayHatch(manual);
            action = "escape and restart";
            game.FinishEscape();
            Check(game.Phase == GamePhase.Ending && game.HasRuby, "Missing ending");
            for (int i = 0; i < 4; i++)
                Check(ModelTests.Snapshot(game.Book.stages[i]) == puzzles[i], $"Lock {i + 1} changed before restart");
            puzzles[4] = ModelTests.Snapshot(game.Current);
            game.Restart();
            notes.Clear();
            crosses = 0;
            CheckReset(1, false, GamePhase.Intro);
            foreach (var stage in game.Book.stages)
            {
                var previous = puzzles[stage.id - 1];
                var current = ModelTests.Snapshot(stage);
                if (stage.id == 2) Check(current == previous, "Restart changed the storage location");
                else Check(current.answer != previous.answer && current.marks != previous.marks,
                    $"Restart reused lock {stage.id}");
            }
        }

        private void PlayHatch(bool manual)
        {
            action = "prepare hatch";
            crosses = 0;
            CheckReset(5, manual);
            var puzzle = ModelTests.Snapshot(game.Current);
            string expired = null;
            int misses = random.Next(13);
            for (int attempt = 0; attempt <= misses; ++attempt)
            {
                if (game.PreparingEscape)
                {
                    action = "wait for explicit start";
                    Check(!game.Elapse(random.Next(1, 121)) && game.RemainingSeconds == 50, "Clock running too early");
                    Check(game.StartDecode() && game.ClockRunning && game.RemainingSeconds == 50, "Clock failed to start");
                }

                bool win = attempt == misses;
                double seconds = game.RemainingSeconds;
                string decoded = ReadSelected();
                Check(decoded == puzzle.answer, "Hatch marks do not match the lock");
                if (!win && expired != null) EditCode(expired, false);
                else EditCode(decoded, !win);
                expired = null;
                Check(game.RemainingSeconds == seconds && game.ManualRead == manual && game.HasRuby &&
                    game.Notes.SequenceEqual(notes) && game.AvailableHints == 0 && game.Attempts == 0,
                    "Hatch progress changed while editing");
                long marks = Marks();
                // Quarter-second steps keep fractional boundaries exact. End every seed with an escape.
                double elapsed = random.Next(221) * 0.25;
                if (win) elapsed = Math.Min(elapsed, seconds - 0.25);
                action = $"hatch attempt {attempt + 1}, elapsed {elapsed}, expected win {win}";
                seconds = Math.Max(0, seconds - elapsed);
                Check(game.Elapse(elapsed) == (seconds == 0), "Clock expiry");
                Check(!game.StartDecode() && game.RemainingSeconds == seconds, "Repeated start changed clock");
                if (!win) seconds = Math.Max(0, seconds - 10);
                game.Submit();
                game.Submit();
                Check(ModelTests.Snapshot(game.Current) == puzzle, "Hatch changed before retry");
                Check(game.RemainingSeconds == seconds && !game.CanSubmit && game.HasRuby,
                    "Duplicate hatch submission or wrong cost");
                if (win)
                {
                    Check(game.Phase == GamePhase.Unlocked && game.Input == decoded && !game.ClockRunning &&
                        !game.Elapse(50) && game.RemainingSeconds == seconds, "Escape failed or clock still running");
                }
                else if (seconds == 0)
                {
                    Check(game.Phase == GamePhase.Failed && !game.Decoding && game.Input == "", "Hatch timeout");
                    action = "retry hatch";
                    game.Retry();
                    CheckReset(5, manual);
                    var next = ModelTests.Snapshot(game.Current);
                    Check(next.answer != puzzle.answer && next.marks != puzzle.marks, "Hatch retry reused the puzzle");
                    expired = puzzle.answer;
                    puzzle = next;
                }
                else
                {
                    Check(game.Phase == GamePhase.Playing && game.ClockRunning && game.Input == "" &&
                        game.Position == 0 && game.Feedback.Length > 0 && Marks() == marks, "Hatch miss handling");
                }
            }
        }

        private void Choose(Stage stage, int wrongRows)
        {
            action = "select and cross records";
            int card = random.Next(6);
            game.ToggleCross(card / 2, card % 2);
            crosses ^= 1 << card;
            foreach (int row in Shuffled(3))
            {
                int column = (stage.correctCards[row][1] - '1') ^ ((wrongRows >> row) & 1);
                if (game.Selected(row) == column) game.Toggle(row, column);
                game.Toggle(row, column);
                Check(game.Selected(row) == column && Marks() == 0 && game.Position == 0, "Card change");
            }
            Check(game.CanDecode, "Decode not available");
            game.StartDecode();
            Check(game.Decoding, "Could not start decoding");
        }

        private void EditCode(string answer, bool wrongDigit)
        {
            var code = answer.ToCharArray();
            if (wrongDigit)
            {
                int slot = random.Next(4);
                const string alphabet = "0123456789ABCDEF";
                int wrong = (alphabet.IndexOf(code[slot]) + random.Next(1, alphabet.Length)) % alphabet.Length;
                code[slot] = alphabet[wrong];
            }
            int detour = random.Next(4);
            foreach (int slot in Shuffled(4))
            {
                action = $"edit slot {slot + 1}";
                game.SelectDigit(slot);
                int row = random.Next(3);
                int col = random.Next(4);
                bool marked = game.IsMarked(row, slot, col);
                var card = game.IsTimed ? game.Current.cards[row] : game.Current.Card(row, game.Selected(row));
                game.ToggleMark(row, slot, col);
                Check(game.DecodeRecord(row) == card && game.IsMarked(row, slot, col) == (marked ^ card.HasDot(slot, col)),
                    "Marked an empty space or missed a printed numeral");
                game.Type(code[slot]);
                Check(game.Position == Math.Min(slot + 1, 3), "Cursor advance");
                if (slot != detour) continue;

                game.SelectDigit(slot);
                game.Backspace();
                int chances = game.Attempts;
                double seconds = game.RemainingSeconds;
                game.Submit();
                Check(game.Digit(slot) == "" && !game.CanSubmit && game.Decoding && game.Attempts == chances &&
                    game.RemainingSeconds == seconds,
                    "Incomplete submission");
                if (game.IsTimed)
                {
                    long marks = Marks();
                    game.BackToInvestigation();
                    game.Visit(random.Next(1, 5));
                    game.Toggle(row, 0);
                    game.ToggleCross(row, 1);
                    game.ReadManual();
                    Check(game.Decoding && !game.IsAway && !game.CanExplore && game.Selected(row) == -1 &&
                        Crosses() == 0 && Marks() == marks && game.Position == slot, "Hatch allowed investigation");
                }
                else VisitAndResume();
                game.Type(char.ToLowerInvariant(code[slot]));
            }
            Check(game.CanSubmit && game.Input == new string(code), "Edited code or slot order");
        }

        private void VisitAndResume()
        {
            // Input concatenates nonempty slots, so compare individual positions across the trip.
            var stage = game.Current;
            int cursor = game.Position;
            var slots = Enumerable.Range(0, 4).Select(game.Digit).ToArray();
            var cards = Enumerable.Range(0, 3).Select(game.Selected).ToArray();
            var before = (game.Attempts, game.Feedback, game.HasRuby, game.ManualRead, Marks(), Crosses());
            var rotations = (game.IsRotated(0), game.IsRotated(1));
            game.BackToInvestigation();
            if (stage.id > 1)
            {
                int stops = random.Next(1, 4);
                for (int i = 0; i < stops; i++)
                {
                    int destination = random.Next(1, stage.id);
                    action = $"visit {destination}";
                    game.Visit(destination);
                    game.Visit(stage.id);
                    Check(game.IsAway && game.Viewed.id == destination && !game.CanDecode && !game.CanSubmit, "Travel");
                    game.Toggle(0, 0);
                    game.ToggleCross(0, 0);
                    game.RotateAppraisal(0);
                    game.StartDecode();
                    game.Type('9');
                    Check(!game.Decoding, "Revisited lock accepted input");
                    Inspect();
                }
                game.ReturnToLock();
            }
            action = "resume decode";
            game.StartDecode();
            Check(game.Decoding && game.Viewed == stage && game.Current == stage, "Returned to wrong lock or screen");
            Check(game.Notes.SequenceEqual(notes), "Notebook changed on return");
            Check(slots.SequenceEqual(Enumerable.Range(0, 4).Select(game.Digit)), "Digit slots changed on return");
            Check(game.Position == cursor, "Cursor moved on return");
            Check(cards.SequenceEqual(Enumerable.Range(0, 3).Select(game.Selected)), "Selected records changed on return");
            Check(rotations == (game.IsRotated(0), game.IsRotated(1)), "Appraisal orientation changed on return");
            Check(before == (game.Attempts, game.Feedback, game.HasRuby, game.ManualRead, Marks(), Crosses()),
                "Progress or annotations changed on return");
        }

        private void Inspect()
        {
            bool searchable = !game.IsAway || game.Viewed.id <= 2;
            Check(game.CanExplore == searchable, "Wrong exploration state");
            foreach (string id in game.Viewed.inspect.Concat(game.Viewed.visible))
            {
                if (random.Next(2) == 0) continue;
                action = $"inspect {id} twice";
                game.Inspect(id);
                game.Inspect(id);
                if (searchable && game.Book.Source(id).kind == "inspect" && !notes.Contains(id)) notes.Add(id);
                Check(game.Notes.SequenceEqual(notes), "Notebook order or duplicate entry");
            }
        }

        private void CheckReset(int stage, bool manual, GamePhase phase = GamePhase.Playing)
        {
            ModelTests.CheckReset(game, stage, phase);
            Check(game.ManualRead == manual && game.Notes.SequenceEqual(notes) && Crosses() == crosses &&
                Marks() == 0, "Reset lost or retained annotations");
        }

        private int[] Shuffled(int count)
        {
            var order = Enumerable.Range(0, count).ToArray();
            for (int i = count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            return order;
        }

        private int Crosses()
        {
            int result = 0;
            for (int i = 0; i < 6; i++)
                if (game.IsCrossed(i / 2, i % 2)) result |= 1 << i;
            return result;
        }

        private long Marks()
        {
            long result = 0;
            for (int i = 0; i < 48; i++)
                if (game.IsMarked(i / 16, i / 4 % 4, i % 4)) result |= 1L << i;
            return result;
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
