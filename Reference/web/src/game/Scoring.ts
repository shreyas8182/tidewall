import { CONFIG } from '../config';

export class Scoring {
  score = 0;
  streak = 0;
  bestStreak = 0;
  shots = 0;
  hits = 0;
  headshots = 0;
  healthBonus = 0;

  get multiplier(): number {
    return Math.min(CONFIG.score.comboMax, 1 + this.streak * CONFIG.score.comboStep);
  }
  get accuracy(): number {
    return this.shots === 0 ? 0 : this.hits / this.shots;
  }

  /** Points for a rival hit. The multiplier applies to the hit; the risk bonus is a flat extra. */
  rivalHit(zone: 'body' | 'head', risk: boolean): number {
    const points = Math.round(CONFIG.score[zone] * this.multiplier) + (risk ? CONFIG.score.risk : 0);
    if (zone === 'head') this.headshots++;
    this.score += points;
    return points;
  }
  flat(points: number): number {
    this.score += points;
    return points;
  }
  /** Call once per shot that connected, after its points are added. */
  extendCombo(): void {
    this.hits++;
    this.streak++;
    this.bestStreak = Math.max(this.bestStreak, this.streak);
  }
  resetCombo(): number {
    const lost = this.multiplier;
    this.streak = 0;
    return lost;
  }
  survive(health: number): number {
    this.healthBonus = health * CONFIG.score.healthBonus;
    return this.flat(this.healthBonus);
  }
}
