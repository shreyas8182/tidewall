import * as THREE from 'three';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import { CONFIG } from '../config';
import type { BoatType } from '../game/types';
import type { Assets } from './Assets';

/** Every boat points along +X. Y = 0 is the waterline. */
export interface BoatModel {
  group: THREE.Group;
  /** What a shot has to hit, in the boat's own space. */
  target: THREE.Box3 | null;
  targetObject?: THREE.Object3D;
  flag?: THREE.Mesh;
  length: number;
}

const paint = (color: number, metalness = 0.1, roughness = 0.3) => new THREE.MeshPhysicalMaterial({ color, metalness, roughness, clearcoat: 0.7, clearcoatRoughness: 0.15 });
const flat = (color: number, roughness = 0.8, metalness = 0) => new THREE.MeshStandardMaterial({ color, roughness, metalness });
const glass = () => new THREE.MeshPhysicalMaterial({ color: 0x0c1a22, metalness: 0.6, roughness: 0.06, envMapIntensity: 1.6 });

interface HullShape { length: number; beam: number; depth: number; draft: number; sheer: number; stern: number; flare: number }
/** Lofts a hull from cross-sections: sharp raked bow, flared sides, square stern. */
function hull({ length, beam, depth, draft, sheer, stern, flare }: HullShape): { shell: THREE.BufferGeometry; deck: THREE.BufferGeometry } {
  const nu = 40, nv = 14, pos: number[] = [], index: number[] = [], edge: number[] = [];
  for (let i = 0; i <= nu; i++) {
    const u = i / nu, half = (beam / 2) * (stern + (1 - stern) * Math.sin(Math.min(1, u * 1.7) * Math.PI / 2)) * Math.pow(Math.max(0, 1 - Math.pow(u, 3.2)), 0.72);
    const top = depth + sheer * u * u, rake = u * u * u * length * 0.09;
    for (let j = 0; j <= nv; j++) {
      const v = (j / nv) * 2 - 1, a = Math.abs(v), side = Math.pow(a, 0.62);
      const y = -draft * (1 - u ** 4 * 0.6) + (top + draft * (1 - u ** 4 * 0.6)) * Math.pow(a, 1.9);
      const w = half * side * (1 - flare * (1 - a)), x = (u - 0.5) * length + rake * Math.pow(a, 1.6);
      pos.push(x, y, Math.sign(v) * w);
      if (j === 0 || j === nv) edge.push(x, y, Math.sign(v) * w);
    }
  }
  for (let i = 0; i < nu; i++) for (let j = 0; j < nv; j++) { const a = i * (nv + 1) + j, b = a + nv + 1; index.push(a, a + 1, b, b, a + 1, b + 1); }
  const s = pos.length / 3; // transom
  pos.push(-length / 2, depth, 0);
  for (let j = 0; j <= nv; j++) pos.push(pos[j * 3]!, pos[j * 3 + 1]!, pos[j * 3 + 2]!);
  for (let j = 0; j < nv; j++) index.push(s, s + 2 + j, s + 1 + j);
  const shell = new THREE.BufferGeometry();
  shell.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); shell.setIndex(index); shell.computeVertexNormals();
  const deck = new THREE.BufferGeometry(), di: number[] = [];
  deck.setAttribute('position', new THREE.Float32BufferAttribute(edge.map((x, i) => (i % 3 === 1 ? x - 0.04 : x)), 3));
  for (let i = 0; i < nu; i++) di.push(i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 2, i * 2 + 1, i * 2 + 3);
  deck.setIndex(di); deck.computeVertexNormals();
  return { shell, deck };
}

class Builder {
  readonly group = new THREE.Group();
  add(g: THREE.BufferGeometry, m: THREE.Material, x = 0, y = 0, z = 0): THREE.Mesh {
    const mesh = new THREE.Mesh(g, m); mesh.position.set(x, y, z); this.group.add(mesh); return mesh;
  }
  hull(shape: HullShape, side: THREE.Material, deck: THREE.Material): void {
    side.side = THREE.DoubleSide; deck.side = THREE.DoubleSide;
    const h = hull(shape); this.add(h.shell, side); this.add(h.deck, deck);
  }
}
/** Side profile given as x,y pairs, extruded across the boat with soft edges. */
const cabin = (points: [number, number][], width: number): THREE.BufferGeometry => {
  const s = new THREE.Shape(points.map(([x, y]) => new THREE.Vector2(x, y)));
  return new THREE.ExtrudeGeometry(s, { depth: width - 0.12, bevelEnabled: true, bevelSize: 0.06, bevelThickness: 0.06, bevelSegments: 3 }).translate(0, 0, -width / 2 + 0.06);
};
const cyl = (r: number, l: number, r2 = r) => new THREE.CylinderGeometry(r2, r, l, 14);

function person(b: Builder, x: number, y: number, z: number, color: number): void {
  b.add(new THREE.CapsuleGeometry(0.2, 0.42, 6, 14), flat(color), x, y + 0.4, z); b.add(new THREE.SphereGeometry(0.135, 16, 12), flat(0x2a2320), x, y + 0.95, z);
}

function goldBoat(): BoatModel {
  const b = new Builder(), gold = paint(0xf0a818, 0.75, 0.2);
  b.hull({ length: 8.6, beam: 2.5, depth: 0.95, draft: 0.35, sheer: 0.35, stern: 0.86, flare: 0.25 }, gold, flat(0xf3ead6, 0.5));
  b.add(new THREE.BoxGeometry(8, 0.09, 0.02), flat(0x20160a), -0.2, 0.62, 1.24); b.add(new THREE.BoxGeometry(8, 0.09, 0.02), flat(0x20160a), -0.2, 0.62, -1.24);
  b.add(cabin([[-0.2, 0.9], [2.0, 1.02], [0.6, 1.62], [0.45, 1.62]], 1.8), glass());
  b.add(cabin([[-3.2, 0.9], [0.2, 0.9], [0.2, 1.12], [-3.2, 1.2]], 1.95), flat(0x5a2c18, 0.55));
  person(b, -0.7, 0.85, 0.42, 0xd2402c); person(b, -0.9, 0.85, -0.42, 0x1a6f86);
  for (const z of [-0.45, 0.45]) { b.add(cabin([[-4.75, 0.5], [-4.1, 0.5], [-4.1, 1.5], [-4.6, 1.5]], 0.5), flat(0x17181a, 0.3), 0, 0, z); }
  b.add(new THREE.TorusGeometry(0.95, 0.045, 8, 24, Math.PI), paint(0xffd257, 0.9, 0.15), -2.3, 1.05, 0).rotation.y = Math.PI / 2;
  return { group: b.group, target: new THREE.Box3(new THREE.Vector3(-4.7, -0.1, -1.4), new THREE.Vector3(4.5, 2.1, 1.4)), length: 8.6 };
}

function bargeBoat(assets: Assets): BoatModel {
  const b = new Builder(), rust = new THREE.MeshStandardMaterial({ ...assets.pbr('rusty_painted_metal', 0.4, 0.35), color: 0xc8c8c8, metalness: 0.4 });
  const body = new THREE.Shape([[-7, 0.95], [-6.2, -0.4], [6, -0.4], [7.2, 1.0]].map(([x, y]) => new THREE.Vector2(x, y)));
  b.add(new THREE.ExtrudeGeometry(body, { depth: 4.6, bevelEnabled: false }).translate(0, 0, -2.3), rust);
  b.add(new THREE.BoxGeometry(14, 0.1, 4.4), new THREE.MeshStandardMaterial({ ...assets.pbr('weathered_planks', 4, 1.4), metalness: 0 }), 0, 1.0, 0);
  for (const z of [-2.25, 2.25]) b.add(new THREE.BoxGeometry(14.1, 0.16, 0.14), flat(0x1f2022, 0.6), 0, 1.1, z);
  const tyre = new THREE.TorusGeometry(0.34, 0.13, 10, 20);
  for (const x of [-5, -2.6, 2.6, 5]) for (const z of [-2.42, 2.42]) b.add(tyre, flat(0x121212, 0.95), x, 0.5, z);
  b.add(cabin([[-6.6, 1], [-4.3, 1], [-4.5, 3.1], [-6.6, 3.1]], 2.4), paint(0xe9e2d2));
  b.add(new THREE.BoxGeometry(1.7, 0.62, 2.5), glass(), -5.45, 2.4, 0); b.add(new THREE.BoxGeometry(2.8, 0.12, 2.9), paint(0xb23a26), -5.5, 3.2, 0);
  b.add(cyl(0.12, 1.3), flat(0x26282a), -6.2, 3.9, 0.7);
  // The paint drum: far bigger and brighter than anything else aboard.
  const drum = new THREE.Group(), pink = paint(0xff2f8a, 0.15, 0.28);
  const profile = [[0, 0], [1.02, 0], [1.08, 0.05], [1.02, 0.1], [1.02, 0.85], [1.08, 0.92], [1.02, 0.99], [1.02, 1.8], [1.08, 1.87], [1.02, 1.94], [1.02, 2.65], [1.08, 2.72], [1.02, 2.78], [0.98, 2.72], [0, 2.7]].map(([x, y]) => new THREE.Vector2(x, y));
  drum.add(new THREE.Mesh(new THREE.LatheGeometry(profile, 40), pink));
  drum.add(new THREE.Mesh(new THREE.CylinderGeometry(1.035, 1.035, 0.72, 40, 1, true), new THREE.MeshStandardMaterial({ map: drumLabel(), roughness: 0.5 })).translateY(1.42));
  const lid = new THREE.Mesh(new THREE.SphereGeometry(0.97, 28, 10, 0, 6.3, 0, 1.2).scale(1, 0.24, 1), paint(0xff62a8, 0, 0.12)); lid.position.y = 2.64; drum.add(lid);
  drum.position.set(1.4, 1.05, 0);
  b.group.add(drum);
  const crate = assets.model('barrel_03'); for (const [x, z] of [[4.6, 1], [5.2, -0.6], [-2.6, -1.2]] as const) { const c = crate.clone(true); c.position.set(x, 1.05, z); b.group.add(c); }
  return { group: b.group, target: new THREE.Box3(new THREE.Vector3(0.3, 1, -1.1), new THREE.Vector3(2.5, 3.9, 1.1)), targetObject: drum, length: 14 };
}
function drumLabel(): THREE.Texture {
  const c = document.createElement('canvas'); c.width = 1024; c.height = 128;
  const x = c.getContext('2d')!; x.fillStyle = '#fff4e0'; x.fillRect(0, 0, 1024, 128); x.fillStyle = '#d4146a'; x.font = '900 92px system-ui, sans-serif'; x.textBaseline = 'middle'; x.textAlign = 'center';
  for (let i = 0; i < 4; i++) x.fillText('PAINT', 128 + i * 256, 68);
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 8; return t;
}

function ferryBoat(): BoatModel {
  const b = new Builder(), white = paint(0xeeeae0), navy = paint(0x8f1f24);
  b.hull({ length: 19, beam: 5, depth: 1.7, draft: 0.6, sheer: 0.7, stern: 0.9, flare: 0.2 }, navy, flat(0x9b7a55, 0.7));
  b.add(cabin([[-8, 1.65], [5.6, 1.75], [4.6, 3.6], [-8, 3.6]], 4.1), white);
  b.add(cabin([[-6, 3.6], [3.2, 3.6], [2.2, 5.2], [-6, 5.2]], 3.3), white);
  b.add(new THREE.BoxGeometry(11.6, 0.75, 4.24), glass(), -1.9, 2.75, 0); b.add(new THREE.BoxGeometry(7.4, 0.68, 3.42), glass(), -2, 4.45, 0);
  for (let i = 0; i < 11; i++) b.add(new THREE.BoxGeometry(0.14, 0.8, 4.28), white, -7.4 + i * 1.1, 2.75, 0);
  for (let i = 0; i < 7; i++) b.add(new THREE.BoxGeometry(0.12, 0.72, 3.46), white, -5.4 + i * 1.1, 4.45, 0);
  b.add(new THREE.BoxGeometry(14.2, 0.12, 4.5), white, -1.4, 3.66, 0); b.add(new THREE.BoxGeometry(10, 0.12, 3.8), white, -1.7, 5.3, 0);
  b.add(cyl(0.62, 1.7, 0.52), navy, -3.9, 6.1, 0); b.add(cyl(0.56, 0.3), flat(0x18191b), -3.9, 7, 0);
  for (const z of [-1.9, 1.9]) for (let i = 0; i < 4; i++) b.add(new THREE.CapsuleGeometry(0.2, 0.7, 5, 10), flat(0xf06a28, 0.6), -5 + i * 2.4, 4, z).rotation.z = Math.PI / 2;
  // Tall flag amidships: the thing to hit
  b.add(cyl(0.07, 5), flat(0xd8d4ca, 0.4, 0.5), 1.0, 7.6, 0);
  const flag = b.add(new THREE.PlaneGeometry(3.4, 2, 24, 10).translate(-1.7, 0, 0), new THREE.MeshStandardMaterial({ map: rivalFlag(), side: THREE.DoubleSide, roughness: 0.8, emissive: 0xff3020, emissiveIntensity: 0.12 }), 0.95, 9.0, 0);
  return { group: b.group, target: new THREE.Box3(new THREE.Vector3(-2.6, 7.9, -0.6), new THREE.Vector3(1.2, 10.2, 0.6)), flag, length: 19 };
}
function rivalFlag(): THREE.Texture {
  const c = document.createElement('canvas'); c.width = 340; c.height = 200;
  const x = c.getContext('2d')!; x.fillStyle = '#d3221f'; x.fillRect(0, 0, 340, 200); x.fillStyle = '#17181b'; x.fillRect(0, 78, 340, 44);
  x.fillStyle = '#fff3df'; x.beginPath(); x.arc(170, 100, 62, 0, 7); x.fill(); x.fillStyle = '#17181b';
  x.beginPath(); x.ellipse(170, 96, 46, 24, 0, 0, 7); x.fill(); x.fillRect(146, 118, 48, 20); x.fillStyle = '#ff7b2e'; x.beginPath(); x.ellipse(170, 94, 36, 14, 0, 0, 7); x.fill();
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t;
}

export function buildSailboat(color: number, sailColor: number, size = 1): BoatModel {
  const b = new Builder();
  b.hull({ length: 9, beam: 2.6, depth: 0.95, draft: 0.4, sheer: 0.45, stern: 0.7, flare: 0.2 }, paint(color), flat(0xa57e52, 0.7));
  b.add(cabin([[-1.4, 0.9], [2.2, 1], [1.7, 1.5], [-1.4, 1.5]], 1.4), paint(0xf2efe6)); b.add(new THREE.BoxGeometry(2.2, 0.2, 1.48), glass(), 0.3, 1.28, 0);
  const spar = flat(0xd9d5cc, 0.4, 0.3);
  b.add(cyl(0.07, 11.4, 0.045), spar, 0.8, 6.5, 0); b.add(cyl(0.045, 4.4), spar, -1.4, 1.95, 0).rotation.z = Math.PI / 2;
  // Sails belly out to leeward
  const sail = (x0: number, x1: number, y0: number, y1: number, belly: number) => {
    const n = 14, pos: number[] = [], idx: number[] = [], uv: number[] = [];
    for (let i = 0; i <= n; i++) for (let j = 0; j <= n; j++) {
      const v = i / n, u = j / n, w = (1 - v) ** 0.85;
      pos.push(x0 + (x1 - x0) * u * w, y0 + (y1 - y0) * v, Math.sin(u * Math.PI * 0.85) * belly * w * (0.5 + v)); uv.push(u, v);
      if (i < n && j < n) { const a = i * (n + 1) + j; idx.push(a, a + 1, a + n + 1, a + n + 1, a + 1, a + n + 2); }
    }
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.setIndex(idx); g.computeVertexNormals();
    return g;
  };
  // Backlit cloth glows, so give it a little of its own light.
  const cloth = new THREE.MeshStandardMaterial({ color: sailColor, side: THREE.DoubleSide, roughness: 0.9, emissive: sailColor, emissiveIntensity: 0.16 });
  b.add(sail(0.7, -3.4, 2.1, 11.7, 0.75), cloth); b.add(sail(4.3, 1.1, 1.3, 10.2, 0.55), cloth);
  person(b, -2.7, 0.8, 0.3, 0x2f5f8a);
  b.group.scale.setScalar(size);
  return { group: b.group, target: null, length: 9 * size };
}

const foamVertex = 'varying vec2 vUv; void main(){ vUv = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.0); }';
const foamFragment = `
  varying vec2 vUv; uniform float time, strength;
  float hash(vec2 p){ return fract(sin(dot(p, vec2(41.3, 289.1))) * 43758.5453); }
  float noise(vec2 p){ vec2 i = floor(p), f = fract(p); f = f*f*(3.0-2.0*f); return mix(mix(hash(i),hash(i+vec2(1,0)),f.x), mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x), f.y); }
  void main(){
    float back = 1.0 - vUv.x, y = abs(vUv.y - 0.5) * 2.0;
    float spread = 0.12 + back * 0.8;
    float arms = smoothstep(0.16, 0.0, abs(y - spread)) * (1.0 - back);
    float churn = smoothstep(0.3 + back * 0.15, 0.0, y) * pow(1.0 - back, 1.6);
    float n = noise(vec2(vUv.x * 26.0 + time * 3.0, vUv.y * 13.0)) * 0.6 + noise(vec2(vUv.x * 60.0 + time * 6.0, vUv.y * 34.0)) * 0.4;
    float a = (arms * 0.9 + churn * 1.3) * smoothstep(0.28, 0.72, n + churn * 0.3) * smoothstep(0.0, 0.03, 1.0 - vUv.x);
    gl_FragColor = vec4(vec3(1.0, 0.93, 0.84) * 0.85, clamp(a * strength, 0.0, 0.9));
  }`;
export function buildWake(length: number, width: number, strength: number): THREE.Mesh<THREE.PlaneGeometry, THREE.ShaderMaterial> {
  const m = new THREE.ShaderMaterial({ vertexShader: foamVertex, fragmentShader: foamFragment, uniforms: { time: { value: 0 }, strength: { value: strength } }, transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -2 });
  const mesh = new THREE.Mesh(new THREE.PlaneGeometry(length, width).rotateX(-Math.PI / 2), m);
  mesh.position.y = 0.05; mesh.renderOrder = 2;
  return mesh;
}

export function buildBoat(type: BoatType, assets: Assets): BoatModel {
  const model = type === 'gold' ? goldBoat() : type === 'barge' ? bargeBoat(assets) : ferryBoat();
  mergeStatic(model);
  const s = CONFIG.aim.boatHitScale;
  if (model.target) { const c = model.target.getCenter(new THREE.Vector3()), h = model.target.getSize(new THREE.Vector3()).multiplyScalar(s / 2); model.target.set(c.clone().sub(h), c.add(h)); }
  return model;
}
/** Joins meshes that share a material, which keeps the draw count low. */
export function mergeStatic(model: BoatModel): void {
  const keep = new Set<THREE.Object3D>([model.flag, model.targetObject].filter((o): o is THREE.Object3D => !!o));
  const groups = new Map<THREE.Material, THREE.Mesh[]>();
  for (const o of model.group.children) if (o instanceof THREE.Mesh && !keep.has(o) && !Array.isArray(o.material)) groups.set(o.material, [...(groups.get(o.material) ?? []), o]);
  for (const [material, meshes] of groups) {
    if (meshes.length < 2) continue;
    const parts = meshes.map((m) => {
      m.updateMatrix();
      const g = (m.geometry.index ? m.geometry.toNonIndexed() : m.geometry.clone()).applyMatrix4(m.matrix);
      for (const name of Object.keys(g.attributes)) if (name !== 'position' && name !== 'normal') g.deleteAttribute(name);
      return g;
    });
    model.group.remove(...meshes);
    model.group.add(new THREE.Mesh(mergeGeometries(parts), material));
  }
}
