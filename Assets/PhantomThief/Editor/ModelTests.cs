using System;
using UnityEditor;
using UnityEngine;

namespace PhantomThief
{
    public static class ModelTests
    {
        [MenuItem("Phantom Thief/Run Model Tests")]
        public static void Run()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/PhantomThief/Data/Stages.json");
            Require(asset != null, "Missing stage data");
            Stage[] stages = StageBook.Parse(asset.text);
            CheckRecords(stages);
            CheckProgression(new GameSession(stages));
            Debug.Log("Phantom Thief model passed: 40 combinations, 5 locks, retries, ending and restart.");
        }

        private static void CheckRecords(Stage[] stages)
        {
            // v0.7 reference values, in A1/B1/C1, A1/B1/C2, ... A2/B2/C2 order.
            string[,] expected =
            {
                { "4752", "0007", "1206", "5665", "7294", "3817", "2648", "6351" },
                { "5263", "7946", "0626", "2551", "0918", "2067", "5483", "7918" },
                { "1921", "2249", "4477", "7733", "0927", "3287", "5475", "6699" },
                { "4291", "7545", "4341", "7503", "4454", "7388", "4432", "7402" },
                { "4543", "3630", "0917", "7172", "1924", "6165", "5550", "2623" }
            };
            Require(stages.Length == 5 && stages[2].Card(1, 1) == "0729", "Stage or card format");
            foreach (Stage stage in stages)
            {
                int matches = 0;
                for (int i = 0; i < 8; i++)
                {
                    var game = new GameSession(new[] { stage });
                    game.StartGame();
                    game.Toggle(2, i % 2);
                    game.Toggle(0, i / 4);
                    game.Toggle(1, i / 2 % 2);
                    Require(game.Result == expected[stage.id - 1, i], $"Stage {stage.id}, combination {i}");
                    Require(!game.CanSubmit && game.Attempts == 3, "Auto-fill or attempt loss");
                    if (game.Result[3] == stage.hint[0])
                    {
                        matches++;
                        Require(game.Result == stage.answer, $"Stage {stage.id} clue mismatch");
                    }
                }
                Require(matches == 1, $"Stage {stage.id} needs a unique clue");
            }
        }

        private static void CheckProgression(GameSession game)
        {
            game.Type('1');
            game.Toggle(1, 0);
            CheckReset(game, 1, GamePhase.Intro);
            game.StartGame();
            game.Toggle(0, 0);
            game.Toggle(1, 0);
            game.Toggle(2, 1);
            Require(game.Result == "0007", "Leading zeroes in restored value");
            Type(game, "0x0021");
            game.Toggle(2, 0);
            Require(game.Result == "4752" && game.Input == "0002", "Independent four-digit input");
            game.Toggle(2, 0);
            Require(game.Result == "" && game.Selected(2) == -1, "Deselect");
            game.Toggle(2, 0);
            Require(game.Result == "4752" && game.Attempts == 3, "Reselect");
            game.Submit();
            game.Submit();
            Require(game.Attempts == 2 && game.Result == "4752" && game.Input == "" &&
                game.Feedback == "암호가 일치하지 않습니다. 남은 기회 2회", "Wrong answer or duplicate submit");
            Submit(game, "4752");
            game.Backspace();
            game.Toggle(0, 0);
            game.FinishEscape();
            Require(game.Phase == GamePhase.Unlocked && game.Selected(0) == 0 &&
                game.Input == "4752" && !game.HasRuby, "Unlocked lock accepts input or skips ahead");
            game.Next();
            game.Next();
            CheckReset(game, 2);

            Submit(game, "0000");
            Submit(game, "0000");
            Submit(game, "2067");
            Require(game.Phase == GamePhase.Unlocked && game.Attempts == 1, "Correct last try without cards");
            game.Next();
            CheckReset(game, 3);
            Submit(game, "5475");
            Require(!game.HasRuby, "Ruby acquired before opening case");
            game.Next();
            CheckRetry(game, 4);
            Submit(game, "7503");
            Require(game.HasRuby && game.Phase == GamePhase.Unlocked, "Ruby acquisition");
            game.Next();
            CheckRetry(game, 5);

            Submit(game, "917");
            Require(game.Input == "917" && !game.CanSubmit && game.Attempts == 3, "Three-digit submission");
            for (int i = 0; i < 4; i++)
                game.Backspace();
            Type(game, "0917");
            Require(game.CanSubmit && game.Input == "0917", "Leading zero in input");
            game.Submit();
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
        }

        private static void CheckRetry(GameSession game, int id)
        {
            CheckReset(game, id);
            Stage original = game.Current;
            game.Toggle(1, 1);
            for (int i = 0; i < 3; i++)
                Submit(game, "0000");
            game.Toggle(1, 0);
            Submit(game, original.answer);
            game.StartGame();
            game.Next();
            game.FinishEscape();
            game.Restart();
            Require(game.Phase == GamePhase.Failed && game.Attempts == 0 && game.Feedback == "잠금 해제 실패" &&
                game.Selected(1) == 1 && game.Input == "" && game.HasRuby == (id == 5), $"Stage {id} failure");
            game.Retry();
            Require(game.Current == original, $"Stage {id} records changed");
            CheckReset(game, id);
        }

        private static void CheckReset(GameSession game, int id, GamePhase phase = GamePhase.Playing)
        {
            Require(game.Phase == phase && game.Current.id == id && game.Attempts == 3 &&
                game.Input == "" && game.Result == "" && game.Feedback == "" && !game.CanSubmit &&
                game.Selected(0) == -1 && game.Selected(1) == -1 && game.Selected(2) == -1 &&
                game.HasRuby == (id == 5), $"Expected clean {phase} at stage {id}");
        }

        private static void Submit(GameSession game, string input)
        {
            Type(game, input);
            game.Submit();
        }

        private static void Type(GameSession game, string input)
        {
            foreach (char digit in input)
                game.Type(digit);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
