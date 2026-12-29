import * as THREE from 'three';
import { Water } from 'three/addons/objects/Water.js';
import { CONFIG } from '../config';

/** Tiling wave normals, built from sines with whole-number frequencies so the edges always meet. */
function waveNormals(size = 512): THREE.DataTexture {
  const waves: [number, number, number, number][] = [];
  let seed = 7;
  const rnd = () => ((seed = (seed * 16807) % 2147483647) / 2147483647);
  for (let i = 0; i < 64; i++) {
    const f = 2 + Math.pow(rnd(), 1.7) * 34, a = rnd() * Math.PI * 2;
    const kx = Math.round(Math.cos(a) * f), ky = Math.round(Math.sin(a) * f);
    if (kx || ky) waves.push([kx, ky, rnd() * Math.PI * 2, 0.5 / Math.pow(Math.hypot(kx, ky), 1.05)]);
  }
  const data = new Uint8Array(size * size * 4), tau = Math.PI * 2;
  for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
    let dx = 0, dy = 0;
    for (const [kx, ky, ph, amp] of waves) {
      const s = ((kx * x + ky * y) / size) * tau + ph, c = Math.cos(s) * Math.exp(Math.sin(s) * 0.7) * amp; // exp() sharpens crests
      dx += c * kx; dy += c * ky;
    }
    const nx = -dx * 0.16, ny = -dy * 0.16, l = Math.hypot(nx, ny, 1), i = (y * size + x) * 4;
    data[i] = (nx / l * 0.5 + 0.5) * 255; data[i + 1] = (ny / l * 0.5 + 0.5) * 255; data[i + 2] = (1 / l * 0.5 + 0.5) * 255; data[i + 3] = 255;
  }
  const t = new THREE.DataTexture(data, size, size);
  t.wrapS = t.wrapT = THREE.RepeatWrapping;
  t.magFilter = THREE.LinearFilter; t.minFilter = THREE.LinearMipmapLinearFilter;
  t.generateMipmaps = true; t.anisotropy = 8; t.needsUpdate = true;
  return t;
}

function patch(source: string, from: string, to: string): string {
  if (!source.includes(from)) throw new Error('Water shader changed; review Ocean.ts before upgrading three');
  return source.replace(from, to);
}

/** The Three.js Water shader, tuned for a low sun: calmer normals far away, foam at the pier, tinted swells. */
export class Ocean {
  readonly water: Water;
  private readonly uniforms: Record<string, THREE.IUniform>;

  constructor(sun: THREE.Vector3, resolution: number) {
    const geometry = new THREE.PlaneGeometry(6000, 6000);
    this.water = new Water(geometry, {
      textureWidth: resolution, textureHeight: Math.round(resolution / 2), waterNormals: waveNormals() as THREE.Texture,
      sunDirection: sun.clone(), sunColor: 0xffc27a, waterColor: 0x0b3f4a, distortionScale: 5, fog: true,
    });
    this.water.rotation.x = -Math.PI / 2;
    this.water.position.y = -CONFIG.world.deckAboveWater;
    const m = this.water.material as THREE.ShaderMaterial;
    let f = m.fragmentShader;
    f = patch(f, 'vec4 noise = getNoise( worldPosition.xz * size );', `
      float dist = length( eye - worldPosition.xyz );
      vec4 noise = getNoise( worldPosition.xz * size );
      vec4 fine = getNoise( worldPosition.zx * size * 3.7 + 31.0 );
      vec4 swell = texture2D( normalSampler, worldPosition.xz * 0.0021 + time * vec2( 0.006, 0.011 ) ) * 2.0 - 1.0;
      noise.xy = noise.xy * 0.75 + fine.xy * 0.4 / ( 1.0 + dist * 0.02 ) + swell.xy * 0.35;
      noise.xy *= mix( 1.0, 0.16, smoothstep( 10.0, 700.0, dist ) );`);
    f = patch(f, 'sunLight( surfaceNormal, eyeDirection, 100.0, 2.0, 0.5, diffuseLight, specularLight );',
      'sunLight( surfaceNormal, eyeDirection, 260.0, 7.0, 0.35, diffuseLight, specularLight );');
    f = patch(f, 'vec3 scatter = theta * waterColor;',
      'vec3 scatter = theta * waterColor * ( 1.0 + 1.6 * smoothstep( 0.02, 0.4, noise.x + noise.y ) );');
    f = patch(f, 'vec3 outgoingLight = albedo;', `
      // Foam where the water meets the pier's pilings
      vec2 edge = vec2( max( abs( worldPosition.x ) - ${CONFIG.world.pierHalfWidth.toFixed(1)}, 0.0 ), max( ${CONFIG.world.pierEnd.toFixed(1)} - worldPosition.z, 0.0 ) );
      float shore = 1.0 - smoothstep( 0.0, 2.4, length( edge ) + noise.x * 1.6 + sin( time * 1.4 + worldPosition.x * 0.7 ) * 0.25 );
      float foam = shore * smoothstep( 0.05, 0.5, noise.y + noise.x * 0.6 + 0.2 );
      foam += smoothstep( 0.62, 0.95, noise.x * 0.8 + swell.y * 0.7 ) * 0.25 * ( 1.0 - smoothstep( 30.0, 160.0, dist ) );
      vec3 outgoingLight = mix( albedo, sunColor * 0.55 + vec3( 0.12, 0.16, 0.2 ), clamp( foam, 0.0, 0.75 ) );`);
    m.fragmentShader = f;
    this.uniforms = m.uniforms;
    this.uniforms.size!.value = 6.5;
  }

  update(time: number, sun: THREE.Vector3, color: THREE.Color): void {
    this.uniforms.time!.value = time * 0.32;
    (this.uniforms.sunDirection!.value as THREE.Vector3).copy(sun);
    (this.uniforms.sunColor!.value as THREE.Color).copy(color);
  }
}
