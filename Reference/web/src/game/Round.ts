import { CONFIG } from '../config';
import { Boats } from './Boats';
import { Player } from './Player';
import { Scoring } from './Scoring';
import { SpawnDirector } from './SpawnDirector';
import type { GameEvent, Random, ShotTarget } from './types';

export interface RoundResult {
  score: number;
  accuracy: number;
  shots: number;
  hits: number;
  headshots: number;
  bestCombo: number;
  healthBonus: number;
  survived: boolean;
}

/** A full round with no drawing and no browser: feed it input and time, read its state and events. */
export class Round {
  time = 0;
  over = false;
  phase = 0;
  readonly scoring = new Scoring();
  readonly player: Player;
  readonly director: SpawnDirector;
  readonly boats: Boats;
  private events: GameEvent[] = [];
  private inFinal = false;
  private survived = false;

  constructor(random: Random = Math.random) {
    const emit = (e: GameEvent) => { this.events.push(e); };
    this.player = new Player(emit);
    this.director = new SpawnDirector(random, emit);
    this.boats = new Boats(random, emit);
  }

  get timeLeft(): number { return Math.max(0, CONFIG.round.duration - this.time); }

  /** Events since the last call. */
  drain(): GameEvent[] {
    const out = this.events;
    this.events = [];
    return out;
  }

  /** `aim` is only called if the marker really fires, so the raycast is skipped otherwise. */
  shoot(aim: () => ShotTarget): boolean {
    if (this.over || !this.player.tryFire()) return false;
    let target = aim();
    if (target.kind === 'rival' && (this.director.rivals[target.spot]?.state ?? 'down') === 'down') target = { kind: 'none' };
    if (target.kind === 'boat' && this.boats.find(target.id)?.hit !== null) target = { kind: 'none' };
    this.events.push({ type: 'shot', target });
    this.scoring.shots++;

    if (target.kind === 'rival' && target.zone !== 'shield') {
      this.hitRival(target.spot, target.zone, 'player');
      this.scoring.extendCombo();
    } else if (target.kind === 'boat') {
      this.hitBoat(target.id);
      this.scoring.extendCombo();
    } else {
      if (target.kind === 'rival') this.events.push({ type: 'shieldBlock', spot: target.spot });
      this.breakCombo();
    }
    return true;
  }

  step(dt: number): void {
    if (this.over) return;
    this.time += dt;
    this.player.step(dt);

    const phase = SpawnDirector.phaseIndex(this.time);
    if (phase !== this.phase) this.events.push({ type: 'phase', index: (this.phase = phase) });
    if (!this.inFinal && this.timeLeft <= CONFIG.round.finalPhase) {
      this.inFinal = true;
      this.events.push({ type: 'finalPhase' });
    }
    if (this.time >= CONFIG.round.duration) return this.end('time');

    if (this.boats.step(dt, this.time)) this.director.dropSharpshooter();
    // A shot may only be let go when it could not break the peek grace promise.
    const holdFire = this.player.wantsPeek && this.player.protectedByGrace;
    const fired = this.director.step(dt, { time: this.time, playerExposed: this.player.exposed && !holdFire, holdFire });
    for (const spot of fired) {
      if (!this.player.exposed || this.player.protectedByGrace) continue;
      this.player.health--;
      this.events.push({ type: 'playerHit', spot, health: this.player.health });
      this.breakCombo();
      if (this.player.health <= 0) return this.end('health');
    }
  }

  result(): RoundResult {
    const s = this.scoring;
    return {
      score: s.score, accuracy: s.accuracy, shots: s.shots, hits: s.hits, headshots: s.headshots,
      bestCombo: s.bestStreak, healthBonus: s.healthBonus, survived: this.survived,
    };
  }

  private hitRival(spot: number, zone: 'body' | 'head', source: 'player' | 'barrel'): void {
    const rival = this.director.rivals[spot];
    if (!rival || rival.state === 'down') return;
    const risk = source === 'player' && rival.state === 'aiming';
    const points = this.scoring.rivalHit(zone, risk);
    const downed = rival.damage(source === 'barrel' ? rival.health : 1);
    this.events.push({ type: 'rivalHit', spot, zone, points, risk, downed, source });
  }

  private hitBoat(id: number): void {
    const boat = this.boats.find(id);
    if (!boat) return;
    boat.hit = 0;
    const points = boat.type === 'gold' ? this.scoring.flat(CONFIG.score.goldBoat)
      : boat.type === 'ferry' && !boat.dropped ? this.scoring.flat(CONFIG.score.ferryFlag) : 0;
    this.events.push({ type: 'boatHit', id, boat: boat.type, points });
    if (boat.type === 'barge') {
      this.director.rivals.forEach((r, spot) => { if (r?.exposed) this.hitRival(spot, 'body', 'barrel'); });
    }
  }

  private breakCombo(): void {
    const from = this.scoring.resetCombo();
    if (from > 1) this.events.push({ type: 'comboReset', from });
  }

  private end(reason: 'time' | 'health'): void {
    this.over = true;
    this.survived = reason === 'time';
    if (this.survived) this.scoring.survive(this.player.health);
    this.events.push({ type: 'end', reason });
  }
}
