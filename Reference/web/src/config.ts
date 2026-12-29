/** Every tunable number in the game. Times are seconds, distances are metres, points are points. */
export const CONFIG = {
  round: { duration: 90, countdown: 3, finalPhase: 10 },
  player: {
    health: 5,
    ammo: 8,
    peekTime: 0.18,
    duckTime: 0.12,
    reloadTime: 1.0,
    fireInterval: 0.14,
    /** No rival shot can land until this long after the player starts to peek. */
    peekGrace: 0.35,
    /** Peek amount (0 ducked, 1 fully up) above which a shot can reach the player. */
    exposedAt: 0.35,
  },
  score: {
    body: 100,
    head: 200,
    risk: 50,
    comboStep: 0.25,
    comboMax: 3,
    healthBonus: 100,
    goldBoat: 500,
    ferryFlag: 200,
  },
  rivals: {
    spots: 3,
    maxAiming: 2,
    riseTime: 0.38,
    fireTime: 0.12,
    duckTime: 0.3,
    downTime: 0.9,
    respawn: [1.0, 2.0],
    firstHide: [0.3, 1.1],
    rookie: { aim: 1.4, linger: 0.9, health: 1 },
    sharpshooter: { aim: 0.8, linger: 0.12, health: 1 },
    shield: { aim: 1.4, linger: 0.8, health: 2 },
  },
  /** Difficulty ramp: the last entry whose `from` has passed is used. Weights pick the next rival's type. */
  phases: [
    { from: 0, active: 2, hide: [1.1, 2.4], weights: { rookie: 1, sharpshooter: 0, shield: 0 } },
    { from: 30, active: 3, hide: [1.0, 2.1], weights: { rookie: 0.6, sharpshooter: 0.4, shield: 0 } },
    { from: 60, active: 3, hide: [0.5, 1.2], weights: { rookie: 0.35, sharpshooter: 0.35, shield: 0.3 } },
  ],
  boats: {
    /** Half-width of the visible crossing. Boats spawn at one side and leave at the other. */
    halfSpan: 62,
    gold: { every: 25, first: 14, jitter: 2, speed: 15, z: -52 },
    barge: { times: [24, 70], jitter: 3, speed: 6.5, z: -40 },
    ferry: { time: 60, speed: 8.5, z: -30, dropX: 7 },
  },
  aim: {
    /** Extra radius around moving boat targets, so a fair-looking shot counts. */
    boatHitScale: 1.2,
    /** How far the camera turns with the cursor, in radians at the screen edge. */
    lookYaw: 0.1,
    lookPitch: 0.05,
  },
  camera: {
    fov: 50,
    duckEye: { x: 0, y: 1.19, z: 0.6 },
    peekEye: { x: 0, y: 1.52, z: 0.5 },
    thirdDuck: { x: 1.15, y: 1.72, z: 2.75 },
    thirdPeek: { x: 1.0, y: 2.05, z: 2.35 },
    viewBlend: 0.35,
    shakeDecay: 5,
  },
  world: {
    /** Cover positions: x, z. The fourth is where the ferry drops its Sharpshooter. */
    cover: [
      { x: -3.7, z: -7.6 },
      { x: 0.35, z: -10.8 },
      { x: 3.9, z: -8.5 },
      { x: 6.9, z: -11.6 },
    ],
    coverHeight: 1.08,
    pierEnd: -14.2,
    pierHalfWidth: 13,
    deckAboveWater: 1.7,
    /** Compass bearing of the sun in radians to the right of straight ahead, and its height. */
    sunBearing: 0.36,
    sunHeight: 0.2,
    sunsetHeight: 0.075,
  },
  effects: { shakeHit: 0.09, shakeFire: 0.012, splatLife: 25, maxSplats: 90, maxChips: 40, tracerSpeed: 95 },
  performance: { targetFps: 57, sampleSeconds: 2.5, maxPixelRatio: 2 },
  audio: { master: 0.55, bpm: 108, finalBpm: 138 },
  booth: { leaderboardSize: 10, resultsIdle: 60, initials: 3, howToSeconds: 15 },
} as const;

export type Range = readonly [number, number];
