import * as THREE from 'three';
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js';
import { OutputPass } from 'three/addons/postprocessing/OutputPass.js';
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js';
import { ShaderPass } from 'three/addons/postprocessing/ShaderPass.js';
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js';
import { CONFIG } from '../config';

/** Final colour grade: warm highlights, cool shadows, vignette, light grain and a hurt pulse. */
const GRADE = {
  uniforms: { tDiffuse: { value: null }, time: { value: 0 }, dusk: { value: 0 }, hurt: { value: 0 }, focus: { value: 0 } },
  vertexShader: 'varying vec2 vUv; void main(){ vUv = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0); }',
  fragmentShader: `
    varying vec2 vUv; uniform sampler2D tDiffuse; uniform float time, dusk, hurt, focus;
    void main(){
      vec2 q = vUv - 0.5; float r = dot(q, q);
      vec3 c = texture2D(tDiffuse, vUv).rgb;
      float ab = 0.0012 * r * 4.0 + hurt * 0.006;
      c.r = texture2D(tDiffuse, vUv + q * ab).r; c.b = texture2D(tDiffuse, vUv - q * ab).b;
      float l = dot(c, vec3(0.2126, 0.7152, 0.0722));
      c = mix(vec3(l), c, 1.12);
      c *= mix(vec3(0.93, 0.98, 1.09), vec3(1.05, 1.0, 0.93), smoothstep(0.08, 0.72, l));
      c = mix(c, c * vec3(1.13, 0.93, 0.9), dusk * 0.8);
      c = mix(c, c * c * (3.0 - 2.0 * c), 0.22);
      c *= 1.0 - smoothstep(0.16, 0.62, r) * (0.42 + focus * 0.12);
      c = mix(c, vec3(0.75, 0.08, 0.05), hurt * smoothstep(0.05, 0.5, r) * 0.55);
      c += (fract(sin(dot(vUv * 913.0 + fract(time), vec2(12.9898, 78.233))) * 43758.5453) - 0.5) * 0.018;
      gl_FragColor = vec4(c, 1.0);
    }`,
};

interface Level { pixels: number; shadow: number; samples: number; bloom: boolean }
const LEVELS: Level[] = [
  { pixels: 2, shadow: 2048, samples: 4, bloom: true },
  { pixels: 1.5, shadow: 2048, samples: 4, bloom: true },
  { pixels: 1.15, shadow: 1024, samples: 2, bloom: true },
  { pixels: 0.85, shadow: 1024, samples: 0, bloom: false },
];

/** Renderer, post-processing and automatic quality. */
export class Stage {
  readonly renderer: THREE.WebGLRenderer;
  readonly scene = new THREE.Scene();
  onShadowSize: (size: number) => void = () => {};
  level = 0;
  private composer!: EffectComposer;
  private readonly grade = new ShaderPass(GRADE);
  private bloom!: UnrealBloomPass;
  private frames = 0;
  private elapsed = 0;
  private lastFps = 0;
  private settled = false;

  constructor(canvas: HTMLCanvasElement, private readonly camera: THREE.PerspectiveCamera) {
    this.renderer = new THREE.WebGLRenderer({ canvas, antialias: false, powerPreference: 'high-performance' });
    this.renderer.shadowMap.enabled = true;
    this.renderer.shadowMap.type = THREE.PCFShadowMap;
    this.renderer.toneMapping = THREE.ACESFilmicToneMapping;
    this.renderer.toneMappingExposure = 0.62;
    this.build();
  }
  private build(): void {
    const l = LEVELS[this.level]!;
    this.composer?.dispose();
    this.composer = new EffectComposer(this.renderer, new THREE.WebGLRenderTarget(1, 1, { type: THREE.HalfFloatType, samples: l.samples }));
    this.composer.addPass(new RenderPass(this.scene, this.camera));
    this.bloom = new UnrealBloomPass(new THREE.Vector2(256, 256), 0.2, 0.45, 1.6);
    this.bloom.enabled = l.bloom;
    this.composer.addPass(this.bloom);
    this.composer.addPass(new OutputPass());
    this.composer.addPass(this.grade);
    this.onShadowSize(l.shadow);
    this.resize();
  }
  resize(): void {
    const w = Math.max(1, innerWidth), h = Math.max(1, innerHeight), ratio = Math.min(devicePixelRatio, CONFIG.performance.maxPixelRatio, LEVELS[this.level]!.pixels);
    this.renderer.setPixelRatio(ratio); this.renderer.setSize(w, h, false);
    this.composer.setPixelRatio(ratio); this.composer.setSize(w, h);
  }
  setLevel(level: number): void { this.level = Math.min(LEVELS.length - 1, Math.max(0, level)); this.build(); this.resetSampling(); }
  resetSampling(): void { this.frames = this.elapsed = 0; }

  /**
   * Drops one quality step when a sample falls below target. If a step does not help, the display itself
   * is the limit (a 50 Hz screen, say), so it goes back and stops there.
   */
  sample(dt: number): void {
    if (this.settled) return;
    if (dt > 0.25 || document.hidden) return this.resetSampling();
    this.frames++; this.elapsed += dt;
    if (this.elapsed < CONFIG.performance.sampleSeconds) return;
    const fps = this.frames / this.elapsed, helped = this.lastFps === 0 || fps > this.lastFps * 1.08;
    if (!helped) { this.settled = true; this.setLevel(this.level - 1); }
    else if (fps < CONFIG.performance.targetFps && this.level < LEVELS.length - 1) { this.lastFps = fps; this.setLevel(this.level + 1); }
    else { this.lastFps = 0; this.resetSampling(); }
  }
  render(time: number, dusk: number, hurt: number, focus: number): void {
    const u = this.grade.uniforms;
    u.time!.value = time; u.dusk!.value = dusk; u.hurt!.value = hurt; u.focus!.value = focus;
    this.bloom.strength = 0.2 + dusk * 0.12;
    this.composer.render();
  }
}
