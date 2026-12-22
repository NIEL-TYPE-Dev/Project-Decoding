using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PhantomThief
{
    [DisallowMultipleComponent]
    public sealed class MuseumGame : MonoBehaviour
    {
        [SerializeField] private TextAsset stageData;
        public GameSession Session { get; private set; }
        private MuseumUI ui;
        private PuzzleView puzzle;
        private TrainingView training;
        private StoryView intro, ending;
        private NewspaperView newspaper;
        private Keyboard keyboard;
        private InputActionMap navigation;
        private Chimes chimes;
        private CanvasGroup page;
        private Coroutine transition;
        private double clockSample;
#if MUSEUM_PLAYTEST || UNITY_EDITOR
        // Local playtest timings exclude penalty seconds. No record IDs or typed digits are logged.
        private double previousInput;
        private bool firstSubmission;
#endif

        private void Awake()
        {
            Application.targetFrameRate = 60;
            var book = StageBook.Parse(stageData.text);
#if MUSEUM_PLAYTEST || UNITY_EDITOR
            var args = System.Environment.GetCommandLineArgs();
            int seedIndex = System.Array.IndexOf(args, "-museumSeed") + 1;
            if (System.Array.IndexOf(args, "-museumTest") >= 0 && seedIndex > 0 &&
                seedIndex < args.Length && int.TryParse(args[seedIndex], out int seed))
                Session = new GameSession(book, seed);
            else
#endif
                Session = new GameSession(book);
            ui = new MuseumUI();
            chimes = new Chimes(gameObject.AddComponent<AudioSource>());

            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(transform, false);
            var screen = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            screen.transform.SetParent(transform, false);
            screen.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = screen.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var root = MuseumUI.Rect(screen.transform, "Museum", 0, 0, 1280, 720);
            root.anchorMin = root.anchorMax = new Vector2(.5f, .5f);
            root.anchoredPosition = Vector2.zero;
            page = root.gameObject.AddComponent<CanvasGroup>();
            intro = new StoryView(ui, root, false, StartTraining, StartMission);
            training = new TrainingView(ui, root, Session, StartMission, chimes);
            ending = new StoryView(ui, root, true);
            newspaper = new NewspaperView(ui, root, () => { Session.Restart(); ShowPage(); });
            puzzle = new PuzzleView(ui, root, Session, Select, StartDecode, Submit,
                Advance, () => { Session.Retry(); ShowPage(); },
                chimes.Turn, chimes.Key);
            navigation = new InputActionMap("Museum");
            navigation.AddAction("Previous", InputActionType.Button, "<Keyboard>/leftArrow").performed += _ => Move(-1);
            navigation.AddAction("Next", InputActionType.Button, "<Keyboard>/rightArrow").performed += _ => Move(1);
            navigation.AddAction("FocusObject", InputActionType.Button, "<Keyboard>/tab").performed += _ =>
                puzzle.CycleObject(keyboard != null && keyboard.shiftKey.isPressed);
            var inspect = navigation.AddAction("Inspect", InputActionType.Button, "<Keyboard>/enter");
            inspect.AddBinding("<Keyboard>/numpadEnter");
            inspect.performed += _ =>
            {
                if (Session.Phase == GamePhase.Intro) StartTraining();
                else if (Session.Phase == GamePhase.Training) training.Confirm();
                else puzzle.ActivateObject();
            };
            navigation.AddAction("Close", InputActionType.Button, "<Keyboard>/escape").performed += _ =>
            {
                if (puzzle.Reading) puzzle.CloseSheet();
            };
            ShowPage(false);
        }

        private void OnEnable()
        {
            navigation.Enable();
            InputSystem.onDeviceChange += DeviceChanged;
            BindKeyboard(Keyboard.current);
        }

        private void OnDisable()
        {
            navigation?.Disable();
            InputSystem.onDeviceChange -= DeviceChanged;
            BindKeyboard(null);
        }

        private void DeviceChanged(InputDevice device, InputDeviceChange change)
        {
            if (device is Keyboard) BindKeyboard(Keyboard.current);
        }

        private void BindKeyboard(Keyboard device)
        {
            if (keyboard != null) keyboard.onTextInput -= Key;
            keyboard = device;
            if (keyboard != null) keyboard.onTextInput += Key;
        }

        private void Move(int direction)
        {
            if (!Session.Decoding || puzzle.Reading) return;
            Session.SelectDigit(Session.Position + direction);
            puzzle.ShowInput();
        }

        private void Key(char character)
        {
            if (Session.Phase == GamePhase.Training)
            {
                training.Type(character);
                return;
            }
            if (!Session.Decoding || puzzle.Reading) return;
            if (character == '\b') Session.Backspace();
            else if (HexDigit.IsInput(character)) Session.Type(character);
            else return;
            puzzle.ShowInput();
            chimes.Key();
        }

        private void StartTraining()
        {
            if (Session.Phase != GamePhase.Intro) return;
            Session.StartTraining();
            ShowPage();
        }

        private void StartMission()
        {
            if (Session.Phase != GamePhase.Intro && Session.Phase != GamePhase.Training) return;
            Session.StartGame();
            clockSample = Time.unscaledTimeAsDouble;
            ShowPage();
        }

        private void Select(int row, int column)
        {
            Session.Toggle(row, column);
            puzzle.ShowSelection();
            chimes.Card(row, Session.Selected(row) != -1);
        }

        private void StartDecode()
        {
            UpdateClock();
            if (puzzle.Reading || !Session.StartDecode()) return;
#if MUSEUM_PLAYTEST || UNITY_EDITOR
            if (Session.ClockRunning)
            {
                previousInput = clockSample;
                firstSubmission = true;
            }
#endif
            puzzle.Refresh();
            chimes.Turn();
        }

        private void Submit()
        {
            UpdateClock();
            if (!Session.CanSubmit || puzzle.Reading) return;
            Session.Submit();
            // Only a nonfatal hatch miss leaves the clock running after submission.
            if (Session.ClockRunning) puzzle.ShowPenalty();
#if MUSEUM_PLAYTEST || UNITY_EDITOR
            if (Session.IsTimed)
            {
                string interval = firstSubmission ? "firstSubmit" : "resubmit";
                Debug.Log($"[EscapeTiming] {interval}={clockSample - previousInput:F3}s " +
                    $"remaining={Session.RemainingSeconds:F3}s result={Session.Phase}");
                previousInput = clockSample;
                firstSubmission = false;
            }
#endif
            puzzle.Refresh();
            if (Session.Phase == GamePhase.Unlocked)
            {
                chimes.Open();
                if (Session.Current.id == 5) StartCoroutine(Escape());
            }
            else if (Session.Current.id == 2) chimes.Patrol();
            else chimes.Wrong();
        }

        private void Advance()
        {
            if (Session.Phase != GamePhase.Unlocked || Session.IsTimed) return;
            Session.Next();
            ShowPage();
            if (Session.IsTimed) chimes.Alarm();
        }

        private void Update() => UpdateClock();

        private void UpdateClock()
        {
            double now = Time.unscaledTimeAsDouble;
            bool expired = Session.Elapse(now - clockSample);
            clockSample = now;
            if (expired)
            {
                puzzle.Refresh();
                chimes.Patrol();
            }
            else if (Session.ClockRunning) puzzle.ShowTime();
        }

        private IEnumerator Escape()
        {
            yield return new WaitForSecondsRealtime(2.4f);
            Session.FinishEscape();
            ShowPage();
            yield return new WaitForSecondsRealtime(4f);
            ending.Root.SetActive(false);
            newspaper.Publish(Session.Evaluation);
            chimes.Turn();
            transition = StartCoroutine(Reveal());
        }

        private void ShowPage(bool animate = true)
        {
            bool start = Session.Phase == GamePhase.Intro;
            bool practice = Session.Phase == GamePhase.Training;
            bool end = Session.Phase == GamePhase.Ending;
            intro.Root.SetActive(start);
            training.Root.SetActive(practice);
            if (practice) training.Begin();
            ending.Root.SetActive(end);
            newspaper.Root.SetActive(false);
            puzzle.Root.SetActive(!start && !practice && !end);
            if (puzzle.Root.activeSelf) puzzle.Refresh();
            if (Session.PreparingEscape) StartCoroutine(puzzle.RevealHatch());
            if (!animate) return;
            if (end) chimes.Escape();
            else chimes.Turn();
            if (transition != null) StopCoroutine(transition);
            transition = StartCoroutine(Reveal());
        }

        private IEnumerator Reveal()
        {
            for (float t = 0; t < .24f; t += Time.unscaledDeltaTime)
            {
                page.alpha = Mathf.SmoothStep(.35f, 1, t / .24f);
                yield return null;
            }
            page.alpha = 1;
            transition = null;
        }

        private void OnDestroy()
        {
            navigation?.Dispose();
            ui?.Dispose();
            chimes?.Dispose();
        }
    }
}
