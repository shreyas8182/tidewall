import { CONFIG } from '../config';
import type { BoatType } from '../game/types';

const KEY = 'tidewall.muted';
/** Every sound is synthesised here, so there are no audio files to license. */
export class Sfx {
  muted = false;
  private ctx: AudioContext | null = null;
  private out!: GainNode;
  private music!: GainNode;
  private noise!: AudioBuffer;
  private timer = 0;
  private nextBeat = 0;
  private step = 0;
  private bpm: number = CONFIG.audio.bpm;
  private intensity = 0;

  constructor() { try { this.muted = localStorage.getItem(KEY) === '1'; } catch { /* sound on */ } }

  /** Browsers only allow sound after a key or click, so call this from one. */
  unlock(): void {
    if (this.ctx) { if (this.ctx.state === 'suspended') void this.ctx.resume(); return; }
    try { this.ctx = new AudioContext(); } catch { return; }
    const c = this.ctx, limiter = c.createDynamicsCompressor();
    limiter.threshold.value = -12; limiter.ratio.value = 8; limiter.connect(c.destination);
    this.out = c.createGain(); this.out.gain.value = this.muted ? 0 : CONFIG.audio.master; this.out.connect(limiter);
    this.music = c.createGain(); this.music.gain.value = 0; this.music.connect(this.out);
    this.noise = c.createBuffer(1, c.sampleRate * 2, c.sampleRate);
    const d = this.noise.getChannelData(0); for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
    this.sea();
  }
  toggleMute(): boolean {
    this.muted = !this.muted;
    try { localStorage.setItem(KEY, this.muted ? '1' : '0'); } catch { /* not remembered */ }
    if (this.ctx) this.out.gain.setTargetAtTime(this.muted ? 0 : CONFIG.audio.master, this.ctx.currentTime, 0.02);
    return this.muted;
  }
  suspend(on: boolean): void { if (this.ctx) void (on ? this.ctx.suspend() : this.ctx.resume()); }

  private sea(): void {
    const c = this.ctx!, s = c.createBufferSource(), f = c.createBiquadFilter(), g = c.createGain(), lfo = c.createOscillator(), depth = c.createGain();
    s.buffer = this.noise; s.loop = true; f.type = 'lowpass'; f.frequency.value = 520; g.gain.value = 0.055; lfo.frequency.value = 0.13; depth.gain.value = 0.03;
    lfo.connect(depth).connect(g.gain); s.connect(f).connect(g).connect(this.out); s.start(); lfo.start();
  }
  private tone(type: OscillatorType, from: number, to: number, time: number, gain: number, o: { at?: number; pan?: number; attack?: number; dest?: AudioNode } = {}): void {
    const c = this.ctx; if (!c) return;
    const t = o.at ?? c.currentTime, osc = c.createOscillator(), g = c.createGain(), p = c.createStereoPanner();
    osc.type = type; osc.frequency.setValueAtTime(from, t); osc.frequency.exponentialRampToValueAtTime(Math.max(1, to), t + time);
    g.gain.setValueAtTime(0.0001, t); g.gain.linearRampToValueAtTime(gain, t + (o.attack ?? 0.003)); g.gain.exponentialRampToValueAtTime(0.0001, t + time);
    p.pan.value = o.pan ?? 0; osc.connect(g).connect(p).connect(o.dest ?? this.out); osc.start(t); osc.stop(t + time + 0.02);
  }
  private hiss(type: BiquadFilterType, from: number, to: number, time: number, gain: number, o: { at?: number; pan?: number; q?: number; dest?: AudioNode } = {}): void {
    const c = this.ctx; if (!c) return;
    const t = o.at ?? c.currentTime, s = c.createBufferSource(), f = c.createBiquadFilter(), g = c.createGain(), p = c.createStereoPanner();
    s.buffer = this.noise; f.type = type; f.Q.value = o.q ?? 0.8; f.frequency.setValueAtTime(from, t); f.frequency.exponentialRampToValueAtTime(to, t + time);
    g.gain.setValueAtTime(gain, t); g.gain.exponentialRampToValueAtTime(0.0001, t + time); p.pan.value = o.pan ?? 0;
    s.connect(f).connect(g).connect(p).connect(o.dest ?? this.out); s.start(t, Math.random()); s.stop(t + time + 0.02);
  }
  private get now(): number { return this.ctx?.currentTime ?? 0; }

  shoot(): void { this.hiss('bandpass', 2600, 700, 0.09, 0.8); this.tone('triangle', 340, 90, 0.08, 0.6); this.hiss('highpass', 5000, 3000, 0.12, 0.12, { at: this.now + 0.03 }); }
  rivalShot(pan: number): void { this.hiss('bandpass', 1500, 420, 0.12, 0.65, { pan }); this.tone('triangle', 230, 60, 0.11, 0.5, { pan }); }
  splat(pan: number, k: number): void { this.hiss('lowpass', 1900, 260, 0.14, 0.7 * k, { pan }); this.tone('sine', 190, 70, 0.1, 0.4 * k, { pan }); }
  splash(pan: number): void { this.hiss('bandpass', 900, 2600, 0.22, 0.14, { pan }); }
  clang(pan: number): void { for (const f of [523, 1187, 1973, 2741]) this.tone('square', f, f * 0.985, 0.24, 0.055, { pan }); this.hiss('highpass', 3000, 2000, 0.05, 0.3, { pan }); }
  wall(): void { this.hiss('lowpass', 1300, 180, 0.2, 0.75); this.tone('sine', 120, 45, 0.16, 0.6); }
  hurt(): void { this.hiss('lowpass', 900, 120, 0.32, 1); this.tone('sawtooth', 190, 55, 0.3, 0.35); }
  hit(streak: number, head: boolean): void {
    const scale = [0, 3, 5, 7, 10], n = Math.min(streak, 11), f = 440 * 2 ** ((scale[n % 5]! + 12 * Math.floor(n / 5)) / 12);
    this.tone('triangle', f, f, 0.16, 0.3); if (head) { this.tone('triangle', f * 1.5, f * 1.5, 0.22, 0.26, { at: this.now + 0.055 }); this.tone('sine', f * 3, f * 3, 0.18, 0.1, { at: this.now + 0.055 }); }
  }
  comboLost(): void { this.tone('triangle', 330, 165, 0.24, 0.2); }
  glint(pan: number, fast: boolean): void { const f = fast ? 1660 : 1245; this.tone('sine', f, f * 1.02, 0.34, 0.22, { pan }); this.tone('sine', f * 1.5, f * 1.5, 0.22, 0.12, { pan, at: this.now + 0.07 }); if (fast) this.tone('sine', f, f, 0.2, 0.16, { pan, at: this.now + 0.17 }); }
  dry(): void { this.hiss('highpass', 4000, 3000, 0.03, 0.35); }
  reload(): void { [0, 0.28, 0.55].forEach((d, i) => this.hiss('bandpass', 1500 + i * 500, 900, 0.07, 0.5, { at: this.now + d, q: 3 })); for (let i = 0; i < 9; i++) this.hiss('bandpass', 3200, 2600, 0.02, 0.16, { at: this.now + 0.32 + i * 0.045, q: 6 }); }
  reloadDone(): void { this.hiss('bandpass', 2400, 1300, 0.06, 0.6, { q: 3 }); this.tone('triangle', 620, 930, 0.09, 0.16); }
  boat(type: BoatType): void {
    if (type === 'gold') { this.tone('sawtooth', 70, 165, 1.4, 0.09, { attack: 0.5 }); [784, 988, 1175].forEach((f, i) => this.tone('triangle', f, f, 0.2, 0.14, { at: this.now + i * 0.09 })); }
    else for (const f of type === 'barge' ? [98, 123] : [131, 165, 196]) { this.tone('sawtooth', f, f * 0.99, 1.1, 0.1, { attack: 0.08 }); }
  }
  gold(): void { [784, 988, 1175, 1568].forEach((f, i) => this.tone('triangle', f, f, 0.32, 0.24, { at: this.now + i * 0.065 })); }
  explosion(): void { this.hiss('lowpass', 2200, 60, 0.9, 1.3); this.tone('sine', 130, 28, 0.7, 1); this.hiss('bandpass', 700, 200, 0.6, 0.5, { at: this.now + 0.12 }); }
  final(): void { [523, 523, 784].forEach((f, i) => this.tone('square', f, f, 0.16, 0.09, { at: this.now + i * 0.13 })); this.bpm = CONFIG.audio.finalBpm; this.intensity = 2; }
  count(go: boolean): void { this.tone('triangle', go ? 880 : 440, go ? 880 : 440, go ? 0.45 : 0.16, 0.32); }
  click(): void { this.tone('triangle', 520, 700, 0.06, 0.16); }
  end(survived: boolean): void { (survived ? [523, 659, 784, 1047] : [392, 330, 262, 196]).forEach((f, i) => this.tone('triangle', f, f, 0.5, 0.24, { at: this.now + i * 0.14 })); }

  /** 0 sets title music, 1 the round, 2 the final ten seconds. */
  startMusic(intensity: number): void {
    if (!this.ctx) return;
    this.intensity = intensity; this.bpm = CONFIG.audio.bpm; this.music.gain.setTargetAtTime(intensity === 0 ? 0.3 : 0.5, this.now, 0.3);
    if (this.timer) return;
    this.nextBeat = this.now + 0.05; this.step = 0;
    this.timer = window.setInterval(() => this.schedule(), 40);
  }
  stopMusic(): void { clearInterval(this.timer); this.timer = 0; if (this.ctx) this.music.gain.setTargetAtTime(0, this.now, 0.15); }

  private schedule(): void {
    const c = this.ctx; if (!c || c.state !== 'running') return;
    if (this.nextBeat < c.currentTime - 0.3) this.nextBeat = c.currentTime + 0.03;
    while (this.nextBeat < c.currentTime + 0.14) {
      const t = this.nextBeat, s = this.step % 16, bar = Math.floor(this.step / 16) % 4, root = [45, 41, 48, 43][bar]!, dest = this.music, hz = (m: number) => 440 * 2 ** ((m - 69) / 12);
      const third = bar === 0 ? 3 : 4, chord = [0, third, 7, 12, 7, third, 12, 16 - (bar === 0 ? 1 : 0)];
      if (this.intensity > 0) {
        if (s % 4 === 0) this.tone('sine', 140, 42, 0.17, 0.85, { at: t, dest });
        if (s % 8 === 4) { this.hiss('bandpass', 1800, 1200, 0.13, 0.42, { at: t, dest }); }
        if (s % 2 === 0) this.hiss('highpass', 8000, 7000, s % 4 === 2 ? 0.07 : 0.025, 0.16, { at: t, dest });
        if ([0, 3, 6, 8, 11, 14].includes(s)) this.tone('sawtooth', hz(root - 12), hz(root - 12), 0.15, 0.26, { at: t, dest });
      }
      if (s === 0) for (const k of [0, third, 7]) this.tone('triangle', hz(root + 12 + k), hz(root + 12 + k), 60 / this.bpm * 3.9, 0.085, { at: t, dest, attack: 0.25 });
      if (this.intensity === 2 || s % 2 === 0) { const n = hz(root + 24 + chord[(this.step >> (this.intensity === 2 ? 0 : 1)) % 8]!); this.tone('triangle', n, n, 0.17, this.intensity === 0 ? 0.08 : 0.11, { at: t, dest, pan: s % 4 < 2 ? -0.35 : 0.35 }); }
      this.step++; this.nextBeat += 60 / this.bpm / 4;
    }
  }
}
