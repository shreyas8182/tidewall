import type { Vector3 } from 'three';
import { CONFIG } from '../config';
import type { Round } from '../game/Round';
import type { BoatType } from '../game/types';
import { drawing, el, points } from './dom';

type Tone = 'info' | 'bad' | 'gold';
const restart = (node: Element, name = 'go') => { node.classList.remove(name); void (node as HTMLElement).offsetWidth; node.classList.add(name); };

/** Everything drawn over the canvas during a round. */
export class Hud {
  readonly root: HTMLElement;
  readonly viewButton = el('button', { class: 'chip', tabindex: -1, 'aria-label': 'Switch camera view' }, 'VIEW');
  readonly muteButton = el('button', { class: 'chip', tabindex: -1 }, 'SOUND');
  readonly peekButton = el('button', { class: 'peek', tabindex: -1, hidden: true }, 'PEEK');
  private readonly pips = Array.from({ length: CONFIG.player.health }, () => el('i'));
  private readonly rounds = Array.from({ length: CONFIG.player.ammo }, () => el('i'));
  private readonly score = el('div', { class: 'score num' }, '0');
  private readonly mult = el('b', { class: 'num' }, 'x1');
  private readonly multBar = el('i');
  private readonly combo = el('div', { class: 'combo' }, this.mult, el('span', {}, this.multBar));
  private readonly timer = el('div', { class: 'timer num', role: 'timer' }, '1:30');
  private readonly ammoText = el('p');
  private readonly ammo = el('div', { class: 'ammo' }, this.ammoText, el('div', {}, ...this.rounds));
  private readonly cross = el('div', { class: 'cross' }, ...[0, 90, 180, 270].map((a) => el('i', { style: `--a:${a}deg` })), drawing('<svg viewBox="0 0 58 58"><circle cx="29" cy="29" r="25" pathLength="1" stroke-dasharray="0 1"/></svg>') as unknown as Node);
  private readonly ring = this.cross.querySelector('circle')!;
  private readonly marker = el('div', { class: 'marker' }, ...[45, 135, 225, 315].map((a) => el('i', { style: `--a:${a}deg` })));
  private readonly call = el('div', { class: 'callout', role: 'status' });
  private readonly boat = el('div', { class: 'alert' });
  private readonly counter = el('div', { class: 'count' });
  private readonly visor = el('canvas', { class: 'visor' });
  private readonly paint = this.visor.getContext('2d')!;
  private blots: { x: number; y: number; r: number; color: string; age: number; seeds: number[] }[] = [];
  private shownScore = 0;
  private alertLeft = 0;
  private aimX = 0;
  private aimY = 0;

  constructor(parent: HTMLElement) {
    this.root = el('div', { class: 'hud', hidden: true }, this.visor,
      el('div', { class: 'tl' }, el('div', { class: 'pips', role: 'img', 'aria-label': 'Health' }, ...this.pips), this.score, this.combo),
      this.timer, el('div', { class: 'tr' }, this.muteButton, this.viewButton), this.ammo, this.boat, this.call, this.cross, this.marker, this.counter, this.peekButton);
    parent.append(this.root);
  }
  show(on: boolean): void { this.root.hidden = !on; }
  setMuted(m: boolean): void { this.muteButton.textContent = m ? 'MUTED' : 'SOUND'; }
  count(text: string): void { this.counter.replaceChildren(...(text ? [el('b', {}, text)] : [])); }

  reset(): void {
    this.shownScore = 0; this.blots = []; this.alertLeft = 0; this.boat.classList.remove('on'); this.call.classList.remove('go'); this.marker.className = 'marker'; this.combo.classList.remove('lost'); this.count('');
    this.root.querySelectorAll('.pop').forEach((p) => p.remove());
    this.paint.clearRect(0, 0, this.visor.width, this.visor.height);
  }
  moveCross(x: number, y: number): void { this.aimX = (x + 1) / 2 * innerWidth; this.aimY = (1 - y) / 2 * innerHeight; }

  update(round: Round, dt: number): void {
    const p = round.player, s = round.scoring;
    this.pips.forEach((n, i) => n.classList.toggle('off', i >= p.health));
    this.rounds.forEach((n, i) => n.classList.toggle('off', i >= p.ammo));
    const text = p.reloading ? 'Reloading' : p.ammo === 0 ? 'Duck to reload' : p.ammo <= 2 ? 'Low ammo' : '';
    if (this.ammoText.textContent !== text) this.ammoText.textContent = text;
    this.ammo.classList.toggle('empty', p.ammo === 0);
    this.shownScore = Math.abs(s.score - this.shownScore) < 2 ? s.score : this.shownScore + (s.score - this.shownScore) * Math.min(1, dt * 14);
    this.score.textContent = points(this.shownScore);
    this.combo.classList.toggle('on', s.multiplier > 1);
    this.mult.textContent = `x${s.multiplier}`;
    this.multBar.style.transform = `scaleX(${(s.multiplier - 1) / (CONFIG.score.comboMax - 1)})`;
    const left = Math.ceil(round.timeLeft - 1e-6);
    this.timer.textContent = `${Math.floor(left / 60)}:${String(left % 60).padStart(2, '0')}`;
    this.timer.classList.toggle('late', round.timeLeft <= CONFIG.round.finalPhase && !round.over);
    const at = `translate(${this.aimX}px, ${this.aimY}px)`;
    this.cross.style.transform = at; this.marker.style.transform = at;
    this.cross.classList.toggle('low', !p.isUp);
    this.cross.style.setProperty('--gap', `${(1 - p.peek) * 9}px`);
    this.ring.setAttribute('stroke-dasharray', `${p.reloading ? 1 - p.reloadLeft / CONFIG.player.reloadTime : 0} 1`);
    if ((this.alertLeft -= dt) <= 0) this.boat.classList.remove('on');
    if (this.blots.length) this.drawVisor(dt);
  }

  popup(at: Vector3, value: number, tag: string, risk: boolean): void {
    if (at.z > 1) return;
    const n = el('div', { class: 'pop num', style: `left:${(at.x + 1) * 50}%;top:${(1 - at.y) * 50}%` }, `+${points(value)}`, (tag || risk) && el('small', {}, [tag, risk && 'RISK'].filter(Boolean).join(' ')));
    n.addEventListener('animationend', () => n.remove());
    this.root.append(n);
  }
  hitMarker(down: boolean, head: boolean): void { this.marker.className = `marker${down ? ' down' : ''}${head ? ' head' : ''}`; restart(this.marker); }
  callout(text: string, tone: Tone): void { this.call.textContent = text; this.call.className = `callout ${tone}`; restart(this.call); }
  alert(title: string, detail: string, type: BoatType): void { this.boat.className = `alert on ${type}`; this.boat.replaceChildren(el('b', {}, title), el('span', {}, detail)); this.alertLeft = 4; }
  comboLost(): void { restart(this.combo, 'lost'); }
  playerHit(health: number): void { this.callout(health === 1 ? 'Hit. One left' : 'Hit', 'bad'); }

  /** Paint on your goggles. It runs, then clears; it stays near the edges so aim is never blocked. */
  visorSplat(color: number, light: boolean): void {
    const hex = `#${color.toString(16).padStart(6, '0')}`, n = light ? 2 : 4;
    for (let i = 0; i < n; i++) {
      const a = Math.random() * Math.PI * 2, k = 0.8 + Math.random() * 0.25;
      this.blots.push({ x: 0.5 + Math.cos(a) * 0.5 * k, y: 0.5 + Math.sin(a) * 0.5 * k, r: 0.05 + Math.random() * 0.085, color: hex, age: 0, seeds: Array.from({ length: 14 }, Math.random) });
    }
  }
  private drawVisor(dt: number): void {
    const c = this.visor, x = this.paint, w = (c.width = Math.round(innerWidth / 1.5)), h = (c.height = Math.round(innerHeight / 1.5));
    this.blots = this.blots.filter((b) => (b.age += dt) < 2.6);
    for (const b of this.blots) {
      const r = b.r * h * Math.min(1, 0.6 + b.age * 6), px = b.x * w, py = b.y * h;
      x.globalAlpha = 0.88 * Math.min(1, (2.6 - b.age) * 1.1); x.fillStyle = x.strokeStyle = b.color; x.lineCap = 'round';
      x.beginPath(); x.arc(px, py, r * 0.72, 0, 7); x.fill();
      b.seeds.forEach((s, i) => {
        const a = (i / b.seeds.length) * 6.283 + s, l = r * (0.7 + s * 0.8);
        x.lineWidth = r * (0.1 + s * 0.24); x.beginPath(); x.moveTo(px, py); x.lineTo(px + Math.cos(a) * l, py + Math.sin(a) * l); x.stroke();
        if (i % 4 === 0) { const d = Math.max(0, b.age - 0.15) * h * 0.075 * (0.4 + s); x.lineWidth = r * 0.13; x.beginPath(); x.moveTo(px + (s - 0.5) * r, py + r * 0.4); x.lineTo(px + (s - 0.5) * r, py + r * 0.6 + d); x.stroke(); }
      });
    }
  }
}
