import { CONFIG } from '../config';
import type { Emit } from './types';

const P = CONFIG.player;

export class Player {
  health: number = P.health;
  ammo: number = P.ammo;
  /** 0 fully ducked, 1 fully up. */
  peek = 0;
  wantsPeek = false;
  /** Seconds since the current peek began. Infinity while no peek is under way. */
  sincePeek = Infinity;
  reloadLeft = 0;
  private cooldown = 0;

  constructor(private readonly emit: Emit) {}

  get isUp(): boolean { return this.peek >= 1; }
  get isDucked(): boolean { return this.peek <= 0; }
  get reloading(): boolean { return this.reloadLeft > 0; }
  /** True when a rival shot landing right now would hit the player rather than the wall. */
  get exposed(): boolean { return this.peek > P.exposedAt; }
  get protectedByGrace(): boolean { return this.sincePeek < P.peekGrace; }

  setPeek(on: boolean): void {
    if (on && !this.wantsPeek) this.sincePeek = 0;
    this.wantsPeek = on;
  }

  requestReload(): void {
    if (this.isDucked && !this.wantsPeek && !this.reloading && this.ammo < P.ammo) {
      this.reloadLeft = P.reloadTime;
      this.emit({ type: 'reloadStart' });
    }
  }

  /** Takes a round from the marker if it can fire. */
  tryFire(): boolean {
    if (!this.isUp || this.cooldown > 0) return false;
    if (this.ammo === 0) {
      this.cooldown = P.fireInterval;
      this.emit({ type: 'dryFire' });
      return false;
    }
    this.ammo--;
    this.cooldown = P.fireInterval;
    return true;
  }

  step(dt: number): void {
    this.cooldown = Math.max(0, this.cooldown - dt);
    const rate = this.wantsPeek ? dt / P.peekTime : -dt / P.duckTime;
    this.peek = Math.min(1, Math.max(0, this.peek + rate));
    if (this.peek > 1 - 1e-6) this.peek = 1;
    if (this.peek < 1e-6) this.peek = 0;
    if (this.isDucked && !this.wantsPeek) this.sincePeek = Infinity;
    else this.sincePeek += dt;

    if (this.reloading) {
      if (!this.isDucked || this.wantsPeek) this.reloadLeft = 0; // standing up cancels it
      else if ((this.reloadLeft -= dt) <= 1e-9) {
        this.reloadLeft = 0;
        this.ammo = P.ammo;
        this.emit({ type: 'reloadDone' });
      }
    } else if (this.ammo === 0) this.requestReload();
  }
}
