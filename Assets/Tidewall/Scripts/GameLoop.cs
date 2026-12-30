using System.Linq;
using Tidewall.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Tidewall.Game
{
    /// <summary>Runs the title demo, the round and the results, and turns keys, mouse and touch into rules input.</summary>
    public sealed class GameLoop : MonoBehaviour
    {
        private const float HowToSeconds = 15, ResultsIdle = 60, PauseIdle = 60, MaxFrame = 0.1f;

        private const string ViewKey = "tidewall.shoulder";

        private enum State { Title, HowTo, Count, Play, Ending, Results, Report }

        public RoundView view;
        public CameraRig rig;
        public Sfx sfx;
        public UIDocument document;
        public Texture2D[] visorSplats;

        private Leaderboard scores;
        private Hud hud;
        private Round round;
        private Bot bot;
        private State state;
        private VisualElement waitBar;
        private Vector2 aim;
        private double carry;
        private float left, clock, cut, pauseIdle;
        private int counted;
        private bool paused, savedView;
        private string initials = "";
        private BrokenRecords broken;
        private Challenge challenge;

        private void Start()
        {
            scores = new Leaderboard();
            hud = new Hud(document.rootVisualElement, visorSplats);
            view.Init(hud, sfx);
            savedView = PlayerPrefs.GetInt(ViewKey, 1) == 1;
            challenge = Challenge.From(ShareLink.Address());
            ShowTitle();
        }

        private static Round NewRound() => new Round(new SeededRandom((uint)System.Guid.NewGuid().GetHashCode()));

        private void ShowTitle()
        {
            state = State.Title;
            paused = false;
            NewDemo();
            hud.ShowRound(false);
            hud.Title(scores, challenge, () => { sfx.Quiet = false; sfx.Play(Sound.Click); ShowHowTo(); }, () => Screen.fullScreen = !Screen.fullScreen);
            rig.ShakeScale = 0.4f;
            rig.Third = true;
            sfx.Quiet = false;
            sfx.Music(0);
            sfx.Quiet = true;
            UnityEngine.Cursor.visible = true;
        }

        private void NewDemo()
        {
            round = NewRound();
            bot = new Bot();
            carry = 0;
            view.ResetView();
        }

        private void ShowHowTo()
        {
            state = State.HowTo;
            left = HowToSeconds;
            PrepareRound();
            hud.ShowRound(false);
            waitBar = hud.HowTo(StartCount);
        }

        private void PrepareRound()
        {
            round = NewRound();
            carry = 0;
            paused = false;
            aim = Vector2.zero;
            view.ResetView();
            hud.ResetRound();
            hud.SetChallenge(challenge);
            rig.ShakeScale = 1;
            rig.Third = savedView;
            sfx.Quiet = false;
        }

        private void StartCount()
        {
            hud.CloseScreen();
            hud.ShowRound(true);
            state = State.Count;
            left = (float)Config.Timing.Countdown;
            counted = 0;
            sfx.Music(1);
            UnityEngine.Cursor.visible = false;
        }

        private void Restart()
        {
            PrepareRound();
            StartCount();
        }

        private void Pause()
        {
            if (paused || state != State.Play && state != State.Count) return;
            paused = true;
            pauseIdle = 0;
            round.Player.SetPeek(false);
            AudioListener.pause = true;
            UnityEngine.Cursor.visible = true;
            hud.Pause(Resume, () => { AudioListener.pause = false; Restart(); }, () => { AudioListener.pause = false; ShowTitle(); });
        }

        private void Resume()
        {
            paused = false;
            AudioListener.pause = false;
            UnityEngine.Cursor.visible = false;
            hud.CloseScreen();
        }

        private void ShowResults(int rank, bool ask, bool champion = false)
        {
            state = State.Results;
            left = ResultsIdle;
            hud.ResetRound();
            UnityEngine.Cursor.visible = true;
            hud.ShowRound(false);
            sfx.Music(0);
            hud.Results(round, scores, rank, champion, broken, challenge, initials, ask ? name =>
            {
                initials = Leaderboard.Clean(name);
                sfx.Play(Sound.Gold);
                var newRank = scores.Add(initials, round.Scoring.Score);
                ShowResults(newRank, false, newRank == 0);
            } : (System.Action<string>)null, Restart, ShowTitle);
        }

        private void ShowReport()
        {
            state = State.Report;
            left = ResultsIdle;
            hud.Report(scores.Report, ShowTitle);
        }

        private void OnApplicationFocus(bool focused) { if (!focused && hud != null) Pause(); }

        private void Update()
        {
            Tidewall.Game.Pace.Busy = state == State.Play || state == State.Count || state == State.Ending;
            var dt = Mathf.Min(Time.deltaTime, MaxFrame) * (paused ? 1 : view.Pace);
            Keys();
            if (paused)
            {
                if (Keyboard.current?.anyKey.isPressed == true || Pointer.current?.delta.ReadValue().sqrMagnitude > 0) pauseIdle = 0;
                else if ((pauseIdle += dt) >= PauseIdle) { AudioListener.pause = false; ShowTitle(); }
                return;
            }
            switch (state)
            {
                case State.Title: Demo(dt); break;
                case State.HowTo:
                    left -= dt;
                    waitBar.style.width = Length.Percent(Mathf.Clamp01(left / HowToSeconds) * 100);
                    if (left <= 0) StartCount();
                    break;
                case State.Count:
                    Point();
                    var n = Mathf.CeilToInt(left);
                    if (n != counted) { counted = n; hud.Count(n.ToString()); sfx.Play(Sound.Count); }
                    if ((left -= dt) > 0) break;
                    state = State.Play;
                    hud.Count("");
                    hud.Callout("Go", Tone.Gold);
                    sfx.Play(Sound.Go);
                    break;
                case State.Play: Play(dt); break;
                case State.Ending:
                    if ((left -= dt) <= 0) ShowResults(0, scores.Qualifies(round.Scoring.Score) || scores.DailyBeats(round.Scoring.Score));
                    break;
                case State.Results:
                    hud.TypeInitials(Keyboard.current);
                    if (state != State.Results) break;
                    if (Keyboard.current?.anyKey.isPressed == true || Pointer.current?.delta.ReadValue().sqrMagnitude > 0) left = ResultsIdle;
                    if ((left -= dt) <= 0) ShowTitle(); // ready for the next person in line
                    break;
                case State.Report:
                    if ((left -= dt) <= 0) ShowTitle();
                    break;
            }
            if (state != State.Title) view.Aim = aim;
            view.Tick(dt, round);
            if (state != State.Title && state != State.Results && state != State.HowTo && state != State.Report) hud.Tick(round, aim, dt);
        }

        private void Play(float dt)
        {
            var mouse = Mouse.current;
            var touch = Touchscreen.current?.primaryTouch;
            if (touch != null && touch.press.wasPressedThisFrame) hud.PeekButton.style.display = DisplayStyle.Flex;
            Point();
            round.Player.SetPeek(Keyboard.current?.spaceKey.isPressed == true || mouse?.rightButton.isPressed == true || hud.TouchPeek);

            Step(dt);
            var held = round.Player.Mounted && (mouse?.leftButton.isPressed == true || TouchHeld());
            if (state == State.Play && (held || mouse?.leftButton.wasPressedThisFrame == true || TouchShot()))
            {
                view.Aim = aim;
                view.Fire(round);
            }
            if (state == State.Play && (Keyboard.current?.gKey.wasPressedThisFrame == true || mouse?.middleButton.wasPressedThisFrame == true || hud.TapThrow))
            {
                view.Aim = aim;
                view.Throw(round);
            }
            if (Keyboard.current?.qKey.wasPressedThisFrame == true || hud.TapWipe) round.Player.RequestWipe();
            hud.TapThrow = hud.TapWipe = false;
            var events = round.Drain();
            view.Handle(round, events);
            if (!round.Over) return;
            var s = round.Scoring;
            broken = scores.RecordsBeaten(s.Shots, s.Accuracy, s.Reactions, s.BestReaction, s.BestStreak);
            scores.AddRecords(s.Shots, s.Accuracy, s.Reactions, s.BestReaction, s.BestStreak);
            scores.AddRound(s.Score, s.Accuracy, round.Boss != null, round.Boss != null && round.Boss.CaptainOut, round.Boss != null && round.Boss.Blown);
            state = State.Ending;
            left = 1.7f;
            round.Player.SetPeek(false);
            hud.Callout(round.Survived ? "Time" : "You are out", round.Survived ? Tone.Gold : Tone.Bad);
            sfx.Music(-1);
            sfx.Play(round.Survived ? Sound.Win : Sound.Lose);
        }

        private void Step(float dt)
        {
            carry += dt;
            for (; carry >= Config.Step && !round.Over; carry -= Config.Step) round.Step(Config.Step);
        }

        /// <summary>Moves the crosshair to the mouse, or to the finger that is not on the peek button.</summary>
        private void Point()
        {
            var at = Mouse.current?.position.ReadValue();
            if (Touchscreen.current != null)
                foreach (var t in Touchscreen.current.touches) if (t.press.isPressed && !OnButton(t.position.ReadValue())) at = t.position.ReadValue();
            if (at.HasValue) aim = new Vector2(Mathf.Clamp(at.Value.x / Screen.width * 2 - 1, -1, 1), Mathf.Clamp(at.Value.y / Screen.height * 2 - 1, -1, 1));
        }

        private bool TouchShot() => Touchscreen.current != null
            && Touchscreen.current.touches.Any(t => t.press.wasPressedThisFrame && !OnButton(t.position.ReadValue()));

        private bool TouchHeld() => Touchscreen.current != null
            && Touchscreen.current.touches.Any(t => t.press.isPressed && !OnButton(t.position.ReadValue()));

        private bool OnButton(Vector2 at)
        {
            var root = document.rootVisualElement;
            var p = new Vector2(at.x / Screen.width * root.resolvedStyle.width, (1 - at.y / Screen.height) * root.resolvedStyle.height);
            return hud.Covers(p);
        }

        private void Keys()
        {
            var k = Keyboard.current;
            if (k == null) return;
            var typing = state == State.Results;
            if (!typing && k.mKey.wasPressedThisFrame) sfx.ToggleMute();
            if (k.vKey.wasPressedThisFrame && !typing && state != State.Title)
            {
                rig.Third = savedView = !rig.Third;
                PlayerPrefs.SetInt(ViewKey, savedView ? 1 : 0);
            }
            if (k.rKey.wasPressedThisFrame && state == State.Play && !paused) round.Player.RequestReload();
            if (k.escapeKey.wasPressedThisFrame)
            {
                if (paused) Resume();
                else if (state == State.HowTo || state == State.Results || state == State.Report) ShowTitle();
                else Pause();
            }
            if (k.f9Key.wasPressedThisFrame)
            {
                if (state == State.Title) ShowReport();
                else if (state == State.Report) ShowTitle();
            }
            if (!k.spaceKey.wasPressedThisFrame && !k.enterKey.wasPressedThisFrame) return;
            if (state == State.Title) { sfx.Quiet = false; sfx.Play(Sound.Click); ShowHowTo(); }
            else if (state == State.HowTo) StartCount();
        }

        /// <summary>The bot plays behind the title screen.</summary>
        private void Demo(float dt)
        {
            clock += dt;
            if ((cut += dt) > 11)
            {
                cut = 0;
                if (view.Throw(round)) round.Player.Grenades++; // the demo never runs out of these either
            }
            var located = view.Locate(bot.Target, out var point);
            var goal = located ? (Vector2)rig.Project(point) : new Vector2(Mathf.Sin(clock * 0.5f) * 0.35f, Mathf.Sin(clock * 0.8f) * 0.08f);
            aim = Vector2.Lerp(aim, goal, World.Damp(9, dt));
            view.Aim = aim;
            var close = located && Vector2.Distance(goal, aim) < 0.02f;
            for (carry += dt; carry >= Config.Step; carry -= Config.Step)
            {
                if (bot.Step(round, Config.Step, close)) view.Fire(round);
                round.Step(Config.Step);
                round.Player.Health = Config.Player.Health; // the demo never runs out
            }
            view.Handle(round, round.Drain());
            if (round.Over) NewDemo();
        }
    }
}
