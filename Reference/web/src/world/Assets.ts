import * as THREE from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';

const TEXTURES = ['weathered_planks', 'wood_floor_deck', 'concrete_wall_008', 'rusty_painted_metal'] as const;
const MODELS = ['wooden_crate_02', 'barrel_03', 'lifebuoy', 'ocean_buoy', 'lateral_sea_marker', 'plastic_crate_02'] as const;
export type TextureName = (typeof TEXTURES)[number];
export type ModelName = (typeof MODELS)[number];

/** Loads everything once, and hands out clones. */
export class Assets {
  private readonly textures = new Map<string, THREE.Texture>();
  private readonly models = new Map<string, THREE.Object3D>();
  fabricNormal!: THREE.Texture;

  async load(onProgress: (done: number) => void): Promise<void> {
    const loader = new THREE.TextureLoader(), gltf = new GLTFLoader(), jobs: Promise<void>[] = [];
    let done = 0;
    const track = (job: Promise<void>) => jobs.push(job.then(() => onProgress(++done / jobs.length)));
    const texture = async (key: string, srgb: boolean) => {
      const t = await loader.loadAsync(`assets/textures/${key}.jpg`);
      t.wrapS = t.wrapT = THREE.RepeatWrapping;
      t.anisotropy = 8;
      if (srgb) t.colorSpace = THREE.SRGBColorSpace;
      this.textures.set(key, t);
    };
    for (const name of TEXTURES) for (const kind of ['diff', 'nor', 'arm']) track(texture(`${name}_${kind}`, kind === 'diff'));
    track(texture('denim_fabric_nor', false));
    for (const name of MODELS) track(gltf.loadAsync(`assets/models/${name}/${name}.gltf`).then(({ scene }) => {
      scene.traverse((o) => { if (o instanceof THREE.Mesh) { o.castShadow = o.receiveShadow = true; } });
      this.models.set(name, scene);
    }));
    await Promise.all(jobs);
    this.fabricNormal = this.textures.get('denim_fabric_nor')!;
  }

  /** Material settings for a texture set, repeated to suit the surface. */
  pbr(name: TextureName, repeatX = 1, repeatY = 1): THREE.MeshStandardMaterialParameters {
    const get = (kind: string) => {
      const t = this.textures.get(`${name}_${kind}`)!;
      if (repeatX === 1 && repeatY === 1) return t;
      const c = t.clone(); c.repeat.set(repeatX, repeatY);
      return c;
    };
    const arm = get('arm');
    return { map: get('diff'), normalMap: get('nor'), roughnessMap: arm, metalnessMap: arm, metalness: 1, roughness: 1 };
  }
  model(name: ModelName): THREE.Object3D { return this.models.get(name)!.clone(true); }
}
