#if MUSEUM_PLAYTEST || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-museumTest") >= 0)
                new GameObject("Museum playthrough").AddComponent<Playthrough>();
        }

        private IEnumerator Start()
        {
            Application.runInBackground = true;
            var steps = Run();
            Exception failure = null;
            while (true)
            {
                try { if (!steps.MoveNext()) break; }
                catch (Exception e) { failure = e; break; }
                yield return steps.Current;
            }

            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (failure == null)
                Debug.Log($"[MuseumTest] PASS {Screen.width}x{Screen.height} — {output ?? "Editor Play Mode"}");
            else
                Debug.LogError($"[MuseumTest] FAIL {failure}");
#if UNITY_EDITOR
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(failure == null ? 0 : 1);
#else
            Application.Quit(failure == null ? 0 : 1);
#endif
        }

        private IEnumerator Run()
        {
            if (!Application.isEditor || !Application.isBatchMode)
            {
                string[] args = Environment.GetCommandLineArgs();
                int index = Array.IndexOf(args, "-museumOutput") + 1;
                Check(index > 0 && index < args.Length && Path.IsPathRooted(args[index]), "Missing absolute -museumOutput");
                output = Directory.CreateDirectory(args[index]).FullName;
            }
            var settle = new WaitForSecondsRealtime(.5f);
            // The batch editor never presents a frame. Only players capture graphics.
            var frame = output == null ? null : new WaitForEndOfFrame();
            yield return settle;
            game = FindAnyObjectByType<MuseumGame>();
            Check(game && State.Phase == GamePhase.Intro, "Expected introduction");
            CheckNotes("gateNote", "route");
            yield return frame;
            Capture("00-intro");
            Click("Start");
            keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.EnableDevice(keyboard);

            for (int id = 1; id <= 5; id++)
            {
                yield return settle;
                CheckFresh(id);
                foreach (string card in new[] { "A1", "A2", "B1", "B2", "C1", "C2" })
                {
                    Target(card);
                    Target("Cross-" + card);
                }
                CheckInspections(id);

                if (id == 1)
                {
                    CheckNote("같은 곳");
                    yield return frame;
                    Capture("01-gate");
                    var cardPoint = Target("A1");
                    Click("Rules");
                    ClickBlocked(cardPoint);
                    Type("1");
                    Check(State.Selected(0) == -1 && State.Input == "", "Guide must block card and keyboard input");
                    yield return settle;
                    yield return frame;
                    Capture("01-rules");
                    Click("CloseRules");
                    yield return frame;
                    ClickObject("Inspect-shift");
                    Click("Inspect-shift");
                    CheckNote("2분");
                    ClickObject("Inspect-keyRule");
                    Click("Inspect-keyRule");
                    CheckNote("최종 승인");
                    CheckNotes("gateNote", "route", "shift", "keyRule");
                    yield return frame;
                    Click("Bookmark-1");
                    CheckNote("2분");
                    Click("A2");
                    Click("B1");
                    Click("C2");
                    yield return frame;
                    Capture("01-records");
                    Click("B1");
                    Click("Bookmark-2");
                    CheckNote("최종 승인");
                    Choose(1);
                    CheckMarks();
                    Check(State.Input == "" && State.Attempts == 3, "Cards must not fill or submit the code");
                    yield return frame;
                    Capture("01-example");

                    // Queue text through the actual Input System, then test synchronous key handling.
                    foreach (char key in "41\b752") InputSystem.QueueTextEvent(keyboard, key);
                    yield return settle;
                    Check(State.Input == "4752", $"Keyboard event input was '{State.Input}' (enabled={keyboard.enabled})");
                    CheckSubmit(true);
                    Type("\b");
                    CheckSubmit(false);
                    Type("2");
                    Click("C1");
                    CheckSubmit(false);
                    Click("C1");
                    CheckSubmit(true);
                    Click("Mark-0-0-1");
                    CheckScratch(1, true);
                    Click("Mark-0-0-1");
                    CheckScratch(1, false);
                    Click("Mark-0-0-1");
                    Click("C2");
                    CheckScratch(1, false);
                    Check(State.Input == "4752" && State.Attempts == 3, "Replacing a card affected code or attempts");
                    Click("Cross-B2");
                    Click("Mark-0-0-1");
                    Click("Submit");
                    CheckMiss(2);
                    Check(State.Selected(0) == 0 && State.Selected(1) == 0 && State.Selected(2) == 1 &&
                          State.IsCrossed(1, 1), "Wrong records changed selection or cross");
                    CheckScratch(1, true);
                    yield return frame;
                    Capture("01-wrong");
                    Click("C1");
                    CheckScratch(1, false);
                    Type("4753");
                    Click("Submit");
                    CheckMiss(1);
                    CheckSelection(1);
                }
                else
                {
                    if (id == 2)
                    {
                        Click("NotePrev");
                        CheckNote("최종 승인");
                        ClickObject("Inspect-desk");
                        Click("Inspect-desk");
                        CheckNote("복도 영상");
                        CheckNotes("gateNote", "route", "shift", "keyRule", "desk");
                        yield return frame;
                        Capture("02-desk");
                    }
                    else
                    {
                        CheckAllNotes();
                        CheckNote(id == 3 ? "단말기" : id == 4 ? "최종 승인" : "정비도");
                    }
                    Choose(id);
                    CheckMarks();
                    if (id == 4)
                    {
                        Click("NoteNext");
                        CheckNote("위조");
                        yield return frame;
                        Capture("04-ledger");
                        Click("NotePrev");
                        CheckNote("최종 승인");
                        yield return frame;
                        Capture("04-example");
                    }
                }

                if (id == 2 || id >= 4)
                {
                    var cardPoint = Target("A2");
                    if (id >= 4)
                    {
                        Click("Cross-A1");
                        Click("Mark-0-0-" + (id == 4 ? 0 : 1));
                    }
                    int mistakes = id == 2 ? 2 : 3;
                    for (int n = 1; n <= mistakes; n++)
                    {
                        Type("0000");
                        Vector2 submitPoint = Click("Submit");
                        if (n < 3)
                        {
                            CheckMiss(3 - n);
                            CheckSelection(id);
                            if (id >= 4) CheckScratch(id == 4 ? 0 : 1, true);
                            continue;
                        }

                        Check(State.Phase == GamePhase.Failed && State.HasRuby == (id == 5), "Failure and ruby");
                        yield return settle;
                        yield return frame;
                        Capture($"0{id}-failed");
                        ClickBlocked(cardPoint);
                        ClickBlocked(submitPoint);
                        Type("9999");
                        Check(State.Phase == GamePhase.Failed && State.Attempts == 0 && State.Input == "" &&
                              State.Selected(0) == 0, "Failure must block play");
                        Click("Retry");
                        yield return settle;
                        CheckFresh(id, true);
                        CheckAllNotes();
                        yield return frame;
                        Capture($"0{id}-retry");
                        Choose(id);
                        CheckSelection(id);
                        Click("Cross-A1");
                        Check(!State.IsCrossed(0, 0), "Cross was not erased");
                    }
                }
                if (id == 5)
                {
                    Type("917");
                    CheckSubmit(false);
                    Check(State.Input == "917", "Short code");
                    Type("\b\b\b");
                }
                CheckSelection(id);
                Type(Answers[id - 1]);
                CheckSubmit(true);
                Check(State.Input == Answers[id - 1], $"Typed value in stage {id}");
                yield return settle;
                yield return frame;
                Capture($"0{id}-playing");
                Vector2 submitted = Click("Submit");
                if (id == 5) ClickBlocked(submitted);
                yield return settle;
                Check(State.Phase == GamePhase.Unlocked && State.HasRuby == (id >= 4), $"Unlock in stage {id}");
                yield return frame;
                Capture($"0{id}-unlocked");
                if (id < 5) Click("Next");
            }

            float deadline = Time.realtimeSinceStartup + 8;
            while (State.Phase != GamePhase.Ending && Time.realtimeSinceStartup < deadline) yield return null;
            Check(State.Phase == GamePhase.Ending && State.HasRuby, "Automatic escape");
            yield return settle;
            yield return frame;
            Capture("06-ending");
            Click("Restart");
            yield return settle;
            Check(State.Phase == GamePhase.Intro && !State.HasRuby, "Restart");
            CheckNotes("gateNote", "route");

            // An expert can reach the case without ever clicking an inspection point.
            Click("Start");
            for (int id = 1; id <= 3; id++)
            {
                yield return settle;
                CheckFresh(id);
                if (id == 1) CheckNotes("gateNote", "route");
                if (id == 2) CheckNotes("gateNote", "route", "keyRule");
                if (id == 3) CheckNotes("gateNote", "route", "keyRule", "vaultPolicy", "caseLedger");
                Type(Answers[id - 1]);
                CheckSubmit(false);
                Choose(id);
                CheckSubmit(true);
                Click("Submit");
                yield return settle;
                Check(State.Phase == GamePhase.Unlocked, $"No-inspection path blocked in stage {id}");
                Click("Next");
            }
            yield return settle;
            CheckFresh(4);
            CheckNotes("gateNote", "route", "keyRule", "vaultPolicy", "caseLedger");
            CheckNote("최종 승인");
            Click("NoteNext");
            CheckNote("위조");
        }

        private static readonly string[] Answers = { "4752", "2067", "5475", "7503", "0917" };
        private static readonly string[] Records = { "111", "212", "221", "122", "121" };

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
            Check(State.Phase == GamePhase.Playing && State.Current.id == id && State.HasRuby == (id == 5) &&
                  State.Attempts == 3 && State.Input == "" && State.Feedback == "", $"Reset stage {id}");
            CheckSubmit(false);
            for (int row = 0; row < 3; row++)
            {
                Check(State.Selected(row) == -1, "Old selection");
                for (int col = 0; col < 2; col++)
                    Check(State.IsCrossed(row, col) == (retry && row == 0 && col == 0), "Unexpected cross after reset");
                for (int group = 0; group < 4; group++)
                for (int bit = 0; bit < 4; bit++)
                    Check(!State.IsMarked(row, group, bit), "Old scratch mark");
            }
        }

        private void CheckSubmit(bool expected)
        {
            Check(State.CanSubmit == expected && ButtonNamed("Submit").IsInteractable() == expected,
                $"Expected submit {expected} at stage {State.Current.id} with input '{State.Input}'");
        }

        private void CheckMiss(int remaining)
        {
            Check(State.Phase == GamePhase.Playing && State.Attempts == remaining && State.Input == "" &&
                  State.Feedback == $"잠금이 풀리지 않습니다. 남은 기회 {remaining}회", "Wrong submission handling");
            CheckSubmit(false);
        }

        private static void CheckNote(string phrase)
        {
            string text = GameObject.Find("NoteText")?.GetComponent<Text>()?.text;
            string Compact(string value) => value.Replace(" ", "").Replace("\n", "").Replace("\r", "");
            Check(text != null && Compact(text).Contains(Compact(phrase)), $"Expected notebook '{phrase}' in '{text}'");
        }

        private void CheckAllNotes() =>
            CheckNotes("gateNote", "route", "shift", "keyRule", "desk", "vaultPolicy", "caseLedger");

        private void CheckNotes(params string[] ids)
        {
            Check(State.Notes.Count == ids.Length && new HashSet<string>(State.Notes).SetEquals(ids),
                $"Unexpected notebook contents: {string.Join(", ", State.Notes)}");
        }

        private static void CheckInspections(int id)
        {
            var expected = new HashSet<string>();
            if (id == 1) { expected.Add("Inspect-shift"); expected.Add("Inspect-keyRule"); }
            if (id == 2) expected.Add("Inspect-desk");
            foreach (var button in FindObjectsByType<Button>(FindObjectsInactive.Exclude))
                if (button.name.StartsWith("Inspect-", StringComparison.Ordinal))
                    Check(expected.Remove(button.name), $"Unexpected {button.name} in stage {id}");
            Check(expected.Count == 0, $"Missing inspection in stage {id}");
        }

        private void CheckMarks()
        {
            CheckSelection(State.Current.id);
            int[] example = { 6, 3, 1 };
            for (int row = 0; row < 3; row++)
            for (int group = 0; group < 4; group++)
            for (int col = 0; col < 4; col++)
            {
                int mask = State.Current.id == 1 && group == 0
                    ? example[row] : State.Current.Card(row, State.Selected(row)).marks[group];
                string name = $"Mark-{row}-{group}-{col}";
                var dot = ButtonNamed(name).transform.Find("Dot")?.GetComponent<Graphic>();
                bool expected = (mask & (8 >> col)) != 0;
                Check(dot && dot.gameObject.activeInHierarchy && (dot.color.r > .6f) == expected, $"Incorrect dot at {name}");
            }
            foreach (var label in game.GetComponentsInChildren<Text>())
                Check(!label.text.Contains(State.Current.answer), "Displayed answer before typing");
        }

        private void CheckScratch(int column, bool expected)
        {
            var slash = ButtonNamed($"Mark-0-0-{column}").transform.Find("Slash");
            Check(State.IsMarked(0, 0, column) == expected && slash && slash.gameObject.activeInHierarchy == expected,
                "Scratch mark state or visibility");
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

        private static void ClickObject(string name)
        {
            Canvas.ForceUpdateCanvases();
            var button = ButtonNamed(name);
            var area = (RectTransform)button.transform.GetChild(0);
            var point = RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(area.rect.center));
            var hit = Hit(point, out var pointer);
            Check(hit == button, $"Cannot inspect illustration {name}");
            ExecuteEvents.Execute(hit.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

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
            if (output == null) return;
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
