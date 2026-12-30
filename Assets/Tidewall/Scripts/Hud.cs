using System;
using System.Collections.Generic;
using Tidewall.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Tidewall.Game
{
    public enum Tone { Info, Bad, Gold }

    /// <summary>Everything drawn over the world: the round display and the menu screens.</summary>
    public sealed class Hud
    {
        private sealed class Pop { public Label Label; public Vector2 At; public float Age; }
        private sealed class Blot { public VisualElement Element; public float Size, Slide, Age; }

        private readonly VisualElement root, round, screen, cross, visor, comboFill, combo, ammoBox;
        private readonly VisualElement[] pips = new VisualElement[Config.Player.Health], shots = new VisualElement[Config.Player.Ammo];
        private readonly Label score, toBeat, multiplier, timer, ammoText, callout, alertTitle, alertDetail, count, penalty;
        private Challenge challenge;
        private bool challengeAnnounced;
        private readonly VisualElement alert, bossBox, bossFill;
        private readonly Label bossStep;
        private readonly List<Pop> pops = new List<Pop>();
        private readonly List<Blot> blots = new List<Blot>();
        private float shownScore, alertLeft, calloutAge = 9, markerAge = 9, countAge = 9, gap, ring;
        private bool markerHead, markerDown, low;

        /// <summary>Shown on touch screens. Hold to peek.</summary>
        public readonly VisualElement PeekButton;
        public bool TouchPeek { get; private set; }

        private readonly Texture2D[] splats;
        private readonly VisualElement flash;
        private readonly VisualElement[] bars = new VisualElement[4], fills = new VisualElement[4];
        private readonly Label grenades, wipes;
        private readonly VisualElement grenadeChip, wipeChip;
        private float flashLeft;

        /// <summary>Set when the grenade or towel button is tapped. The game loop reads and clears them.</summary>
        public bool TapThrow { get; set; }
        public bool TapWipe { get; set; }
        /// <summary>The round display, for things laid over it.</summary>
        public VisualElement RoundLayer => round;
        public bool Playing => round.style.display == DisplayStyle.Flex;

        public Hud(VisualElement root, Texture2D[] splats)
        {
            this.splats = splats;
            this.root = root;
            root.AddToClassList("root-font");
            root.pickingMode = PickingMode.Ignore;
            visor = Add(root, "fill");
            flash = Add(root, "fill");
            flash.style.opacity = 0;
            round = Add(root, "fill");
            for (var i = 0; i < bars.Length; i++)
            {
                bars[i] = Add(round, "rival-bar");
                fills[i] = Add(bars[i], "rival-fill");
            }

            var left = Add(round, "top-left");
            var row = Add(left, "row");
            for (var i = 0; i < pips.Length; i++) pips[i] = Add(row, "pip");
            score = Text(left, "0", "score");
            toBeat = Text(left, "", "to-beat");
            combo = Add(left, "row", "combo");
            multiplier = Text(combo, "x1", "multiplier");
            comboFill = Add(Add(combo, "combo-bar"), "combo-fill");

            var middle = Add(round, "top-middle");
            timer = Text(middle, "1:30", "timer");
            penalty = Text(middle, $"-{Config.Timing.HitPenalty:0} s", "penalty");
            bossBox = Add(middle, "boss");
            var name = Add(bossBox, "boss-head");
            Text(name, "IRON TIDE", "boss-name");
            bossStep = Text(name, "", "boss-kind");
            bossFill = Add(Add(bossBox, "boss-bar"), "boss-fill");
            bossBox.style.display = DisplayStyle.None;
            alert = Add(middle, "alert");
            alertTitle = Text(alert, "", "alert-title");
            alertDetail = Text(alert, "", "alert-detail");

            ammoBox = Add(round, "bottom-right");
            ammoText = Text(ammoBox, "", "ammo-text");
            row = Add(ammoBox, "row", "right");
            for (var i = 0; i < shots.Length; i++) shots[i] = Add(row, "shot");

            var items = Add(round, "bottom-left");
            (grenadeChip, grenades) = Item(items, "G", "Grenade", () => TapThrow = true);
            (wipeChip, wipes) = Item(items, "Q", "Wipe clean", () => TapWipe = true);

            callout = Text(Add(round, "callout-row"), "", "callout");
            cross = Add(round, "cross");
            cross.generateVisualContent += DrawCross;
            count = Text(Add(round, "fill", "center"), "", "count");
            PeekButton = Text(round, "PEEK", "peek");
            PeekButton.style.display = DisplayStyle.None;
            PeekButton.pickingMode = PickingMode.Position;
            PeekButton.RegisterCallback<PointerDownEvent>(e => { TouchPeek = true; PeekButton.CapturePointer(e.pointerId); });
            PeekButton.RegisterCallback<PointerUpEvent>(e => { TouchPeek = false; PeekButton.ReleasePointer(e.pointerId); });
            PeekButton.RegisterCallback<PointerCaptureOutEvent>(e => TouchPeek = false);
            screen = Add(root, "fill");
            ShowRound(false);
        }

        private static VisualElement Add(VisualElement parent, params string[] classes)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (var c in classes) e.AddToClassList(c);
            parent.Add(e);
            return e;
        }

        private static Label Text(VisualElement parent, string text, params string[] classes)
        {
            var e = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (var c in classes) e.AddToClassList(c);
            parent.Add(e);
            return e;
        }

        private static (VisualElement, Label) Item(VisualElement parent, string key, string name, Action tap)
        {
            var chip = Add(parent, "item");
            chip.pickingMode = PickingMode.Position;
            chip.RegisterCallback<PointerDownEvent>(e => { if (e.pointerType != UnityEngine.UIElements.PointerType.mouse) tap(); });
            Text(chip, key, "key");
            Text(chip, name, "item-name");
            return (chip, Text(chip, "0", "item-count"));
        }

        /// <summary>True when a touch at this panel position is on a button and not on the pier.</summary>
        public bool Covers(Vector2 at) => PeekButton.resolvedStyle.display == DisplayStyle.Flex
            && (PeekButton.worldBound.Contains(at) || grenadeChip.worldBound.Contains(at) || wipeChip.worldBound.Contains(at));

        /// <summary>Health over a rival's head. Alpha 0 hides it.</summary>
        public void RivalBar(int spot, Vector3 at, float health, float alpha)
        {
            bars[spot].style.opacity = alpha;
            if (alpha <= 0) return;
            var p = OnPanel(at);
            bars[spot].style.translate = new Translate(p.x, p.y);
            fills[spot].style.width = Length.Percent(health * 100);
            fills[spot].style.backgroundColor = health > 0.6f ? World.Hex(0x6fe06a) : World.Hex(0xffb038);
        }

        /// <summary>First the captain's health, then what is left of the TNT.</summary>
        public void BossBar(float left, bool on, bool tnt = false)
        {
            callout.parent.style.top = Length.Percent(on ? 29 : 23); // clear of the boss bar and the boat notice
            bossBox.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            bossFill.style.width = Length.Percent(left * 100);
            bossFill.EnableInClassList("tnt", tnt);
            bossStep.text = tnt ? "2 of 2: shoot the TNT" : "1 of 2: beat the captain";
        }

        /// <summary>Tints the whole screen for a moment, for a burst close by.</summary>
        public void Flash(Color color, float strength)
        {
            flash.style.backgroundColor = color;
            flashLeft = strength;
        }

        public void CleanVisor() { foreach (var b in blots) b.Age = Mathf.Max(b.Age, 2.2f); }

        private static Button Press(VisualElement parent, string text, bool primary, Action action)
        {
            var b = new Button(action) { text = text };
            b.AddToClassList(primary ? "primary" : "soft");
            parent.Add(b);
            return b;
        }

        private static string Points(double n) => Math.Round(n).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        public void ShowRound(bool on) => round.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>Call once as a real round starts. Never during the title demo.</summary>
        public void SetChallenge(Challenge challenge)
        {
            this.challenge = challenge;
            challengeAnnounced = false;
            toBeat.text = challenge.Active ? $"to beat: {Points(challenge.Score)}" : "";
        }

        public void ResetRound()
        {
            shownScore = 0; alertLeft = 0; calloutAge = markerAge = countAge = 9;
            foreach (var p in pops) p.Label.RemoveFromHierarchy();
            pops.Clear();
            blots.Clear();
            visor.Clear();
            flashLeft = 0;
            flash.style.opacity = 0;
            foreach (var b in bars) b.style.opacity = 0;
        }

        public void Callout(string text, Tone tone)
        {
            callout.text = text;
            callout.style.color = tone == Tone.Bad ? World.Hex(0xffab98) : tone == Tone.Gold ? World.Hex(0xffd257) : Color.white;
            calloutAge = 0;
        }

        public void Alert(string title, string detail, Color color)
        {
            alertTitle.text = title;
            alertTitle.style.color = color;
            alertDetail.text = detail;
            alertLeft = 4;
        }

        public void Count(string text) { count.text = text; countAge = 0; }
        public void HitMarker(bool down, bool head) { markerDown = down; markerHead = head; markerAge = 0; }

        public void Popup(Vector3 at, int points, string tag)
        {
            if (at.z < 0) return;
            var label = Text(round, "+" + Points(points) + (tag.Trim().Length > 0 ? $" <size=60%><color=#ffc94d>{tag.Trim()}</color></size>" : ""), "pop");
            pops.Add(new Pop { Label = label, At = at });
        }

        /// <summary>Paint on your goggles. It stays near the edges so aim is never blocked, then slides off.</summary>
        public void VisorSplat(Color color, int amount)
        {
            var height = root.resolvedStyle.height;
            for (var i = 0; i < amount; i++)
            {
                float a = (i + UnityEngine.Random.value) / amount * Mathf.PI * 2, k = UnityEngine.Random.Range(0.47f, 0.55f), size = height * UnityEngine.Random.Range(0.24f, 0.46f);
                var e = Add(visor, "blot");
                e.style.width = e.style.height = size;
                e.style.left = Length.Percent((0.5f + Mathf.Cos(a) * k) * 100);
                e.style.top = Length.Percent((0.5f + Mathf.Sin(a) * k) * 100);
                e.style.rotate = new Rotate(UnityEngine.Random.value * 360);
                e.style.backgroundImage = new StyleBackground(splats[UnityEngine.Random.Range(0, splats.Length)]);
                e.style.unityBackgroundImageTintColor = color;
                blots.Add(new Blot { Element = e, Size = size, Slide = UnityEngine.Random.Range(0.02f, 0.06f) * height });
            }
        }

        public Vector2 OnPanel(Vector2 at) => new Vector2((at.x + 1) / 2 * root.resolvedStyle.width, (1 - at.y) / 2 * root.resolvedStyle.height);

        public void Tick(Round r, Vector2 aim, float dt)
        {
            var p = r.Player;
            var s = r.Scoring;
            for (var i = 0; i < pips.Length; i++) pips[i].EnableInClassList("off", i >= p.Health);
            for (var i = 0; i < shots.Length; i++) shots[i].EnableInClassList("off", i >= p.Ammo);
            ammoBox.style.display = p.Mounted ? DisplayStyle.None : DisplayStyle.Flex;
            ammoText.text = p.Running ? "" : p.Wiping ? "Wiping" : p.Reloading ? "Reloading" : p.Ammo == 0 ? "Duck to reload" : p.Ammo <= 2 ? "Low ammo" : "";
            ammoText.EnableInClassList("empty", p.Ammo == 0 && !p.Reloading);
            grenades.text = p.Grenades.ToString();
            wipes.text = p.Wipes.ToString();
            grenadeChip.EnableInClassList("used", p.Grenades == 0 || p.Running);
            wipeChip.EnableInClassList("used", p.Wipes == 0 || p.Health >= Config.Player.Health || p.Running);
            cross.style.opacity = p.Running ? 0 : 1;
            flashLeft = Mathf.Max(0, flashLeft - dt * 0.9f);
            flash.style.opacity = flashLeft;
            shownScore = Mathf.Abs(s.Score - shownScore) < 2 ? s.Score : Mathf.Lerp(shownScore, s.Score, World.Damp(14, dt));
            score.text = Points(shownScore);
            if (!challengeAnnounced && challenge.Beats(s.Score))
            {
                challengeAnnounced = true;
                Callout("Challenge beaten", Tone.Gold);
            }
            combo.EnableInClassList("on", s.Multiplier > 1);
            multiplier.text = "x" + s.Multiplier.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            comboFill.style.width = Length.Percent((float)((s.Multiplier - 1) / (Config.Score.ComboMax - 1) * 100));
            var left = (int)Math.Ceiling(r.TimeLeft - 1e-6);
            timer.text = $"{left / 60}:{left % 60:00}";
            if (r.TimeLost > shownLost) penaltyAge = 0;
            shownLost = r.TimeLost;
            penaltyAge += dt;
            timer.EnableInClassList("hurt", penaltyAge < 0.45f);
            penalty.style.opacity = Mathf.Clamp01((1.5f - penaltyAge) * 3);
            penalty.style.translate = new Translate(0, -14 * Mathf.Exp(-penaltyAge * 9));
            var late = r.TimeLeft <= Config.Timing.FinalPhase && !r.Over;
            timer.EnableInClassList("late", late);
            timer.style.scale = Vector2.one * (late ? 1 + 0.08f * Mathf.Exp(-5 * (1 - Mathf.Repeat((float)r.TimeLeft, 1))) : 1 + 0.18f * Mathf.Exp(-penaltyAge * 9));

            alertLeft -= dt;
            alert.style.opacity = Mathf.Clamp01(alertLeft * 4);
            calloutAge += dt;
            callout.style.opacity = Mathf.Clamp01(calloutAge * 12) * Mathf.Clamp01((1.5f - calloutAge) * 3);
            callout.style.scale = Vector2.one * (1 + 0.25f * Mathf.Exp(-calloutAge * 14));
            countAge += dt;
            count.style.opacity = Mathf.Clamp01((0.95f - countAge) * 4);
            count.style.scale = Vector2.one * (0.85f + 0.5f * Mathf.Exp(-countAge * 7));

            var at = OnPanel(aim);
            cross.style.translate = new Translate(at.x, at.y);
            gap = (1 - (float)p.Peek) * 9;
            low = !p.IsUp;
            ring = p.Reloading ? 1 - (float)(p.ReloadLeft / Config.Player.ReloadTime) : p.Wiping ? 1 - (float)(p.WipeLeft / Config.Player.WipeTime) : 0;
            markerAge += dt;
            cross.MarkDirtyRepaint();

            for (var i = pops.Count - 1; i >= 0; i--)
            {
                var pop = pops[i];
                pop.Age += dt;
                if (pop.Age > 0.95f) { pop.Label.RemoveFromHierarchy(); pops.RemoveAt(i); continue; }
                var on = OnPanel(pop.At);
                pop.Label.style.translate = new Translate(on.x, on.y - 46 * (1 - Mathf.Exp(-pop.Age * 5)));
                pop.Label.style.opacity = Mathf.Clamp01((0.95f - pop.Age) * 4);
                pop.Label.style.scale = Vector2.one * (1 + 0.35f * Mathf.Exp(-pop.Age * 16));
            }
            for (var i = blots.Count - 1; i >= 0; i--)
            {
                var b = blots[i];
                b.Age += dt;
                if (b.Age > 2.6f) { b.Element.RemoveFromHierarchy(); blots.RemoveAt(i); continue; }
                b.Element.style.translate = new Translate(-b.Size / 2, -b.Size / 2 + b.Slide * b.Age * b.Age * 0.4f);
                b.Element.style.scale = Vector2.one * Mathf.Min(1, 0.6f + b.Age * 7);
                b.Element.style.opacity = 0.92f * Mathf.Min(1, (2.6f - b.Age) * 1.1f);
            }
        }

        private void DrawCross(MeshGenerationContext context)
        {
            var g = context.painter2D;
            void Line(float angle, float from, float to, float width, Color color)
            {
                var d = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                g.strokeColor = color;
                g.lineWidth = width;
                g.BeginPath();
                g.MoveTo(d * from);
                g.LineTo(d * to);
                g.Stroke();
            }
            void Dot(float radius, Color color)
            {
                g.fillColor = color;
                g.BeginPath();
                g.Arc(Vector2.zero, radius, 0, 360);
                g.Fill();
            }
            var dark = new Color(0.02f, 0.06f, 0.09f, 0.7f);
            Dot(4, dark);
            Dot(2.5f, Color.white);
            for (var i = 0; i < 4; i++)
            {
                var fade = low ? 0.35f : 1;
                Line(i * Mathf.PI / 2, 6.5f + gap, 19.5f + gap, 4.5f, new Color(dark.r, dark.g, dark.b, dark.a * fade));
                Line(i * Mathf.PI / 2, 7.5f + gap, 18.5f + gap, 2.5f, new Color(1, 1, 1, fade));
            }
            if (ring > 0)
            {
                g.strokeColor = World.Player;
                g.lineWidth = 4;
                g.BeginPath();
                g.Arc(Vector2.zero, 27, -90, -90 + 360 * ring);
                g.Stroke();
            }
            if (markerAge > 0.26f) return;
            var u = markerAge / 0.26f;
            var tint = markerHead ? World.Hex(0xffc94d) : Color.white;
            tint.a = 1 - u * u;
            for (var i = 0; i < 4; i++) Line((i + 0.5f) * Mathf.PI / 2, 10 + u * 6, (markerDown ? 28 : 23) + u * 6, 3.5f, tint);
        }

        // ---- Menu screens ----

        public void CloseScreen() => screen.Clear();

        private VisualElement Open(params string[] classes)
        {
            screen.Clear();
            return Add(screen, classes);
        }

        private static void DailyRow(VisualElement box, Leaderboard board)
        {
            var champ = board.Daily;
            var daily = Add(box, "daily");
            if (champ.HasChampion)
            {
                Text(daily, "Today's champion", "daily-label");
                Text(daily, $"{champ.Initials}  {Points(champ.Score)}", "daily-value");
            }
            else
            {
                daily.AddToClassList("none");
                Text(daily, "No champion yet today", "daily-label");
            }
        }

        private static void TopTenRows(VisualElement parent, Leaderboard board, int mine)
        {
            Text(parent, "Top ten", "heading");
            for (var i = 0; i < Leaderboard.Size; i++)
            {
                var row = Add(parent, "board-row");
                var filled = i < board.Entries.Count;
                if (!filled) row.AddToClassList("none");
                if (mine == i + 1) row.AddToClassList("me");
                Text(row, (i + 1).ToString(), "board-rank");
                Text(row, filled ? board.Entries[i].initials : "---", "board-name");
                Text(row, filled ? Points(board.Entries[i].score) : "0", "board-score");
            }
        }

        private static void RecordRows(VisualElement parent, DayRecords records)
        {
            Text(parent, "Today's records", "heading");
            foreach (var (name, has, value) in new[]
            {
                ("Fastest reaction", records.HasReaction, records.FastestReaction.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s"),
                ("Best accuracy", records.HasAccuracy, Math.Round(records.BestAccuracy * 100) + "%"),
                ("Longest combo", records.HasCombo, records.LongestCombo + " in a row"),
            })
            {
                var row = Add(parent, "board-row");
                if (!has) row.AddToClassList("none");
                Text(row, name, "board-name");
                Text(row, has ? value : "---", "board-score");
            }
        }

        private static void SkillBar(VisualElement parent, string name, Skill skill)
        {
            var row = Add(parent, "skill");
            Text(row, name, "skill-name");
            var bar = Add(row, "skill-bar");
            if (!skill.Known) bar.AddToClassList("none");
            var fill = Add(bar, "skill-fill");
            fill.style.width = Length.Percent(skill.Known ? skill.Value : 0);
            Text(row, skill.Known ? skill.Value.ToString() : "-", "skill-value");
        }

        private static void PlayStyleBox(VisualElement box, PlayStyle style)
        {
            var section = Add(box, "play-style");
            Text(section, "Your play style", "heading");
            Text(section, style.Name, "style-name");
            Text(section, style.Line, "body");
            SkillBar(section, "Aim", style.Aim);
            SkillBar(section, "Speed", style.Speed);
            SkillBar(section, "Nerve", style.Nerve);
        }

        private static void Board(VisualElement parent, Leaderboard board, int mine, PlayStyle style)
        {
            var box = Add(parent, "board");
            DailyRow(box, board);
            TopTenRows(box, board, mine);
            PlayStyleBox(box, style);
        }

        public void Title(Leaderboard board, Challenge challenge, Action play, Action fullScreen)
        {
            var s = Open("fill", "title-screen");
            var left = Add(s, "title-left");
            Text(left, "TIDEWALL", "logo");
            Text(left, "Hold the pier for 90 seconds. Peek, splat the rivals, duck before they fire, and run when it is time to move.", "pitch");
            if (challenge.Active) Text(left, $"Your friend scored {Points(challenge.Score)}. Beat it!", "challenge-line");
            var row = Add(left, "row");
            Press(row, "Play", true, play);
            Press(row, "Full screen", false, fullScreen);
            var keys = Add(left, "row", "keys");
            foreach (var (key, use) in new[] { ("Space", "peek"), ("Click", "shoot"), ("G", "grenade"), ("Q", "wipe clean"), ("R", "reload"), ("V", "view"), ("M", "sound") })
            {
                var pair = Add(keys, "row"); // a key and its use wrap together
                Text(pair, key, "key");
                Text(pair, use, "key-use");
            }

            var box = Add(s, "board");
            DailyRow(box, board);
            var swap = Add(box, "board-swap");
            TopTenRows(swap, board, 0);
            var showingRecords = false;
            swap.schedule.Execute(() =>
            {
                showingRecords = !showingRecords;
                swap.Clear();
                if (showingRecords) RecordRows(swap, board.Records); else TopTenRows(swap, board, 0);
            }).Every(8000).StartingIn(8000);
        }

        /// <summary>Returns the bar that shows how long is left before the round starts by itself.</summary>
        public VisualElement HowTo(Action start)
        {
            var card = Add(Open("fill", "center", "dim"), "card");
            Text(card, "How to play", "heading");
            var steps = Add(card, "steps");
            foreach (var (title, text) in new[]
            {
                ("Hold Space to peek", "Or hold the right mouse button. Let go to duck. You reload in cover."),
                ("Click to shoot", "One headshot takes a rival out. Body hits take two. Hits in a row raise your multiplier."),
                ("Duck on the glint", "A flash and a chime mean a rival is about to fire. Each hit you take costs health and 2 seconds."),
            })
            {
                var step = Add(steps, "step");
                Text(step, title, "step-title");
                Text(step, text, "body");
            }
            var boats = Add(card, "boats");
            Text(boats, "<color=#5ee2e9>G</color>  throws a paint grenade, even from cover. It reaches rivals who are hiding", "body");
            Text(boats, "<color=#5ee2e9>Q</color>  wipes off paint while you are ducked, for two health. You have one towel", "body");
            Text(boats, "<color=#ffd257>Gold boat</color>  500 points", "body");
            Text(boats, "<color=#ff7db6>Paint barge</color>  shoot the barrel to splat every exposed rival", "body");
            Text(boats, "<color=#ff8d7a>Ferry</color>  hit its flag to stop a Sharpshooter", "body");
            Text(boats, "<color=#ff6a52>Final boss</color>  a gunboat comes in at the end, and you get a turret. Hold the click to fire, duck when its gun spins up. Beat the captain first, then shoot the TNT to blow up the ship", "body");
            Press(card, "Start", true, start);
            return Add(Add(card, "wait"), "wait-fill");
        }

        public void Pause(Action resume, Action restart, Action quit)
        {
            var card = Add(Open("fill", "center", "dim"), "card", "small");
            Text(card, "Paused", "heading");
            Press(card, "Resume", true, resume);
            Press(card, "Restart round", false, restart);
            Press(card, "Quit to title", false, quit);
        }

        public void Report(DayReport report, Action close)
        {
            var card = Add(Open("fill", "center", "dim"), "card", "report");
            Text(card, "Today at the booth", "heading");
            foreach (var (name, value) in new[]
            {
                ("Rounds played", report.RoundsFinished.ToString()),
                ("Average score", Points(report.AverageScore)),
                ("Best score", Points(report.BestScore)),
                ("Average accuracy", $"{Math.Round(report.AverageAccuracy * 100)}%"),
                ("Met the boss", report.RoundsMetBoss.ToString()),
                ("Captain out, ship left", report.BossWinsCaptain.ToString()),
                ("Ship blown up", report.BossWinsTnt.ToString()),
            })
            {
                var row = Add(card, "stat");
                Text(row, name, "stat-name");
                Text(row, value, "stat-value");
            }
            Press(card, "Close", true, close);
        }

        /// <summary>Save is null when the score did not make the board, or is already saved.</summary>
        private double shownLost;
        private float penaltyAge = 9;
        private TextField initialsField;
        private Action submitInitials;

        /// <summary>Types into the initials box from the keyboard. Unity's own text field misses letters in some browsers.</summary>
        public void TypeInitials(Keyboard keys)
        {
            if (keys == null || initialsField == null || initialsField.panel == null || !initialsField.isReadOnly) return;
            foreach (var key in keys.allKeys)
            {
                if (key == null || !key.wasPressedThisFrame) continue;
                var code = key.keyCode;
                var text = initialsField.value;
                if (code == Key.Backspace) initialsField.value = text.Length > 0 ? text.Substring(0, text.Length - 1) : "";
                else if (code == Key.Enter || code == Key.NumpadEnter) { submitInitials(); return; }
                else if (code >= Key.A && code <= Key.Z) initialsField.value = text + (char)('A' + (code - Key.A));
                else if (code >= Key.Digit1 && code <= Key.Digit9) initialsField.value = text + (char)('1' + (code - Key.Digit1));
                else if (code == Key.Digit0) initialsField.value = text + "0";
            }
        }

        /// <summary>Pulls the few numbers Coach needs out of a finished round.</summary>
        private static RoundSummary Summarize(Round r)
        {
            var s = r.Scoring;
            var p = r.Player;
            return new RoundSummary
            {
                Survived = r.Survived,
                HitsTaken = (int)Math.Round(r.TimeLost / Config.Timing.HitPenalty),
                Shots = s.Shots, Hits = s.Hits, Headshots = s.Headshots,
                Reactions = s.Reactions, AverageReaction = s.AverageReaction,
                MetBoss = r.Boss != null,
                CaptainBeaten = r.Boss != null && r.Boss.CaptainOut,
                ShipBlown = r.Boss != null && r.Boss.Blown,
                GrenadesUnused = p.Thrown == 0,
                WipesUnused = p.Wipes >= Config.Player.Wipes,
            };
        }

        public void Results(Round r, Leaderboard board, int rank, bool champion, BrokenRecords broken, Challenge challenge, string initials, Action<string> save, Action again, Action title)
        {
            var card = Add(Open("fill", "center", "dim"), "card", "results");
            var left = Add(card, "results-left");
            var s = r.Scoring;
            Text(left, rank == 1 ? "New high score" : rank > 1 ? $"You placed number {rank}" : champion ? "Today's champion" : r.Survived ? "You held the wall" : "Splatted out", "heading");
            var grade = Rank.Of(r);
            var top = Add(left, "score-row");
            Text(top, Points(s.Score), "final");
            var badge = Add(top, "rank");
            Text(badge, grade.Letter, "rank-letter", "rank-" + grade.Letter.ToLowerInvariant());
            var about = Add(badge, "rank-about");
            Text(about, "Rank", "stat-name");
            Text(about, grade.Title, "stat-value");
            var tip = Add(left, "tip");
            Text(tip, "Next time", "tip-label");
            Text(tip, Coach.Tip(Summarize(r)), "body");
            if (challenge.Active)
            {
                var margin = challenge.Margin(s.Score);
                Text(left, margin > 0 ? $"You beat the {Points(challenge.Score)} challenge by {Points(margin)}!"
                    : margin == 0 ? $"You tied the {Points(challenge.Score)} challenge."
                    : $"You missed the {Points(challenge.Score)} challenge by {Points(-margin)}.", "challenge-line");
            }
            string Seconds(double t) => t.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s";
            var taken = (int)Math.Round(r.TimeLost / Config.Timing.HitPenalty);
            foreach (var (name, value, record) in new[]
            {
                ("Accuracy", $"{Math.Round(s.Accuracy * 100)}% ({s.Hits} of {s.Shots})", broken.Accuracy), ("Headshots", s.Headshots.ToString(), false),
                ("Reaction time", s.Reactions == 0 ? "No hits to time" : $"{Seconds(s.AverageReaction)} average, {Seconds(s.BestReaction)} best", broken.Reaction),
                ("Rivals out", s.RivalsOut.ToString(), false), ("Best combo", $"{s.BestStreak} in a row", broken.Combo),
                ("Hits taken", taken == 0 ? "None" : $"{taken}, cost {r.TimeLost:0} seconds", false),
                ("Final boss", r.Boss == null ? "Not reached" : !r.Boss.CaptainOut ? $"{100 - 100 * r.Boss.Health / Config.Boss.Health}% damage" : $"{(r.Boss.Blown ? "Blown up" : "Captain out")} in {(r.Boss.Blown ? r.Boss.DownAfter : r.Boss.CaptainAfter).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} s", false),
                ("Health bonus", r.Survived ? "+" + Points(s.HealthBonus) : "None, survive to earn it", false),
            })
            {
                var row = Add(left, "stat");
                Text(row, name, "stat-name");
                var right = Add(row, "row");
                Text(right, value, "stat-value");
                if (record) Text(right, "Record today", "record-tag");
            }
            if (save != null)
            {
                Text(left, board.DailyBeats(s.Score) ? "You are today's champion. Enter your initials" : "You made the board. Enter your initials", "body", "ask");
                var row = Add(left, "row");
                var field = new TextField { maxLength = 3, value = initials };
                field.AddToClassList("initials");
                field.RegisterValueChangedCallback(e => field.SetValueWithoutNotify(Leaderboard.Clean(e.newValue)));
                void Submit() { if (field.value.Length > 0) save(field.value); }
                initialsField = field;
                submitInitials = Submit;
                field.isReadOnly = !Application.isMobilePlatform; // TouchScreenKeyboard.isSupported is true in desktop browsers too
                if (!field.isReadOnly) field.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { e.StopPropagation(); Submit(); } }, TrickleDown.TrickleDown);
                row.Add(field);
                Press(row, "Save score", true, Submit);
                field.schedule.Execute(() => field.Focus()).StartingIn(50);
            }
            if (s.Score > 0)
            {
                var share = Add(left, "row", "share");
                Label shareStatus = null;
                Press(share, "Challenge a friend", false, () =>
                {
                    var link = Challenge.LinkFor(ShareLink.Address(), s.Score);
                    ShareLink.Copy(link);
                    shareStatus.text = "Copying…";
                    IVisualElementScheduledItem poll = null;
                    poll = shareStatus.schedule.Execute(() =>
                    {
                        var state = ShareLink.State();
                        if (state == ShareLink.CopyState.Waiting) return;
                        shareStatus.text = state == ShareLink.CopyState.Copied ? "Link copied" : link;
                        poll.Pause();
                    }).Every(100);
                });
                shareStatus = Text(share, "", "share-status");
            }
            var buttons = Add(left, "row", "buttons");
            Press(buttons, "Play again", save == null, again);
            Press(buttons, "Title screen", false, title);
            Board(card, board, rank, PlayStyle.Of(Summarize(r)));
        }
    }
}
