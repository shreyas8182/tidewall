import { expect, it } from 'vitest';
import { Bot } from '../src/game/Bot';
import { Round } from '../src/game/Round';
import { seeded } from '../src/game/types';

it('the demo player finishes full rounds, scores, and leaves nothing in a bad state', () => {
  for (let seed = 0; seed < 12; seed++) {
    const round = new Round(seeded(seed)), bot = new Bot();
    while (!round.over) {
      if (bot.step(round, 1 / 120, true)) round.shoot(() => {
        const t = bot.target;
        return !t ? { kind: 'none' } : t.kind === 'boat' ? { kind: 'boat', id: t.id } : { kind: 'rival', spot: t.id, zone: 'head' };
      });
      round.step(1 / 120);
      expect(round.player.ammo).toBeGreaterThanOrEqual(0);
      expect(round.player.health).toBeGreaterThanOrEqual(0);
    }
    expect(round.result().score).toBeGreaterThan(1000);
    expect(round.result().accuracy).toBeLessThanOrEqual(1);
  }
});
