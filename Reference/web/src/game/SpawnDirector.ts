import { CONFIG } from '../config';
import { Rival } from './Rival';
import { between, type Emit, type Random, type RivalType } from './types';

const R = CONFIG.rivals;
export const FERRY_SPOT = R.spots;

export interface StepInput { time: number; playerExposed: boolean; holdFire: boolean }

/** Decides who is behind which cover, and enforces the ramp and the aim limit. */
export class SpawnDirector {
  /** Index is the cover spot. The last one is only used by the ferry's Sharpshooter. */
  readonly rivals: (Rival | null)[] = Array.from({ length: R.spots + 1 }, () => null);
  private queue: number[] = [];
  private lastSpot = -1;

  constructor(private readonly random: Random, private readonly emit: Emit) {}

  static phaseIndex(time: number): number {
    let index = 0;
    CONFIG.phases.forEach((p, i) => { if (time >= p.from) index = i; });
    return index;
  }

  get aiming(): number { return this.rivals.filter((r) => r?.holdsAimSlot).length; }

  /** Drops the ferry's extra Sharpshooter at the end of the pier. */
  dropSharpshooter(): void {
    this.rivals[FERRY_SPOT] = new Rival('sharpshooter', FERRY_SPOT, this.random, this.emit, true);
  }

  /** Returns the spots whose shots arrived during this step. */
  step(dt: number, { time, playerExposed, holdFire }: StepInput): number[] {
    const phase = CONFIG.phases[SpawnDirector.phaseIndex(time)]!;
    const fired: number[] = [];

    this.rivals.forEach((rival, spot) => {
      if (!rival) return;
      if (rival.step(dt, { mayAim: this.aiming < R.maxAiming, holdFire, playerExposed, hide: phase.hide })) fired.push(spot);
      if (rival.state === 'down' && rival.time >= R.downTime) {
        this.rivals[spot] = null;
        // Counted from the moment of the hit, so the replacement arrives 1 to 2 s after it.
        if (!rival.extra) this.queue.push(Math.max(0, between(this.random, R.respawn) - rival.time));
      }
    });

    const present = this.rivals.slice(0, R.spots).filter(Boolean).length;
    this.queue = this.queue.map((t) => t - dt);
    const wanted = phase.active - present - this.queue.filter((t) => t > 0).length;
    this.queue = this.queue.filter((t) => t > 0);
    for (let i = 0; i < wanted; i++) this.spawn(phase.weights);
    return fired;
  }

  private spawn(weights: Record<RivalType, number>): void {
    const free = this.rivals.slice(0, R.spots).flatMap((r, i) => (r ? [] : [i]));
    if (free.length === 0) return;
    // Prefer somewhere new, so the player has to move their aim.
    const fresh = free.length > 1 ? free.filter((i) => i !== this.lastSpot) : free;
    const spot = fresh[Math.floor(this.random() * fresh.length)]!;
    this.lastSpot = spot;
    this.rivals[spot] = new Rival(this.pick(weights), spot, this.random, this.emit);
  }

  private pick(weights: Record<RivalType, number>): RivalType {
    let roll = this.random() * (weights.rookie + weights.sharpshooter + weights.shield);
    for (const type of ['rookie', 'sharpshooter', 'shield'] as const) {
      roll -= weights[type];
      if (roll < 0) return type;
    }
    return 'rookie';
  }
}
