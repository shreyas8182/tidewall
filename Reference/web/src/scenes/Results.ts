import { CONFIG } from '../config';
import type { RoundResult } from '../game/Round';
import { cleanInitials } from '../storage/leaderboard';
import { el, points } from '../ui/dom';
import type { App, Scene } from './App';
import { Game } from './Game';
import { boardList, Title } from './Title';

export class Results implements Scene {
  private root!: HTMLElement;
  private idle: number = CONFIG.booth.resultsIdle;
  private readonly abort = new AbortController();

  constructor(private readonly app: App, private readonly result: RoundResult, private readonly reason: 'time' | 'health') {}

  enter(): void {
    for (const n of ['pointermove', 'keydown', 'pointerdown']) addEventListener(n, () => { this.idle = CONFIG.booth.resultsIdle; }, { signal: this.abort.signal });
    this.render(null, this.app.board.qualifies(this.result.score));
    this.app.sfx.startMusic(0);
  }
  exit(): void { this.abort.abort(); this.root.remove(); }

  private render(rank: number | null, ask: boolean): void {
    const { result: r, app } = this;
    this.root?.remove();
    const again = el('button', { class: ask ? 'soft' : 'primary', type: 'button', onclick: () => app.go(new Game(app, false)) }, 'Play again');
    const home = el('button', { class: 'soft', type: 'button', onclick: () => app.go(new Title(app)) }, 'Title screen');
    const input = el('input', { id: 'initials', maxlength: CONFIG.booth.initials, autocomplete: 'off', autocapitalize: 'characters', spellcheck: 'false', value: app.lastInitials, required: true });
    input.addEventListener('input', () => { input.value = cleanInitials(input.value); });
    const form = el('form', { class: 'initials', onsubmit: (e: Event) => {
      e.preventDefault();
      const name = cleanInitials(input.value); if (!name) { input.focus(); return; }
      app.lastInitials = name; app.sfx.gold(); this.render(app.board.add(name, r.score), false);
    } }, el('label', { for: 'initials' }, 'You made the board. Enter your initials'), el('div', { class: 'row' }, input, el('button', { class: 'primary' }, 'Save score')));
    const stat = (k: string, v: string) => [el('dt', {}, k), el('dd', { class: 'num' }, v)];
    const heading = rank === 1 ? 'New high score' : rank ? `You placed number ${rank}` : this.reason === 'time' ? 'You held the wall' : 'Splatted out';
    this.root = el('main', { class: 'screen center' }, el('div', { class: 'card results' },
      el('div', {}, el('h2', {}, heading), el('div', { class: 'final num' }, points(r.score)),
        el('dl', { class: 'stats' }, ...stat('Accuracy', `${Math.round(r.accuracy * 100)}% (${r.hits} of ${r.shots})`), ...stat('Best combo', `${r.bestCombo} in a row`), ...stat('Headshots', String(r.headshots)), ...stat('Health bonus', r.survived ? `+${points(r.healthBonus)}` : 'None, survive to earn it')),
        ask ? form : el('div', { style: 'height:1.4em' }), el('div', { class: 'row' }, again, home)),
      boardList(app.board, rank)));
    app.ui.append(this.root);
    if (ask) { input.focus(); input.select(); }
  }
  key(e: KeyboardEvent, down: boolean): boolean {
    if (!down || e.repeat || e.target instanceof HTMLInputElement || e.target instanceof HTMLButtonElement) return false;
    if (e.code === 'Enter') { this.app.go(new Game(this.app, false)); return true; }
    if (e.code === 'Escape') { this.app.go(new Title(this.app)); return true; }
    return false;
  }
  update(dt: number): void {
    // An abandoned results screen goes back to the demo, ready for the next person in line.
    if ((this.idle -= dt) <= 0) { this.app.go(new Title(this.app)); return; }
    this.app.view.update(dt, null);
  }
}
