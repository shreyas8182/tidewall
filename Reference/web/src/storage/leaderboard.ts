import { CONFIG } from '../config';

export interface Entry { initials: string; score: number; at: number }
type Store = Pick<Storage, 'getItem' | 'setItem' | 'removeItem'>;

const KEY = 'tidewall.leaderboard.v1';

/** Even reading `window.localStorage` can throw when storage is blocked. */
export function browserStore(): Store | null {
  try {
    const s = globalThis.localStorage;
    s.setItem('tidewall.test', '1');
    s.removeItem('tidewall.test');
    return s;
  } catch {
    return null;
  }
}

export const cleanInitials = (raw: string): string =>
  raw.toUpperCase().replace(/[^A-Z]/g, '').slice(0, CONFIG.booth.initials);

const isEntry = (e: unknown): e is Entry => {
  const x = e as Entry | null;
  return typeof x === 'object' && x !== null && typeof x.initials === 'string' && Number.isFinite(x.score) && Number.isFinite(x.at);
};

/** Top ten on this computer. Falls back to memory if storage is unavailable. */
export class Leaderboard {
  private entries: Entry[] = [];

  constructor(private readonly store: Store | null = browserStore()) {
    try {
      const data: unknown = JSON.parse(store?.getItem(KEY) ?? '[]');
      if (Array.isArray(data)) this.entries = data.filter(isEntry).map((e) => ({ ...e, initials: cleanInitials(e.initials) }));
    } catch { /* unreadable data starts an empty board */ }
    this.trim();
  }

  get persistent(): boolean { return this.store !== null; }
  list(): readonly Entry[] { return this.entries; }
  qualifies(score: number): boolean {
    return score > 0 && (this.entries.length < CONFIG.booth.leaderboardSize || score > this.entries.at(-1)!.score);
  }
  /** Returns the rank from 1, or null if the score did not make the board. */
  add(initials: string, score: number, at = Date.now()): number | null {
    if (!this.qualifies(score)) return null;
    const entry: Entry = { initials: cleanInitials(initials).padEnd(CONFIG.booth.initials, 'A'), score, at };
    this.entries.push(entry);
    this.trim();
    this.save();
    return this.entries.indexOf(entry) + 1 || null;
  }
  clear(): void { this.entries = []; this.save(); }

  private trim(): void {
    this.entries.sort((a, b) => b.score - a.score || a.at - b.at);
    this.entries.length = Math.min(this.entries.length, CONFIG.booth.leaderboardSize);
  }
  private save(): void {
    try { this.store?.setItem(KEY, JSON.stringify(this.entries)); } catch { /* full or blocked: keep the in-memory board */ }
  }
}
