// Exports the web version's code-built models for Unity.
// Run from the web project: node ../TidewallUnity/Tools/export/export-models.mjs <output folder>
// Unity space here is three.js space with z mirrored: (x, y, z) -> (x, y, -z).
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { createServer } from 'vite';

const out = process.argv[2];
const fakeContext = new Proxy({}, { get: () => () => {}, set: () => true });
globalThis.document = { createElement: () => ({ width: 0, height: 0, getContext: () => fakeContext }) };

const vite = await createServer({ server: { middlewareMode: true }, appType: 'custom', logLevel: 'error' });
const load = (path) => vite.ssrLoadModule(path);
const THREE = await load('three');
const { Dock, buildIslands } = await load('/src/world/Dock.ts');
const { buildBoat, buildSailboat } = await load('/src/world/BoatModels.ts');
const { Character } = await load('/src/world/Characters.ts');

/** Reads a Poly Haven glTF without a browser: geometry only, textures by name. */
function gltf(name) {
  const dir = join('public/assets/models', name), json = JSON.parse(readFileSync(join(dir, `${name}.gltf`), 'utf8'));
  const bins = json.buffers.map((b) => readFileSync(join(dir, decodeURIComponent(b.uri))));
  const read = (i) => {
    const a = json.accessors[i], v = json.bufferViews[a.bufferView], n = { SCALAR: 1, VEC2: 2, VEC3: 3, VEC4: 4 }[a.type];
    const Type = { 5121: Uint8Array, 5123: Uint16Array, 5125: Uint32Array, 5126: Float32Array }[a.componentType];
    if (v.byteStride && v.byteStride !== n * Type.BYTES_PER_ELEMENT) throw new Error(`${name}: interleaved buffers are not supported`);
    const b = bins[v.buffer], start = b.byteOffset + (v.byteOffset ?? 0) + (a.byteOffset ?? 0);
    return new THREE.BufferAttribute(new Type(b.buffer.slice(start, start + a.count * n * Type.BYTES_PER_ELEMENT)), n);
  };
  const root = new THREE.Group();
  const visit = (i, parent) => {
    const node = json.nodes[i], o = new THREE.Group();
    if (node.matrix) o.applyMatrix4(new THREE.Matrix4().fromArray(node.matrix));
    if (node.translation) o.position.fromArray(node.translation);
    if (node.rotation) o.quaternion.fromArray(node.rotation);
    if (node.scale) o.scale.fromArray(node.scale);
    parent.add(o);
    for (const p of node.mesh === undefined ? [] : json.meshes[node.mesh].primitives) {
      const g = new THREE.BufferGeometry();
      g.setAttribute('position', read(p.attributes.POSITION)); g.setAttribute('normal', read(p.attributes.NORMAL));
      const uv = read(p.attributes.TEXCOORD_0);
      for (let k = 0; k < uv.count; k++) uv.setY(k, 1 - uv.getY(k));
      g.setAttribute('uv', uv); g.setIndex(read(p.indices));
      const m = new THREE.MeshStandardMaterial({ roughness: 1, metalness: 1 }); m.userData.texture = name;
      o.add(new THREE.Mesh(g, m));
    }
    for (const c of node.children ?? []) visit(c, o);
  };
  for (const i of json.scenes[json.scene ?? 0].nodes) visit(i, root);
  return root;
}
const models = new Map();
const fabric = new THREE.Texture(); fabric.name = 'denim_fabric';
const assets = {
  fabricNormal: fabric,
  pbr(name, x = 1, y = 1) { const t = new THREE.Texture(); t.name = name; t.repeat.set(x, y); return { map: t, metalness: 1, roughness: 1 }; },
  model(name) { if (!models.has(name)) models.set(name, gltf(name)); return models.get(name).clone(true); },
};

const chunks = []; let offset = 0;
const write = (array) => { const b = Buffer.from(array.buffer, array.byteOffset, array.byteLength); chunks.push(b); offset += b.length; };
const round = (x) => Math.round(x * 1000) / 1000;

function describe(m) {
  const map = m.map, name = m.userData.texture ?? (map?.isCanvasTexture ? 'canvas' : map?.name) ?? (m.normalMap ? m.normalMap.name : '');
  const e = m.emissive && m.emissiveIntensity ? m.emissive.clone().multiplyScalar(m.emissiveIntensity) : new THREE.Color(0);
  return { texture: name || '', repeat: map ? [map.repeat.x, map.repeat.y] : [1, 1], roughness: round(m.roughness), metallic: round(m.metalness), emission: [round(e.r), round(e.g), round(e.b)], doubleSided: m.side === THREE.DoubleSide, bump: round(m.normalScale?.x ?? 1) };
}

/** Joins everything under `root` that shares a material into one part. Plain colours move to the vertices. */
function group(name, root, { extra = {}, skip = [], canvas = '' } = {}) {
  root.updateMatrixWorld(true);
  const inverse = root.matrixWorld.clone().invert(), parts = new Map();
  root.traverse((o) => {
    if (!o.isMesh || !o.material.isMeshStandardMaterial || !o.visible) return;
    for (let p = o; p; p = p.parent) if (skip.includes(p)) return;
    const d = describe(o.material); if (d.texture === 'canvas') d.texture = canvas;
    const { repeat, ...look } = d, key = JSON.stringify([look, !!o.isSkinnedMesh]);
    if (!parts.has(key)) parts.set(key, { look, skinned: !!o.isSkinnedMesh, pos: [], nor: [], uv: [], col: [], bone: [], weight: [], index: [] });
    const part = parts.get(key), g = o.geometry, a = g.attributes, base = part.pos.length / 3;
    const m = o.isSkinnedMesh ? new THREE.Matrix4() : inverse.clone().multiply(o.matrixWorld), n3 = new THREE.Matrix3().getNormalMatrix(m), v = new THREE.Vector3();
    const c = o.material.color;
    for (let i = 0; i < a.position.count; i++) {
      v.fromBufferAttribute(a.position, i).applyMatrix4(m); part.pos.push(v.x, v.y, -v.z);
      v.fromBufferAttribute(a.normal, i).applyMatrix3(n3).normalize(); part.nor.push(v.x, v.y, -v.z);
      part.uv.push(a.uv ? a.uv.getX(i) * repeat[0] : 0, a.uv ? a.uv.getY(i) * repeat[1] : 0);
      const vc = o.material.vertexColors && a.color;
      part.col.push(c.r * (vc ? a.color.getX(i) : 1), c.g * (vc ? a.color.getY(i) : 1), c.b * (vc ? a.color.getZ(i) : 1));
      if (o.isSkinnedMesh) for (let k = 0; k < 4; k++) { part.bone.push(a.skinIndex.getComponent(i, k)); part.weight.push(a.skinWeight.getComponent(i, k)); }
    }
    const count = g.index ? g.index.count : a.position.count, at = (i) => (g.index ? g.index.getX(i) : i) + base, flip = m.determinant() < 0;
    for (let i = 0; i < count; i += 3) part.index.push(at(i), at(i + (flip ? 1 : 2)), at(i + (flip ? 2 : 1)));
  });
  return {
    name, ...extra,
    parts: [...parts.values()].map((p) => {
      const start = offset;
      for (const k of ['pos', 'nor', 'uv', 'col', ...(p.skinned ? ['bone', 'weight'] : [])]) write(new Float32Array(p[k]));
      write(new Uint32Array(p.index));
      return { ...p.look, skinned: p.skinned, vertices: p.pos.length / 3, indices: p.index.length, offset: start };
    }),
  };
}
const bounds = (b) => ({ min: [b.min.x, b.min.y, -b.max.z], max: [b.max.x, b.max.y, -b.min.z] });
const groups = [], dock = new Dock(assets);
// Buoys bob, so they leave the dock and get a part of their own.
dock.floating.forEach(({ object }, i) => {
  const p = object.position.clone(); object.removeFromParent(); object.position.set(0, 0, 0);
  const holder = new THREE.Group(); holder.add(object); groups.push(group(`Float_${i}`, holder, { extra: { origin: [p.x, p.y, -p.z] } }));
});
groups.push(group('Dock', dock.group), group('Islands', buildIslands()));
for (const type of ['gold', 'barge', 'ferry']) {
  const b = buildBoat(type, assets), name = `Boat_${type}`;
  const loose = b.flag ?? b.targetObject;
  groups.push(group(name, b.group, { skip: loose ? [loose] : [], extra: { bounds: [bounds(b.target)] } }));
  if (loose) {
    const p = loose.position.clone(); loose.removeFromParent(); loose.position.set(0, 0, 0);
    groups.push(group(`${name}_target`, loose, { canvas: type === 'ferry' ? 'rival_flag' : 'drum_label', extra: { origin: [p.x, p.y, -p.z] } }));
  }
}
[[0xf2efe8, 0xfff3dd, 1], [0x1d3f5c, 0xf6d9b4, 1.15], [0x7d2320, 0xf3e8d6, 1.3], [0xe9e4d8, 0xe8795a, 1.1]].forEach(([h, s, k], i) => {
  const b = buildSailboat(h, s, k), holder = new THREE.Group(); holder.add(b.group); groups.push(group(`Sail_${i}`, holder));
});
for (const outfit of ['rookie', 'sharpshooter', 'shield', 'player', 'arms']) {
  const c = new Character(outfit === 'arms' ? 'player' : outfit, assets, outfit === 'arms');
  const joints = c.mesh.skeleton.bones.map((b) => { const p = b.getWorldPosition(new THREE.Vector3()); return [p.x, p.y, -p.z]; });
  groups.push(group(`Body_${outfit}`, c.mesh, { extra: { joints: joints.flat() } }));
  const m = c.marker.userData.muzzle; c.marker.removeFromParent();
  groups.push(group(`Marker_${outfit}`, c.marker, { extra: { origin: [m.x, m.y, -m.z] } }));
  if (c.lens) { c.lens.removeFromParent(); const h = new THREE.Group(); h.add(c.lens); groups.push(group(`Lens_${outfit}`, h)); }
  if (c.shield) { c.shield.removeFromParent(); c.shield.position.set(0, 0, 0); c.shield.rotation.set(0, 0, 0); groups.push(group('Shield', c.shield, { canvas: 'hazard' })); }
}
groups.find((g) => g.name === 'Dock').bounds = dock.blockers.map(bounds);

writeFileSync(join(out, 'world.json'), JSON.stringify({ groups }));
writeFileSync(join(out, 'world.bytes'), Buffer.concat(chunks));
for (const g of groups) console.log(g.name.padEnd(20), g.parts.map((p) => `${p.texture || 'plain'}:${p.vertices}`).join(' '));
await vite.close();
