using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tidewall.Game
{
    public enum Sound
    {
        Shoot, RivalShot, Splat, Splash, Clang, Wall, Hurt, ComboLost, Glint, GlintFast, Dry, Reload, ReloadDone,
        BoatGold, BoatHorn, Gold, Explosion, Final, Count, Go, Click, Win, Lose,
        Throw, Burst, Boom, Step, Wipe, Healed, Move, Spin, Fuse, Blast, Roll,
        Slide, Turret, Overheat, RadioOn, RadioOff, Order, OrderDone,
    }

    /// <summary>Plays sounds. Every one is synthesised at start-up, so there are no audio files to license.</summary>
    public sealed class Sfx : MonoBehaviour
    {
        private const string MutedKey = "tidewall.muted";

        private readonly Dictionary<Sound, AudioClip> clips = new Dictionary<Sound, AudioClip>();
        private readonly AudioClip[] notes = new AudioClip[24];
        private readonly AudioClip[] tracks = new AudioClip[3];
        private AudioSource[] voices;
        private AudioSource music, sea;
        private int next;
        private float musicGoal;

        public bool Muted { get; private set; }

        private void Awake()
        {
            voices = new AudioSource[16];
            for (var i = 0; i < voices.Length; i++) voices[i] = Source(false);
            music = Source(true);
            sea = Source(true);
            foreach (Sound s in Enum.GetValues(typeof(Sound))) clips[s] = Synth.Make(s);
            for (var i = 0; i < 12; i++) { notes[i] = Synth.Note(i, false); notes[i + 12] = Synth.Note(i, true); }
            for (var i = 0; i < 3; i++) tracks[i] = Synth.Music(i);
            sea.clip = Synth.Sea();
            sea.volume = 0.5f;
            sea.Play();
            Muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;
            AudioListener.volume = Muted ? 0 : 0.8f;
        }

        private AudioSource Source(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0;
            return s;
        }

        public void ToggleMute()
        {
            Muted = !Muted;
            PlayerPrefs.SetInt(MutedKey, Muted ? 1 : 0);
            PlayerPrefs.Save();
            AudioListener.volume = Muted ? 0 : 0.8f;
        }

        /// <summary>The title demo turns this off so it plays silently.</summary>
        public bool Quiet { get; set; }

        public void Play(Sound sound, float pan = 0, float volume = 1) => Play(clips[sound], pan, volume);
        public void Hit(int streak, bool head) => Play(notes[Mathf.Clamp(streak, 0, 11) + (head ? 12 : 0)], 0, 1);

        private void Play(AudioClip clip, float pan, float volume)
        {
            if (Quiet) return;
            var v = voices[next++ % voices.Length];
            v.clip = clip;
            v.panStereo = pan;
            v.volume = volume;
            v.Play();
        }

        /// <summary>0 title, 1 round, 2 final ten seconds, -1 fades out.</summary>
        public void Music(int track)
        {
            if (Quiet) return;
            musicGoal = track < 0 ? 0 : track == 0 ? 0.35f : 0.55f;
            if (track < 0 || music.clip == tracks[track] && music.isPlaying) return;
            music.clip = tracks[track];
            music.Play();
        }

        private void Update() => music.volume = Mathf.MoveTowards(music.volume, musicGoal, Time.unscaledDeltaTime * 1.2f);
    }

    /// <summary>A tiny offline synthesiser: tones and filtered noise mixed into clips.</summary>
    public static class Synth
    {
        private const int Rate = 32000;
        private enum Wave { Sine, Triangle, Square, Saw }
        private enum Filter { Low, Band, High }

        private sealed class Track
        {
            public readonly float[] Data;
            private readonly System.Random random = new System.Random(3);
            private readonly bool wrap;
            public Track(float seconds, bool wrap = false) { Data = new float[(int)(seconds * Rate)]; this.wrap = wrap; }

            private void Add(int i, float v)
            {
                if (wrap) Data[i % Data.Length] += v;
                else if (i < Data.Length) Data[i] += v;
            }

            public Track Tone(Wave wave, float from, float to, float time, float gain, float at = 0, float attack = 0.003f)
            {
                var n = (int)(time * Rate);
                var phase = 0f;
                for (int i = 0, start = (int)(at * Rate); i < n; i++)
                {
                    float t = i / (float)Rate, u = i / (float)n;
                    phase += from * Mathf.Pow(to / from, u) / Rate;
                    phase -= Mathf.Floor(phase);
                    var v = wave == Wave.Sine ? Mathf.Sin(phase * 2 * Mathf.PI) : wave == Wave.Triangle ? 1 - 4 * Mathf.Abs(phase - 0.5f)
                        : wave == Wave.Square ? (phase < 0.5f ? 1 : -1) : 2 * phase - 1;
                    var envelope = t < attack ? t / attack : Mathf.Pow(0.0005f, (t - attack) / Mathf.Max(0.001f, time - attack));
                    Add(start + i, v * envelope * gain);
                }
                return this;
            }

            public Track Hiss(Filter filter, float from, float to, float time, float gain, float at = 0, float q = 0.8f)
            {
                var n = (int)(time * Rate);
                float low = 0, band = 0;
                for (int i = 0, start = (int)(at * Rate); i < n; i++)
                {
                    var u = i / (float)n;
                    var f = 2 * Mathf.Sin(Mathf.PI * Mathf.Min(0.24f, from * Mathf.Pow(to / from, u) / Rate));
                    var noise = (float)random.NextDouble() * 2 - 1;
                    low += f * band;
                    // Very high notes need less damping than asked for, or this filter runs away and turns into loud crackle.
                    var damp = Mathf.Min(1 / q, 0.75f * (2 / f - f / 2));
                    var high = noise - low - damp * band;
                    band += f * high;
                    var v = filter == Filter.Low ? low : filter == Filter.Band ? band / q : high;
                    Add(start + i, v * Mathf.Pow(0.0005f, u) * gain);
                }
                return this;
            }

            public Track Chord(Wave wave, float[] notes, float time, float gain, float gap, float attack = 0.003f)
            {
                for (var i = 0; i < notes.Length; i++) Tone(wave, notes[i], notes[i], time, gain, i * gap, attack);
                return this;
            }

            public AudioClip Clip(string name)
            {
                for (var i = 0; i < Data.Length; i++) { var x = Data[i]; Data[i] = x / (1 + Mathf.Abs(x) * 0.35f); }
                var clip = AudioClip.Create(name, Data.Length, 1, Rate, false);
                clip.SetData(Data, 0);
                return clip;
            }
        }

        public static AudioClip Make(Sound sound)
        {
            Track t;
            switch (sound)
            {
                case Sound.Shoot: t = new Track(0.18f).Hiss(Filter.Band, 2600, 700, 0.09f, 0.8f).Tone(Wave.Triangle, 340, 90, 0.08f, 0.6f).Hiss(Filter.High, 5000, 3000, 0.12f, 0.12f, 0.03f); break;
                case Sound.RivalShot: t = new Track(0.14f).Hiss(Filter.Band, 1500, 420, 0.12f, 0.65f).Tone(Wave.Triangle, 230, 60, 0.11f, 0.5f); break;
                case Sound.Splat: t = new Track(0.16f).Hiss(Filter.Low, 1900, 260, 0.14f, 0.7f).Tone(Wave.Sine, 190, 70, 0.1f, 0.4f); break;
                case Sound.Splash: t = new Track(0.24f).Hiss(Filter.Band, 900, 2600, 0.22f, 0.14f); break;
                case Sound.Clang:
                    t = new Track(0.26f).Hiss(Filter.High, 3000, 2000, 0.05f, 0.3f);
                    foreach (var f in new[] { 523f, 1187, 1973, 2741 }) t.Tone(Wave.Square, f, f * 0.985f, 0.24f, 0.055f);
                    break;
                case Sound.Wall: t = new Track(0.22f).Hiss(Filter.Low, 1300, 180, 0.2f, 0.75f).Tone(Wave.Sine, 120, 45, 0.16f, 0.6f); break;
                case Sound.Hurt: t = new Track(0.34f).Hiss(Filter.Low, 900, 120, 0.32f, 1).Tone(Wave.Saw, 190, 55, 0.3f, 0.35f); break;
                case Sound.ComboLost: t = new Track(0.26f).Tone(Wave.Triangle, 330, 165, 0.24f, 0.2f); break;
                case Sound.Glint: t = new Track(0.36f).Tone(Wave.Sine, 1245, 1270, 0.34f, 0.22f).Tone(Wave.Sine, 1868, 1868, 0.22f, 0.12f, 0.07f); break;
                case Sound.GlintFast: t = new Track(0.4f).Tone(Wave.Sine, 1660, 1693, 0.34f, 0.22f).Tone(Wave.Sine, 2490, 2490, 0.22f, 0.12f, 0.07f).Tone(Wave.Sine, 1660, 1660, 0.2f, 0.16f, 0.17f); break;
                case Sound.Dry: t = new Track(0.05f).Hiss(Filter.High, 4000, 3000, 0.03f, 0.35f); break;
                case Sound.Reload:
                    t = new Track(0.8f);
                    for (var i = 0; i < 3; i++) t.Hiss(Filter.Band, 1500 + i * 500, 900, 0.07f, 0.5f, i * 0.275f, 3);
                    for (var i = 0; i < 9; i++) t.Hiss(Filter.Band, 3200, 2600, 0.02f, 0.16f, 0.32f + i * 0.045f, 6);
                    break;
                case Sound.ReloadDone: t = new Track(0.12f).Hiss(Filter.Band, 2400, 1300, 0.06f, 0.6f, 0, 3).Tone(Wave.Triangle, 620, 930, 0.09f, 0.16f); break;
                case Sound.BoatGold: t = new Track(1.45f).Tone(Wave.Saw, 70, 165, 1.4f, 0.09f, 0, 0.5f).Chord(Wave.Triangle, new[] { 784f, 988, 1175 }, 0.2f, 0.14f, 0.09f); break;
                case Sound.BoatHorn: t = new Track(1.15f).Chord(Wave.Saw, new[] { 131f, 165, 196 }, 1.1f, 0.1f, 0, 0.08f); break;
                case Sound.Gold: t = new Track(0.55f).Chord(Wave.Triangle, new[] { 784f, 988, 1175, 1568 }, 0.32f, 0.24f, 0.065f); break;
                case Sound.Explosion: t = new Track(0.95f).Hiss(Filter.Low, 2200, 60, 0.9f, 1.3f).Tone(Wave.Sine, 130, 28, 0.7f, 1).Hiss(Filter.Band, 700, 200, 0.6f, 0.5f, 0.12f); break;
                case Sound.Final: t = new Track(0.45f).Chord(Wave.Square, new[] { 523f, 523, 784 }, 0.16f, 0.09f, 0.13f); break;
                case Sound.Count: t = new Track(0.18f).Tone(Wave.Triangle, 440, 440, 0.16f, 0.32f); break;
                case Sound.Go: t = new Track(0.47f).Tone(Wave.Triangle, 880, 880, 0.45f, 0.32f); break;
                case Sound.Click: t = new Track(0.08f).Tone(Wave.Triangle, 520, 700, 0.06f, 0.16f); break;
                case Sound.Throw: t = new Track(0.3f).Hiss(Filter.Band, 500, 1700, 0.24f, 0.4f, 0, 2).Hiss(Filter.Band, 3400, 2800, 0.03f, 0.3f, 0, 5); break;
                case Sound.Burst: t = new Track(0.8f).Hiss(Filter.Low, 3200, 110, 0.6f, 1.3f).Tone(Wave.Sine, 170, 38, 0.45f, 1).Hiss(Filter.Band, 1400, 420, 0.5f, 0.5f, 0.06f); break;
                case Sound.Boom: t = new Track(1.6f).Hiss(Filter.Low, 420, 45, 1.5f, 1.1f, 0, 0.7f).Tone(Wave.Sine, 62, 26, 1.1f, 0.9f, 0, 0.02f); break;
                case Sound.Step: t = new Track(0.12f).Hiss(Filter.Low, 620, 160, 0.1f, 0.8f).Tone(Wave.Sine, 130, 62, 0.08f, 0.5f); break;
                case Sound.Wipe:
                    t = new Track(1.1f);
                    for (var i = 0; i < 4; i++) t.Hiss(Filter.Band, i % 2 == 0 ? 900 : 1500, i % 2 == 0 ? 1700 : 800, 0.24f, 0.3f, i * 0.26f, 1.4f);
                    break;
                case Sound.Spin: t = new Track(1.3f).Tone(Wave.Saw, 85, 520, 1.25f, 0.12f, 0, 0.3f).Tone(Wave.Square, 170, 1040, 1.25f, 0.035f, 0, 0.4f).Hiss(Filter.Band, 500, 2400, 1.2f, 0.16f, 0, 3); break;
                case Sound.Fuse: t = new Track(1.05f).Hiss(Filter.High, 3800, 6200, 1.0f, 0.5f, 0, 1.2f).Hiss(Filter.High, 5200, 5200, 0.5f, 0.45f, 0.5f).Tone(Wave.Triangle, 700, 1500, 1.0f, 0.05f, 0, 0.3f); break;
                case Sound.Blast:
                    // The crack, the thump, a second blast, then a long roll across the water with bits coming down.
                    t = new Track(4.2f).Hiss(Filter.High, 5000, 1200, 0.12f, 0.9f).Hiss(Filter.Low, 3600, 60, 1.5f, 2.2f).Tone(Wave.Sine, 95, 22, 1.4f, 1.7f)
                        .Hiss(Filter.Low, 2400, 55, 1.2f, 1.5f, 0.45f).Tone(Wave.Sine, 80, 24, 1.0f, 1.1f, 0.45f).Hiss(Filter.Low, 300, 40, 3.8f, 1.6f, 0.3f, 0.7f);
                    for (var i = 0; i < 9; i++) t.Hiss(Filter.Band, 900 + i * 170, 500, 0.12f, 0.22f, 1.1f + i * 0.21f, 2);
                    break;
                case Sound.Roll: t = new Track(0.42f).Hiss(Filter.Low, 900, 140, 0.16f, 0.9f).Tone(Wave.Sine, 105, 48, 0.14f, 0.7f).Hiss(Filter.Band, 1300, 600, 0.3f, 0.28f, 0.06f, 1.4f); break;
                case Sound.Slide: t = new Track(0.55f).Hiss(Filter.Band, 1500, 500, 0.5f, 0.5f, 0, 1.1f).Hiss(Filter.Low, 500, 150, 0.4f, 0.4f); break;
                case Sound.Turret: t = new Track(0.17f).Hiss(Filter.Band, 1900, 420, 0.10f, 0.75f).Tone(Wave.Triangle, 210, 62, 0.11f, 0.8f).Hiss(Filter.High, 4200, 2600, 0.05f, 0.16f, 0.04f); break;
                case Sound.Overheat: t = new Track(1.3f).Hiss(Filter.High, 3600, 2200, 1.25f, 0.42f, 0, 1.2f).Tone(Wave.Square, 620, 590, 0.12f, 0.07f).Tone(Wave.Square, 620, 590, 0.12f, 0.07f, 0.18f); break;
                case Sound.RadioOn: t = new Track(0.30f).Hiss(Filter.Band, 1900, 1700, 0.16f, 0.4f, 0, 3).Tone(Wave.Sine, 1180, 1180, 0.05f, 0.14f, 0.05f).Tone(Wave.Sine, 1560, 1560, 0.09f, 0.14f, 0.11f); break;
                case Sound.RadioOff: t = new Track(0.20f).Tone(Wave.Sine, 980, 940, 0.05f, 0.09f).Hiss(Filter.Band, 2100, 1300, 0.15f, 0.3f, 0.03f, 3); break;
                case Sound.Order: t = new Track(0.6f).Chord(Wave.Triangle, new[] { 392f, 392, 587 }, 0.24f, 0.2f, 0.11f); break;
                case Sound.OrderDone: t = new Track(0.9f).Chord(Wave.Triangle, new[] { 587f, 784, 988, 1175 }, 0.4f, 0.22f, 0.08f); break;
                case Sound.Healed: t = new Track(0.5f).Chord(Wave.Sine, new[] { 523f, 784, 1047 }, 0.34f, 0.24f, 0.07f); break;
                case Sound.Move: t = new Track(0.8f).Tone(Wave.Square, 2350, 2250, 0.16f, 0.07f).Tone(Wave.Square, 2350, 2500, 0.42f, 0.08f, 0.22f).Hiss(Filter.Band, 2600, 2300, 0.6f, 0.14f, 0, 5); break;
                case Sound.Win: t = new Track(1f).Chord(Wave.Triangle, new[] { 523f, 659, 784, 1047 }, 0.5f, 0.24f, 0.14f); break;
                default: t = new Track(1f).Chord(Wave.Triangle, new[] { 392f, 330, 262, 196 }, 0.5f, 0.24f, 0.14f); break;
            }
            return t.Clip(sound.ToString());
        }

        /// <summary>Hit chime that climbs a pentatonic scale as the streak grows.</summary>
        public static AudioClip Note(int step, bool head)
        {
            var scale = new[] { 0, 3, 5, 7, 10 };
            var f = 440 * Mathf.Pow(2, (scale[step % 5] + 12 * (step / 5)) / 12f);
            var t = new Track(0.3f).Tone(Wave.Triangle, f, f, 0.16f, 0.3f);
            if (head) t.Tone(Wave.Triangle, f * 1.5f, f * 1.5f, 0.22f, 0.26f, 0.055f).Tone(Wave.Sine, f * 3, f * 3, 0.18f, 0.1f, 0.055f);
            return t.Clip("Hit");
        }

        public static AudioClip Sea()
        {
            const int seconds = 12;
            var data = new float[seconds * Rate];
            var random = new System.Random(5);
            float low = 0, last = 0;
            for (var i = 0; i < data.Length; i++)
            {
                low += ((float)random.NextDouble() * 2 - 1 - low) * 0.1f;
                last += (low - last) * 0.25f;
                data[i] = last * (0.55f + 0.3f * Mathf.Sin(i / (float)data.Length * 4 * Mathf.PI));
            }
            for (int i = 0, n = Rate / 2; i < n; i++) data[i] = Mathf.Lerp(data[data.Length - n + i], data[i], i / (float)n);
            var clip = AudioClip.Create("Sea", data.Length - Rate / 2, 1, Rate, false);
            Array.Resize(ref data, data.Length - Rate / 2);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>A four-bar loop. Intensity 0 is the title, 1 the round, 2 the final ten seconds.</summary>
        public static AudioClip Music(int intensity)
        {
            var beat = 60f / (intensity == 2 ? 138 : 108) / 4;
            var t = new Track(beat * 64, true);
            float Hz(int midi) => 440 * Mathf.Pow(2, (midi - 69) / 12f);
            for (var step = 0; step < 64; step++)
            {
                int s = step % 16, bar = step / 16, root = new[] { 45, 41, 48, 43 }[bar], third = bar == 0 ? 3 : 4;
                var chord = new[] { 0, third, 7, 12, 7, third, 12, bar == 0 ? 15 : 16 };
                var at = step * beat;
                if (intensity > 0)
                {
                    if (s % 4 == 0) t.Tone(Wave.Sine, 140, 42, 0.17f, 0.85f, at);
                    if (s % 8 == 4) t.Hiss(Filter.Band, 1800, 1200, 0.13f, 0.42f, at);
                    if (s % 2 == 0) t.Hiss(Filter.High, 7000, 6000, s % 4 == 2 ? 0.07f : 0.025f, 0.12f, at);
                    if (s == 0 || s == 3 || s == 6 || s == 8 || s == 11 || s == 14) t.Tone(Wave.Saw, Hz(root - 12), Hz(root - 12), 0.15f, 0.26f, at);
                }
                if (s == 0) foreach (var k in new[] { 0, third, 7 }) t.Tone(Wave.Triangle, Hz(root + 12 + k), Hz(root + 12 + k), beat * 15.6f, 0.085f, at, 0.25f);
                if (intensity != 2 && s % 2 != 0) continue;
                var n = Hz(root + 24 + chord[(intensity == 2 ? step : step / 2) % 8]);
                t.Tone(Wave.Triangle, n, n, 0.17f, intensity == 0 ? 0.08f : 0.11f, at);
            }
            return t.Clip("Music");
        }
    }
}
