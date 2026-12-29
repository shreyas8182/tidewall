import * as THREE from 'three';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import type { Assets } from './Assets';
import { box, capsule, ellipsoid, emptySculpt, sculpt, toGeometry, type Prim, type Sculpt, type V3 } from './sculpt';

/** Bones, in the order used by skin indices. Everyone faces -Z in their own space. */
const B = { hips: 0, spine: 1, chest: 2, neck: 3, head: 4, armR: 5, foreR: 6, handR: 7, armL: 8, foreL: 9, handL: 10, legR: 11, shinR: 12, footR: 13, legL: 14, shinL: 15, footL: 16 } as const;
const PARENT = [-1, 0, 1, 2, 3, 2, 5, 6, 2, 8, 9, 0, 11, 12, 0, 14, 15];
const REGION = { jersey: 0, sleeve: 1, pants: 2, pad: 3, glove: 4, boot: 5, vest: 6, pod: 7, cloth: 8, helmet: 9, mask: 10, trim: 11 } as const;

const UPPER = 0.285, FORE = 0.255, THIGH = 0.43, SHIN = 0.42;
const armDir = (s: number): V3 => [0.5 * s, -0.866, 0];
const along = (p: V3, d: V3, l: number): V3 => [p[0] + d[0] * l, p[1] + d[1] * l, p[2] + d[2] * l];
const shoulder = (s: number): V3 => [0.185 * s, 1.43, 0.005];
const elbow = (s: number) => along(shoulder(s), armDir(s), UPPER);
const wrist = (s: number) => along(elbow(s), armDir(s), FORE);
const hip = (s: number): V3 => [0.095 * s, 0.93, 0];
const knee = (s: number): V3 => [0.095 * s, 0.93 - THIGH, 0];
const ankle = (s: number): V3 => [0.095 * s, 0.93 - THIGH - SHIN, 0];
const JOINTS: V3[] = [[0, 0.95, 0], [0, 1.07, 0], [0, 1.25, 0], [0, 1.48, 0.005], [0, 1.57, 0],
  shoulder(1), elbow(1), wrist(1), shoulder(-1), elbow(-1), wrist(-1), hip(1), knee(1), ankle(1), hip(-1), knee(-1), ankle(-1)];

/** Hand frame in bind space: along the forearm, the axis of whatever is gripped, and the palm's facing. */
const handAxes = (s: number): readonly [V3, V3, V3] => [armDir(s), [0, 0, -1], [-0.866 * s, -0.5, 0]];
const GRIP = { a: 0.082, n: 0.03 };

let cached: { body: Sculpt; arms: Sculpt } | null = null;

function buildSculpt(): { body: Sculpt; arms: Sculpt } {
  if (cached) return cached;
  const prims: Prim[] = [
    ellipsoid([0, 0.955, 0.005], [0.168, 0.13, 0.125], { bone: B.hips, region: REGION.pants }),
    ellipsoid([0, 1.1, 0], [0.155, 0.17, 0.112], { bone: B.spine, region: REGION.jersey, blend: 0.06 }),
    ellipsoid([0, 1.3, 0.005], [0.182, 0.2, 0.125], { bone: B.chest, region: REGION.jersey, blend: 0.06 }),
    capsule([-0.11, 1.435, 0.01], [0.11, 1.435, 0.01], 0.07, 0.07, { bone: B.chest, region: REGION.jersey, blend: 0.05 }),
    capsule([0, 1.44, 0.012], [0, 1.575, 0], 0.066, 0.06, { bone: B.neck, region: REGION.cloth, blend: 0.035 }),
    // Chest rig, belt and pod pack
    box([0, 1.27, -0.012], [0.135, 0.125, 0.128], 0.045, { bone: B.chest, region: REGION.vest, rigid: true, blend: 0.012 }),
    ...[-0.085, 0, 0.085].map((x) => box([x, 1.215, -0.14], [0.036, 0.062, 0.026], 0.014, { bone: B.chest, region: REGION.vest, rigid: true, blend: 0.006 })),
    box([0, 1.33, 0.105], [0.125, 0.13, 0.045], 0.03, { bone: B.chest, region: REGION.vest, rigid: true, blend: 0.012 }),
    capsule([-0.13, 1.44, -0.05], [-0.1, 1.44, 0.08], 0.032, 0.032, { bone: B.chest, region: REGION.vest, rigid: true, blend: 0.03 }),
    capsule([0.13, 1.44, -0.05], [0.1, 1.44, 0.08], 0.032, 0.032, { bone: B.chest, region: REGION.vest, rigid: true, blend: 0.03 }),
    box([0, 1.03, 0.002], [0.17, 0.03, 0.128], 0.02, { bone: B.hips, region: REGION.vest, rigid: true, blend: 0.01 }),
    ...[-0.11, -0.037, 0.037, 0.11].map((x) => capsule([x, 0.98, 0.158 - Math.abs(x) * 0.25], [x * 1.05, 1.15, 0.165 - Math.abs(x) * 0.25], 0.0325, 0.03, { bone: B.spine, region: REGION.pod, blend: 0.003, rigid: true })),
  ];
  for (const s of [1, -1]) {
    const [arm, fore, leg, shin, foot] = s > 0 ? [B.armR, B.foreR, B.legR, B.shinR, B.footR] : [B.armL, B.foreL, B.legL, B.shinL, B.footL];
    const d = armDir(s), out: V3 = [0.866 * s, 0.5, 0];
    const back = (p: V3, l: number): V3 => [p[0] + out[0] * l * 0.6, p[1] + out[1] * l * 0.6, p[2] + l * 0.8];
    prims.push(
      ellipsoid(shoulder(s), [0.078, 0.078, 0.076], { bone: arm, region: REGION.jersey, blend: 0.05 }),
      capsule(shoulder(s), elbow(s), 0.068, 0.054, { bone: arm, region: REGION.sleeve, blend: 0.04 }),
      capsule(elbow(s), along(elbow(s), d, FORE * 0.9), 0.055, 0.043, { bone: fore, region: REGION.sleeve, blend: 0.03 }),
      capsule(back(elbow(s), 0.022), along(back(elbow(s), 0.02), d, 0.12), 0.046, 0.036, { bone: fore, region: REGION.pad, rigid: true, blend: 0.012 }),
      capsule(hip(s), knee(s), 0.092, 0.064, { bone: leg, region: REGION.pants, blend: 0.05 }),
      capsule(knee(s), along(ankle(s), [0, 1, 0], 0.08), 0.066, 0.052, { bone: shin, region: REGION.pants, blend: 0.03 }),
      box([0.095 * s, knee(s)[1] - 0.03, -0.045], [0.05, 0.085, 0.034], 0.026, { bone: shin, region: REGION.pad, rigid: true, blend: 0.012 }),
      capsule([0.095 * s, 0.17, 0.006], [0.095 * s, 0.07, 0.006], 0.052, 0.05, { bone: foot, region: REGION.boot, blend: 0.015 }),
      box([0.095 * s, 0.045, -0.06], [0.048, 0.045, 0.135], 0.035, { bone: foot, region: REGION.boot, blend: 0.03 }),
    );
  }
  // Loose cloth: long folds that gather towards the joints.
  const folds = (x: number, y: number, z: number) =>
    0.0032 * Math.sin(y * 62 + Math.sin(x * 38 + z * 21) * 1.9) * Math.sin(x * 27 - z * 33 + y * 9) + 0.0016 * Math.sin(y * 120 + x * 70 - z * 50);
  const body = emptySculpt();
  sculpt(body, prims, [-0.52, -0.03, -0.26], [0.52, 1.62, 0.26], 0.0135, folds);

  // Head: helmet, mask and jaw guard, rigid on the head bone.
  const h = (region: number, blend = 0.008) => ({ bone: B.head, region, blend });
  const head: Prim[] = [
    ellipsoid([0, 1.692, 0.018], [0.102, 0.122, 0.122], h(REGION.helmet)),
    ellipsoid([0, 1.655, -0.03], [0.094, 0.105, 0.103], h(REGION.mask, 0.012)),
    box([0, 1.592, -0.078], [0.052, 0.044, 0.062], 0.036, h(REGION.mask, 0.03)),
    box([0, 1.6, -0.142], [0.024, 0.018, 0.012], 0.008, h(REGION.trim, 0.008)),
    box([0.049, 1.598, -0.108], [0.012, 0.024, 0.03], 0.008, h(REGION.trim, 0.006)),
    box([-0.049, 1.598, -0.108], [0.012, 0.024, 0.03], 0.008, h(REGION.trim, 0.006)),
    ellipsoid([0.096, 1.645, 0.0], [0.02, 0.058, 0.052], h(REGION.trim, 0.012)),
    ellipsoid([-0.096, 1.645, 0.0], [0.02, 0.058, 0.052], h(REGION.trim, 0.012)),
    box([0, 1.752, -0.128], [0.078, 0.009, 0.055], 0.008, h(REGION.trim, 0.02)),
    capsule([0, 1.8, -0.06], [0, 1.795, 0.09], 0.016, 0.014, h(REGION.trim, 0.02)),
    // Goggle frame
    capsule([-0.082, 1.722, -0.075], [0, 1.728, -0.138], 0.011, 0.012, h(REGION.trim)), capsule([0.082, 1.722, -0.075], [0, 1.728, -0.138], 0.011, 0.012, h(REGION.trim)),
    capsule([-0.084, 1.64, -0.07], [-0.03, 1.632, -0.13], 0.011, 0.011, h(REGION.trim)), capsule([0.084, 1.64, -0.07], [0.03, 1.632, -0.13], 0.011, 0.011, h(REGION.trim)),
    capsule([-0.03, 1.632, -0.13], [0, 1.645, -0.135], 0.011, 0.011, h(REGION.trim)), capsule([0.03, 1.632, -0.13], [0, 1.645, -0.135], 0.011, 0.011, h(REGION.trim)),
  ];
  sculpt(body, head, [-0.13, 1.53, -0.21], [0.13, 1.84, 0.17], 0.0068);

  const arms = emptySculpt();
  for (const s of [1, -1]) {
    const w = wrist(s), axes = handAxes(s), [a, g, n] = axes, bone = s > 0 ? B.handR : B.handL;
    const p = (u: number, v: number, m: number): V3 => [w[0] + a[0] * u + g[0] * v + n[0] * m, w[1] + a[1] * u + g[1] * v + n[1] * m, w[2] + a[2] * u + g[2] * v + n[2] * m];
    const t = (region: number, blend = 0.006) => ({ bone, region, blend });
    const hand: Prim[] = [
      capsule(p(-0.035, 0, 0), p(0.015, 0, 0), 0.041, 0.034, t(REGION.trim)),
      box(p(0.052, 0, 0.0), [0.042, 0.043, 0.0165], 0.015, t(REGION.glove, 0.02), axes),
      box(p(0.055, 0, -0.016), [0.03, 0.034, 0.008], 0.007, t(REGION.pad, 0.004), axes),
      capsule(p(0.025, 0.036, 0.006), p(0.066, 0.052, 0.03), 0.0145, 0.0125, t(REGION.glove, 0.014)),
      capsule(p(0.066, 0.052, 0.03), p(0.096, 0.038, 0.052), 0.0125, 0.011, t(REGION.glove)),
    ];
    for (let f = 0; f < 4; f++) {
      const v = 0.032 - f * 0.0215, l = f === 1 || f === 2 ? 0.006 : 0;
      hand.push(
        capsule(p(0.09, v, 0.002), p(0.118 + l, v, 0.024), 0.0122, 0.0116, t(REGION.glove, 0.005)),
        capsule(p(0.118 + l, v, 0.024), p(0.108, v, 0.056), 0.0116, 0.011, t(REGION.glove, 0.004)),
        capsule(p(0.108, v, 0.056), p(0.082, v, 0.06), 0.011, 0.01, t(REGION.glove, 0.004)),
      );
    }
    const lo = [1e3, 1e3, 1e3], hi = [-1e3, -1e3, -1e3];
    for (const c of [p(-0.08, 0, 0), p(0.14, 0.07, 0.08), p(0.14, -0.06, -0.04), p(-0.03, 0.07, 0.08), p(0.14, -0.06, 0.08)]) c.forEach((x, i) => { lo[i] = Math.min(lo[i]!, x - 0.03); hi[i] = Math.max(hi[i]!, x + 0.03); });
    sculpt(arms, hand, lo as unknown as V3, hi as unknown as V3, 0.0052);
  }
  cached = { body, arms };
  return cached;
}

function join(a: Sculpt, b: Sculpt): Sculpt {
  const n = a.region.length;
  return {
    position: a.position.concat(b.position), normal: a.normal.concat(b.normal), uv: a.uv.concat(b.uv), region: a.region.concat(b.region),
    skinIndex: a.skinIndex.concat(b.skinIndex), skinWeight: a.skinWeight.concat(b.skinWeight), index: a.index.concat(b.index.map((i) => i + n)),
  };
}
/** Only the triangles moved by the arms, for the first-person view. */
function armsOnly(s: Sculpt): Sculpt {
  const isArm = (v: number) => {
    let w = 0;
    for (let i = 0; i < 4; i++) { const b = s.skinIndex[v * 4 + i]!; if (b === B.foreR || b === B.foreL || b === B.handR || b === B.handL || b === B.armR || b === B.armL) w += s.skinWeight[v * 4 + i]!; }
    return w > 0.6;
  };
  const index: number[] = [];
  for (let i = 0; i < s.index.length; i += 3) if (isArm(s.index[i]!) && isArm(s.index[i + 1]!) && isArm(s.index[i + 2]!)) index.push(s.index[i]!, s.index[i + 1]!, s.index[i + 2]!);
  return { ...s, index };
}

export type Outfit = 'rookie' | 'sharpshooter' | 'shield' | 'player';
type Palette = Record<keyof typeof REGION, number>;
const OUTFITS: Record<Outfit, Palette & { lens: number; accent: number }> = {
  rookie: { jersey: 0xd9742b, sleeve: 0xa8987c, pants: 0x6b6253, pad: 0x26282b, glove: 0x2d2f33, boot: 0x3b2c20, vest: 0x474a3a, pod: 0xe0a23a, cloth: 0x2a2c30, helmet: 0xd9742b, mask: 0x2b2e33, trim: 0x15171a, lens: 0xffa03a, accent: 0xff9a3c },
  sharpshooter: { jersey: 0x5b3a8c, sleeve: 0x2c2838, pants: 0x2a2b33, pad: 0x6d4fb0, glove: 0x1f2024, boot: 0x1d1d20, vest: 0x1e2026, pod: 0x8a63d8, cloth: 0x1b1a22, helmet: 0x2a2734, mask: 0x4a3278, trim: 0x101114, lens: 0xc05cff, accent: 0xc79bff },
  shield: { jersey: 0x9c2424, sleeve: 0x3a3c40, pants: 0x3a3c40, pad: 0x1c1d20, glove: 0x1c1d20, boot: 0x1e1c1b, vest: 0x2a2c30, pod: 0xb8b8b8, cloth: 0x1f2023, helmet: 0xb02a2a, mask: 0x222428, trim: 0x101113, lens: 0xff5a3a, accent: 0xff7a5c },
  player: { jersey: 0x127a86, sleeve: 0x24505a, pants: 0x3f4a45, pad: 0x1f2426, glove: 0x23292b, boot: 0x2b2622, vest: 0x2c3431, pod: 0x35c2c9, cloth: 0x20282a, helmet: 0x127a86, mask: 0x23282a, trim: 0x121516, lens: 0x58e0ff, accent: 0x6ff0ff },
};

/** The paintball marker. Origin is the pistol grip, muzzle towards -Z. */
export const MUZZLE = new THREE.Vector3(0, 0.082, -0.56);
const FOREGRIP = new THREE.Vector3(0, 0.012, -0.235);
export function buildMarker(accent: number, long = false): THREE.Group {
  const dark: THREE.BufferGeometry[] = [], metal: THREE.BufferGeometry[] = [], color: THREE.BufferGeometry[] = [];
  const add = (list: THREE.BufferGeometry[], g: THREE.BufferGeometry, x: number, y: number, z: number, rx = 0, ry = 0, rz = 0) => {
    g.rotateX(rx).rotateY(ry).rotateZ(rz).translate(x, y, z); list.push(g.index ? g.toNonIndexed() : g);
  };
  const tube = (r1: number, r2: number, l: number) => new THREE.CylinderGeometry(r1, r2, l, 20);
  const slab = (w: number, h: number, d: number, bevel = 0.005) => {
    const s = new THREE.Shape(); const x = w / 2 - bevel, y = h / 2 - bevel;
    s.moveTo(-x, -y - bevel); s.lineTo(x, -y - bevel); s.lineTo(x + bevel, -y); s.lineTo(x + bevel, y); s.lineTo(x, y + bevel); s.lineTo(-x, y + bevel); s.lineTo(-x - bevel, y); s.lineTo(-x - bevel, -y);
    return new THREE.ExtrudeGeometry(s, { depth: d - bevel * 2, bevelEnabled: true, bevelSize: bevel * 0.6, bevelThickness: bevel, bevelSegments: 1 }).translate(0, 0, -d / 2 + bevel);
  };
  const L = long ? 0.12 : 0;
  add(dark, slab(0.036, 0.105, 0.048, 0.01), 0, -0.02, 0.008, 0.22);
  add(color, slab(0.038, 0.056, 0.27), 0, 0.075, -0.06);
  add(dark, slab(0.04, 0.018, 0.3), 0, 0.038, -0.07);
  add(dark, slab(0.028, 0.012, 0.2), 0, 0.109, -0.05);
  for (let i = 0; i < 7; i++) add(dark, slab(0.03, 0.008, 0.014, 0.002), 0, 0.118, -0.13 + i * 0.026);
  add(metal, tube(0.0135, 0.0135, 0.34 + L), 0, 0.082, -0.36 - L / 2, Math.PI / 2);
  add(dark, tube(0.0175, 0.0175, 0.1), 0, 0.082, -0.24, Math.PI / 2);
  add(dark, tube(0.018, 0.018, 0.07), 0, 0.082, -0.52 - L, Math.PI / 2);
  add(dark, tube(0.0175, 0.02, 0.1), 0, 0.002, -0.235);
  add(dark, new THREE.TorusGeometry(0.028, 0.004, 8, 18, Math.PI), 0, 0.03, -0.052, Math.PI, Math.PI / 2);
  add(metal, slab(0.006, 0.03, 0.007, 0.002), 0, 0.014, -0.046, -0.25);
  add(dark, tube(0.02, 0.024, 0.05), 0, 0.125, -0.13);
  const hopper = new THREE.SphereGeometry(1, 28, 18); hopper.scale(0.043, 0.038, 0.088); add(dark, hopper, 0, 0.166, -0.1);
  const lid = new THREE.SphereGeometry(1, 24, 10, 0, Math.PI * 2, 0, 0.9); lid.scale(0.036, 0.0425, 0.076); add(color, lid, 0, 0.1645, -0.1);
  // Air tank doubles as the stock
  add(metal, new THREE.CapsuleGeometry(0.041, 0.15, 8, 22), 0, 0.02, 0.2, Math.PI / 2 - 0.12);
  add(dark, tube(0.02, 0.024, 0.05), 0, 0.034, 0.085, Math.PI / 2 - 0.12);
  add(dark, tube(0.0425, 0.0425, 0.05), 0, 0.02, 0.2, Math.PI / 2 - 0.12);
  if (long) { add(dark, tube(0.021, 0.018, 0.17), 0, 0.152, 0.02, Math.PI / 2); add(metal, tube(0.024, 0.024, 0.02), 0, 0.152, -0.07, Math.PI / 2); }

  const group = new THREE.Group();
  const mesh = (list: THREE.BufferGeometry[], m: THREE.Material) => {
    for (const g of list) for (const name of Object.keys(g.attributes)) if (!['position', 'normal', 'uv'].includes(name)) g.deleteAttribute(name);
    const x = new THREE.Mesh(mergeGeometries(list), m); x.castShadow = true; group.add(x);
  };
  mesh(dark, new THREE.MeshStandardMaterial({ color: 0x1b1d20, roughness: 0.55, metalness: 0.25 }));
  mesh(metal, new THREE.MeshStandardMaterial({ color: 0x9aa1a8, roughness: 0.28, metalness: 0.95 }));
  mesh(color, new THREE.MeshStandardMaterial({ color: new THREE.Color(accent).multiplyScalar(0.55), roughness: 0.42, metalness: 0.4 }));
  group.userData.muzzle = MUZZLE.clone().setZ(MUZZLE.z - L);
  return group;
}

export interface Pose {
  /** 0 crouched behind cover, 1 standing to shoot. */
  rise: number;
  /** World point the marker points at. */
  aim: THREE.Vector3;
  /** 0 marker held low, 1 shouldered. */
  ready: number;
  /** Kick from firing, 1 fading to 0. */
  recoil: number;
  /** Flinch from being hit, 1 fading to 0. */
  hit: number;
  /** 0 to 1 progress of going down. */
  down: number;
  reload: number;
  time: number;
}

const v = (): THREE.Vector3 => new THREE.Vector3();
const smooth = (x: number) => { const t = Math.min(1, Math.max(0, x)); return t * t * (3 - 2 * t); };
const mix = (a: number, b: number, t: number) => a + (b - a) * t;
const frame = (dir: THREE.Vector3, pole: THREE.Vector3): THREE.Quaternion => {
  const x = dir.clone().normalize(), z = v().crossVectors(x, pole).normalize(), y = v().crossVectors(z, x);
  return new THREE.Quaternion().setFromRotationMatrix(new THREE.Matrix4().makeBasis(x, y, z));
};

export class Character {
  readonly root = new THREE.Group();
  readonly marker: THREE.Group;
  readonly mesh: THREE.SkinnedMesh;
  readonly shield: THREE.Group | null = null;
  private readonly bones: THREE.Bone[];
  private readonly lens: THREE.Mesh | null = null;
  private readonly glow: THREE.MeshStandardMaterial | null = null;
  private readonly invBind = new Map<number, THREE.Quaternion>();

  constructor(readonly outfit: Outfit, assets: Assets, firstPerson = false) {
    const { body, arms } = buildSculpt(), look = OUTFITS[outfit];
    const all = join(body, arms), palette = (Object.keys(REGION) as (keyof typeof REGION)[]).map((k) => look[k]);
    const shade = (x: number, y: number, z: number, r: number): number => {
      if (r === REGION.jersey) return Math.abs(x) < 0.03 || (y > 1.36 && y < 1.385) ? 0.55 : 1;
      if (r === REGION.pants) return 0.86 + 0.16 * Math.sin(x * 31 + Math.sin(y * 23) * 2) * Math.sin(y * 19 + z * 27);
      if (r === REGION.helmet) return Math.abs(y - 1.69) < 0.017 ? 0.18 : 1;
      if (r === REGION.mask) return y < 1.64 && Math.sin(y * 420) > 0.35 && z < -0.06 ? 0.45 : 1;
      return 1;
    };
    const geometry = toGeometry(firstPerson ? armsOnly(all) : all, palette, shade);
    const material = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.82, metalness: 0, normalMap: assets.fabricNormal, normalScale: new THREE.Vector2(0.7, 0.7) });
    this.mesh = new THREE.SkinnedMesh(geometry, material);
    this.mesh.castShadow = !firstPerson;
    this.mesh.receiveShadow = true;
    this.mesh.frustumCulled = false;

    this.bones = JOINTS.map(() => new THREE.Bone());
    JOINTS.forEach((p, i) => {
      const parent = PARENT[i]!, o = parent < 0 ? [0, 0, 0] : JOINTS[parent]!;
      this.bones[i]!.position.set(p[0] - o[0]!, p[1] - o[1]!, p[2] - o[2]!);
      if (parent >= 0) this.bones[parent]!.add(this.bones[i]!);
    });
    this.root.add(this.bones[0]!, this.mesh);
    this.root.updateMatrixWorld(true);
    this.mesh.bind(new THREE.Skeleton(this.bones));
    for (const s of [1, -1]) {
      const d = new THREE.Vector3(...armDir(s)), back = new THREE.Vector3(0, 0, 1), down = new THREE.Vector3(0, -1, 0), fwd = new THREE.Vector3(0, 0, -1);
      const [arm, fore, hand, leg, shin] = s > 0 ? [B.armR, B.foreR, B.handR, B.legR, B.shinR] : [B.armL, B.foreL, B.handL, B.legL, B.shinL];
      for (const b of [arm, fore]) this.invBind.set(b, frame(d, back).invert());
      for (const b of [leg, shin]) this.invBind.set(b, frame(down, fwd).invert());
      const [a, g] = handAxes(s);
      this.invBind.set(hand, frame(new THREE.Vector3(...a), new THREE.Vector3(...g)).invert());
    }

    this.marker = buildMarker(look.accent, outfit === 'sharpshooter');
    this.root.add(this.marker);
    if (!firstPerson) {
      // Goggle lens: a curved strip that sits just proud of the mask.
      const strip = new THREE.SphereGeometry(1, 40, 14, Math.PI * 1.5 - 1.02, 2.04, 1.13, 0.72).scale(0.098, 0.115, 0.112).translate(0, 1.68 - 1.57, -0.03);
      this.glow = new THREE.MeshPhysicalMaterial({ color: new THREE.Color(look.lens).multiplyScalar(0.42), metalness: 0.85, roughness: 0.09, envMapIntensity: 1.9, emissive: look.lens, emissiveIntensity: 0.06, side: THREE.DoubleSide });
      this.lens = new THREE.Mesh(strip, this.glow);
      this.bones[B.head]!.add(this.lens);
    }
    if (outfit === 'shield') { this.shield = buildShield(assets); this.root.add(this.shield); }
  }

  bone(name: keyof typeof B): THREE.Bone { return this.bones[B[name]]!; }
  headCenter(out = v()): THREE.Vector3 { return this.bone('head').localToWorld(out.set(0, 0.09, -0.02)); }
  chestCenter(out = v()): THREE.Vector3 { return this.bone('chest').localToWorld(out.set(0, 0.05, 0)); }
  muzzle(out = v()): THREE.Vector3 { return this.marker.localToWorld(out.copy(this.marker.userData.muzzle as THREE.Vector3)); }
  setLensGlow(k: number): void { if (this.glow) this.glow.emissiveIntensity = 0.06 + k; }
  setFade(visible: boolean): void { this.root.visible = visible; }

  private setWorld(index: number, q: THREE.Quaternion): void {
    const parent = this.bones[index]!.parent!.getWorldQuaternion(new THREE.Quaternion()).invert();
    this.bones[index]!.quaternion.copy(parent.multiply(q));
    this.bones[index]!.updateMatrixWorld(true);
  }
  /** Bends a two-bone limb so its end reaches `target`, with the joint pushed towards `pole`. */
  private reach(a: number, b: number, la: number, lb: number, target: THREE.Vector3, pole: THREE.Vector3): void {
    const from = this.bones[a]!.getWorldPosition(v()), to = target.clone().sub(from);
    const d = Math.min(la + lb - 0.002, Math.max(0.08, to.length())); to.normalize();
    const side = pole.clone().addScaledVector(to, -pole.dot(to)).normalize();
    const cos = Math.min(1, Math.max(-1, (la * la + d * d - lb * lb) / (2 * la * d))), sin = Math.sqrt(1 - cos * cos);
    const mid = from.clone().addScaledVector(to, la * cos).addScaledVector(side, la * sin), end = from.clone().addScaledVector(to, d);
    // The bind-pose pole is recorded on the bending side, so elbows and knees keep a sensible twist.
    this.setWorld(a, frame(mid.clone().sub(from), side).multiply(this.invBind.get(a)!));
    this.setWorld(b, frame(end.sub(mid), side).multiply(this.invBind.get(b)!));
  }

  /** Poses the whole body from a few numbers. Feet stay planted; arms always reach the marker. */
  pose(p: Pose): void {
    const rise = smooth(p.rise), down = smooth(p.down), t = p.time, breathe = Math.sin(t * 1.9) * 0.006;
    const yawToAim = this.root.worldToLocal(p.aim.clone());
    const yaw = Math.max(-0.7, Math.min(0.7, Math.atan2(-yawToAim.x, -yawToAim.z))) * (1 - down);
    const hips = this.bones[0]!;
    const lunge = Math.sin(Math.min(1, p.rise) * Math.PI) * 0.03;
    hips.position.set(0.02 * Math.sin(t * 0.9) * rise, mix(0.33, 0.885, rise) - down * 0.42 + breathe, mix(0.1, 0.04, rise) + p.hit * 0.07 + down * 0.16);
    hips.rotation.set(mix(-0.35, -0.08, rise) - lunge, yaw * 0.45 + 0.32 * rise, 0, 'YXZ');
    const lean = mix(-0.52, -0.1, rise) + p.hit * 0.28 + down * 0.35;
    this.bones[B.spine]!.rotation.set(lean * 0.5, yaw * 0.2 - 0.1 * rise, p.hit * 0.1, 'YXZ');
    this.bones[B.chest]!.rotation.set(lean * 0.5 + breathe * 0.8, yaw * 0.35 - 0.12 * rise, p.hit * 0.12, 'YXZ');
    this.root.updateMatrixWorld(true);

    const rootQ = this.root.getWorldQuaternion(new THREE.Quaternion());
    const dir = (x: number, y: number, z: number) => new THREE.Vector3(x, y, z).applyQuaternion(rootQ);

    // Head looks at the aim point, tipped onto the marker while it is shouldered.
    const headPos = this.bones[B.head]!.getWorldPosition(v()), look = p.aim.clone().sub(headPos).normalize();
    const lookQ = new THREE.Quaternion().setFromRotationMatrix(new THREE.Matrix4().lookAt(v(), look, dir(0, 1, 0)));
    lookQ.multiply(new THREE.Quaternion().setFromEuler(new THREE.Euler(p.hit * 0.45 + down * 0.3 + p.reload * -0.35, p.hit * 0.3, -0.13 * p.ready * rise + p.hit * 0.25)));
    this.bones[B.neck]!.rotation.set(-lean * 0.5, 0, 0);
    this.bones[B.neck]!.updateMatrixWorld(true);
    this.setWorld(B.head, lookQ);

    // Marker: shouldered along the aim line, or held low across the chest.
    const chestQ = this.bones[B.chest]!.getWorldQuaternion(new THREE.Quaternion());
    const shoulderR = this.bones[B.armR]!.getWorldPosition(v()), ready = smooth(p.ready) * (1 - down);
    const aimDir = p.aim.clone().sub(shoulderR).normalize(), up = dir(0, 1, 0), right = v().crossVectors(aimDir, up).normalize();
    const high = shoulderR.clone().addScaledVector(aimDir, 0.27 - p.recoil * 0.045).addScaledVector(up, 0.035 + p.recoil * 0.008).addScaledVector(right, this.shield ? 0.1 : -0.075).addScaledVector(up, this.shield ? -0.09 : 0);
    const low = this.chestCenter().add(new THREE.Vector3(0.1, -0.16, -0.3).applyQuaternion(chestQ));
    const highQ = new THREE.Quaternion().setFromRotationMatrix(new THREE.Matrix4().lookAt(v(), aimDir, up)).multiply(new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(1, 0, 0), p.recoil * 0.07));
    const lowQ = chestQ.clone().multiply(new THREE.Quaternion().setFromEuler(new THREE.Euler(0.75 + p.reload * 0.25, 0.55, 0.35 * p.reload, 'YXZ')));
    const pos = low.lerp(high, ready), rot = lowQ.slerp(highQ, ready);
    this.marker.position.copy(this.root.worldToLocal(pos.clone()));
    this.marker.quaternion.copy(rootQ.clone().invert().multiply(rot));
    this.marker.updateMatrixWorld(true);

    const gripAt = (local: THREE.Vector3) => this.marker.localToWorld(local.clone());
    const mDir = (x: number, y: number, z: number) => new THREE.Vector3(x, y, z).applyQuaternion(rot);
    // Right hand on the pistol grip: fingers wrap forwards around a vertical bar.
    this.hold(1, gripAt(new THREE.Vector3(0, -0.012, 0.006)), mDir(0.12, 0.2, -1), mDir(0, 1, 0.2), dir(0.75, -0.6, 0.35));
    if (this.shield) {
      const hold = this.chestCenter().add(new THREE.Vector3(-0.1, mix(-0.05, -0.02, rise), -0.4 + p.recoil * 0.02 + p.hit * 0.1).applyQuaternion(rootQ));
      hold.y = Math.min(hold.y, this.headCenter().y - 0.6) - down * 0.3;
      this.shield.position.copy(this.root.worldToLocal(hold.clone()));
      this.shield.rotation.set(-0.06 + down * 0.7, yaw, down * 0.4);
      this.shield.updateMatrixWorld(true);
      this.hold(-1, this.shield.localToWorld(new THREE.Vector3(-0.02, -0.04, 0.07)), dir(0.7, 0.1, -0.6), dir(0, 1, 0), dir(-0.7, -0.6, 0.3));
    } else {
      const loading = Math.sin(Math.min(1, p.reload) * Math.PI);
      const at = gripAt(FOREGRIP.clone().lerp(new THREE.Vector3(-0.02, 0.26, -0.1), loading));
      this.hold(-1, at, mDir(0.35, 0.35, -0.85), mDir(0, 1, 0.05), dir(-0.7, -0.75, 0.2));
    }

    for (const s of [1, -1]) {
      const wide = mix(0.17, 0.13, rise) * s;
      const foot = this.root.localToWorld(new THREE.Vector3(wide, 0.085, (s > 0 ? mix(0.22, 0.2, rise) : -0.12)));
      const [leg, shin, f] = s > 0 ? [B.legR, B.shinR, B.footR] : [B.legL, B.shinL, B.footL];
      this.reach(leg, shin, THIGH, SHIN, foot, dir(0.35 * s, 0, -1));
      this.setWorld(f, rootQ.clone().multiply(new THREE.Quaternion().setFromEuler(new THREE.Euler(0, s > 0 ? -0.45 : 0.1, 0))));
    }
  }

  private hold(s: 1 | -1, grip: THREE.Vector3, along: THREE.Vector3, axis: THREE.Vector3, pole: THREE.Vector3): void {
    const [arm, fore, hand] = s > 0 ? [B.armR, B.foreR, B.handR] : [B.armL, B.foreL, B.handL];
    const q = frame(along, axis).multiply(this.invBind.get(hand)!);
    const [a, , n] = handAxes(s);
    const offset = new THREE.Vector3(...a).multiplyScalar(GRIP.a).addScaledVector(new THREE.Vector3(...n), GRIP.n).applyQuaternion(q);
    this.reach(arm, fore, UPPER, FORE, grip.clone().sub(offset), pole);
    this.setWorld(hand, q);
  }
}

export const SHIELD_SIZE = { w: 0.62, h: 0.9 };
function buildShield(assets: Assets): THREE.Group {
  const g = new THREE.Group(), { w, h } = SHIELD_SIZE;
  const curve = (geo: THREE.BufferGeometry, k = 0.5) => {
    const p = geo.attributes.position!;
    for (let i = 0; i < p.count; i++) p.setZ(i, p.getZ(i) + p.getX(i) ** 2 * k);
    geo.computeVertexNormals();
    return geo;
  };
  const metal = new THREE.MeshStandardMaterial({ ...assets.pbr('rusty_painted_metal', 0.5, 0.75), color: 0xffffff, roughness: 0.8, metalness: 0.25 });
  const trim = new THREE.MeshStandardMaterial({ color: 0x1c1e21, roughness: 0.6, metalness: 0.4 });
  const plate = new THREE.Mesh(curve(new THREE.BoxGeometry(w, h, 0.02, 14, 4, 1)), metal);
  const rail = (pw: number, ph: number, x: number, y: number) => { const m = new THREE.Mesh(curve(new THREE.BoxGeometry(pw, ph, 0.035, 14, 1, 1).translate(x, y, 0)), trim); m.castShadow = true; return m; };
  g.add(plate, rail(w + 0.02, 0.035, 0, h / 2), rail(w + 0.02, 0.035, 0, -h / 2), rail(0.035, h, w / 2, 0), rail(0.035, h, -w / 2, 0));
  const chevron = new THREE.Mesh(curve(new THREE.PlaneGeometry(w * 0.8, 0.13, 14, 1).translate(0, 0.2, 0.0135).rotateY(Math.PI)), new THREE.MeshStandardMaterial({ map: hazardTexture(), roughness: 0.6, side: THREE.DoubleSide }));
  g.add(chevron);
  const handle = new THREE.Mesh(new THREE.CapsuleGeometry(0.014, 0.12, 4, 10).translate(-0.02, -0.04, 0.07), trim);
  g.add(handle);
  plate.castShadow = true;
  return g;
}
function hazardTexture(): THREE.Texture {
  const c = document.createElement('canvas'); c.width = 256; c.height = 64;
  const x = c.getContext('2d')!;
  x.fillStyle = '#e8b52c'; x.fillRect(0, 0, 256, 64); x.fillStyle = '#17181a';
  for (let i = -1; i < 8; i++) { x.beginPath(); x.moveTo(i * 40, 64); x.lineTo(i * 40 + 20, 64); x.lineTo(i * 40 + 52, 0); x.lineTo(i * 40 + 32, 0); x.fill(); }
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace;
  return t;
}
