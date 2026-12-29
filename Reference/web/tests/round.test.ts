import { describe, expect, it } from 'vitest';
import { CONFIG } from '../src/config';
import { Rival } from '../src/game/Rival';
import { Round } from '../src/game/Round';
import { Scoring } from '../src/game/Scoring';
import { SpawnDirector } from '../src/game/SpawnDirector';
import { seeded, type GameEvent, type RivalType, type ShotTarget } from '../src/game/types';

const DT = 1 / 120;
const none = (): ShotTarget => ({ kind: 'none' });
const run = (round: Round, seconds: number, each?: () => void): GameEvent[] => {
  const out: GameEvent[] = [];
  for (let t = 0; t < seconds; t += DT) { round.step(DT); each?.(); out.push(...round.drain()); }
  return out;
};
const standUp = (r: Round) => { r.player.setPeek(true); r.player.peek = 1; };
/** Puts a rival of a known type in spot 0, in a known state. */
const place = (round: Round, type: RivalType, state: Rival['state'] = 'aiming') => {
  const rival = new Rival(type, 0, seeded(1), (e) => { round['events'].push(e); });
  rival.state = state;
  round.director.rivals[0] = rival;
  return rival;
};
const fire = (r: Round, target: ShotTarget) => { r.player.step(CONFIG.player.fireInterval); return r.shoot(() => target); };

describe('scoring', () => {
  it('raises the multiplier 0.25 per hit up to x3', () => {
    const s = new Scoring();
    expect(s.multiplier).toBe(1);
    s.extendCombo(); expect(s.multiplier).toBe(1.25);
    for (let i = 0; i < 20; i++) s.extendCombo();
    expect(s.multiplier).toBe(3);
  });
  it('pays 100 body, 200 head, +50 risk', () => {
    const s = new Scoring();
    expect(s.rivalHit('body', false)).toBe(100);
    expect(s.rivalHit('head', false)).toBe(200);
    expect(s.rivalHit('body', true)).toBe(150);
  });
});

describe('player', () => {
  it('takes 0.18 s to peek and 0.12 s to duck, and only shoots when fully up', () => {
    const { player: p } = new Round(seeded(1));
    p.setPeek(true);
    p.step(0.17); expect(p.isUp).toBe(false); expect(p.tryFire()).toBe(false);
    p.step(0.011); expect(p.isUp).toBe(true); expect(p.tryFire()).toBe(true);
    p.setPeek(false);
    p.step(0.11); expect(p.isDucked).toBe(false);
    p.step(0.011); expect(p.isDucked).toBe(true);
  });
  it('reloads automatically in cover when empty, and standing up cancels it', () => {
    const { player: p } = new Round(seeded(1));
    p.ammo = 0;
    p.step(0.5); expect(p.reloading).toBe(true);
    p.setPeek(true); p.step(0.1); expect(p.reloading).toBe(false); expect(p.ammo).toBe(0);
    p.setPeek(false); p.step(0.2); p.step(0.01); p.step(1.0);
    expect(p.ammo).toBe(8);
  });
  it('will not reload while up', () => {
    const { player: p } = new Round(seeded(1));
    p.setPeek(true); p.step(0.2); p.ammo = 3; p.requestReload();
    expect(p.reloading).toBe(false);
  });
});

describe('shooting', () => {
  it('gives the risk bonus only while the rival is aiming, then downs a Rookie', () => {
    const round = new Round(seeded(2)); standUp(round);
    const rival = place(round, 'rookie', 'aiming');
    fire(round, { kind: 'rival', spot: 0, zone: 'body' });
    expect(round.scoring.score).toBe(150);
    expect(rival.state).toBe('down');
    fire(round, { kind: 'rival', spot: 0, zone: 'body' });
    expect(round.scoring.score).toBe(150);
    expect(round.scoring.streak).toBe(0);
  });
  it('blocks shield hits and takes two head hits to down a Shield', () => {
    const round = new Round(seeded(2)); standUp(round);
    const rival = place(round, 'shield', 'firing');
    fire(round, { kind: 'rival', spot: 0, zone: 'shield' });
    expect(round.scoring.score).toBe(0);
    fire(round, { kind: 'rival', spot: 0, zone: 'head' }); expect(rival.state).toBe('firing');
    fire(round, { kind: 'rival', spot: 0, zone: 'head' }); expect(rival.state).toBe('down');
    expect(round.scoring.score).toBe(200 + 250);
  });
  it('resets the combo on a miss', () => {
    const round = new Round(seeded(2)); standUp(round);
    round.scoring.extendCombo();
    fire(round, none());
    expect(round.scoring.multiplier).toBe(1);
  });
});

describe('rivals', () => {
  it.each([['rookie', 1.4], ['sharpshooter', 0.8]] as const)('%s aims for %s s', (type, aim) => {
    const events: GameEvent[] = [];
    const rival = new Rival(type, 0, seeded(3), (e) => events.push(e));
    const ctx = { mayAim: true, holdFire: false, playerExposed: false, hide: [1, 1] as const };
    let t = 0, started = 0;
    while (!events.some((e) => e.type === 'rivalFire')) {
      rival.step(DT, ctx); t += DT;
      if (!started && events.some((e) => e.type === 'rivalAim')) started = t;
      expect(t).toBeLessThan(10);
    }
    expect(t - started).toBeCloseTo(aim, 1);
  });
  it('hits the wall when the player is ducked and the player when up', () => {
    for (const up of [false, true]) {
      const round = new Round(seeded(4));
      if (up) { standUp(round); round.player.sincePeek = 1; }
      place(round, 'sharpshooter').time = 0.79;
      const events = run(round, 0.05);
      expect(events.find((e) => e.type === 'rivalFire')).toMatchObject({ result: up ? 'player' : 'wall' });
      expect(round.player.health).toBe(up ? 4 : 5);
    }
  });
  it('never hurts the player within 0.35 s of the start of a peek, however they time it', () => {
    let hits = 0;
    for (let seed = 0; seed < 40; seed++) {
      const random = seeded(seed), round = new Round(random);
      let flip = 0, peekedAt = -1;
      for (let t = 0; t < 90 && !round.over; t += DT) {
        if (t >= flip) {
          const on = !round.player.wantsPeek;
          round.player.setPeek(on);
          if (on) peekedAt = round.time;
          flip = t + 0.1 + random() * 0.9;
        }
        round.step(DT);
        for (const e of round.drain()) if (e.type === 'playerHit') { hits++; expect(round.time - peekedAt).toBeGreaterThanOrEqual(0.35 - 1e-9); }
      }
    }
    expect(hits).toBeGreaterThan(50);
  });
  it('keeps to the ramp and never lets more than two aim at once', () => {
    for (let seed = 0; seed < 25; seed++) {
      const round = new Round(seeded(seed));
      const random = seeded(seed + 999);
      const seen = [new Set<RivalType>(), new Set<RivalType>(), new Set<RivalType>()];
      while (!round.over) {
        round.step(DT);
        for (const e of round.drain()) if (e.type === 'rivalSpawn') seen[SpawnDirector.phaseIndex(round.time)]!.add(e.rival);
        const main = round.director.rivals.slice(0, 3).filter((r) => r && r.state !== 'down');
        expect(main.length).toBeLessThanOrEqual(round.time < 30 ? 2 : 3);
        expect(round.director.aiming).toBeLessThanOrEqual(2);
        const target = round.director.rivals.find((r) => r?.exposed);
        if (target && random() < 0.01) target.damage(9);
      }
      expect([...seen[0]!]).toEqual(['rookie']);
      expect(seen[1]!.has('shield')).toBe(false);
    }
  });
  it('replaces a downed rival 1 to 2 s later', () => {
    for (let seed = 0; seed < 30; seed++) {
      const round = new Round(seeded(seed));
      run(round, 0.1);
      const victim = round.director.rivals.find(Boolean)!;
      victim.damage(9);
      let t = 0;
      while (!round.drain().some((e) => e.type === 'rivalSpawn')) { round.step(DT); t += DT; expect(t).toBeLessThan(3); }
      expect(t).toBeGreaterThan(0.95); expect(t).toBeLessThan(2.05);
    }
  });
});

describe('boats', () => {
  it('runs a gold boat about every 25 s, two barges and one ferry at 60 s', () => {
    const round = new Round(seeded(5));
    const spawns: [string, number][] = [];
    while (!round.over) { round.step(DT); for (const e of round.drain()) if (e.type === 'boatSpawn') spawns.push([e.boat, round.time]); }
    const of = (b: string) => spawns.filter(([x]) => x === b).map(([, t]) => t);
    const gold = of('gold');
    expect(gold.length).toBeGreaterThanOrEqual(3);
    gold.slice(1).forEach((t, i) => expect(Math.abs(t - gold[i]! - 25)).toBeLessThanOrEqual(4.1));
    expect(of('barge')).toHaveLength(2);
    expect(of('ferry')[0]).toBeCloseTo(60, 1);
    expect(of('ferry')).toHaveLength(1);
  });
  it('gold boat pays 500 once', () => {
    const round = new Round(seeded(5)); standUp(round);
    const boat = round.boats.launch('gold');
    fire(round, { kind: 'boat', id: boat.id }); fire(round, { kind: 'boat', id: boat.id });
    expect(round.scoring.score).toBe(500);
  });
  it('barrel splats exposed rivals and leaves hidden ones', () => {
    const round = new Round(seeded(5)); standUp(round);
    const a = place(round, 'shield', 'aiming');
    const b = new Rival('rookie', 1, seeded(1), () => {});
    round.director.rivals[1] = b;
    fire(round, { kind: 'boat', id: round.boats.launch('barge').id });
    expect(a.state).toBe('down'); expect(b.state).toBe('hidden');
    expect(round.scoring.score).toBe(100);
  });
  it('ferry drops a Sharpshooter unless its flag is hit first', () => {
    for (const hit of [false, true]) {
      const round = new Round(seeded(6));
      const boat = round.boats.launch('ferry');
      if (hit) { standUp(round); fire(round, { kind: 'boat', id: boat.id }); round.player.setPeek(false); }
      const events = run(round, 12);
      expect(events.some((e) => e.type === 'ferryDrop')).toBe(!hit);
      expect(events.some((e) => e.type === 'rivalSpawn' && e.spot === 3)).toBe(!hit);
    }
  });
});

describe('round end', () => {
  it('lasts 90 s and pays 100 per health left', () => {
    const round = new Round(seeded(7));
    round.player.health = 3;
    while (!round.over) round.step(DT);
    expect(round.time).toBeCloseTo(90, 1);
    expect(round.result()).toMatchObject({ survived: true, healthBonus: 300, score: 300 });
  });
  it('ends at 0 health with no bonus', () => {
    const round = new Round(seeded(7));
    round.player.health = 1; standUp(round); round.player.sincePeek = 1;
    place(round, 'rookie').time = 1.39;
    const events = run(round, 0.05);
    expect(events).toContainEqual({ type: 'end', reason: 'health' });
    expect(round.result()).toMatchObject({ survived: false, healthBonus: 0 });
  });
});
