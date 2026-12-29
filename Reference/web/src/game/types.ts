export type RivalType = 'rookie' | 'sharpshooter' | 'shield';
export type RivalState = 'hidden' | 'rising' | 'aiming' | 'firing' | 'ducking' | 'down';
export type BoatType = 'gold' | 'barge' | 'ferry';
export type HitZone = 'body' | 'head' | 'shield';

/** What the raycast under the crosshair found. The renderer works this out; the rules only see this. */
export type ShotTarget =
  | { kind: 'rival'; spot: number; zone: HitZone }
  | { kind: 'boat'; id: number }
  | { kind: 'none' };

export type GameEvent =
  | { type: 'shot'; target: ShotTarget }
  | { type: 'dryFire' }
  | { type: 'reloadStart' }
  | { type: 'reloadDone' }
  | { type: 'rivalSpawn'; spot: number; rival: RivalType }
  | { type: 'rivalAim'; spot: number; rival: RivalType }
  | { type: 'rivalFire'; spot: number; result: 'player' | 'wall' }
  | { type: 'rivalHit'; spot: number; zone: 'body' | 'head'; points: number; risk: boolean; downed: boolean; source: 'player' | 'barrel' }
  | { type: 'shieldBlock'; spot: number }
  | { type: 'comboReset'; from: number }
  | { type: 'playerHit'; spot: number; health: number }
  | { type: 'boatSpawn'; id: number; boat: BoatType }
  | { type: 'boatHit'; id: number; boat: BoatType; points: number }
  | { type: 'ferryDrop'; id: number }
  | { type: 'phase'; index: number }
  | { type: 'finalPhase' }
  | { type: 'end'; reason: 'time' | 'health' };

export type Emit = (event: GameEvent) => void;
export type Random = () => number;
export const between = (random: Random, [a, b]: readonly [number, number]): number => a + (b - a) * random();

/** Small seedable generator, so tests and the demo are repeatable. */
export function seeded(seed: number): Random {
  let s = seed >>> 0;
  return () => {
    s = (s + 0x6d2b79f5) >>> 0;
    let t = s;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}
