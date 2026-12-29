import * as THREE from 'three';

/**
 * A small modelling kit: describe a shape as blended primitives, then turn it into a smooth
 * mesh (naive surface nets) with bone weights and a colour region per vertex.
 */
export type V3 = readonly [number, number, number];
export interface Prim {
  distance: (x: number, y: number, z: number) => number;
  bone: number;
  region: number;
  /** Hard gear keeps its shape; only cloth takes folds. */
  rigid?: boolean;
  /** Blend radius with what came before. */
  blend: number;
}
type Tag = { bone: number; region: number; blend?: number; rigid?: boolean };

export const capsule = (a: V3, b: V3, ra: number, rb: number, t: Tag): Prim => {
  const [ax, ay, az] = a, bx = b[0] - ax, by = b[1] - ay, bz = b[2] - az, len = bx * bx + by * by + bz * bz || 1e-9;
  return {
    blend: 0.02, ...t,
    distance: (x, y, z) => {
      const px = x - ax, py = y - ay, pz = z - az;
      const h = Math.min(1, Math.max(0, (px * bx + py * by + pz * bz) / len));
      return Math.hypot(px - bx * h, py - by * h, pz - bz * h) - (ra + (rb - ra) * h);
    },
  };
};
export const ellipsoid = (c: V3, r: V3, t: Tag): Prim => ({
  blend: 0.02, ...t,
  distance: (x, y, z) => {
    const px = (x - c[0]) / r[0], py = (y - c[1]) / r[1], pz = (z - c[2]) / r[2];
    const k0 = Math.hypot(px, py, pz), k1 = Math.hypot(px / r[0], py / r[1], pz / r[2]);
    return k1 < 1e-6 ? -Math.min(...r) : (k0 * (k0 - 1)) / k1;
  },
});
/** Rounded box, optionally in a rotated frame given by three unit axes. */
export const box = (c: V3, half: V3, round: number, t: Tag, axes?: readonly [V3, V3, V3]): Prim => ({
  blend: 0.02, ...t,
  distance: (x, y, z) => {
    let px = x - c[0], py = y - c[1], pz = z - c[2];
    if (axes) {
      const [u, v, w] = axes, a = px, b = py, d = pz;
      px = a * u[0] + b * u[1] + d * u[2]; py = a * v[0] + b * v[1] + d * v[2]; pz = a * w[0] + b * w[1] + d * w[2];
    }
    const qx = Math.abs(px) - half[0] + round, qy = Math.abs(py) - half[1] + round, qz = Math.abs(pz) - half[2] + round;
    return Math.hypot(Math.max(qx, 0), Math.max(qy, 0), Math.max(qz, 0)) + Math.min(0, Math.max(qx, qy, qz)) - round;
  },
});

export interface Sculpt {
  position: number[]; normal: number[]; uv: number[]; region: number[];
  skinIndex: number[]; skinWeight: number[]; index: number[];
}
export const emptySculpt = (): Sculpt => ({ position: [], normal: [], uv: [], region: [], skinIndex: [], skinWeight: [], index: [] });

export function sculpt(out: Sculpt, prims: Prim[], min: V3, max: V3, cell: number, displace?: (x: number, y: number, z: number) => number, softness = 0.028): void {
  const field = (x: number, y: number, z: number): number => {
    let d = 1e3, near = 1e3, rigid = false;
    for (const p of prims) {
      const e = p.distance(x, y, z), k = p.blend;
      if (e < near) { near = e; rigid = !!p.rigid; }
      const h = Math.max(k - Math.abs(d - e), 0) / k;
      d = Math.min(d, e) - h * h * k * 0.25;
    }
    return d < 0.03 && displace && !rigid ? d + displace(x, y, z) : d;
  };
  const nx = Math.ceil((max[0] - min[0]) / cell) + 1, ny = Math.ceil((max[1] - min[1]) / cell) + 1, nz = Math.ceil((max[2] - min[2]) / cell) + 1;
  const grid = new Float32Array(nx * ny * nz), at = (i: number, j: number, k: number) => i + nx * (j + ny * k);
  for (let k = 0; k < nz; k++) for (let j = 0; j < ny; j++) for (let i = 0; i < nx; i++)
    grid[at(i, j, k)] = field(min[0] + i * cell, min[1] + j * cell, min[2] + k * cell);

  const ids = new Int32Array(nx * ny * nz).fill(-1), base = out.position.length / 3;
  let count = 0;
  const e = cell * 0.35;
  for (let k = 0; k < nz - 1; k++) for (let j = 0; j < ny - 1; j++) for (let i = 0; i < nx - 1; i++) {
    let sx = 0, sy = 0, sz = 0, n = 0;
    for (let axis = 0; axis < 3; axis++) for (let q = 0; q < 4; q++) {
      const a = q & 1, b = q >> 1;
      const [dx, dy, dz] = axis === 0 ? [0, a, b] : axis === 1 ? [a, 0, b] : [a, b, 0];
      const u = grid[at(i + dx, j + dy, k + dz)]!;
      const v = grid[at(i + dx + +(axis === 0), j + dy + +(axis === 1), k + dz + +(axis === 2))]!;
      if (u < 0 === v < 0) continue;
      const t = u / (u - v);
      sx += dx + (axis === 0 ? t : 0); sy += dy + (axis === 1 ? t : 0); sz += dz + (axis === 2 ? t : 0); n++;
    }
    if (n === 0) continue;
    let x = min[0] + (i + sx / n) * cell, y = min[1] + (j + sy / n) * cell, z = min[2] + (k + sz / n) * cell;
    let gx = 0, gy = 0, gz = 0;
    // Slide the vertex onto the true surface, which removes the grid look.
    for (let pass = 0; pass < 2; pass++) {
      gx = field(x + e, y, z) - field(x - e, y, z); gy = field(x, y + e, z) - field(x, y - e, z); gz = field(x, y, z + e) - field(x, y, z - e);
      const l = Math.hypot(gx, gy, gz) || 1; gx /= l; gy /= l; gz /= l;
      const d = Math.max(-cell * 0.5, Math.min(cell * 0.5, field(x, y, z)));
      x -= gx * d; y -= gy * d; z -= gz * d;
    }
    const weights = new Map<number, number>();
    let near = 1e3, region = 0;
    for (const p of prims) {
      const d = p.distance(x, y, z);
      if (d < near) { near = d; region = p.region; }
      weights.set(p.bone, Math.max(weights.get(p.bone) ?? 0, Math.exp(-Math.max(d, 0) / softness)));
    }
    const top = [...weights].sort((a, b) => b[1] - a[1]).slice(0, 4);
    while (top.length < 4) top.push([0, 0]);
    const total = top.reduce((s, w) => s + w[1], 0) || 1;
    ids[at(i, j, k)] = base + count++;
    out.position.push(x, y, z); out.normal.push(gx, gy, gz); out.region.push(region);
    out.uv.push((x + z) * 5, y * 5);
    out.skinIndex.push(...top.map((w) => w[0])); out.skinWeight.push(...top.map((w) => w[1] / total));
  }
  for (let k = 1; k < nz - 1; k++) for (let j = 1; j < ny - 1; j++) for (let i = 1; i < nx - 1; i++) {
    const u = grid[at(i, j, k)]!;
    for (let axis = 0; axis < 3; axis++) {
      const v = grid[at(i + +(axis === 0), j + +(axis === 1), k + +(axis === 2))]!;
      if (u < 0 === v < 0) continue;
      const q = axis === 0 ? [at(i, j - 1, k - 1), at(i, j, k - 1), at(i, j, k), at(i, j - 1, k)]
        : axis === 1 ? [at(i - 1, j, k - 1), at(i - 1, j, k), at(i, j, k), at(i, j, k - 1)]
        : [at(i - 1, j - 1, k), at(i, j - 1, k), at(i, j, k), at(i - 1, j, k)];
      const [a, b, c, d] = q.map((n) => ids[n]!) as [number, number, number, number];
      if (u < 0) out.index.push(a, b, c, a, c, d); else out.index.push(a, c, b, a, d, c);
    }
  }
}

export function toGeometry(s: Sculpt, palette: readonly THREE.ColorRepresentation[], shade?: (x: number, y: number, z: number, region: number) => number): THREE.BufferGeometry {
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(s.position, 3));
  g.setAttribute('normal', new THREE.Float32BufferAttribute(s.normal, 3));
  g.setAttribute('uv', new THREE.Float32BufferAttribute(s.uv, 2));
  g.setAttribute('skinIndex', new THREE.Uint16BufferAttribute(s.skinIndex, 4));
  g.setAttribute('skinWeight', new THREE.Float32BufferAttribute(s.skinWeight, 4));
  g.setIndex(s.index);
  const colors = palette.map((c) => new THREE.Color(c)), out = new Float32Array(s.region.length * 3);
  s.region.forEach((r, i) => {
    const k = shade ? shade(s.position[i * 3]!, s.position[i * 3 + 1]!, s.position[i * 3 + 2]!, r) : 1, c = colors[r]!;
    out[i * 3] = c.r * k; out[i * 3 + 1] = c.g * k; out[i * 3 + 2] = c.b * k;
  });
  g.setAttribute('color', new THREE.BufferAttribute(out, 3));
  return g;
}
