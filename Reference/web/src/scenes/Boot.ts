import { el } from '../ui/dom';

/** Loading screen. It exists before any 3D does. */
export class Boot {
  private readonly bar = el('i', { style: 'transform:scaleX(0)' });
  private readonly note = el('p', { role: 'status' }, 'Loading the pier');
  private readonly root = el('div', { class: 'screen boot' }, el('h1', {}, 'TIDEWALL'), el('div', { class: 'bar' }, this.bar), this.note);
  constructor(ui: HTMLElement) { ui.append(this.root); }
  progress(k: number): void { this.bar.style.transform = `scaleX(${k})`; }
  async say(text: string): Promise<void> { this.note.textContent = text; await new Promise((r) => setTimeout(r, 30)); }
  fail(text: string): void { this.note.textContent = text; this.bar.parentElement!.hidden = true; this.root.append(el('p', {}, el('button', { class: 'primary', onclick: () => location.reload() }, 'Try again'))); }
  done(): void { this.root.remove(); }
}
