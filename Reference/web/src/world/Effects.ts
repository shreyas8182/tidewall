import * as THREE from 'three';
import { CONFIG } from '../config';
import { seeded } from '../game/types';

const E = CONFIG.effects;
export const PAINT = { player: 0x14d2dc, rookie: 0xff8a1f, sharpshooter: 0xb45cff, shield: 0xff3b30, barrel: 0xff2f8a } as const;

function splatTexture(seed: number): THREE.Texture {
  const c = document.createElement('canvas'); c.width = c.height = 128;
  const x = c.getContext('2d')!, r = seeded(seed); x.fillStyle = '#fff';
  const blob = (px: number, py: number, s: number) => { x.beginPath(); x.arc(px, py, s, 0, 7); x.fill(); };
  for (let i = 0; i < 9; i++) blob(64 + (r() - 0.5) * 24, 64 + (r() - 0.5) * 24, 13 + r() * 9);
  for (let i = 0; i < 17; i++) {
    const a = r() * 6.28, l = 24 + r() * 32, w = 2 + r() * 4;
    x.lineWidth = w; x.lineCap = 'round'; x.strokeStyle = '#fff';
    x.beginPath(); x.moveTo(64, 64); x.lineTo(64 + Math.cos(a) * l, 64 + Math.sin(a) * l); x.stroke();
    blob(64 + Math.cos(a) * l, 64 + Math.sin(a) * l, w * (0.8 + r() * 0.8));
  }
  return new THREE.CanvasTexture(c);
}
function glintTexture(): THREE.Texture {
  const c = document.createElement('canvas'); c.width = c.height = 256;
  const x = c.getContext('2d')!;
  const radial = (r: number, stops: [number, string][]) => { const g = x.createRadialGradient(128, 128, 0, 128, 128, r); stops.forEach(([o, s]) => g.addColorStop(o, s)); x.fillStyle = g; x.fillRect(0, 0, 256, 256); };
  x.globalCompositeOperation = 'lighter';
  radial(70, [[0, 'rgba(255,255,255,1)'], [0.18, 'rgba(255,240,210,.85)'], [0.5, 'rgba(255,190,110,.18)'], [1, 'rgba(255,170,80,0)']]);
  for (const [sx, sy] of [[1, 0.028], [0.028, 0.62]] as const) { x.save(); x.translate(128, 128); x.scale(sx, sy); x.translate(-128, -128); radial(128, [[0, 'rgba(255,255,255,1)'], [0.5, 'rgba(255,225,180,.5)'], [1, 'rgba(255,200,120,0)']]); x.restore(); }
  return new THREE.CanvasTexture(c);
}

interface Drop { p: THREE.Vector3; v: THREE.Vector3; life: number; size: number; gravity: number }
interface Pellet { mesh: THREE.Mesh; from: THREE.Vector3; to: THREE.Vector3; t: number; time: number; arc: number; done: () => void }
interface Decal { mesh: THREE.Mesh; age: number; life: number }

/** Paint, chips, droplets, pellets and warning glints. Everything is pooled. */
export class Effects {
  readonly group = new THREE.Group();
  private readonly splats = [1, 2, 3, 4].map(splatTexture);
  private readonly materials = new Map<string, THREE.MeshStandardMaterial>();
  private readonly plane = new THREE.PlaneGeometry(1, 1);
  private readonly drops: Drop[] = [];
  private readonly dropMesh: THREE.InstancedMesh;
  private cursor = 0;
  private pellets: Pellet[] = [];
  private decals: Decal[] = [];
  private chips: THREE.Mesh[] = [];
  private readonly glints: THREE.Sprite[] = [];
  private readonly pelletGeometry = new THREE.SphereGeometry(0.03, 10, 8);
  private readonly pelletMaterials = new Map<number, THREE.Material>();
  private readonly chipGeometry: THREE.BufferGeometry;
  private readonly chipMaterial = new THREE.MeshStandardMaterial({ color: 0x7d7a74, roughness: 1, polygonOffset: true, polygonOffsetFactor: -3 });
  private readonly puffs: { sprite: THREE.Sprite; age: number }[] = [];

  constructor() {
    this.dropMesh = new THREE.InstancedMesh(new THREE.SphereGeometry(1, 8, 6), new THREE.MeshStandardMaterial({ roughness: 0.25 }), 420);
    this.dropMesh.frustumCulled = false;
    const zero = new THREE.Matrix4().makeScale(0, 0, 0);
    for (let i = 0; i < 420; i++) { this.dropMesh.setMatrixAt(i, zero); this.dropMesh.setColorAt(i, new THREE.Color()); this.drops.push({ p: new THREE.Vector3(), v: new THREE.Vector3(), life: 0, size: 0, gravity: 9 }); }
    this.group.add(this.dropMesh);
    const glint = glintTexture();
    for (let i = 0; i < CONFIG.world.cover.length; i++) {
      const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: glint, blending: THREE.AdditiveBlending, depthWrite: false, depthTest: false, transparent: true, fog: false }));
      s.visible = false; s.renderOrder = 10; this.glints.push(s); this.group.add(s);
    }
    const soft = document.createElement('canvas'); soft.width = soft.height = 64;
    const x = soft.getContext('2d')!, g = x.createRadialGradient(32, 32, 0, 32, 32, 32); g.addColorStop(0, 'rgba(255,255,255,.7)'); g.addColorStop(1, 'rgba(255,255,255,0)'); x.fillStyle = g; x.fillRect(0, 0, 64, 64);
    const softMap = new THREE.CanvasTexture(soft);
    for (let i = 0; i < 10; i++) { const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: softMap, transparent: true, depthWrite: false, color: 0xffe9d2 })); s.visible = false; this.puffs.push({ sprite: s, age: 9 }); this.group.add(s); }
    // A chip is a shallow dish of broken concrete.
    this.chipGeometry = new THREE.CircleGeometry(0.05, 9); const r = seeded(4), p = this.chipGeometry.attributes.position!;
    for (let i = 1; i < p.count - 1; i++) { const k = 0.65 + r() * 0.6; p.setXY(i, p.getX(i) * k, p.getY(i) * k); }
    p.setXY(p.count - 1, p.getX(1), p.getY(1));
  }

  splat(point: THREE.Vector3, normal: THREE.Vector3, color: number, size: number, parent: THREE.Object3D = this.group, life: number = E.splatLife): void {
    const k = Math.floor(Math.random() * this.splats.length), key = `${k}:${color}`;
    let m = this.materials.get(key);
    if (!m) this.materials.set(key, (m = new THREE.MeshStandardMaterial({ map: this.splats[k]!, color, transparent: true, roughness: 0.22, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -4, side: THREE.DoubleSide, emissive: color, emissiveIntensity: 0.12 })));
    const mesh = new THREE.Mesh(this.plane, m);
    mesh.scale.setScalar(size); mesh.renderOrder = 3;
    mesh.position.copy(point).addScaledVector(normal, 0.006);
    mesh.lookAt(point.clone().add(normal)); mesh.rotateZ(Math.random() * 6.28);
    this.group.add(mesh);
    if (parent !== this.group) { this.group.updateMatrixWorld(); parent.attach(mesh); }
    this.decals.push({ mesh, age: 0, life });
    if (this.decals.length > E.maxSplats) this.decals.shift()!.mesh.removeFromParent();
  }
  chip(point: THREE.Vector3, normal: THREE.Vector3): void {
    const m = new THREE.Mesh(this.chipGeometry, this.chipMaterial);
    m.position.copy(point).addScaledVector(normal, 0.003); m.lookAt(point.clone().add(normal)); m.rotateZ(Math.random() * 6); m.scale.setScalar(0.5 + Math.random() * 0.8);
    m.receiveShadow = true; this.group.add(m); this.chips.push(m);
    if (this.chips.length > E.maxChips) this.chips.shift()!.removeFromParent();
    this.burst(point, normal, 0x9d9a94, 9, 1.8, 0.012);
  }
  burst(point: THREE.Vector3, normal: THREE.Vector3, color: number, count: number, speed: number, size = 0.018, gravity = 9): void {
    const c = new THREE.Color(color);
    for (let i = 0; i < count; i++) {
      const id = (this.cursor = (this.cursor + 1) % this.drops.length), d = this.drops[id]!;
      d.p.copy(point); d.v.randomDirection().multiplyScalar(speed * (0.3 + Math.random())).addScaledVector(normal, speed * 0.8);
      d.life = 0.45 + Math.random() * 0.5; d.size = size * (0.5 + Math.random()); d.gravity = gravity;
      this.dropMesh.setColorAt(id, c);
    }
    this.dropMesh.instanceColor!.needsUpdate = true;
  }
  puff(at: THREE.Vector3): void {
    const p = this.puffs.reduce((a, b) => (a.age > b.age ? a : b)); p.age = 0; p.sprite.position.copy(at); p.sprite.visible = true;
  }
  /** Sends a paintball along a slight arc, then calls back. */
  pellet(from: THREE.Vector3, to: THREE.Vector3, color: number, done: () => void, maxTime = 0.3): void {
    let m = this.pelletMaterials.get(color);
    if (!m) this.pelletMaterials.set(color, (m = new THREE.MeshStandardMaterial({ color, emissive: color, emissiveIntensity: 1.6, roughness: 0.3 })));
    const mesh = new THREE.Mesh(this.pelletGeometry, m), d = from.distanceTo(to);
    mesh.position.copy(from); mesh.lookAt(to); mesh.scale.set(1, 1, 7);
    this.group.add(mesh);
    this.pellets.push({ mesh, from: from.clone(), to: to.clone(), t: 0, time: Math.min(maxTime, d / E.tracerSpeed), arc: Math.min(0.35, d * 0.006), done });
  }
  /** `strength` 0 hides the glint. It swells and flickers as the shot gets close. */
  glint(spot: number, at: THREE.Vector3 | null, strength: number, distance: number, time: number): void {
    const s = this.glints[spot]!; s.visible = !!at && strength > 0;
    if (!at || strength <= 0) return;
    s.position.copy(at);
    const pulse = 0.82 + 0.18 * Math.sin(time * (14 + strength * 34)), size = distance * (0.045 + 0.085 * strength) * pulse;
    s.scale.set(size * 1.25, size, 1); s.material.rotation = 0.12 + time * 0.5;
    s.material.color.setHex(0xffd9a0).lerp(new THREE.Color(0xff5a3a), strength ** 2).multiplyScalar(1.1 + strength * 1.6);
  }

  update(dt: number): void {
    const m = new THREE.Matrix4(), q = new THREE.Quaternion(), s = new THREE.Vector3();
    this.drops.forEach((d, i) => {
      if (d.life <= 0) return;
      d.life -= dt; d.v.y -= d.gravity * dt; d.p.addScaledVector(d.v, dt);
      s.setScalar(d.life > 0 ? d.size * Math.min(1, d.life * 5) : 0);
      this.dropMesh.setMatrixAt(i, m.compose(d.p, q, s));
    });
    this.dropMesh.instanceMatrix.needsUpdate = true;
    this.pellets = this.pellets.filter((p) => {
      p.t += dt;
      const u = Math.min(1, p.t / p.time);
      p.mesh.position.lerpVectors(p.from, p.to, u).y += Math.sin(u * Math.PI) * p.arc;
      if (u < 1) return true;
      p.mesh.removeFromParent(); p.done(); return false;
    });
    this.decals = this.decals.filter((d) => {
      d.age += dt;
      const left = d.life - d.age;
      if (left < 0.6) d.mesh.scale.multiplyScalar(Math.max(0.001, 1 - dt * 5));
      if (left > 0) return true;
      d.mesh.removeFromParent(); return false;
    });
    for (const p of this.puffs) {
      if (p.age > 0.35) continue;
      p.age += dt; p.sprite.scale.setScalar(0.08 + p.age * 0.9); p.sprite.material.opacity = Math.max(0, 0.4 - p.age * 1.2); p.sprite.visible = p.age < 0.34;
    }
  }
  clear(): void {
    for (const p of this.pellets) p.mesh.removeFromParent();
    for (const d of this.decals) d.mesh.removeFromParent();
    for (const c of this.chips) c.removeFromParent();
    this.pellets = []; this.decals = []; this.chips = [];
    this.glints.forEach((g) => { g.visible = false; });
  }
}
