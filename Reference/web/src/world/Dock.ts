import * as THREE from 'three';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import { CONFIG } from '../config';
import { seeded } from '../game/types';
import type { Assets } from './Assets';

const W = CONFIG.world;
const rnd = seeded(11);
const span = (a: number, b: number) => a + (b - a) * rnd();

/** A board with its texture taken from inside a single plank of the source image. */
function board(w: number, h: number, d: number, strip: (i: number) => [number, number], acrossU: boolean, density = 0.5): THREE.BufferGeometry {
  const g = new THREE.BoxGeometry(w, h, d);
  const p = g.attributes.position!, n = g.attributes.normal!, uv = g.attributes.uv!;
  const [lo, hi] = strip(Math.floor(rnd() * 9)), shift = rnd();
  const dims = [w, h, d], longest = dims.indexOf(Math.max(...dims));
  const tone = span(0.78, 1.12), colors = new Float32Array(p.count * 3);
  for (let i = 0; i < p.count; i++) {
    const pos = [p.getX(i), p.getY(i), p.getZ(i)], nor = [Math.abs(n.getX(i)), Math.abs(n.getY(i)), Math.abs(n.getZ(i))];
    const normalAxis = nor.indexOf(Math.max(...nor));
    const across = [0, 1, 2].find((a) => a !== longest && a !== normalAxis) ?? (longest + 1) % 3;
    const s = THREE.MathUtils.lerp(lo, hi, pos[across]! / dims[across]! + 0.5), t = pos[longest]! * density + shift;
    if (acrossU) uv.setXY(i, s, t); else uv.setXY(i, t, s);
    colors[i * 3] = tone; colors[i * 3 + 1] = tone * span(0.985, 1); colors[i * 3 + 2] = tone * span(0.96, 1);
  }
  g.setAttribute('color', new THREE.BufferAttribute(colors, 3));
  return g;
}
const greyStrip = (i: number): [number, number] => [0.07 + i * 0.1115, 0.158 + i * 0.1115];
const warmStrip = (i: number): [number, number] => [0.012 + i / 12, 0.071 + i / 12];

export class Dock {
  readonly group = new THREE.Group();
  /** Solid things a shot can stop on. */
  readonly blockers: THREE.Box3[] = [];
  readonly wall: THREE.Mesh;
  private readonly lamps: THREE.MeshStandardMaterial;
  private readonly floating: { object: THREE.Object3D; phase: number }[] = [];
  private readonly flags: THREE.Mesh[] = [];

  constructor(private readonly assets: Assets) {
    const grey = new THREE.MeshStandardMaterial({ ...assets.pbr('weathered_planks'), color: new THREE.Color(1.25, 1.02, 0.84), vertexColors: true, envMapIntensity: 0.8 });
    const warm = new THREE.MeshStandardMaterial({ ...assets.pbr('wood_floor_deck'), color: new THREE.Color(1.75, 1.85, 1.75), vertexColors: true, envMapIntensity: 0.7 });
    this.lamps = new THREE.MeshStandardMaterial({ color: 0xffe2b0, emissive: 0xffb25a, emissiveIntensity: 1 });

    this.deck(grey);
    this.wall = this.playerWall();
    W.cover.forEach((c, i) => this.crate(c.x, c.z, warm, i));
    this.props(grey);
    this.group.traverse((o) => { if (o instanceof THREE.Mesh) o.receiveShadow = true; });
  }

  private put(geometry: THREE.BufferGeometry, material: THREE.Material, cast = true): THREE.Mesh {
    const m = new THREE.Mesh(geometry, material);
    m.castShadow = cast; m.receiveShadow = true;
    this.group.add(m);
    return m;
  }

  private deck(wood: THREE.Material): void {
    const planks: THREE.BufferGeometry[] = [], width = 0.225, near = 5, far = W.pierEnd;
    for (let x = -W.pierHalfWidth; x < W.pierHalfWidth; x += width) {
      let z = near + span(0, 2);
      while (z > far) {
        const len = Math.min(span(3.4, 5), z - far);
        if (len > 0.1) planks.push(board(width - 0.012, 0.05, len - 0.01, greyStrip, true, 0.34).rotateZ(span(-0.006, 0.006)).translate(x + width / 2, -0.025 + span(-0.004, 0.003), z - len / 2));
        z -= len;
      }
    }
    this.put(mergeGeometries(planks), wood, false);
    // Dark underside so no water shows between planks, then beams, kerb and pilings.
    const under = this.put(new THREE.BoxGeometry(W.pierHalfWidth * 2 - 0.1, 0.1, near - far + 1.8), new THREE.MeshStandardMaterial({ color: 0x120d0a, roughness: 1 }), false);
    under.position.set(0, -0.11, (near + far) / 2 + 0.95);
    const beams: THREE.BufferGeometry[] = [];
    for (let x = -W.pierHalfWidth; x < W.pierHalfWidth; x += 4) beams.push(board(3.98, 0.17, 0.24, greyStrip, true).translate(x + 2, 0.085, far + 0.14));
    for (const s of [-1, 1]) for (let z = near; z > far; z -= 4) beams.push(board(0.24, 0.17, 3.98, greyStrip, true).translate(s * (W.pierHalfWidth - 0.14), 0.085, z - 2));
    for (let x = -W.pierHalfWidth; x < W.pierHalfWidth; x += 4) beams.push(board(3.98, 0.4, 0.2, greyStrip, true).translate(x + 2, -0.28, far - 0.02));
    this.put(mergeGeometries(beams), wood);
    const poles: THREE.BufferGeometry[] = [];
    const pole = (x: number, z: number, top: number) => {
      const g = new THREE.CylinderGeometry(0.17, 0.19, top + 4, 14).translate(x, (top - 4) / 2, z);
      const n = g.attributes.position!.count, c = new Float32Array(n * 3);
      for (let i = 0; i < n; i++) { const k = g.attributes.position!.getY(i) < -1 ? 0.35 : 0.8; c.set([k, k, k], i * 3); }
      g.setAttribute('color', new THREE.BufferAttribute(c, 3));
      poles.push(g);
    };
    for (let x = -W.pierHalfWidth + 0.1; x <= W.pierHalfWidth; x += 4.3) pole(x, far - 0.25, Math.abs(x) > 11 ? 1.1 : 0.32);
    for (const s of [-1, 1]) for (let z = far + 4; z < near; z += 4.3) pole(s * (W.pierHalfWidth + 0.2), z, 0.95);
    this.put(mergeGeometries(poles), wood);
    // Sagging ropes between the side posts
    const rope = new THREE.MeshStandardMaterial({ color: 0xb79c6d, roughness: 1 }), ropes: THREE.BufferGeometry[] = [];
    for (const s of [-1, 1]) for (let z = far + 4; z < near - 4.3; z += 4.3) {
      const x = s * (W.pierHalfWidth + 0.2);
      ropes.push(new THREE.TubeGeometry(new THREE.QuadraticBezierCurve3(new THREE.Vector3(x, 0.8, z), new THREE.Vector3(x, 0.25, z + 2.15), new THREE.Vector3(x, 0.8, z + 4.3)), 16, 0.028, 7));
    }
    this.put(mergeGeometries(ropes), rope);
  }

  private playerWall(): THREE.Mesh {
    // Broken-topped concrete barrier. Its right end is lower and jagged, as if already well used.
    const x0 = -3.6, x1 = 1.25, top = 1.03, seg = 60, g = new THREE.BoxGeometry(x1 - x0, top, 0.36, seg, 12, 5);
    const p = g.attributes.position!, uv = g.attributes.uv!, r = seeded(5), jag = Array.from({ length: seg + 1 }, () => r());
    for (let i = 0; i < p.count; i++) {
      const u = (p.getX(i) + (x1 - x0) / 2) / (x1 - x0), y = p.getY(i) / top + 0.5, cell = Math.round(u * seg);
      const z = p.getZ(i) / 0.18, soft = Math.abs(z) > 0.95 && y > 0.99 ? 0.02 : 0;
      const wear = y > 0.9 ? jag[cell]! * 0.012 : 0;
      p.setY(i, y * top - wear - soft - (y > 0.5 ? Math.max(0, u - 0.94) * 1.3 * (0.6 + jag[cell]!) * y : 0));
      p.setX(i, p.getX(i) + (x0 + x1) / 2);
      p.setZ(i, p.getZ(i) - 0.68 + (1 - y) * z * 0.07);
    }
    for (let i = 0; i < p.count; i++) uv.setXY(i, p.getX(i) * 0.42, (p.getY(i) + p.getZ(i)) * 0.42);
    g.computeVertexNormals();
    const wall = this.put(g, new THREE.MeshStandardMaterial({ ...this.assets.pbr('concrete_wall_008'), color: 0xb9b6b0, metalness: 0, normalScale: new THREE.Vector2(1.6, 1.6) }));
    const rebar = new THREE.MeshStandardMaterial({ color: 0x5a3320, roughness: 0.9, metalness: 0.4 });
    for (const [x, tilt] of [[1.16, 0.25], [1.05, -0.12]] as const) {
      const bar = this.put(new THREE.CylinderGeometry(0.008, 0.008, 0.22, 6), rebar);
      bar.position.set(x, 0.98, -0.68 + tilt * 0.4); bar.rotation.z = -tilt - 0.2;
    }
    return wall;
  }

  /** Slatted shipping crate with a frame and one diagonal brace. */
  private crate(cx: number, cz: number, wood: THREE.Material, variant: number): void {
    const w = variant === 3 ? 1.25 : 1.5, h = W.coverHeight, d = 0.92, parts: THREE.BufferGeometry[] = [], slats = 6, sh = (h - 0.02) / slats;
    const add = (bw: number, bh: number, bd: number, x: number, y: number, z: number, rz = 0) => parts.push(board(bw, bh, bd, warmStrip, false, 0.55).rotateZ(rz).translate(x, y, z));
    for (let i = 0; i < slats; i++) {
      const y = sh * (i + 0.5) + 0.01;
      for (const s of [-1, 1]) {
        add(w - 0.06, sh - 0.012, 0.024, 0, y, s * (d / 2 - 0.03));
        parts.push(board(0.024, sh - 0.012, d - 0.08, warmStrip, false, 0.55).translate(s * (w / 2 - 0.03), y, 0));
      }
    }
    for (const s of [-1, 1]) {
      const z = s * (d / 2 - 0.005);
      for (const e of [-1, 1]) { add(0.11, h, 0.034, e * (w / 2 - 0.055), h / 2, z); add(w - 0.22, 0.1, 0.034, 0, e > 0 ? h - 0.05 : 0.05, z); }
      const a = Math.atan2(h - 0.2, w - 0.22);
      add(Math.hypot(w - 0.22, h - 0.2) - 0.07, 0.1, 0.028, 0, h / 2, z, variant % 2 ? a : -a);
      for (const e of [-1, 1]) parts.push(board(0.034, h, 0.1, warmStrip, false).translate(s * (w / 2 - 0.004), h / 2, e * (d / 2 - 0.06)));
    }
    for (let i = 0; i < 5; i++) parts.push(board(w + 0.02, 0.026, d / 5 - 0.008, warmStrip, false, 0.55).translate(0, h, (i - 2) * (d / 5)));
    parts.push(new THREE.BoxGeometry(w - 0.1, h - 0.06, d - 0.1).translate(0, h / 2, 0));
    const inner = parts.at(-1)!;
    inner.setAttribute('color', new THREE.BufferAttribute(new Float32Array(inner.attributes.position!.count * 3).fill(0.06), 3));
    const m = this.put(mergeGeometries(parts), wood);
    const rz = cz + d / 2 + 0.25; // the crate stands in front of the rival
    m.position.set(cx, 0, rz);
    this.blockers.push(new THREE.Box3(new THREE.Vector3(cx - w / 2, 0, rz - d / 2), new THREE.Vector3(cx + w / 2, h + 0.013, rz + d / 2)));
  }

  private solid(object: THREE.Object3D): void {
    this.group.add(object);
    object.updateMatrixWorld(true);
    this.blockers.push(new THREE.Box3().setFromObject(object));
  }

  private props(wood: THREE.Material): void {
    const A = this.assets;
    const model = (name: Parameters<Assets['model']>[0], x: number, y: number, z: number, ry = 0, s = 1) => {
      const m = A.model(name); m.position.set(x, y, z); m.rotation.y = ry; m.scale.setScalar(s); return m;
    };
    for (const [x, z, r] of [[-8.6, -7.2, 0], [-9.3, -7.7, 1], [-8.9, -8.3, 2.2], [9.3, -6.4, 0.4], [9.9, -7.1, 2]] as const) this.solid(model('barrel_03', x, 0, z, r));
    this.solid(model('wooden_crate_02', -7.6, 0, -10.8, 0.5, 1.15)); this.solid(model('wooden_crate_02', 9.9, 0, -10.6, -0.35, 1.15));
    this.solid(model('wooden_crate_02', -7.45, 0.5, -10.75, 0.2, 1));
    this.solid(model('plastic_crate_02', -2.1, 0, -12.6, 0.4, 1.3)); this.solid(model('plastic_crate_02', -2.0, 0.32, -12.6, 0.2, 1.3));
    this.solid(model('plastic_crate_02', 2.6, 0, -4.9, 1.2, 1.2));

    // Lamp posts, with a lifebuoy on the left one
    const metal = new THREE.MeshStandardMaterial({ color: 0x23282c, roughness: 0.5, metalness: 0.7 });
    for (const [x, z] of [[-11.6, W.pierEnd + 1.2], [11.6, W.pierEnd + 1.2], [-11.6, -4], [11.6, -4]] as const) {
      const post = this.put(new THREE.CylinderGeometry(0.045, 0.07, 4.2, 12), metal); post.position.set(x, 2.1, z);
      const arm = this.put(new THREE.TorusGeometry(0.35, 0.028, 8, 16, Math.PI), metal); arm.position.set(x - Math.sign(x) * 0.35, 4.18, z);
      const shade = this.put(new THREE.CylinderGeometry(0.06, 0.2, 0.16, 20, 1, true), metal); shade.position.set(x - Math.sign(x) * 0.7, 4.12, z);
      const bulb = this.put(new THREE.SphereGeometry(0.075, 16, 12), this.lamps, false); bulb.position.set(x - Math.sign(x) * 0.7, 4.03, z);
    }
    const buoy = model('lifebuoy', -11.6, 1.45, W.pierEnd + 1.32); this.group.add(buoy);

    // Bunting strung between the far posts
    const cord = new THREE.QuadraticBezierCurve3(new THREE.Vector3(-11.6, 4.2, W.pierEnd + 1.2), new THREE.Vector3(0, 3.1, W.pierEnd + 1), new THREE.Vector3(11.6, 4.2, W.pierEnd + 1.2));
    this.put(new THREE.TubeGeometry(cord, 40, 0.012, 5), new THREE.MeshStandardMaterial({ color: 0x33302c }));
    const tri = new THREE.BufferGeometry();
    tri.setAttribute('position', new THREE.Float32BufferAttribute([-0.13, 0, 0, 0.13, 0, 0, 0, -0.34, 0], 3)); tri.computeVertexNormals();
    [0xe05a33, 0xf2e6cf, 0x1a8f98, 0xe8b53a].map((c) => new THREE.MeshStandardMaterial({ color: c, side: THREE.DoubleSide, roughness: 0.9 })).forEach((m, k, all) => {
      for (let i = k; i < 38; i += all.length) { const f = this.put(tri, m, false); f.position.copy(cord.getPoint((i + 0.5) / 38)); this.flags.push(f); }
    });
    // Mooring bollards along the edge
    const iron = new THREE.MeshStandardMaterial({ color: 0x2b2a29, roughness: 0.55, metalness: 0.8 });
    const profile = [[0.16, 0], [0.16, 0.04], [0.1, 0.07], [0.085, 0.24], [0.15, 0.3], [0.15, 0.35], [0, 0.38]].map(([x, y]) => new THREE.Vector2(x, y));
    for (const x of [-7, -2.4, 2.6, 5.6, 9.6]) this.put(new THREE.LatheGeometry(profile, 22), iron).position.set(x, 0, W.pierEnd + 0.65);
    // A coil of rope
    const coil = Array.from({ length: 150 }, (_, i) => { const a = i * 0.32, r = 0.3 - (i % 50) * 0.0022; return new THREE.Vector3(Math.cos(a) * r, 0.03 + Math.floor(i / 25) * 0.035, Math.sin(a) * r); });
    this.put(new THREE.TubeGeometry(new THREE.CatmullRomCurve3(coil), 400, 0.024, 6), new THREE.MeshStandardMaterial({ color: 0xc2a670, roughness: 1 })).position.set(-5.6, 0, -5);

    const float = (name: 'ocean_buoy' | 'lateral_sea_marker', x: number, z: number, s: number) => {
      const o = model(name, x, -W.deckAboveWater, z, rnd() * 6, s); this.group.add(o); this.floating.push({ object: o, phase: rnd() * 9 });
    };
    float('lateral_sea_marker', -25, -62, 1.1); float('lateral_sea_marker', 34, -78, 1.1);
    float('ocean_buoy', -9, -27, 1); float('ocean_buoy', 12.5, -33, 1);
    void wood;
  }

  update(time: number, dusk: number): void {
    this.lamps.emissiveIntensity = 0.8 + dusk * 5;
    this.flags.forEach((f, i) => { f.rotation.x = 0.35 + Math.sin(time * 2.6 + i * 0.7) * 0.28; f.rotation.y = Math.sin(time * 1.7 + i) * 0.2; });
    for (const { object, phase } of this.floating) {
      object.position.y = -W.deckAboveWater + Math.sin(time * 0.9 + phase) * 0.12;
      object.rotation.x = Math.sin(time * 0.8 + phase) * 0.07; object.rotation.z = Math.sin(time * 0.63 + phase * 2) * 0.07;
    }
  }
}

/** Hazy headlands on the horizon. */
export function buildIslands(): THREE.Group {
  const group = new THREE.Group();
  const island = (cx: number, cz: number, w: number, h: number, seed: number, color: number) => {
    const r = seeded(seed), a = Array.from({ length: 7 }, () => r() * 6.28), nx = 90, nz = 14;
    const g = new THREE.PlaneGeometry(w, w * 0.3, nx, nz).rotateX(-Math.PI / 2), p = g.attributes.position!;
    for (let i = 0; i < p.count; i++) {
      const u = p.getX(i) / w * 2, q = p.getZ(i) / (w * 0.15);
      const body = Math.max(0, 1 - Math.abs(u) ** 2.2) * Math.max(0, 1 - q * q);
      const ridge = 0.55 + 0.26 * Math.sin(u * 4.2 + a[0]!) + 0.15 * Math.sin(u * 9.7 + a[1]! + q) + 0.07 * Math.sin(u * 23 + a[2]! + q * 3) + 0.035 * Math.sin(u * 51 + a[3]! - q * 6);
      p.setY(i, body * ridge * h - 2);
    }
    g.computeVertexNormals();
    const m = new THREE.Mesh(g, new THREE.MeshStandardMaterial({ color, roughness: 1, envMapIntensity: 0.6 }));
    m.position.set(cx, -W.deckAboveWater, cz);
    group.add(m);
  };
  island(-560, -1000, 900, 150, 3, 0x3d4a45); island(-900, -760, 620, 105, 8, 0x37443c); island(760, -1300, 560, 62, 21, 0x46504f);
  return group;
}
