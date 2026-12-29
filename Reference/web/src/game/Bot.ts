import type { Round } from './Round';

export interface BotTarget { kind: 'rival' | 'boat'; id: number }

/** Plays the title-screen demo: waits, peeks, picks a target, and ducks before most shots land. */
export class Bot {
  target: BotTarget | null = null;
  private upFor = 0;
  private rest = 0.8;
  private settle = 0;

  /** `onTarget` says whether the crosshair is close enough. Returns true when it wants to shoot. */
  step(round: Round, dt: number, onTarget: boolean): boolean {
    const p = round.player, rivals = round.director.rivals;
    const danger = rivals.some((r) => r?.state === 'aiming' && r.aimProgress > 0.82);
    const boat = round.boats.active.find((b) => b.hit === null && Math.abs(b.x) < 24 && !(b.type === 'ferry' && b.dropped));
    const spot = rivals.reduce((best, r, i) => (r && r.state !== 'down' && r.exposure > 0.5 && (best < 0 || r.aimProgress > rivals[best]!.aimProgress) ? i : best), -1);
    const next: BotTarget | null = boat && (spot < 0 || boat.type !== 'gold') ? { kind: 'boat', id: boat.id } : spot >= 0 ? { kind: 'rival', id: spot } : null;
    if (next?.id !== this.target?.id || next?.kind !== this.target?.kind) { this.target = next; this.settle = 0; }

    if (p.wantsPeek) {
      this.upFor += dt;
      if ((danger && this.upFor > 0.4) || p.ammo === 0 || this.upFor > 3.2 || (!next && this.upFor > 0.8)) { p.setPeek(false); this.rest = p.ammo < 3 ? 1.3 : 0.5; if (p.ammo < 3) this.reloadSoon = true; }
    } else {
      this.rest -= dt;
      if (this.reloadSoon && p.isDucked) { p.requestReload(); this.reloadSoon = false; }
      if (this.rest <= 0 && !p.reloading && !danger && next) { p.setPeek(true); this.upFor = 0; }
    }
    this.settle = onTarget && p.isUp ? this.settle + dt : 0;
    if (this.settle < 0.13) return false;
    this.settle = -0.12;
    return true;
  }
  private reloadSoon = false;
}
