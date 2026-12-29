import * as THREE from 'three';
import { Sky } from 'three/addons/objects/Sky.js';
import { CONFIG } from '../config';

const W = CONFIG.world;

/** Sky, sun, haze and image-based light. `dusk` runs from golden hour (0) to sunset (1). */
export class SkyLight {
  readonly direction = new THREE.Vector3();
  readonly sunColor = new THREE.Color();
  readonly sun = new THREE.DirectionalLight(0xffffff, 1);
  private readonly fill = new THREE.DirectionalLight(0xbcd2ff, 1);
  private readonly bounce = new THREE.HemisphereLight(0xbcd0ff, 0x6b4a34, 0.5);
  private readonly sky = new Sky();
  private readonly fog = new THREE.FogExp2(0xb0abb4, 0.00105);
  private current = -1;

  constructor(private readonly scene: THREE.Scene, renderer: THREE.WebGLRenderer) {
    this.sky.scale.setScalar(4500);
    // The stock sky is brighter than our exposure wants, so tone it down and deepen the blue overhead.
    const m = this.sky.material, end = 'gl_FragColor = vec4( texColor, 1.0 );';
    if (!m.fragmentShader.includes(end)) throw new Error('Sky shader changed; review SkyLight.ts before upgrading three');
    const look = 'vec3 direction = normalize( vWorldPosition - cameraPosition );';
    if (!m.fragmentShader.includes(look)) throw new Error('Sky shader changed; review SkyLight.ts before upgrading three');
    // Mirror the sky below the horizon, so rippled reflections never sample black.
    m.fragmentShader = m.fragmentShader.replace(look, `${look} direction.y = abs( direction.y );`).replace(end, `
      float overhead = smoothstep( 0.02, 0.5, direction.y );
      texColor = texColor * mix( vec3( 0.40, 0.37, 0.36 ), vec3( 0.20, 0.27, 0.40 ), overhead );
      // Soft shoulder: the glow around the sun keeps its colour instead of clipping to white.
      float bright = dot( texColor, vec3( 0.2126, 0.7152, 0.0722 ) );
      texColor = texColor / ( 1.0 + bright * 0.42 ) * mix( vec3( 1.0 ), vec3( 1.12, 0.92, 0.66 ), smoothstep( 0.6, 4.0, bright ) );
      texColor += vec3( 5.0, 3.9, 2.4 ) * smoothstep( 0.99955, 0.9998, cosTheta ) * showSunDisc * step( 0.02, direction.y + 1.0 );
      gl_FragColor = vec4( texColor, 1.0 );`);
    const u = this.sky.material.uniforms;
    u.rayleigh!.value = 2.1;
    u.mieCoefficient!.value = 0.0032;
    u.mieDirectionalG!.value = 0.8;
    u.cloudCoverage!.value = 0.46;
    u.cloudDensity!.value = 0.42;
    u.cloudElevation!.value = 0.55;
    u.cloudScale!.value = 0.00023;
    this.sun.castShadow = true;
    this.sun.shadow.bias = -0.0004;
    this.sun.shadow.normalBias = 0.05;
    this.sun.shadow.radius = 3.5;
    const c = this.sun.shadow.camera;
    c.left = -16; c.right = 16; c.top = 13; c.bottom = -13; c.near = 5; c.far = 90;
    this.fill.position.set(-5, 7, 12);
    scene.add(this.sky, this.sun, this.sun.target, this.fill, this.bounce);
    scene.fog = this.fog;
    this.sun.target.position.set(0, 0, -7);

    this.set(0);
    const pmrem = new THREE.PMREMGenerator(renderer), env = new THREE.Scene();
    u.showSunDisc!.value = 0;
    env.add(this.sky);
    scene.environment = pmrem.fromScene(env, 0.02, 1, 10000).texture;
    u.showSunDisc!.value = 1;
    scene.add(this.sky);
    pmrem.dispose();
  }

  setShadowSize(size: number): void {
    this.sun.shadow.mapSize.set(size, size);
    this.sun.shadow.map?.dispose();
    this.sun.shadow.map = null;
  }

  update(time: number): void { this.sky.material.uniforms.time!.value = time; }

  set(dusk: number): void {
    if (Math.abs(dusk - this.current) < 0.002) return;
    this.current = dusk;
    const h = THREE.MathUtils.lerp(W.sunHeight, W.sunsetHeight, dusk);
    this.direction.set(Math.sin(W.sunBearing) * Math.cos(h), Math.sin(h), -Math.cos(W.sunBearing) * Math.cos(h));
    this.sky.material.uniforms.sunPosition!.value.copy(this.direction);
    this.sunColor.set(0xffc58a).lerp(new THREE.Color(0xff7a3c), dusk);
    // Shadows use a slightly higher sun so they stay readable on the deck.
    this.sun.position.copy(this.direction).setY(Math.max(this.direction.y, 0.3)).multiplyScalar(45).add(this.sun.target.position);
    this.sun.color.copy(this.sunColor);
    this.sun.intensity = THREE.MathUtils.lerp(4.6, 4.2, dusk);
    this.fill.intensity = THREE.MathUtils.lerp(2.6, 1.9, dusk);
    this.fill.color.set(0xcfe0ff).lerp(new THREE.Color(0xb79ad8), dusk);
    this.bounce.intensity = THREE.MathUtils.lerp(0.7, 0.5, dusk);
    this.fog.color.set(0xb0abb4).lerp(new THREE.Color(0xa8707a), dusk);
    this.scene.environmentIntensity = THREE.MathUtils.lerp(1.5, 1.1, dusk);
  }
}
