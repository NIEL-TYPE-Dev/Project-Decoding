#if MUSEUM_PLAYTEST || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace PhantomThief
{
    // Standalone development player: -museumTest -museumOutput "<absolute directory>"
    public sealed class Playthrough : MonoBehaviour
    {
        private MuseumGame game;
        private Keyboard keyboard;
        private GameSession State => game.Session;
        private string output;
        private bool openedManual;
        private int round = 1, rounds = 1;
        private Exception failure;
        private readonly string[] firstAnswers = new string[5];
        private readonly HashSet<(int stage, int hint)> hints = new HashSet<(int, int)>();
        private int chances = 3, wrong;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-museumTest") < 0) return;
            var driver = new GameObject("Museum playthrough").AddComponent<Playthrough>();
            Application.logMessageReceived += driver.OnLog;
        }

        private void OnDestroy() => Application.logMessageReceived -= OnLog;

        // Unity can catch exceptions in event handlers before they reach the scenario enumerator.
        private void OnLog(string message, string trace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                failure ??= new InvalidOperationException($"{type}: {message}\n{trace}");
        }

        private IEnumerator Start()
        {
            Application.runInBackground = true;
#if UNITY_EDITOR
            // A headless editor has no focused Game view for keyboard state events.
            var focusMode = InputSystem.settings.editorInputBehaviorInPlayMode;
            var backgroundMode = InputSystem.settings.backgroundBehavior;
            if (Application.isBatchMode)
            {
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            }
#endif
            // Step each nested scenario ourselves so assertion failures reach the process exit code.
            var steps = new Stack<IEnumerator>();
            steps.Push(Run());
            while (steps.Count != 0 && failure == null)
            {
                object next;
                try
                {
                    if (!steps.Peek().MoveNext()) { steps.Pop(); continue; }
                    next = steps.Peek().Current;
                }
                catch (Exception e) { failure = e; break; }
                if (next is IEnumerator subtest && !(next is CustomYieldInstruction))
                    steps.Push(subtest);
                else
                    yield return next;
            }

            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
#if UNITY_EDITOR
            if (Application.isBatchMode)
            {
                InputSystem.settings.editorInputBehaviorInPlayMode = focusMode;
                InputSystem.settings.backgroundBehavior = backgroundMode;
            }
#endif
            Application.logMessageReceived -= OnLog;
            if (failure == null)
                Debug.Log($"[MuseumTest] PASS rounds={rounds} {Screen.width}x{Screen.height} — {output ?? "Editor Play Mode"}");
            else
                Debug.LogError($"[MuseumTest] FAIL round={round}/{rounds} stage={game?.Session?.Current?.id} {failure}");
#if UNITY_EDITOR
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(failure == null ? 0 : 1);
#else
            Application.Quit(failure == null ? 0 : 1);
#endif
        }

        private IEnumerator Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            int option = Array.IndexOf(args, "-museumRounds");
            if (option >= 0)
                Check(option + 1 < args.Length && int.TryParse(args[option + 1], out rounds) &&
                    rounds >= 1 && rounds <= 100, "Expected -museumRounds in 1..100");
            string directory = null;
            if (!Application.isEditor || !Application.isBatchMode)
            {
                int index = Array.IndexOf(args, "-museumOutput") + 1;
                Check(index > 0 && index < args.Length && Path.IsPathRooted(args[index]), "Missing absolute -museumOutput");
                directory = args[index];
            }
            yield return Settle();
            game = FindAnyObjectByType<MuseumGame>();
            keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.EnableDevice(keyboard);
            for (round = 1; round <= rounds; round++)
            {
                Debug.Log($"[MuseumTest] START round={round}/{rounds}");
                if (directory != null)
                    output = Directory.CreateDirectory(rounds == 1 ? directory : Path.Combine(directory, $"round-{round:D3}")).FullName;
                CheckInvitation();
                yield return Snapshot("00-intro");
                yield return InvestigationRun();
                yield return Restart();
                yield return EmptyJournalRun();
                yield return Restart();
                yield return SkipAfterMistakes();
                yield return FinishWithoutHelp(3, readEvidence: true);
                yield return Restart();
                yield return OpenTraining();
                yield return FinishTraining(withoutMarks: true);
                yield return FinishWithoutHelp(4);
                if (round < rounds) yield return Restart();
            }
        }

        private IEnumerator Restart()
        {
            var previous = Array.ConvertAll(State.Book.stages, stage => stage.answer);
            Click("Restart");
            yield return Settle();
            openedManual = false;
            chances = 3;
            wrong = 0;
            hints.Clear();
            CheckInvitation();
            foreach (var stage in State.Book.stages)
                Check(stage.id == 2 ? stage.answer == "2067" : stage.answer != previous[stage.id - 1],
                    $"Unexpected code on restart at stage {stage.id}");
        }

        private void CheckInvitation()
        {
            CheckEvaluation();
            Check(State.Evaluation.PlaySeconds == 0 && !Visible("Newspaper"), "Ending leaked into invitation");
            Check(Shows("v" + Application.version), "Missing game version on the invitation");
            Check(game && State.Phase == GamePhase.Intro && !State.HasRuby && !State.ManualRead && State.RemainingSeconds == 0 && !Visible("EscapeTimer") &&
                  Shows("해독 훈련") && Shows("바로 잠입") && !Visible("Training"), "Invitation choices");
            Target("Train");
            Target("Start");
            CheckNotes();
        }

        private IEnumerator InvestigationRun()
        {
            yield return TrainWithMarks();
            for (int id = 1; id <= 5; id++)
            {
                yield return Settle();
                CheckFresh(id);
                if (id == 1)
                    yield return Gate();
                else if (id == 5)
                    yield return TimedEscape();
                else
                {
                    yield return Snapshot($"0{id}-field");
                    if (id == 2)
                    {
                        yield return Patrol();
                        yield return Exhibition();
                    }
                    if (id == 3) yield return Vault();
                    if (id == 4) yield return Appraisals();
                    var cardPoint = Target("A2");
                    if (id == 4) Click("Cross-A1");
                    Choose(id);
                    yield return EnterDecode();
                    CheckMarks();
                    if (id == 2)
                    {
                        Check(Shows("보관 위치 확인"), "Missing location action");
                        string location = ReadCode();
                        Check(location == "2067", "The museum location must stay fixed");
                        Miss(2, Mistype(location));
                        yield return Snapshot("02-wrong");
                    }
                    if (id == 4) yield return FailAndRetry(cardPoint);
                }
                string code = ReadCode();
                if (id == 5)
                {
                    string partial = code.Substring(1);
                    Type(partial);
                    CheckSubmit(false);
                    Check(State.Input == partial && State.Position == 3, "Short code");
                    Type("\b\b\b");
                    Check(State.Input == "" && State.Position == 0, "Backspace from empty last slot");
                }
                else CheckSelection(id);
                Type(code.ToLowerInvariant());
                CheckMissCleared();
                CheckSubmit(true);
                Check(State.Input == code, $"Typed value in stage {id}");
                yield return Snapshot($"0{id}-playing");
                Vector2 submitted = Submit();
                if (id == 5) ClickBlocked(submitted);
                yield return Settle();
                Type("0");
                Check(State.Phase == GamePhase.Unlocked && State.HasRuby == (id == 5), $"Unlock in stage {id}");
                Check(State.Input == code && !Visible("EscapePenalty") && State.Feedback == "", "Input or penalty after unlock");
                // Keep the submitted solution, including the hatch actually opened after retries.
                firstAnswers[id - 1] = code;
                Check(Shows(State.Current.incident) && Shows(State.Current.afterUnlock) && !Visible("Hint"),
                    "Missing incident or unexpected hint after unlock");
                CheckNoTravel();
                yield return Snapshot($"0{id}-unlocked");
                if (id < 5)
                {
                    Click("Next");
                    if (id == 4)
                        Check(State.IsTimed && State.HasRuby && State.RemainingSeconds == 50 && Visible("EscapeTimer") &&
                              Shows("00:50") && Shows("경보 발생") && Shows($"{chances} / 3"), "Taking the ruby");
                }
            }

            yield return WaitForEnding(1);
        }

        private IEnumerator WaitForEnding(int gameNumber)
        {
            double finish = State.Evaluation.PlaySeconds;
            float deadline = Time.realtimeSinceStartup + 8;
            while (State.Phase != GamePhase.Ending && Time.realtimeSinceStartup < deadline) yield return null;
            Check(State.Phase == GamePhase.Ending && State.HasRuby, "Automatic escape");
            Check(Visible("MoonlitPlinth") && Shows("둥근 달빛만 남았다") && Shows("루비 획득 · 탈출 성공") &&
                  !Visible("Restart") && !Visible("Newspaper"), "Missing epilogue or premature newspaper");
            CheckNoTravel();
            yield return Settle();
            if (gameNumber == 1) yield return Snapshot("06-ending");
            deadline = Time.realtimeSinceStartup + 8;
            while (!Visible("Newspaper") && Time.realtimeSinceStartup < deadline) yield return null;
            yield return Settle();
            Check(State.Phase == GamePhase.Ending && !Visible("MoonlitPlinth") && Visible("Newspaper") &&
                  Shows("DAILY NEWS") && Shows("WANTED") && Shows("처음부터") &&
                  !Visible("EscapeTimer") && !Shows("플레이 시간") && !Shows("평가 시간"), "Newspaper layout");
            CheckNoTravel();
            CheckEvaluation();
            var result = State.Evaluation;
            Check(finish > 0 && result.PlaySeconds == finish, "Clock ran through the ending");
            double seconds = result.AdjustedSeconds;
            string expectedRank = seconds <= 480 ? "S" : seconds <= 540 ? "A" :
                                  seconds <= 600 ? "B" : seconds <= 660 ? "C" : "D";
            string Printed(string name) => Compact(GameObject.Find(name)?.GetComponent<Text>()?.text ?? "");
            Check(result.Rank == expectedRank && Printed("NewspaperRank") == Compact(expectedRank + " RANK") &&
                  Printed("NewspaperTitle") == Compact(result.Title) &&
                  Printed("NewspaperBounty") == "₩" + result.Bounty.ToString("N0", CultureInfo.InvariantCulture),
                $"Incorrect newspaper for {seconds:F2}s, expected {expectedRank}/{result.Title}/{result.Bounty}");
            Check(!Visible("GradeTable") && !Shows("등급표"), "The newspaper should show only the earned rank");
            foreach (var grade in EscapeEvaluation.Grades)
                if (grade.rank != result.Rank)
                    Check(!Shows(grade.title) && !Shows(grade.rank + " RANK") &&
                          !Shows("₩" + grade.bounty.ToString("N0", CultureInfo.InvariantCulture)),
                        "Unrelated newspaper grade " + grade.rank);
            Debug.Log($"[Newspaper] game={gameNumber} rank={result.Rank} misses={wrong} hints={hints.Count}");
            Target("Restart");
            yield return Snapshot($"{gameNumber + 5:D2}-newspaper");
        }

        private static WaitForSecondsRealtime Settle() => new WaitForSecondsRealtime(.35f);

        private IEnumerator Snapshot(string label)
        {
            // The batch editor never presents a frame.
            if (output == null) yield break;
            yield return new WaitForEndOfFrame();
            Capture(label);
            // Resume during Update so the next click can be rendered before checking its targets.
            yield return null;
        }

        private const string HexLegend = "10=A 11=B 12=C 13=D 14=E 15=F";

        private IEnumerator OpenTraining(bool byKeyboard = false)
        {
            if (byKeyboard) yield return PressKey(Key.Enter);
            else Click("Train");
            yield return Settle();
            Check(State.Evaluation.PlaySeconds == 0, "Practice should not count toward the rank");
            Check(State.Phase == GamePhase.Training && Visible("Training") && !Visible("Puzzle") &&
                  !Visible("Book") && !Visible("A1") && !Visible("Submit") && !Visible("Digit-0") &&
                  !Shows("공용 기회") && !Shows("1 / 5") && !Visible("StartMission"), "Practice only");
            CheckNoTravel();
            CheckPracticeInput("");
            Check(Shows(HexLegend) && Shows("금색 테두리의 8 두 개를 눌러 봐") &&
                  !Shows("8 + 4 + 2 = 14") && Shows("해독법은 수첩의 보안 매뉴얼에서"),
                "Missing first hint or premature solution");
            Target("SkipTraining");
            CheckPracticeGrid(firstPair: false);
        }

        private void CheckPracticeGrid(bool firstPair)
        {
            Check(State.Training.FirstPairDone == firstPair, "Unexpected first pair state");
            int[] rows = { 8 + 4 + 1, 8 + 2, 8 + 1 };
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < 4; col++)
            {
                int value = 8 >> col;
                string name = $"PracticeMark-{row}-{col}";
                bool printed = (rows[row] & value) != 0;
                Check(Visible(name) == printed, "Practice slot " + name);
                if (!printed) continue;
                Target(name);
                var button = ButtonNamed(name);
                Check(Array.Exists(button.GetComponentsInChildren<Text>(), t => t.text == value.ToString()),
                    "Practice number " + name);
                var outline = button.transform.Find("Highlight");
                bool highlighted = outline && outline.gameObject.activeInHierarchy;
                bool initialPair = row < 2 && value == 8;
                Check(highlighted == (!firstPair && initialPair), "Practice highlight " + name);
                CheckPracticeMark(row, col, firstPair && initialPair);
            }
        }

        private void CheckPracticeMark(int row, int col, bool expected)
        {
            var slash = ButtonNamed($"PracticeMark-{row}-{col}").transform.Find("Slash");
            Check(State.Training.IsMarked(row, col) == expected && slash &&
                  slash.gameObject.activeInHierarchy == expected, $"Practice scratch mark {row}, {col}");
        }

        private void CheckPracticeInput(string expected)
        {
            var label = GameObject.Find("PracticeInput")?.GetComponent<Text>();
            Check(State.Training.Input == expected && label && label.text == expected &&
                  ButtonNamed("PracticeSubmit").IsInteractable() == (expected != ""), "Practice input " + expected);
        }

        private IEnumerator TrainWithMarks()
        {
            yield return OpenTraining(byKeyboard: true);
            yield return Snapshot("00-training");
            yield return PressKey(Key.Enter);
            Check(State.Training.Mistakes == 0, "Empty practice submission counted");
            Click("PracticeMark-0-0");
            CheckPracticeMark(0, 0, true);
            CheckPracticeMark(1, 0, false);
            Click("PracticeMark-1-0");
            CheckPracticeGrid(firstPair: true);
            Check(Shows("아직 한 쌍이 더 남았네") && !Shows("8 + 4 + 2 = 14"), "Second pair hint");
            yield return Snapshot("00-pair");
            Click("PracticeMark-0-3");
            CheckPracticeMark(2, 3, false);
            Check(Shows("아직 한 쌍이 더 남았네"), "A single mark advanced the pair hint");
            Click("PracticeMark-0-3");
            CheckPracticeMark(0, 3, false);
            Click("PracticeMark-0-3");
            Click("PracticeMark-2-3");
            CheckPracticeMark(0, 3, true);
            CheckPracticeMark(2, 3, true);
            Check(Shows("합이 10 이상이면"), "Missing hex prompt after both pairs");
            Click("PracticeMark-1-0");
            Check(Shows("A와 B의 8을 한 쌍"), "Undoing the first pair left the sum prompt visible");
            Click("PracticeMark-1-0");
            Check(Shows("합이 10 이상이면"), "Restoring the pair did not restore the hex prompt");
            Type("5");
            CheckPracticeInput("5");
            Type("\b");
            CheckPracticeInput("");
            yield return FinishTraining(withoutMarks: false);
        }

        private IEnumerator FinishTraining(bool withoutMarks)
        {
            InputSystem.QueueTextEvent(keyboard, withoutMarks ? 'E' : 'e');
            yield return Settle();
            CheckPracticeInput("E");
            if (withoutMarks) yield return PressKey(Key.Enter);
            else Click("PracticeSubmit");
            yield return Settle();
            Type("0");
            Check(State.Phase == GamePhase.Training && State.Training.Solved && State.Training.Input == "E" &&
                  Shows("8 + 4 + 2 = 14") &&
                  Shows("됐어. 실전에선 이렇게 한 자리씩 네 번이면 돼") && Shows("잠입 시작"),
                "Practice success must wait for the player");
            yield return Snapshot(withoutMarks ? "09-direct-success" : "00-success");
            Check(State.Evaluation.PlaySeconds == 0, "Practice success started evaluation early");
            Click("StartMission");
        }

        private IEnumerator SkipAfterMistakes()
        {
            yield return OpenTraining();
            Click("PracticeMark-0-0");
            for (int i = 1; i <= 4; i++)
            {
                Type("0");
                CheckPracticeInput("0");
                Check(!Shows("같은 숫자를 하나만 지우진 않았나") && !Shows("A와 C에서 1을 한 쌍 지워 봐"),
                    "Stale practice feedback on entry " + i);
                Click("PracticeSubmit");
                yield return null;
                Check(State.Phase == GamePhase.Training && State.Training.Mistakes == i &&
                      !State.Training.Solved && !Visible("Retry"), "Practice retry " + i);
                CheckPracticeInput("");
                CheckPracticeMark(0, 0, true);
                CheckPracticeMark(1, 0, false);
                Check(Shows(i == 1 ? "같은 숫자를 하나만 지우진 않았나" : "A와 C에서 1을 한 쌍 지워 봐"),
                    "Missing practice feedback " + i);
                if (i <= 2) yield return Snapshot("08-error-" + i);
            }
            Click("PracticeMark-2-3");
            Click("PracticeMark-0-3");
            Click("PracticeMark-1-0");
            Check(Shows("합이 10 이상이면"), "Marking the ones before the eights left a stale hint");
            Type("9");
            Check(State.Evaluation.PlaySeconds == 0, "Practice mistakes started evaluation early");
            Click("SkipTraining");
            yield return Settle();
            CheckFresh(1);
            yield return Snapshot("08-skipped");
        }

        // One full investigation and one direct route, both without requesting a hint.
        private IEnumerator FinishWithoutHelp(int gameNumber, bool readEvidence = false)
        {
            bool neededNewAnswer = false;
            for (int id = 1; id <= 5; id++)
            {
                yield return null;
                CheckFresh(id);
                if (!readEvidence) CheckNotes();
                else if (State.CanExplore)
                {
                    yield return OpenExplore();
                    foreach (var item in State.Book.exploration.objects)
                    {
                        if (item.stage != id || !string.IsNullOrEmpty(item.parent)) continue;
                        if (item.id == "cart" || item.id == "folder")
                        {
                            yield return EnterGroup(item.id);
                            foreach (var child in State.Book.exploration.objects)
                                if (child.parent == item.id) yield return Inspect(child.id, "");
                            yield return LeaveGroup(item.id);
                        }
                        else yield return Inspect(item.id, "");
                    }
                    yield return CloseExplore();
                }
                Check(!Visible("Hints"), "Unrequested hint");
                if (id < 5) Choose(id);
                yield return null;
                Click("Decode");
                yield return null;
                CheckDecoding(0);
                yield return ReplayAndUnlock(gameNumber);
                if (State.Input != firstAnswers[id - 1]) neededNewAnswer = true;
                yield return null;
                Check(State.Phase == GamePhase.Unlocked && !State.ManualRead, "Unprompted route " + id);
                if (id < 5) Click("Next");
            }
            Check(neededNewAnswer, $"First game's answers opened all five locks in game {gameNumber}");
            yield return WaitForEnding(gameNumber);
        }

        private IEnumerator Gate()
        {
            Type("12");
            Check(State.Input == "" && !State.ManualRead, "Investigation must ignore digits");
            yield return Snapshot("01-gate");
            yield return ReadHints(1);
            yield return Journal("01-journal");
            yield return OpenExplore("01-booth");
            yield return CloseExplore();
            CheckNotes();
            yield return OpenExplore();
            yield return Inspect("shift", "00:02:00", "01-shift", byKeyboard: true);
            yield return Inspect("shift", "00:02:00");
            yield return CloseExplore(escape: true);
            CheckNotes("shift");
            Click("Cross-B2");
            Click("A1");
            Click("B1");
            CheckDecode(false);
            Click("C2");
            CheckDecode(true);
            Click("A1");
            CheckDecode(false);
            Click("A1");
            CheckDecode(true);
            yield return Snapshot("01-records");

            yield return EnterDecode();
            CheckMarks();
            yield return Snapshot("01-decode");

            // A slash is a manual note, even when another row has the same number.
            int first = MarkFirstNumber();
            for (int row = 1; row < 3; row++)
            for (int col = 0; col < 4; col++)
                if (Visible($"Mark-{row}-{col}")) CheckScratch(row, col, false);
            Click($"Mark-0-{first}");
            CheckScratch(0, first, false);
            Click($"Mark-0-{first}");
            foreach (char key in "0G1\b") InputSystem.QueueTextEvent(keyboard, key);
            yield return Settle();
            Check(State.Input == "0" && State.Digit(1) == "" && State.Position == 1, "Leading zero or empty-slot Backspace");
            int second = MarkFirstNumber();
            yield return Arrow(Key.LeftArrow, 0);
            CheckScratch(0, first, true);
            yield return Arrow(Key.RightArrow, 1);
            CheckScratch(0, second, true);
            Click("ClearMarks");
            CheckScratch(0, second, false);
            Check(State.IsMarked(0, 0, first) && State.Digit(0) == "0", "Clearing affected a different digit");
            Type("7aG");
            Check(State.Input == "07A" && State.Position == 3, "Lowercase or invalid hex key");
            Type("F");
            CheckSubmit(true);
            Type("\b");
            Check(State.Position == 3 && State.Digit(3) == "" && State.Input == "07A", "Backspace on occupied slot");
            CheckSubmit(false);
            // A correct code with an incorrect selection must still be rejected.
            string correct = State.Current.answer;
            Click("Digit-0");
            Type(correct);
            CheckSubmit(true);
            yield return ManualFromBook();
            Click("Back");
            yield return Settle();
            CheckDecode(true);
            Type("0\b");
            Check(State.Input == correct && State.Attempts == 3, "Field changed code or attempts");
            yield return ReadHints(2, "01-hint");
            yield return OpenExplore();
            yield return Inspect("shift", "00:02:00");
            yield return CloseExplore();
            Check(State.Selected(0) == 0 && State.Selected(1) == 0 && State.Selected(2) == 1 &&
                  State.IsCrossed(1, 1) && State.IsMarked(0, 0, first) && State.Input == correct &&
                  State.Position == 3 && State.Attempts == 3, "Exploration changed pending decode state");
            yield return EnterDecode(3);
            for (int digit = 3; digit >= 0; --digit)
            {
                Click("Digit-" + digit);
                yield return null;
                Check(State.Position == digit && State.Input == correct, "Slot click changed the code");
                CheckMarks();
            }
            CheckScratch(0, first, true);
            Submit(miss: true);
            CheckMiss(2);
            Check(State.Selected(0) == 0 && State.Selected(1) == 0 && State.Selected(2) == 1 &&
                  State.IsCrossed(1, 1), "Wrong records changed selection or cross");
            CheckScratch(0, first, true);
            yield return Snapshot("01-wrong");
            Click("Digit-1");
            Type("G");
            Click("Digit-0");
            Click($"Mark-0-{first}");
            CheckScratch(0, first, false);
            Click($"Mark-0-{first}");
            CheckMiss(2);
            Type("8");
            CheckMissCleared();
            Click("Back");
            yield return Settle();
            Click("C1");
            Check(State.Input == "8" && State.IsCrossed(1, 1), "Selection change erased input or cross");
            yield return EnterDecode();
            CheckMarks();
            CheckScratch(0, first, false);
            yield return Snapshot("01-example");
            Check(ReadCode() == correct, "Gate marks changed after the wrong selection");
            Type(Mistype(correct));
            Submit(miss: true);
            CheckMiss(1);
            string miss = State.Feedback;
            Click("Back");
            yield return Settle();
            Click("Cross-B2");
            Click("Cross-B2");
            Check(State.Feedback == miss, "Crossing a record cleared the miss");
            Click("C2");
            Check(State.Selected(2) == 1 && State.Feedback == "", "Changing a record kept the miss");
            Click("C1");
            CheckSelection(1);
            yield return EnterDecode();
            CheckMissCleared();
        }

        private IEnumerator ReadHints(int count, string capture = null)
        {
            var target = Target("A1");
            string input = State.Input;
            int attempts = State.Attempts, selected = State.Selected(0);
            Click("Hint");
            yield return null;
            Check(Visible("Hints") && Hit(target, out _)?.name != "A1", "Hint click leak");
            ClickBlocked(target);
            Type("5");
            for (int i = 0; i < count; ++i)
            {
                if (i > 0) Click("HintNext");
                hints.Add((State.Current.id, i));
                CheckEvaluation();
                for (int j = 0; j < State.Current.hints.Length; ++j)
                    Check(Shows(State.Current.hints[j].line) == (i == j), $"Wrong hint at {State.Current.id}/{i}");
                Check(ButtonNamed("HintNext").IsInteractable() == (i + 1 < count) &&
                      ButtonNamed("HintPrev").IsInteractable() == (i > 0), "Hint availability");
            }
            if (capture != null) yield return Snapshot(capture);
            if (count > 1)
            {
                Click("HintPrev");
                Check(Shows(State.Current.hints[count - 2].line), "Previous hint");
                yield return PressKey(Key.Escape);
            }
            else Click("CloseHint");
            Check(!Visible("Hints") && State.Input == input && State.Attempts == attempts &&
                  State.Selected(0) == selected, "Hint changed pending state");
            CheckEvaluation();
            Target("A1");
        }

        private IEnumerator EnterGroup(string id, string capture = null)
        {
            var notes = new List<string>(State.Notes).ToArray();
            Click("Inspect-" + id);
            yield return null;
            Check(Visible("ExploreView") && !Visible("Inspect-" + id), "Group did not open " + id);
            foreach (var item in State.Book.exploration.objects)
            {
                string button = "Inspect-" + item.id;
                Check(Visible(button) == (item.parent == id), "Incorrect child visibility " + button);
                if (item.parent == id) Target(button);
            }
            CheckNotes(notes);
            if (capture != null) yield return Snapshot(capture);
        }

        private IEnumerator LeaveGroup(string id)
        {
            Click("CloseExplore");
            yield return null;
            Target("Inspect-" + id);
        }

        private IEnumerator Patrol()
        {
            Check(chances == 1 && State.Evaluation.HintsRead == 2, "Gate costs lost at exhibition");
            Choose(2);
            yield return EnterDecode();
            Type(Mistype(ReadCode()));
            Submit(miss: true);
            yield return null;
            Check(State.Phase == GamePhase.Failed && Shows("잠입 실패"), "Missing patrol on third shared miss");
            yield return Snapshot("02-patrol");
            yield return RetryAtGate();
            yield return OpenExplore();
            yield return Inspect("shift", "00:02:00");
            yield return CloseExplore();
            yield return ReadHints(2); // Already read on the first visit.
            yield return UnlockUntil(2);
        }

        private IEnumerator RetryAtGate()
        {
            Check(chances == 0 && State.Phase == GamePhase.Failed && Visible("Retry"), "Expected exhausted chances");
            var answers = Array.ConvertAll(State.Book.stages, stage => stage.answer);
            double elapsed = State.Evaluation.PlaySeconds;
            Click("Retry");
            openedManual = false;
            chances = 3;
            yield return Settle();
            CheckFresh(1);
            Check(State.Evaluation.PlaySeconds > elapsed, "Gate retry reset or paused the clock");
            foreach (var stage in State.Book.stages)
                Check(stage.answer == answers[stage.id - 1], $"Gate retry rerolled stage {stage.id}");
        }

        // Replay cleared locks through the same visible controls after a three-miss failure.
        private IEnumerator UnlockUntil(int destination)
        {
            for (int id = State.Current.id; id < destination; ++id)
            {
                Choose(id);
                Click("Decode");
                yield return null;
                Type(ReadCode());
                Submit();
                yield return null;
                Check(State.Phase == GamePhase.Unlocked, $"Replay blocked at {id}");
                Click("Next");
                yield return null;
                CheckFresh(id + 1);
            }
        }

        private IEnumerator Exhibition()
        {
            CheckNotes("shift");
            yield return OpenExplore("02-exhibition");
            yield return Inspect("plaques", "④ 붉은 루비", "02-plaques");
            yield return Inspect("rail", "이송구", "02-rail");
            yield return EnterGroup("cart", "02-cart");
            yield return Inspect("loading", "안쪽", "02-loading");
            CheckNotes("shift", "plaques", "rail", "loading");
            yield return LeaveGroup("cart");
            yield return CloseExplore();
            yield return Journal("02-journal", "loading", "안쪽");
        }

        private IEnumerator Vault()
        {
            yield return OpenExplore("03-vault");
            yield return Inspect("seal", "삼각형", "03-seal");
            yield return Inspect("vaultPolicy", "인장 관리대장", "03-policy");
            yield return CloseExplore();
            CheckNotes("shift", "plaques", "rail", "loading", "vaultPolicy");
            yield return Visit(1);
            yield return OpenExplore();
            yield return Inspect("ledger", "내 것과 같은 모양", "03-ledger");
            yield return CloseExplore();
            Click("Return");
            yield return null;
            CheckFresh(3);
            CheckNotes("shift", "plaques", "rail", "loading", "vaultPolicy", "ledger");
        }

        private IEnumerator Appraisals()
        {
            yield return OpenExplore("04-case");
            yield return Inspect("ruby", "안쪽", "04-ruby");
            yield return EnterGroup("folder", "04-folder");
            yield return Inspect("report1", "R-17", "04-report1");
            CheckNotes("shift", "plaques", "rail", "loading", "vaultPolicy", "ledger");
            yield return LeaveGroup("folder");
            yield return CloseExplore();

            Click("Folder");
            yield return null;
            Click("Inspect-report2");
            yield return null;
            Click("Rotate");
            Check(!State.IsRotated(0) && State.IsRotated(1) && !State.CanDecode, "Independent rotation");
            yield return Snapshot("04-rotated");
            Click("CloseDetail");
            yield return null;
            yield return Inspect("index", "황혼", "04-index");
            Check(State.IsRotated(1) && State.Selected(2) == -1, "Index modified record or orientation");
            Click("Inspect-report2");
            yield return null;
            var diagrams = GameObject.Find("AppraisalDetail").GetComponentsInChildren<Transform>();
            var facet = Array.Find(diagrams, node => node.name == "Facet");
            Check(facet && facet.up.y < -.99f, "Reference face not rotated on reopening");
            Click("Rotate");
            Check(facet.up.y > .99f && !State.IsRotated(1), "Second rotation did not restore reference face");
            yield return Snapshot("04-report2");
            Click("CloseDetail");
            yield return null;
            yield return CloseExplore();
            CheckNotes("shift", "plaques", "rail", "loading", "vaultPolicy", "ledger", "index");
        }

        private IEnumerator RevisitBeforeTheft(string prefix, int markedColumn)
        {
            Type(prefix);
            CheckMissCleared();
            Check(State.Position == 2, "Partial input");
            Click("Back");
            yield return Settle();
            yield return Visit(2, "04-travel");
            yield return Snapshot("04-return-hall");
            yield return OpenExplore();
            yield return EnterGroup("cart");
            yield return Inspect("handling", "광학 센서", "04-handling");
            yield return LeaveGroup("cart");
            yield return CloseExplore();
            yield return Visit(1);
            yield return Snapshot("04-return-gate");
            yield return OpenExplore();
            yield return Inspect("keyRule", "제3조");
            yield return CloseExplore();
            CheckNotes("shift", "plaques", "rail", "loading", "vaultPolicy", "ledger", "index", "handling", "keyRule");
            Click("Return");
            yield return Settle();
            Check(!State.IsAway && State.Viewed.id == 4 && !State.HasRuby, "Return to case");
            yield return Journal("04-journal", "handling", "광학 센서");
            yield return ReadHints(2);
            Click("Folder");
            yield return null;
            Click("Inspect-report1");
            yield return null;
            Click("Rotate");
            Check(State.IsRotated(0) && !State.IsRotated(1), "Report 1 rotation");
            Click("CloseDetail");
            yield return null;
            yield return CloseExplore();
            CheckSelection(4);
            Check(State.IsCrossed(0, 0) && State.Input == prefix && State.Attempts == 1 && State.Feedback == "",
                "Visit lost cross, digits or attempts, or restored a stale miss");
            yield return EnterDecode(2);
            Check(State.IsMarked(0, 0, markedColumn), "Visit lost scratch mark");
            yield return Snapshot("04-resume");
        }

        private void CheckPreparation(bool retry)
        {
            Check(State.PreparingEscape && !State.ClockRunning && State.RemainingSeconds == 50 &&
                  Visible("HatchReady") && Visible("EscapeTimer") && !Visible("EscapePenalty") && Shows("00:50") &&
                  Shows("옥상 점검구 K-27") && Shows("제한 시간 50초") && Shows("10초 차감") &&
                  Shows("경보 발생") == !retry && State.Retried == retry, "Hatch preparation");
            CheckNoTravel();
            CheckDecode(true);
            Check(!Visible("Hint") && !Visible("Book") && !Visible("Records") && !Visible("Folder") &&
                  !Visible("Decoding") && Shows($"{chances} / 3") && !Shows(State.Current.answer), "Premature controls or digits");
            for (int row = 0; row < 3; row++)
            {
                var data = State.Current.cards[row];
                Check(State.Selected(row) == -1 && Visible("HatchSource-" + data.id) && Shows(data.info),
                    "Missing fixed source " + data.id);
                for (int digit = 0; digit < 4; digit++)
                for (int bit = 0; bit < 4; bit++)
                    Check(!State.IsMarked(row, digit, bit), "Escape retry retained a mark");
            }
            Target("Decode");
        }

        private void CheckEscapePenalty(bool retyping = false)
        {
            var penalty = GameObject.Find("EscapePenalty")?.GetComponent<Text>();
            Check(penalty && penalty.text == "-10초" && penalty.transform.parent.name == "EscapeTimer" &&
                  Shows("10초 차감") && Shows($"{chances} / 3") && !Shows("남은 시간 10초 차감"),
                "Missing timer penalty, duplicated deduction or missing permanent rule");
            if (retyping) CheckMissCleared();
            else Check(State.Feedback == "잠금이 풀리지 않습니다." && Shows(State.Feedback), "Timed miss feedback");
        }

        private IEnumerator TimedEscape()
        {
            var notes = new List<string>(State.Notes).ToArray();
            double prepared = State.Evaluation.PlaySeconds;
            Type("9999");
            yield return PressKey(Key.Escape);
            yield return Settle();
            CheckFresh(5);
            Check(State.Evaluation.PlaySeconds > prepared, "Hatch preparation did not count toward the rank");
            yield return Snapshot("05-ready");

            var start = ButtonNamed("Decode");
            Click("Decode");
            Check(State.ClockRunning && State.RemainingSeconds == 50 && State.Position == 0, "Clock not started");
            yield return Settle();
            CheckDecoding(0);
            CheckMarks();
            Check(State.RemainingSeconds < 50, "Clock did not advance");
            yield return Snapshot("05-decode");
            int first = MarkFirstNumber();
            string original = ReadCode();
            CheckScratch(0, first, true);
            string prefix = original.Substring(0, 2);
            Type(prefix);
            yield return PressKey(Key.Escape);
            double before = State.RemainingSeconds;
            start.onClick.Invoke();
            Check(State.RemainingSeconds == before && State.Input == prefix && State.Position == 2,
                "Repeated start or escape key reset the puzzle");
            State.Elapse(State.RemainingSeconds - .05);
            yield return Settle();
            CheckEvaluation();
            Check(State.Phase == GamePhase.Failed && State.HasRuby && Shows("00:00") &&
                  !Visible("Submit") && !Visible("Decode"), "Natural timeout with partial input");
            yield return Snapshot("05-timeout");
            double timeout = State.Evaluation.PlaySeconds;
            Click("Retry");
            yield return Settle();
            CheckFresh(5, true);
            Check(State.Evaluation.PlaySeconds > timeout, "Hatch retry reset or paused the clock");
            yield return Snapshot("05-retry");
            yield return EnterDecode();
            string retry = ReadCode();
            Check(retry != original, "Timeout retry reused the hatch code");
            first = MarkFirstNumber();
            State.Elapse(State.RemainingSeconds - 40);
            for (int i = 0; i < 2; i++)
            {
                double beforeMiss = State.RemainingSeconds;
                Type(original);
                Vector2 submit = Submit(miss: true);
                ClickBlocked(submit);
                Check(State.ClockRunning && State.Input == "" && State.Position == 0 &&
                      State.RemainingSeconds == beforeMiss - 10, "Penalty or duplicate click");
                CheckEscapePenalty();
                CheckScratch(0, first, true);
                Check(ReadCode() == retry, "An incorrect submission rerolled the hatch");
                if (i == 0)
                {
                    yield return Snapshot("05-penalty");
                    Type(retry.Substring(0, 1));
                    Check(State.Position == 1 && State.Input == retry.Substring(0, 1), "Escape re-entry");
                    CheckEscapePenalty(retyping: true);
                    yield return Snapshot("05-penalty-reentry");
                    Type("\b");
                    // The first timer must not hide a later penalty.
                    yield return new WaitForSecondsRealtime(.55f);
                }
            }
            double lastMiss = Time.unscaledTimeAsDouble;
            yield return new WaitForSecondsRealtime(.6f);
            if (Time.unscaledTimeAsDouble - lastMiss < .95) CheckEscapePenalty();
            yield return new WaitForSecondsRealtime(.6f);
            Check(!Visible("EscapePenalty") && Shows("10초 차감") &&
                  State.Feedback == "잠금이 풀리지 않습니다." && Shows(State.Feedback), "Only the timer penalty should expire");
            CheckNotes(notes);
            Type(original);
            Submit(miss: true);
            yield return null;
            Check(State.Phase == GamePhase.Failed && State.RemainingSeconds > 0 && !Visible("Submit") &&
                  !Visible("EscapePenalty"), "Final chance did not end the run while time remained");
            yield return Snapshot("05-exhausted");
            yield return RetryAtGate();
            yield return UnlockUntil(5);
            yield return EnterDecode();
            Check(ReadCode() == retry, "Gate retry changed the hatch");
            State.Elapse(State.RemainingSeconds - 10);
            Type(original);
            Submit(miss: true);
            yield return null;
            Check(State.Phase == GamePhase.Failed && State.HasRuby && State.RemainingSeconds == 0 &&
                  !Visible("EscapePenalty"), "Penalty at ten seconds or less");
            yield return Snapshot("05-failed");
            Click("Retry");
            yield return Settle();
            CheckFresh(5, true);
            yield return EnterDecode();
            Check(ReadCode() != retry && State.Attempts == 2, "Penalty retry must reroll and retain remaining chances");
            CheckDecoding(0);
        }

        private IEnumerator FailAndRetry(Vector2 cardPoint)
        {
            const int id = 4;
            string code = ReadCode();
            string wrong = Mistype(code);
            int first = MarkFirstNumber();
            Miss(1, wrong);
            CheckScratch(0, first, true);
            yield return RevisitBeforeTheft(code.Substring(0, 2), first);
            Check(ReadCode() == code, "Visiting another room changed the case");
            // Returning restores the cursor after the two entered digits. The scratch is on digit one.
            Click("Digit-0");
            CheckScratch(0, first, true);
            Click("Digit-2");
            Type(wrong.Substring(2));
            var submitPoint = Submit(miss: true);
            yield return Settle();
            Check(State.Phase == GamePhase.Failed && !State.HasRuby, "Failure and ruby");
            CheckNoTravel();
            yield return Snapshot($"0{id}-failed");
            ClickBlocked(cardPoint);
            ClickBlocked(submitPoint);
            Type("9999");
            Check(State.Phase == GamePhase.Failed && State.Attempts == 0 && State.Input == "", "Failure must block play");
            yield return RetryAtGate();
            yield return UnlockUntil(2);
            yield return OpenExplore();
            yield return EnterGroup("cart");
            yield return Inspect("handling", "광학 센서");
            yield return LeaveGroup("cart");
            yield return CloseExplore();
            yield return UnlockUntil(id);
            CheckNotes("handling");
            yield return Snapshot($"0{id}-retry");
            yield return OpenExplore();
            yield return Inspect("ruby", "안쪽");
            yield return EnterGroup("folder");
            yield return Inspect("index", "황혼");
            yield return LeaveGroup("folder");
            yield return CloseExplore();
            yield return ReadHints(3, $"0{id}-hint");
            Choose(id);
            CheckSelection(id);
            Check(!State.IsCrossed(0, 0), "Cross was not erased");
            yield return EnterDecode();
            Check(ReadCode() == code, "Retry changed the case");
        }

        // Enter the same first game's answers in each later game. Use the normal input queue
        // and the real Submit button, even if a generated answer happens to match the old one.
        private IEnumerator TypeFirstAnswer(int gameNumber)
        {
            int id = State.Current.id;
            if (id < 5) CheckSelection(id);
            string first = firstAnswers[id - 1];
            Check(State.Input == "" && State.Position == 0 && first?.Length == 4, "Not ready to replay a solution");
            foreach (char key in first) InputSystem.QueueTextEvent(keyboard, key);
            yield return null;
            Check(State.Input == first, $"Replay input mismatch in game {gameNumber}, stage {id}");
            CheckSubmit(true);
        }

        private IEnumerator ReplayFirstAnswer(int gameNumber, string code)
        {
            int id = State.Current.id;
            string first = firstAnswers[id - 1];
            yield return TypeFirstAnswer(gameNumber);
            double seconds = State.RemainingSeconds;
            Submit(miss: code != first);
            string context = $"[AnswerReplay] round={round}/{rounds} game={gameNumber}/4 stage={id}";
            if (id == 2)
            {
                Check(code == first && State.Phase == GamePhase.Unlocked,
                    $"{context} fixed storage address rejected");
                Debug.Log($"{context} accepted=fixed cost=0");
                yield break;
            }

            // Nonconsecutive games may share a solution. Only the current marks decide whether it opens.
            if (code == first)
            {
                Check(State.Phase == GamePhase.Unlocked &&
                      State.RemainingSeconds == seconds, $"{context} rejected a matching solution");
                Debug.Log($"{context} accepted=match cost=0");
                yield break;
            }

            if (chances == 0)
            {
                Check(State.Phase == GamePhase.Failed && !State.CanSubmit && !Visible("Newspaper") &&
                      State.RemainingSeconds == (id == 5 ? seconds - 10 : 0), $"{context} failed to exhaust chances");
                // The result panel needs a rendered frame before its Retry button can receive a pointer.
                yield return null;
                yield return RetryAtGate();
                yield return UnlockUntil(id);
                if (id < 5) Choose(id);
                yield return EnterDecode();
            }
            else if (id == 5)
            {
                Check(State.ClockRunning && State.RemainingSeconds == seconds - 10 && State.Input == "" &&
                      State.Position == 0, $"{context} wrong escape penalty");
                CheckEscapePenalty();
                CheckSubmit(false);
            }
            else
            {
                CheckMiss(chances);
                CheckSelection(id);
            }
            Check(ReadCode() == code, $"{context} changed the lock after a miss");
            Debug.Log($"{context} rejected=1 cost=" + (id == 5 ? "1attempt+10s" : "1attempt"));
        }

        private IEnumerator ReplayAndUnlock(int gameNumber)
        {
            string code = ReadCode();
            yield return ReplayFirstAnswer(gameNumber, code);
            if (State.Phase == GamePhase.Unlocked) yield break;
            Type(code);
            CheckMissCleared();
            CheckSubmit(true);
            Submit();
            Check(State.Phase == GamePhase.Unlocked && !Visible("EscapePenalty"),
                "Current solution failed or kept a penalty after replay");
        }

        private IEnumerator EmptyJournalRun()
        {
            // Skip at the invitation and decode before opening the manual.
            Click("Start");
            yield return Settle();
            CheckFresh(1);
            Choose(1);
            yield return EnterDecode();
            Click("Back");
            yield return Settle();
            yield return ManualFromBook();
            Click("Cross-A1");
            yield return EnterDecode();
            string gate = ReadCode();
            Check(gate != firstAnswers[0], "Consecutive games reused the gate code");
            yield return ReplayFirstAnswer(2, gate);
            for (int left = 1; left >= 0; --left)
            {
                yield return TypeFirstAnswer(2);
                Submit(miss: true);
                if (left > 0) CheckMiss(left);
            }
            yield return Settle();
            Check(State.Current.id == 1 && State.Phase == GamePhase.Failed && State.Attempts == 0 &&
                  !State.HasRuby && Shows("잠금 해제 실패") && Visible("Retry") &&
                  !Visible("Next") && !Visible("Restart") && !Visible("MoonlitPlinth"),
                "Repeating only the first game's answer must exhaust all gate attempts without reaching the ending");
            Debug.Log($"[AnswerReplayOnly] PASS round={round}/{rounds} game=2/4 stage=1 submissions=3 rejected=3 ending=false");
            yield return RetryAtGate();

            for (int id = 1; id <= 5; id++)
            {
                CheckNotes();
                if (id == 3) yield return Observe("seal");
                if (id == 4)
                {
                    Check(Shows("보석에도 지문이") && !Shows("공통 색인표") && !Shows("케이스 주의사항"),
                        "Case dialogue assumes a missed source");
                    yield return Snapshot("07-case");
                    yield return Journal("07-empty");
                }
                if (id < 5) Choose(id);
                yield return EnterDecode();
                if (id == 1)
                {
                    Check(ReadCode() == gate, "Gate retry changed the code");
                    Type(gate);
                    CheckSubmit(true);
                    Submit();
                }
                else yield return ReplayAndUnlock(2);
                yield return Settle();
                Check(State.Phase == GamePhase.Unlocked, $"Empty journal path blocked in stage {id}");
                if (id == 5) break;
                Click("Next");
                yield return Settle();
                CheckFresh(id + 1);
            }
            yield return WaitForEnding(2);
            CheckNotes();
        }

        private IEnumerator PressKey(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        private IEnumerator Arrow(Key key, int expected)
        {
            yield return PressKey(key);
            Check(State.Position == expected, $"{key} expected digit {expected}, got {State.Position}, enabled {keyboard.enabled}");
        }

        private IEnumerator EnterDecode(int position = 0)
        {
            CheckDecode(true);
            Click("Decode");
            yield return Settle();
            CheckDecoding(position);
        }

        private IEnumerator Visit(int destination, string capture = null)
        {
            int active = State.Current.id;
            int attempts = State.Attempts;
            bool ruby = State.HasRuby;
            Click("Travel");
            yield return Settle();
            for (int n = 1; n <= 5; ++n)
                Check(Visible("Visit-" + n) == (n < active), $"Invalid travel option {n}");
            if (capture != null) yield return Snapshot(capture);
            Click("Visit-" + destination);
            yield return Settle();
            Check(State.IsAway && State.Viewed.id == destination && State.Current.id == active &&
                  State.Attempts == attempts && State.HasRuby == ruby && !State.Decoding &&
                  !State.CanDecode && !State.CanSubmit, $"Visit from {active} to {destination}");
            Check(!Visible("Decode") && !Visible("A1") && !Visible("Submit") && !Visible("Digit-0") && !Visible("Hint"),
                "Revisited lock still has puzzle controls");
            Check(!Shows(State.Viewed.afterUnlock), "Replayed an incident during a visit");
            Target("Return");
            Target("Book");
            CheckInspections(destination);
        }

        private IEnumerator OpenExplore(string capture = null)
        {
            string fieldControl = State.IsAway ? "Return" : "A1";
            var blocked = Target(fieldControl);
            var notes = new List<string>(State.Notes).ToArray();
            string input = State.Input;
            int attempts = State.Attempts;
            Click("Explore");
            yield return null;
            Target("CloseExplore");
            Check(Visible("ExploreView") && Hit(blocked, out _)?.name != fieldControl, "Explore field click leak");
            Type("6");
            var scene = State.Viewed;
            var art = GameObject.Find("ExploreArt").GetComponent<RectTransform>();
            Vector2 Point(float x, float y) => RectTransformUtility.WorldToScreenPoint(null,
                art.TransformPoint(new Vector3(art.rect.xMin + x, art.rect.yMax - y)));

            var expected = new HashSet<string>();
            foreach (var item in State.Book.exploration.objects)
                if (item.stage == scene.id && string.IsNullOrEmpty(item.parent)) expected.Add(item.id);
            foreach (var item in State.Book.exploration.objects)
            {
                string name = "Inspect-" + item.id;
                Check(Visible(name) == expected.Contains(item.id), $"Unexpected target state for {item.id}");
                if (!expected.Remove(item.id)) continue;
                var r = item.rect;
                var center = Point(r[0] + r[2] * .5f, r[1] + r[3] * .5f);
                Check(Hit(center, out _)?.name == name, $"Misaligned region for {item.id} at {center}");
            }
            Check(expected.Count == 0, $"Missing exploration objects in stage {scene.id}");
            // Margins, blank art and the rectangular corners outside each polygon must be inert.
            ClickBlocked(Point(-6, 70));
            ClickBlocked(Point(205, 25));
            if (scene.id == 3) ClickBlocked(Point(245, 91));
            Check(Visible("ExploreView") && !Visible("CloseDetail") && State.Input == input &&
                  State.Attempts == attempts, "Background interaction changed the investigation");
            CheckNotes(notes);
            if (capture != null) yield return Snapshot(capture);
        }

        private IEnumerator CloseExplore(bool escape = false)
        {
            if (escape) yield return PressKey(Key.Escape);
            else Click("CloseExplore");
            yield return null;
            CheckInspections(State.Viewed.id);
        }

        private IEnumerator Observe(string id, string view = null, string detail = null)
        {
            var notes = new List<string>(State.Notes).ToArray();
            yield return OpenExplore(view);
            yield return Inspect(id, State.Book.Source(id).text, detail);
            yield return CloseExplore();
            CheckNotes(notes);
        }

        private IEnumerator Inspect(string id, string phrase, string capture = null, bool byKeyboard = false)
        {
            var source = State.Book.Source(id);
            var notes = new List<string>(State.Notes);
            if (source.kind == "inspect" && !notes.Contains(id)) notes.Add(id);
            string input = State.Input;
            int attempts = State.Attempts;
            string name = "Inspect-" + id;
            var blocked = Target(name);
            if (byKeyboard)
            {
                // Start with no hover even if the physical mouse rests on a target.
                foreach (var region in GameObject.Find("ExploreArt").GetComponentsInChildren<Button>())
                    ExecuteEvents.Execute(region.gameObject, new PointerEventData(EventSystem.current),
                        ExecuteEvents.pointerExitHandler);
                yield return PressKey(Key.Tab);
                yield return PressKey(Key.Enter);
            }
            else Click(name);
            yield return null;
            Target("CloseDetail");
            Check(!Visible("ExploreView") && Hit(blocked, out _)?.name != name, "Detail click leak");
            Check(Shows(source.label), "Missing detail title " + id);
            CheckNote(source.text);
            CheckNote(phrase);
            Type("5");
            CheckNotes(notes.ToArray());
            if (capture != null) yield return Snapshot(capture);
            if (byKeyboard) yield return PressKey(Key.Escape);
            else Click("CloseDetail");
            yield return null;
            Check(Visible("ExploreView") && !Visible("CloseDetail") &&
                  State.Input == input && State.Attempts == attempts, "Detail did not return to exploration");
            Target(name);
            CheckNotes(notes.ToArray());
        }

        private IEnumerator Journal(string capture, string id = null, string phrase = null)
        {
            Click("Book");
            yield return Settle();
            Check(new HashSet<string>(State.Book.briefing).SetEquals(new[] { "gateNote", "manual", "caseRule", "locationRule", "hatchRule" }), "Briefing entries");
            foreach (string brief in State.Book.briefing) Target("Note-" + brief);
            foreach (string idToRead in new[] { "locationRule", "caseRule", "hatchRule" })
            {
                Click("Note-" + idToRead);
                CheckNote(State.Book.Source(idToRead).text);
            }
            Click("Journal");
            yield return Settle();
            var notes = new List<string>(State.Notes);
            if (notes.Count == 0) CheckNote("아직 기록한 내용이 없다.");
            Check(Visible("NoteNext") == (notes.Count > 5), "Page controls revealed unread notes");
            for (int start = 0; start < Math.Max(1, notes.Count); start += 5)
            {
                if (start > 0)
                {
                    Click("NoteNext");
                    // Newly activated rows receive their raycast depth in the next canvas pass.
                    yield return null;
                    Check(!ButtonNamed("NoteNext").IsInteractable(), "Journal page overflow");
                }
                foreach (var source in State.Book.sources)
                {
                    int index = notes.IndexOf(source.id);
                    bool onPage = index >= start && index < start + 5;
                    Check(Visible("Note-" + source.id) == onPage, "Journal entry " + source.id);
                    if (source.kind == "inspect" && index < 0)
                        Check(!Shows(source.label), "Journal revealed hidden source " + source.id);
                    if (!onPage) continue;
                    Click("Note-" + source.id);
                    CheckNote(source.text);
                    Check(Shows(Notebook.Origin(source)),
                        "Journal origin " + source.id);
                }
            }
            if (id != null)
            {
                Click("Note-" + id);
                yield return null;
                CheckNote(phrase);
            }
            yield return Snapshot(capture);
            if (notes.Count > 5)
            {
                Click("NotePrev");
                yield return null;
                CheckNote(State.Book.Source(notes[0]).text);
                Target("Note-" + notes[0]);
                Check(!ButtonNamed("NotePrev").IsInteractable(), "Journal page underflow");
            }
            Click("CloseBook");
            yield return null;
        }

        private IEnumerator ManualFromBook()
        {
            string before = State.Input;
            bool decode = State.Decoding;
            int position = State.Position;
            Vector2 blocked = Target(decode ? "Submit" : "A1");
            Click("Book");
            yield return Settle();
            Type("1");
            Check(State.Input == before && Hit(blocked, out _)?.name != (decode ? "Submit" : "A1"), "Book input leak");
            yield return Snapshot(decode ? "01-briefing" : "07-briefing");
            Click("Note-manual");
            yield return Settle();
            Check(State.ManualRead && Shows("8 + 4 + 2 = 14") && Shows("14를 E로 입력") && Shows(HexLegend), "Manual source");
            openedManual = true;
            if (decode) yield return Snapshot("01-manual");
            Type("28");
            Check(Hit(blocked, out _)?.name != (decode ? "Submit" : "A1"), "Click passed through manual");
            if (decode) yield return Arrow(Key.LeftArrow, position);
            Click("CloseManual");
            yield return Settle();
            Target("Note-manual");
            Click("CloseBook");
            yield return null;
            Check(State.Decoding == decode && State.Input == before && State.Position == position &&
                  State.Attempts == 3, "A modal changed the pending lock");
            if (decode) CheckSubmit(true);
        }

        private static readonly string[] Records = { "111", "212", "221", "122" };

        private static void Choose(int id)
        {
            for (int row = 0; row < 3; row++)
                Click($"{(char)('A' + row)}{Records[id - 1][row]}");
        }

        private void CheckSelection(int id)
        {
            for (int row = 0; row < 3; row++)
                Check(State.Selected(row) == Records[id - 1][row] - '1', $"Selection {id}, row {row}");
        }

        private void CheckFresh(int id, bool retry = false)
        {
            CheckEvaluation();
            Check(State.Phase == GamePhase.Playing && State.Current.id == id && State.HasRuby == (id == 5) &&
                  Shows("공용 기회") && Shows($"{chances} / 3") && State.Input == "" && State.Feedback == "", $"Reset stage {id}");
            Check(!State.IsAway && State.Viewed.id == id && State.Position == 0, "Fresh lock location or digit");
            Check(State.ManualRead == openedManual && !Visible("Manual") && !Visible("Training"),
                "Unexpected manual or training");
            if (id == 5)
            {
                CheckPreparation(retry);
                return;
            }
            if (id == 1)
            {
                CheckNotes();
                Check(!State.ManualRead && State.Training.Input == "" && State.Training.Mistakes == 0 &&
                      !State.Training.Solved && !State.Training.FirstPairDone, "Practice state leaked into gate");
                for (int row = 0; row < 3; row++)
                for (int col = 0; col < 4; col++)
                    Check(!State.Training.IsMarked(row, col), "Practice marks leaked into gate");
            }
            CheckDecode(false);
            Check(Shows(State.Current.line) && !Visible("Hints"), "Investigation dialogue");
            Target("Hint");
            Check(Visible("Travel") == (id > 1), "Travel availability");
            CheckInspections(id);
            foreach (var card in State.Current.cards)
            {
                Target(card.id);
                Target("Cross-" + card.id);
                var labels = ButtonNamed(card.id).GetComponentsInChildren<Text>();
                Check(Array.Exists(labels, label => Compact(label.text) == Compact(card.info)),
                    $"Unexpected stage {id} record for {card.id}, expected {card.info}");
            }
            for (int row = 0; row < 3; row++)
            {
                string title = GameObject.Find("RecordLabel-" + row)?.GetComponent<Text>()?.text;
                Check(title != null && Compact(title) == Compact(State.Current.recordLabels[row]),
                    $"Unexpected record heading in stage {id}, row {row}: {title}");
                Check(State.Selected(row) == -1, "Old selection");
                for (int col = 0; col < 2; col++)
                    Check(!State.IsCrossed(row, col), "Unexpected cross after reset");
                for (int group = 0; group < 4; group++)
                for (int bit = 0; bit < 4; bit++)
                    Check(!State.IsMarked(row, group, bit), "Old scratch mark");
            }
        }

        private static bool Visible(string name) => GameObject.Find(name) != null;

        private static string Compact(string value) => value.Replace(" ", "").Replace("\n", "").Replace("\r", "");

        private bool Shows(string phrase)
        {
            foreach (var label in game.GetComponentsInChildren<Text>())
                if (Compact(label.text).Contains(Compact(phrase))) return true;
            return false;
        }

        private void CheckDecode(bool ready)
        {
            Check(!State.Decoding && State.CanDecode == ready && ButtonNamed("Decode").IsInteractable() == ready,
                $"Decode button ready should be {ready}");
            Check(!Visible("Digit-0") && !Visible("Submit") && !Visible("ClearMarks") && !Visible("Back"),
                "Decode controls in field");
            foreach (var button in game.GetComponentsInChildren<Button>())
                Check(!button.name.StartsWith("Mark-", StringComparison.Ordinal), "Printed mark visible in field");
        }

        private static void CheckNoTravel() =>
            Check(!Visible("Travel") && !Visible("Return") && !Visible("Explore"),
                "Field controls outside investigation");

        private void CheckDecoding(int position)
        {
            Check(State.Decoding && State.Position == position && State.ManualRead == openedManual && Shows(HexLegend) &&
                  Shows($"{chances} / 3") &&
                  !Visible("Manual") && !Visible("Training") &&
                  !Visible("Decode") && !Visible("Hint") && !Visible("A1") && !Shows("연습") && !Shows("XOR"),
                $"Expected decode at {position}, got {State.Position}");
            CheckNoTravel();
            for (int i = 0; i < 4; i++) Target("Digit-" + i);
            if (State.IsTimed)
            {
                Check(State.ClockRunning && !Visible("HatchReady") && !Visible("Back") && !Visible("Book") &&
                      Visible("EscapeTimer") && Shows("암호 제출") && !Shows("기록과 암호 제출") &&
                      Shows("야간 보안 보고서") && Shows("전자 잠금 기록") && Shows("현장 인증 표식"),
                      "Hatch decode controls or source labels");
            }
            else
            {
                Target("Back");
                Target("Book");
            }
            CheckSubmit(State.Input.Length == 4);
        }

        private static string Mistype(string code) => code.Substring(0, 3) + (code[3] == '0' ? '1' : '0');

        private void CheckEvaluation()
        {
            var result = State.Evaluation;
            Check(State.Attempts == chances && result.WrongSubmissions == wrong && result.HintsRead == hints.Count &&
                  Math.Abs(result.AdjustedSeconds - (result.PlaySeconds + 20 * (wrong + hints.Count))) < .0001,
                $"Expected attempts={chances} misses={wrong} hints={hints.Count}, " +
                $"got {State.Attempts}/{result.WrongSubmissions}/{result.HintsRead}");
        }

        private Vector2 Submit(bool miss = false)
        {
            Vector2 point = Click("Submit");
            if (miss)
            {
                chances--;
                wrong++;
            }
            CheckEvaluation();
            return point;
        }

        private void Miss(int remaining, string digits)
        {
            Type(digits);
            Submit(miss: true);
            CheckMiss(remaining);
            CheckSelection(State.Current.id);
        }

        private void CheckSubmit(bool expected)
        {
            Check(State.CanSubmit == expected && ButtonNamed("Submit").IsInteractable() == expected,
                $"Expected submit {expected} at stage {State.Current.id} with input '{State.Input}'");
            for (int i = 0; i < 4; i++)
            {
                string shown = ButtonNamed("Digit-" + i).GetComponentInChildren<Text>().text;
                Check(shown == (State.Digit(i) == "" ? "–" : State.Digit(i)), $"Displayed digit {i + 1} is '{shown}'");
            }
        }

        private void CheckMiss(int remaining)
        {
            Check(State.Phase == GamePhase.Playing && State.Decoding && State.Position == 0 &&
                  State.Attempts == remaining && State.Input == "" &&
                  State.Feedback.Contains($"남은 기회 {remaining}회"), "Wrong submission handling");
            Check(Shows(State.Feedback) && Shows($"{remaining} / 3"), "Missing feedback or remaining chances");
            CheckSubmit(false);
        }

        private void CheckMissCleared()
        {
            Check(State.Feedback == "" && !Shows("잠금이 풀리지 않습니다.") && !Shows("다른 전시품이 보관되어 있어"),
                $"Stale miss in stage {State.Current.id}");
        }

        private static void CheckNote(string phrase)
        {
            string text = GameObject.Find("NoteText")?.GetComponent<Text>()?.text;
            Check(text != null && Compact(text).Contains(Compact(phrase)), $"Expected notebook '{phrase}' in '{text}'");
        }

        private void CheckNotes(params string[] ids)
        {
            Check(State.Notes.Count == ids.Length && new HashSet<string>(State.Notes).SetEquals(ids),
                $"Unexpected notebook contents: {string.Join(", ", State.Notes)}");
        }

        private void CheckInspections(int id)
        {
            bool canExplore = !State.IsAway || id == 1 || id == 2;
            Check(State.CanExplore == canExplore && Visible("Explore") == canExplore,
                $"Explore availability for stage {id}, revisiting {State.IsAway}");
            Check(!Visible("ExploreView") && !Visible("CloseDetail"), "Unclosed exploration modal");
            if (canExplore) Target("Explore");
            foreach (var button in game.GetComponentsInChildren<Button>())
                Check(!button.name.StartsWith("Inspect-", StringComparison.Ordinal), "Object exposed in field " + button.name);
        }

        // Solve the four positions from the visible labels, independently of the stored solution.
        private string ReadCode()
        {
            int previous = State.Position;
            var code = new char[4];
            for (int digit = 0; digit < code.Length; digit++)
            {
                if (State.Position != digit) Click("Digit-" + digit);
                Check(State.Position == digit, $"Could not inspect digit {digit}");
                code[digit] = CheckMarks();
            }
            if (State.Position != previous) Click("Digit-" + previous);
            string result = new string(code);
            Check(result == State.Current.answer, $"Displayed marks disagree with stage {State.Current.id}");
            return result;
        }

        private char CheckMarks()
        {
            int sum = 0;
            for (int col = 0; col < 4; col++)
            {
                int number = 8 >> col;
                int count = 0;
                for (int row = 0; row < 3; row++)
                {
                    string name = $"Mark-{row}-{col}";
                    bool printed = Visible(name);
                    Check(printed == State.DecodeRecord(row).HasDot(State.Position, col), $"Wrong printed slot at {name}");
                    if (!printed) continue;
                    var label = ButtonNamed(name).transform.Find("Value")?.GetComponent<Text>();
                    Check(label && label.text == number.ToString(), $"Incorrect number at {name}");
                    count++;
                }
                if (count % 2 != 0) sum += number;
            }
            Check(!Shows(State.Current.answer), "Displayed answer before typing");
            return "0123456789ABCDEF"[sum];
        }

        private int MarkFirstNumber()
        {
            for (int col = 0; col < 4; col++)
            {
                if (!Visible($"Mark-0-{col}")) continue;
                Click($"Mark-0-{col}");
                CheckScratch(0, col, true);
                return col;
            }
            throw new InvalidOperationException($"Empty first record at position {State.Position}");
        }

        private void CheckScratch(int row, int column, bool expected)
        {
            var slash = ButtonNamed($"Mark-{row}-{column}").transform.Find("Slash");
            Check(State.IsMarked(row, State.Position, column) == expected && slash &&
                  slash.gameObject.activeInHierarchy == expected, $"Scratch mark {row}, {State.Position}, {column}");
        }

        private void Type(string keys)
        {
            foreach (char key in keys) keyboard.OnTextInput(key);
        }

        private static Button ButtonNamed(string name)
        {
            var button = GameObject.Find(name)?.GetComponent<Button>();
            Check(button, $"No active button named {name}");
            return button;
        }

        private static Vector2 Target(string name, bool press = false)
        {
            Canvas.ForceUpdateCanvases();
            Button button = ButtonNamed(name);
            var rect = (RectTransform)button.transform;
            var canvas = button.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            var hit = Hit(point, out var pointer);
            Check(hit == button && button.IsInteractable(),
                $"Cannot reach {name} at {point}, hit {hit}, depth {button.targetGraphic.depth}, blocked {!button.IsInteractable()}");
            if (press) ExecuteEvents.Execute(hit.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            return point;
        }

        private static Vector2 Click(string name) => Target(name, true);

        private static void ClickBlocked(Vector2 point)
        {
            var hit = Hit(point, out var pointer);
            if (hit && hit.name != "Retry")
                ExecuteEvents.Execute(hit.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static Button Hit(Vector2 point, out PointerEventData pointer)
        {
            pointer = new PointerEventData(EventSystem.current) { position = point };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            return hits.Count == 0 ? null : hits[0].gameObject.GetComponentInParent<Button>();
        }

        private void Capture(string label)
        {
            // A hidden Windows player may skip presenting the swap chain. Draw the
            // same canvas into an offscreen surface for a deterministic capture.
            var camera = Camera.main;
            var canvas = game.GetComponentInChildren<Canvas>();
            var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
            var previous = RenderTexture.active;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                canvas.worldCamera = camera;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
                bool hasContent = false;
                for (int y = 1; y < 24 && !hasContent; y++)
                for (int x = 1; x < 40 && !hasContent; x++)
                    hasContent = image.GetPixel(x * image.width / 40, y * image.height / 24).grayscale > .28f;
                Check(hasContent, "Blank frame in " + label);
                File.WriteAllBytes(Path.Combine(output, label + ".png"), image.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.worldCamera = null;
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Destroy(image);
            }
        }

        private static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }
    }
}
#endif
