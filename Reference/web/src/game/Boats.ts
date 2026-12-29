import { CONFIG } from '../config';
import { between, type BoatType, type Emit, type Random } from './types';

const B = CONFIG.boats;

export interface Boat {
  readonly id: number;
  readonly type: BoatType;
  /** 1 sails left to right, -1 right to left. */
  readonly direction: 1 | -1;
  readonly speed: number;
  readonly z: number;
  x: number;
  /** Seconds since the target on this boat was hit, or null. */
  hit: number | null;
  dropped: boolean;
}

/** Schedules and moves the boats that matter to the rules. Sailboats are scenery and live in the renderer. */
export class Boats {
  readonly active: Boat[] = [];
  private readonly schedule: { at: number; type: BoatType }[] = [];
  private nextId = 1;

  constructor(private readonly random: Random, private readonly emit: Emit) {
    const jitter = (j: number) => between(random, [-j, j]);
    for (let t: number = B.gold.first; t < CONFIG.round.duration - 5; t += B.gold.every) this.schedule.push({ at: t + jitter(B.gold.jitter), type: 'gold' });
    for (const t of B.barge.times) this.schedule.push({ at: t + jitter(B.barge.jitter), type: 'barge' });
    this.schedule.push({ at: B.ferry.time, type: 'ferry' });
    this.schedule.sort((a, b) => a.at - b.at);
  }

  find(id: number): Boat | undefined { return this.active.find((b) => b.id === id); }

  /** Moves everything. Returns true when the ferry drops its Sharpshooter this step. */
  step(dt: number, time: number): boolean {
    while (this.schedule[0] && this.schedule[0].at <= time) this.launch(this.schedule.shift()!.type);
    let drop = false;
    for (const boat of this.active) {
      boat.x += boat.direction * boat.speed * dt;
      if (boat.hit !== null) boat.hit += dt;
      if (boat.type === 'ferry' && !boat.dropped && boat.hit === null && boat.x * boat.direction >= B.ferry.dropX * boat.direction) {
        boat.dropped = drop = true;
        this.emit({ type: 'ferryDrop', id: boat.id });
      }
    }
    for (let i = this.active.length - 1; i >= 0; i--) {
      const b = this.active[i]!;
      if (b.x * b.direction > B.halfSpan) this.active.splice(i, 1);
    }
    return drop;
  }

  launch(type: BoatType): Boat {
    const direction = type === 'ferry' || this.random() < 0.5 ? 1 : -1;
    const boat: Boat = {
      id: this.nextId++, type, direction, speed: B[type].speed, z: B[type].z,
      x: -direction * (type === 'ferry' ? B.halfSpan * 0.72 : B.halfSpan), hit: null, dropped: false,
    };
    this.active.push(boat);
    this.emit({ type: 'boatSpawn', id: boat.id, boat: type });
    return boat;
  }
}
