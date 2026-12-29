import { CONFIG } from '../config';
import { Bot } from '../game/Bot';
import { Round } from '../game/Round';
import { el, points } from '../ui/dom';
import type { Leaderboard } from '../storage/leaderboard';
import type { App, Scene } from './App';
import { Game } from './Game';

export function boardList(board: Leaderboard, highlight: number | null = null): HTMLElement {
  const list = board.list();
  return el('section', { class: 'board' }, el('h2', {}, 'Top ten'), el('ol', {}, ...Array.from({ length: CONFIG.booth.leaderboardSize }, (_, i) => {
    const e = list[i];
    return el('li', { class: e ? (highlight === i + 1 ? 'me' : '') : 'none' }, el('span', { class: 'num' }, String(i + 1)), el('b', {}, e?.initials ?? '---'), el('span', { class: 'num' }, e ? points(e.score) : '0'));
  })), !board.persistent && el('p', {}, 'Scores reset when this page closes, because browser storage is off.'));
}

/** Title screen over a live demo played by the bot. */
export class Title implements Scene {
  private root!: HTMLElement;
  private dialog: HTMLElement | null = null;
  private round = new Round();
  private bot = new Bot();
  private carry = 0;
  private clock = 0;
  private cut = 0;
  private readonly saved: App['cameras']['mode'];

  constructor(private readonly app: App) { this.saved = app.cameras.mode; }

  enter(): void {
    this.app.hud.show(false); this.app.view.reset(); this.app.sfx.startMusic(0);
    this.app.cameras.shakeScale = 0.4;
    this.render();
  }
  exit(): void { this.root.remove(); this.dialog?.remove(); this.app.cameras.setMode(this.saved); }

  private render(): void {
    this.root?.remove();
    const fullscreen = el('button', { class: 'soft', onclick: () => { void (document.fullscreenElement ? document.exitFullscreen() : document.documentElement.requestFullscreen?.())?.catch?.(() => {}); } }, 'Full screen');
    this.root = el('main', { class: 'screen title' },
      el('div', {}, el('h1', {}, 'TIDEWALL'),
        el('p', { class: 'pitch' }, 'Peek over the wall, splat the rivals, duck before they splat you. You have 90 seconds and five hits.'),
        el('div', { class: 'row' }, el('button', { class: 'primary', onclick: () => this.start() }, 'Play'), fullscreen),
        el('div', { class: 'keys' }, ...([['Space', 'peek'], ['Click', 'shoot'], ['R', 'reload'], ['V', 'view']] as const).map(([k, v]) => el('span', {}, el('kbd', {}, k), ` ${v}`)))),
      boardList(this.app.board));
    this.app.ui.append(this.root);
  }
  private start(): void { this.app.sfx.unlock(); this.app.sfx.click(); this.app.go(new Game(this.app, true)); }

  key(e: KeyboardEvent, down: boolean): boolean {
    if (!down || e.repeat) return false;
    if (this.dialog) { if (e.code === 'Escape') { this.closeDialog(); return true; } return false; }
    if (e.code === 'F9') { this.askClear(); return true; }
    if (e.code === 'Space' || e.code === 'Enter') { if (document.activeElement instanceof HTMLButtonElement) return false; this.start(); return true; }
    return false;
  }
  private askClear(): void {
    const cancel = el('button', { class: 'soft', onclick: () => this.closeDialog() }, 'Keep scores');
    this.dialog = el('div', { class: 'screen center', role: 'dialog', 'aria-modal': 'true' }, el('div', { class: 'card small' }, el('h2', {}, 'Clear the leaderboard?'),
      el('p', {}, `This removes all ${this.app.board.list().length} scores on this computer. It can't be undone.`),
      el('div', { class: 'stack' }, cancel, el('button', { class: 'primary', onclick: () => { this.app.board.clear(); this.closeDialog(); this.render(); } }, 'Clear scores'))));
    this.app.ui.append(this.dialog); cancel.focus();
  }
  private closeDialog(): void { this.dialog?.remove(); this.dialog = null; }

  update(dt: number): void {
    const { view, cameras } = this.app;
    this.clock += dt; this.cut += dt;
    if (this.cut > 14) { this.cut = 0; cameras.setMode(cameras.mode === 'first' ? 'third' : 'first'); }
    const t = this.bot.target, goal = t && view.locate(t.kind, t.id);
    const p = goal ? view.project(goal) : { x: Math.sin(this.clock * 0.5) * 0.35, y: Math.sin(this.clock * 0.8) * 0.08 };
    const k = 1 - Math.exp(-dt * 9);
    view.aim.x += (p.x - view.aim.x) * k; view.aim.y += (p.y - view.aim.y) * k;
    const close = !!goal && Math.hypot(p.x - view.aim.x, p.y - view.aim.y) < 0.02;
    this.carry += dt;
    for (; this.carry > 1 / 120; this.carry -= 1 / 120) {
      if (this.bot.step(this.round, 1 / 120, close)) view.fire(this.round, true);
      this.round.step(1 / 120);
      this.round.player.health = CONFIG.player.health; // the demo never dies
    }
    view.handle(this.round, this.round.drain(), true);
    view.update(dt, this.round);
    if (this.round.over) { this.round = new Round(); this.bot = new Bot(); view.reset(); }
  }
}
