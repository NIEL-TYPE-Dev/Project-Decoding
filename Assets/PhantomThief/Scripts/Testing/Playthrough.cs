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
                Debug.Log($"[MuseumTest] PASS {Screen.width}x{Screen.height} — inspect captures in {output}");
            else
                Debug.LogError($"[MuseumTest] FAIL {failure}");
#if !UNITY_EDITOR
            Application.Quit(failure == null ? 0 : 1);
#endif
        }

        private IEnumerator Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-museumOutput") + 1;
            Check(index > 0 && index < args.Length && Path.IsPathRooted(args[index]), "Missing absolute -museumOutput");
            output = Directory.CreateDirectory(args[index]).FullName;
            var settle = new WaitForSecondsRealtime(0.6f);
            var frame = new WaitForEndOfFrame();
            yield return settle;
            game = FindAnyObjectByType<MuseumGame>();
            Check(game && State.Phase == GamePhase.Intro, "Expected introduction");
            yield return frame;
            Capture("00-intro");
            Click("Start");

            string[] answers = { "4752", "2067", "5475", "7503", "0917" };
            for (int id = 1; id <= 5; id++)
            {
                yield return settle;
                CheckFresh(id);
                foreach (string card in new[] { "A1", "A2", "B1", "B2", "C1", "C2" })
                    Target(card);
                Check(!ButtonNamed("Submit").IsInteractable(), $"Premature submit in stage {id}");

                if (id == 1)
                {
                    Click("A1"); Click("B1"); Click("C2");
                    Check(State.Result == "0007" && State.Input == "", "Mock selection");
                    yield return settle;
                    yield return frame;
                    Capture("01-example");
                    Click("C1");
                    Check(State.Result == "4752" && State.Attempts == 3, "Replacement");
                    Click("C1");
                    Check(State.Result == "", "Deselection");
                    // Exercise Unity's input pipeline as well as the synchronous checks below.
                    keyboard = InputSystem.AddDevice<Keyboard>();
                    InputSystem.EnableDevice(keyboard);
                    foreach (char key in "01\b002") InputSystem.QueueTextEvent(keyboard, key);
                    yield return settle;
                    Check(State.Input == "0002", $"Keyboard event input was '{State.Input}' (enabled={keyboard.enabled})");
                    Click("C2"); Click("C1");
                    Check(State.Input == "0002" && State.Result == "4752" && State.Attempts == 3, "Independent fields");
                    Click("Submit");
                    yield return settle;
                    Check(State.Attempts == 2 && State.Result == "4752" && State.Input == "", "Wrong matching suffix");
                    yield return frame;
                    Capture("01-wrong");
                }
                if (id == 2 || id >= 4)
                {
                    if (id >= 4) Click("A1");
                    Vector2 cardPoint = Target("A2");
                    int mistakes = id == 2 ? 2 : 3;
                    for (int n = 1; n <= mistakes; n++)
                    {
                        Type("0000");
                        Vector2 submitPoint = Click("Submit");
                        yield return settle;
                        Check(State.Attempts == 3 - n && State.Input == "", $"Attempt {n} in stage {id}");
                        if (n < 3) continue;
                        Check(State.Phase == GamePhase.Failed && State.HasRuby == (id == 5), "Failure and ruby");
                        yield return frame;
                        Capture($"0{id}-failed");
                        ClickBlocked(cardPoint);
                        ClickBlocked(submitPoint);
                        Type("9999");
                        Check(State.Phase == GamePhase.Failed && State.Attempts == 0 && State.Input == "" &&
                              State.Selected(0) == 0, "Failure must block play");
                        Click("Retry");
                        yield return settle;
                        CheckFresh(id);
                    }
                }

                if (id == 3) { Click("A2"); Click("B2"); Click("C1"); }
                if (id == 4) { Click("A1"); Click("B2"); Click("C2"); }
                if (id == 5)
                {
                    Click("A1"); Click("B2"); Click("C1");
                    Type("917");
                    Check(!ButtonNamed("Submit").IsInteractable() && State.Input == "917", "Short code");
                    Type("\b\b\b");
                }
                string answer = answers[id - 1];
                Check(State.Result == (id == 2 ? "" : answer), $"Restored value in stage {id}");
                Type(answer);
                Check(State.Input == answer, $"Typed value in stage {id}");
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
            Click("Start");
            yield return settle;
            CheckFresh(1);
        }

        private void CheckFresh(int id)
        {
            Check(State.Phase == GamePhase.Playing && State.Current.id == id && State.HasRuby == (id == 5) &&
                  State.Attempts == 3 && State.Result == "" && State.Input == "" && State.Feedback == "" &&
                  State.Selected(0) == -1 && State.Selected(1) == -1 && State.Selected(2) == -1, $"Reset stage {id}");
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
            Check(hit == button && button.IsInteractable(), $"Cannot reach {name} at {point}, hit {hit}");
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
                Check(image.GetPixel(50, 50) != image.GetPixel(image.width / 2, image.height / 2),
                    "Blank frame in " + label);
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
