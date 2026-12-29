import { CONFIG, type Range } from '../config';
import { between, type Emit, type Random, type RivalState, type RivalType } from './types';

const R = CONFIG.rivals;

export interface RivalContext {
  /** True when another rival may start rising towards an aim. */
  mayAim: boolean;
  /** True while the peek grace period means no shot may be let go. */
  holdFire: boolean;
  playerExposed: boolean;
  hide: Range;
}

/** One rival behind one piece of cover: hidden, rising, aiming, firing, ducking, and finally down. */
export class Rival {
  state: RivalState = 'hidden';
  health: number;
  /** Seconds spent in the current state. */
  time = 0;
  private wait: number;

  constructor(
    readonly type: RivalType,
    readonly spot: number,
    private readonly random: Random,
    private readonly emit: Emit,
    /** Dropped by the ferry: not replaced once down. */
    readonly extra = false,
  ) {
    this.health = R[type].health;
    this.wait = between(random, R.firstHide);
    emit({ type: 'rivalSpawn', spot, rival: type });
  }

  /** 0 behind cover, 1 fully up. */
  get exposure(): number {
    switch (this.state) {
      case 'rising': return Math.min(1, this.time / R.riseTime);
      case 'aiming':
      case 'firing': return 1;
      case 'ducking': return Math.max(0, 1 - this.time / R.duckTime);
      default: return 0;
    }
  }
  get exposed(): boolean { return this.exposure > 0.35; }
  get holdsAimSlot(): boolean { return this.state === 'rising' || this.state === 'aiming'; }
  /** 0 to 1 while the warning glint grows. */
  get aimProgress(): number { return this.state === 'aiming' ? Math.min(1, this.time / R[this.type].aim) : 0; }

  private go(state: RivalState): void { this.state = state; this.time = 0; }

  /** Returns true if this hit put the rival out. */
  damage(amount: number): boolean {
    if (this.state === 'down') return false;
    this.health -= amount;
    if (this.health > 0) return false;
    this.go('down');
    return true;
  }

  /** Advances the state machine. Returns true on the frame a shot reaches the player's position. */
  step(dt: number, ctx: RivalContext): boolean {
    this.time += dt;
    switch (this.state) {
      case 'hidden':
        if (this.time >= this.wait && ctx.mayAim) this.go('rising');
        break;
      case 'rising':
        if (this.time >= R.riseTime) {
          this.go('aiming');
          this.emit({ type: 'rivalAim', spot: this.spot, rival: this.type });
        }
        break;
      case 'aiming':
        if (this.time >= R[this.type].aim && !ctx.holdFire) {
          this.go('firing');
          this.emit({ type: 'rivalFire', spot: this.spot, result: ctx.playerExposed ? 'player' : 'wall' });
          return true;
        }
        break;
      case 'firing':
        if (this.time >= R.fireTime + R[this.type].linger) this.go('ducking');
        break;
      case 'ducking':
        if (this.time >= R.duckTime) {
          this.go('hidden');
          this.wait = between(this.random, ctx.hide);
        }
        break;
      case 'down':
        break;
    }
    return false;
  }
}
