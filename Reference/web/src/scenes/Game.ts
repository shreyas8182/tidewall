import { CONFIG } from '../config';
import { Round } from '../game/Round';
import { drawing, el } from '../ui/dom';
import type { App, Scene } from './App';
import { Results } from './Results';
import { Title } from './Title';

const STEP = 1 / 120;
const pic = (body: string) => drawing(`<svg viewBox="0 0 240 130" aria-hidden="true"><rect width="240" height="78" fill="#e9a667"/><circle cx="178" cy="66" r="24" fill="#fff0c9"/><rect y="70" width="240" height="60" fill="#1d6b78"/>${body}</svg>`);
const wall = '<path d="M0 98h240v32H0z" fill="#9b978f"/><path d="M0 98h240v5H0z" fill="#c9c4b9"/>';
const rival = (x: number, y: number) => `<g transform="translate(${x} ${y})"><path d="M-17 34c0-16 6-21 17-21s17 5 17 21z" fill="#d9742b"/><circle r="12" fill="#2b2e33"/><path d="M-9-3h18v6h-18z" fill="#ffa03a"/></g><path d="M${x - 24} ${y + 24}h48v26h-48z" fill="#7b4c2a"/>`;

type Phase = 'howto' | 'count' | 'play' | 'ending';

export class Game implements Scene {
  private round = new Round();
  private phase: Phase = 'howto';
  private overlay: HTMLElement | null = null;
  private paused = false;
  private left = 0;
  private counted = 0;
  private carry = 0;
  private bar: HTMLElement | null = null;
  private readonly holds = new Set<string>();
  private readonly abort = new AbortController();
  private endReason: 'time' | 'health' = 'time';

  constructor(private readonly app: App, private readonly showHowTo: boolean) {}

  enter(): void {
    const { hud, cameras, view, stage } = this.app, on = { signal: this.abort.signal }, canvas = stage.renderer.domElement;
    view.reset(); hud.reset(); hud.show(true); cameras.shakeScale = shakeOn ? 1 : 0; hud.setMuted(this.app.sfx.muted);
    this.app.aim.set(0, 0);
    document.body.classList.add('aiming');

    // Only presses that land on the canvas shoot, so HUD buttons can never fire a shot.
    canvas.addEventListener('mousedown', (e) => {
      if (e.button === 2) this.hold('mouse', true);
      else if (e.button === 0) { this.point(e.clientX, e.clientY); this.shoot(); }
    }, on);
    addEventListener('mouseup', (e) => { if (e.button === 2) this.hold('mouse', false); }, on);
    addEventListener('mousemove', (e) => {
      this.point(e.clientX, e.clientY);
      if (this.holds.has('mouse') && !(e.buttons & 2)) this.hold('mouse', false); // released outside the window
    }, on);
    canvas.addEventListener('touchstart', (e) => { e.preventDefault(); hud.peekButton.hidden = false; const t = e.changedTouches[0]!; this.point(t.clientX, t.clientY); this.shoot(); }, { ...on, passive: false });
    canvas.addEventListener('touchmove', (e) => { e.preventDefault(); const t = e.targetTouches[0]!; this.point(t.clientX, t.clientY); }, { ...on, passive: false });
    hud.peekButton.hidden = !matchMedia('(pointer: coarse)').matches;
    hud.peekButton.addEventListener('pointerdown', (e) => { e.preventDefault(); hud.peekButton.setPointerCapture(e.pointerId); this.hold('touch', true); hud.peekButton.classList.add('on'); }, on);
    for (const n of ['pointerup', 'pointercancel']) hud.peekButton.addEventListener(n, () => { this.hold('touch', false); hud.peekButton.classList.remove('on'); }, on);
    hud.viewButton.addEventListener('click', () => { cameras.toggle(); hud.viewButton.blur(); }, on);
    hud.muteButton.addEventListener('click', () => { hud.setMuted(this.app.sfx.toggleMute()); hud.muteButton.blur(); }, on);

    if (this.showHowTo) this.howTo(); else this.countdown();
  }
  exit(): void { this.abort.abort(); this.overlay?.remove(); document.body.classList.remove('aiming'); this.app.hud.show(false); this.app.sfx.stopMusic(); }

  private point(x: number, y: number): void { this.app.aim.set((x / innerWidth) * 2 - 1, 1 - (y / innerHeight) * 2); }
  private get live(): boolean { return this.phase === 'play' && !this.paused; }
  private hold(source: string, on: boolean): void {
    if (on) this.holds.add(source); else this.holds.delete(source);
    this.round.player.setPeek(this.live && this.holds.size > 0);
  }
  private shoot(): void {
    if (!this.live) return;
    this.app.view.aim.copy(this.app.aim);
    this.app.view.fire(this.round);
  }

  private show(node: HTMLElement): void { this.overlay?.remove(); this.overlay = node; this.app.ui.append(node); document.body.classList.remove('aiming'); }
  private hide(): void { this.overlay?.remove(); this.overlay = null; document.body.classList.add('aiming'); }

  private howTo(): void {
    this.phase = 'howto'; this.left = CONFIG.booth.howToSeconds; this.bar = el('i');
    const step = (art: Element, title: string, text: string) => el('div', {}, art, el('h3', {}, title), el('p', {}, text));
    this.show(el('div', { class: 'screen center' }, el('div', { class: 'card' }, el('h2', {}, 'How to play'),
      el('div', { class: 'steps' },
        step(pic(rival(120, 48) + wall + '<path d="M120 102l15 13h-9v10h-12v-10h-9z" fill="#0d7f8a"/>'), 'Hold Space to peek', 'Or hold the right mouse button. Let go to duck. You reload in cover.'),
        step(pic(rival(120, 48) + '<g stroke="#fff" stroke-width="3" fill="none"><circle cx="120" cy="48" r="17"/><path d="M120 22v14M120 60v14M94 48h14M132 48h14"/></g>' + wall), 'Click to shoot', 'Heads score double. Every hit in a row raises your multiplier.'),
        step(pic(rival(120, 48) + '<path d="M120 14l5 27 27 7-27 6-5 26-5-26-27-6 27-7z" fill="#fff3c4"/>' + wall), 'Duck on the glint', 'A flash and a chime mean a rival is about to fire. Hit them then for +50.')),
      el('div', { class: 'boats' }, el('span', {}, el('b', { style: 'color:#ffd257' }, 'Gold boat '), '500 points'), el('span', {}, el('b', { style: 'color:#ff7db6' }, 'Paint barge '), 'shoot the barrel to splat every exposed rival'), el('span', {}, el('b', { style: 'color:#ff8d7a' }, 'Ferry '), 'hit its flag to stop a Sharpshooter')),
      el('button', { class: 'primary', onclick: () => this.countdown() }, 'Start'), el('div', { class: 'bar' }, this.bar))));
  }
  private countdown(): void { this.hide(); this.phase = 'count'; this.left = CONFIG.round.countdown; this.counted = 0; this.app.sfx.unlock(); this.app.sfx.startMusic(1); }

  private pause(): void {
    if (this.paused || (this.phase !== 'play' && this.phase !== 'count')) return;
    this.paused = true; this.holds.clear(); this.round.player.setPeek(false); this.app.sfx.suspend(true);
    const resume = el('button', { class: 'primary', onclick: () => this.resume() }, 'Resume');
    const shake = el('button', { class: 'soft', onclick: () => { shakeOn = !shakeOn; this.app.cameras.shakeScale = shakeOn ? 1 : 0; shake.textContent = label(); } });
    const label = () => `Screen shake: ${shakeOn ? 'on' : 'off'}`; shake.textContent = label();
    this.show(el('div', { class: 'screen center' }, el('div', { class: 'card small' }, el('h2', {}, 'Paused'), el('div', { class: 'stack' }, resume, shake,
      el('button', { class: 'soft', onclick: () => { this.app.sfx.suspend(false); this.app.go(new Game(this.app, false)); } }, 'Restart round'),
      el('button', { class: 'soft', onclick: () => { this.app.sfx.suspend(false); this.app.go(new Title(this.app)); } }, 'Quit to title')))));
    resume.focus();
  }
  private resume(): void { this.paused = false; this.hide(); this.app.sfx.suspend(false); this.carry = 0; }
  blur(): void { this.holds.clear(); this.round.player.setPeek(false); this.pause(); }

  key(e: KeyboardEvent, down: boolean): boolean {
    if (e.code === 'Space') {
      if (this.paused) return false;
      if (this.phase === 'howto') { if (down && !e.repeat) this.countdown(); return true; }
      if (!e.repeat) this.hold('space', down);
      return true;
    }
    if (!down || e.repeat) return false;
    switch (e.code) {
      case 'Escape': if (this.paused) this.resume(); else if (this.phase === 'howto') this.app.go(new Title(this.app)); else this.pause(); return true;
      case 'KeyR': if (this.live) this.round.player.requestReload(); return true;
      case 'KeyV': this.app.cameras.toggle(); return true;
      case 'KeyM': this.app.hud.setMuted(this.app.sfx.toggleMute()); return true;
      case 'Enter': if (this.phase === 'howto') { this.countdown(); return true; } return false;
      default: return false;
    }
  }

  update(dt: number): void {
    const { view, hud, aim, sfx } = this.app;
    if (this.paused) return;
    view.aim.copy(aim); hud.moveCross(aim.x, aim.y);
    if (this.phase === 'howto') {
      this.left -= dt; this.bar!.style.transform = `scaleX(${Math.max(0, this.left / CONFIG.booth.howToSeconds)})`;
      if (this.left <= 0) this.countdown();
    } else if (this.phase === 'count') {
      const n = Math.ceil(this.left);
      if (n !== this.counted) { this.counted = n; hud.count(String(n)); sfx.count(false); }
      if ((this.left -= dt) <= 0) { this.phase = 'play'; hud.count(''); hud.callout('Go', 'gold'); sfx.count(true); this.hold('none', false); }
    } else if (this.phase === 'play') {
      this.carry += dt;
      for (; this.carry >= STEP && !this.round.over; this.carry -= STEP) this.round.step(STEP);
      const events = this.round.drain(), end = events.find((e) => e.type === 'end');
      view.handle(this.round, events);
      if (end?.type === 'end') {
        this.phase = 'ending'; this.left = 1.7; this.endReason = end.reason; this.round.player.setPeek(false);
        hud.callout(end.reason === 'time' ? 'Time' : 'You are out', end.reason === 'time' ? 'gold' : 'bad'); sfx.end(end.reason === 'time'); sfx.stopMusic();
      }
    } else if ((this.left -= dt) <= 0) { this.app.go(new Results(this.app, this.round.result(), this.endReason)); return; }
    hud.update(this.round, dt);
    view.update(dt, this.round);
  }
}
let shakeOn = !matchMedia('(prefers-reduced-motion: reduce)').matches;
