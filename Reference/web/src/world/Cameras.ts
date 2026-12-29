import * as THREE from 'three';
import { CONFIG } from '../config';

export type ViewMode = 'first' | 'third';
const C = CONFIG.camera, KEY = 'tidewall.view';
const ease = (x: number) => x * x * (3 - 2 * x);

/** Moves one camera between the first-person eye and the over-the-shoulder position. Rules never see it. */
export class Cameras {
  readonly camera = new THREE.PerspectiveCamera(C.fov, 16 / 9, 0.05, 9000);
  mode: ViewMode = 'first';
  /** 0 first person, 1 third person. */
  blend = 0;
  shakeScale = 1;
  private trauma = 0;
  private yaw = 0;
  private pitch = 0;
  private kick = 0;

  constructor() {
    try { if (localStorage.getItem(KEY) === 'third') { this.mode = 'third'; this.blend = 1; } } catch { /* keep the default */ }
  }
  toggle(): void { this.setMode(this.mode === 'first' ? 'third' : 'first', true); }
  setMode(mode: ViewMode, remember = false): void {
    this.mode = mode;
    if (remember) try { localStorage.setItem(KEY, mode); } catch { /* not remembered */ }
  }
  shake(amount: number): void { this.trauma = Math.min(0.14, this.trauma + amount * this.shakeScale); }
  recoil(): void { this.kick = 1; }

  update(dt: number, peek: number, aim: THREE.Vector2, time: number): void {
    const goal = this.mode === 'third' ? 1 : 0;
    this.blend = goal > this.blend ? Math.min(goal, this.blend + dt / C.viewBlend) : Math.max(goal, this.blend - dt / C.viewBlend);
    const up = ease(peek), b = ease(this.blend), v = (p: { x: number; y: number; z: number }) => new THREE.Vector3(p.x, p.y, p.z);
    const first = v(C.duckEye).lerp(v(C.peekEye), up), third = v(C.thirdDuck).lerp(v(C.thirdPeek), up);
    const follow = 1 - Math.exp(-dt * 14);
    this.yaw += (-aim.x * CONFIG.aim.lookYaw - this.yaw) * follow;
    this.pitch += (aim.y * CONFIG.aim.lookPitch - this.pitch) * follow;
    this.kick *= Math.exp(-dt * 13); this.trauma *= Math.exp(-dt * C.shakeDecay);
    const n = (k: number) => Math.sin(time * k) * Math.sin(time * k * 0.37 + 1.3);
    const cam = this.camera;
    cam.position.lerpVectors(first, third, b);
    cam.position.x += this.trauma * n(71) * 0.6; cam.position.y += this.trauma * n(83) * 0.6 + Math.sin(time * 1.5) * 0.003;
    const base = THREE.MathUtils.lerp(-0.045 + 0.02 * (1 - up), -0.075, b);
    cam.rotation.set(base + this.pitch + this.kick * 0.006 * this.shakeScale + this.trauma * n(67) * 0.4, this.yaw + this.trauma * n(59) * 0.4, this.trauma * n(47) * 0.5, 'YXZ');
    cam.updateMatrixWorld(true);
  }
  resize(aspect: number): void {
    this.camera.aspect = aspect;
    // On narrow screens keep all three rivals in frame by widening the view.
    const minHorizontal = 2 * Math.atan(Math.tan(THREE.MathUtils.degToRad(C.fov / 2)) * 1.5);
    this.camera.fov = Math.max(C.fov, THREE.MathUtils.radToDeg(2 * Math.atan(Math.tan(minHorizontal / 2) / aspect)));
    this.camera.updateProjectionMatrix();
  }
}
