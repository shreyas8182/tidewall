import { describe, expect, it } from 'vitest';
import { cleanInitials, Leaderboard } from '../src/storage/leaderboard';

const memory = (initial?: string) => {
  let value: string | null = initial ?? null;
  return { getItem: () => value, setItem: (_: string, v: string) => { value = v; }, removeItem: () => { value = null; } };
};

describe('leaderboard', () => {
  it('keeps the top ten in order and survives a reload', () => {
    const store = memory(), board = new Leaderboard(store);
    for (let i = 1; i <= 12; i++) board.add('abc', i * 100, i);
    const again = new Leaderboard(store).list();
    expect(again).toHaveLength(10);
    expect(again[0]).toMatchObject({ initials: 'ABC', score: 1200 });
    expect(again[9]!.score).toBe(300);
  });
  it('reports the rank, and null when the score is too low', () => {
    const board = new Leaderboard(memory());
    for (let i = 1; i <= 10; i++) board.add('AAA', i * 100, i);
    expect(board.add('NEW', 950)).toBe(2);
    expect(board.add('LOW', 100)).toBeNull();
    expect(board.qualifies(0)).toBe(false);
  });
  it('works with no storage, throwing storage and corrupt data', () => {
    const throwing = { getItem: () => { throw new Error(); }, setItem: () => { throw new Error(); }, removeItem: () => {} };
    for (const store of [null, throwing, memory('{nope'), memory('[1,null,{"score":"x"}]')]) {
      const board = new Leaderboard(store);
      expect(board.list()).toHaveLength(0);
      expect(board.add('ABC', 10)).toBe(1);
      board.clear();
      expect(board.list()).toHaveLength(0);
    }
  });
  it('cleans initials', () => { expect(cleanInitials('a1<b>cd')).toBe('ABC'); });
});
