import * as THREE from 'three';
import type { Sfx } from '../audio/sfx';
import { CONFIG } from '../config';
import type { Round } from '../game/Round';
import type { BoatType, GameEvent, RivalType, ShotTarget } from '../game/types';
import type { Hud } from '../ui/Hud';
import type { Assets } from './Assets';
import { buildBoat, buildSailboat, buildWake, mergeStatic, type BoatModel } from './BoatModels';
import type { Cameras } from './Cameras';
import { Character, SHIELD_SIZE, type Pose } from './Characters';
import { buildIslands, Dock } from './Dock';
import { Effects, PAINT } from './Effects';
import { Ocean } from './Ocean';
import type { SkyLight } from './SkyLight';

interface Actor { character: Character; pose: Pose; ready: number; type: RivalType; lastHit: 'head' | 'body' }
interface BoatActor { model: BoatModel; wake: THREE.Mesh<THREE.PlaneGeometry, THREE.ShaderMaterial>; type: BoatType; last: number }
interface Ray { target: ShotTarget; point: THREE.Vector3; normal: THREE.Vector3; surface: 'rival' | 'shield' | 'cover' | 'deck' | 'water' | 'boat' | 'sky'; parent?: THREE.Object3D }

const W = CONFIG.world, WATER = -W.deckAboveWater, UP = new THREE.Vector3(0, 1, 0);
const HEAD_RADIUS = 0.155, BODY_RADIUS = 0.23;
const pose = (aim: THREE.Vector3): Pose => ({ rise: 0, aim, ready: 0, recoil: 0, hit: 0, down: 0, reload: 0, time: Math.random() * 20 });

/** Draws a Round. Reads its state each frame and turns its events into sound, paint and HUD. */
export class RoundView {
  readonly effects = new Effects();
  readonly dock: Dock;
  readonly ocean: Ocean;
  dusk = 0;
  hurt = 0;
  /** Where the crosshair points, -1 to 1 on both axes. */
  readonly aim = new THREE.Vector2();
  private readonly pool = new Map<string, Character>();
  private readonly actors: (Actor | null)[] = W.cover.map(() => null);
  private readonly boats = new Map<number, BoatActor>();
  private readonly boatPool = new Map<BoatType, BoatActor[]>();
  private readonly player: Character;
  private readonly arms: Character;
  private readonly playerPose = pose(new THREE.Vector3(0, 1.4, -12));
  private readonly sails: { model: BoatModel; wake: THREE.Mesh<THREE.PlaneGeometry, THREE.ShaderMaterial>; speed: number; z: number; x: number }[] = [];
  private readonly gulls: { mesh: THREE.Mesh; r: number; speed: number; phase: number; y: number }[] = [];
  private readonly raycaster = new THREE.Raycaster();
  private readonly aimPoint = new THREE.Vector3(0, 1.4, -12);
  private time = 0;
  private hop = 0;

  constructor(private readonly scene: THREE.Scene, private readonly cameras: Cameras, private readonly sky: SkyLight, assets: Assets, private readonly hud: Hud, private readonly sfx: Sfx, reflection: number) {
    this.dock = new Dock(assets);
    this.ocean = new Ocean(sky.direction, reflection);
    scene.add(this.dock.group, this.ocean.water, buildIslands(), this.effects.group);

    this.player = new Character('player', assets);
    this.player.root.position.set(-0.42, 0, 0.12);
    this.arms = new Character('player', assets, true);
    scene.add(this.player.root, this.arms.root);
    for (const type of ['rookie', 'sharpshooter', 'shield'] as const) W.cover.forEach((c, spot) => {
      if (spot === CONFIG.rivals.spots && type !== 'sharpshooter') return;
      const ch = new Character(type, assets); ch.root.position.set(c.x, 0, c.z); ch.root.lookAt(-c.x, 0, -2 * c.z); ch.root.visible = false;
      ch.root.rotation.y = Math.atan2(c.x, c.z);
      this.pool.set(`${type}${spot}`, ch); scene.add(ch.root);
    });
    for (const type of ['gold', 'barge', 'ferry'] as const) this.boatPool.set(type, [this.makeBoat(type, assets), ...(type === 'gold' ? [this.makeBoat(type, assets)] : [])]);

    const sails: [number, number, number, number, number, number][] = [[0xf2efe8, 0xfff3dd, 1, -95, -45, 1.5], [0x1d3f5c, 0xf6d9b4, 1.15, -140, 40, -1.9], [0x7d2320, 0xf3e8d6, 1.3, -210, 95, 2.4], [0xe9e4d8, 0xe8795a, 1.1, -170, -120, 2.1]];
    for (const [hull, sail, size, z, x, speed] of sails) {
      const model = buildSailboat(hull, sail, size), wake = buildWake(20 * size, 7 * size, 0.4);
      mergeStatic(model); wake.position.x = -9 * size; model.group.add(wake); scene.add(model.group);
      this.sails.push({ model, wake, speed, z, x });
    }
    const wing = new THREE.BufferGeometry();
    wing.setAttribute('position', new THREE.Float32BufferAttribute([0, 0, -0.18, 0, 0, 0.22, -0.55, 0.12, 0.02, 0, 0, -0.18, 0.55, 0.12, 0.02, 0, 0, 0.22, -0.55, 0.12, 0.02, 0, 0, 0.22, -1.15, 0, 0.16, 0.55, 0.12, 0.02, 1.15, 0, 0.16, 0, 0, 0.22], 3)); wing.computeVertexNormals();
    for (let i = 0; i < 7; i++) {
      const mesh = new THREE.Mesh(wing.clone(), new THREE.MeshStandardMaterial({ color: 0xe9e6e0, side: THREE.DoubleSide, roughness: 1 })); scene.add(mesh);
      this.gulls.push({ mesh, r: 16 + i * 6, speed: 0.1 + (i % 3) * 0.03, phase: i * 1.7, y: 11 + (i % 4) * 3.2 });
    }
  }

  private makeBoat(type: BoatType, assets: Assets): BoatActor {
    const model = buildBoat(type, assets), long = type === 'gold' ? 30 : type === 'ferry' ? 34 : 20;
    const wake = buildWake(long, type === 'gold' ? 8 : 10, type === 'gold' ? 1.2 : 0.7);
    wake.position.x = -long / 2 + model.length * 0.42; model.group.add(wake); model.group.visible = false; this.scene.add(model.group);
    return { model, wake, type, last: -99 };
  }

  reset(): void {
    this.effects.clear();
    this.actors.fill(null);
    for (const c of this.pool.values()) c.root.visible = false;
    for (const b of this.boats.values()) b.model.group.visible = false;
    this.boats.clear();
    this.hurt = 0; this.dusk = 0;
    Object.assign(this.playerPose, { recoil: 0, hit: 0, reload: 0 });
  }

  /** What is under the crosshair right now. The same test serves both camera views. */
  cast(round: Round): Ray {
    this.raycaster.setFromCamera(this.aim, this.cameras.camera);
    const ray = this.raycaster.ray, at = (d: number) => ray.at(d, new THREE.Vector3());
    let best = 400;
    let hit: Ray = { target: { kind: 'none' }, point: at(best), normal: ray.direction.clone().negate(), surface: 'sky' };
    const take = (point: THREE.Vector3 | null, make: (p: THREE.Vector3) => Omit<Ray, 'point'>) => {
      const d = point ? ray.origin.distanceTo(point) : Infinity;
      if (point && d < best) { best = d; hit = { point: point.clone(), ...make(point) }; }
    };
    const plane = (y: number, surface: 'deck' | 'water') => {
      if (ray.direction.y >= 0) return;
      const p = at((y - ray.origin.y) / ray.direction.y);
      if (surface === 'deck' && (Math.abs(p.x) > W.pierHalfWidth || p.z < W.pierEnd)) return;
      take(p, () => ({ target: { kind: 'none' }, normal: UP.clone(), surface }));
    };
    plane(0, 'deck'); plane(WATER, 'water');
    for (const b of this.dock.blockers) take(ray.intersectBox(b, new THREE.Vector3()), (p) => ({ target: { kind: 'none' }, normal: boxNormal(b, p), surface: 'cover' }));

    this.actors.forEach((actor, spot) => {
      const rival = round.director.rivals[spot];
      if (!actor || !rival || rival.state === 'down' || rival.exposure <= 0) return;
      const c = actor.character, onRay = new THREE.Vector3(), onBody = new THREE.Vector3();
      if (c.shield) {
        const inv = c.shield.matrixWorld.clone().invert(), local = ray.clone().applyMatrix4(inv), half = SHIELD_SIZE.w / 2 + 0.02;
        const p = local.intersectBox(new THREE.Box3(new THREE.Vector3(-half, -SHIELD_SIZE.h / 2, -0.03), new THREE.Vector3(half, SHIELD_SIZE.h / 2, 0.06)), new THREE.Vector3());
        take(p && p.applyMatrix4(c.shield.matrixWorld), () => ({ target: { kind: 'rival', spot, zone: 'shield' }, normal: new THREE.Vector3(0, 0, -1).transformDirection(c.shield!.matrixWorld), surface: 'shield', parent: c.shield! }));
      }
      const head = c.headCenter();
      if (ray.distanceSqToPoint(head) < HEAD_RADIUS ** 2) {
        const p = ray.closestPointToPoint(head, new THREE.Vector3()).addScaledVector(ray.direction, -0.11);
        take(p, () => ({ target: { kind: 'rival', spot, zone: 'head' }, normal: p.clone().sub(head).normalize(), surface: 'rival', parent: c.bone('head') }));
      }
      const chest = c.chestCenter(), hips = c.bone('hips').getWorldPosition(new THREE.Vector3());
      if (ray.distanceSqToSegment(hips, chest.clone().lerp(head, 0.35), onRay, onBody) < BODY_RADIUS ** 2) {
        onRay.addScaledVector(ray.direction, -0.14);
        // With a shield up, only the head counts.
        take(onRay, () => ({ target: { kind: 'rival', spot, zone: c.shield ? 'shield' : 'body' }, normal: ray.direction.clone().negate(), surface: 'rival', parent: c.bone('chest') }));
      }
    });
    for (const [id, b] of this.boats) {
      const inv = b.model.group.matrixWorld.clone().invert(), p = ray.clone().applyMatrix4(inv).intersectBox(b.model.target!, new THREE.Vector3());
      take(p && p.applyMatrix4(b.model.group.matrixWorld), () => ({ target: { kind: 'boat', id }, normal: ray.direction.clone().negate(), surface: 'boat', parent: b.model.group }));
    }
    return hit;
  }
  /** World position of something the demo player wants to shoot. */
  locate(kind: 'rival' | 'boat', id: number, head = false): THREE.Vector3 | null {
    if (kind === 'rival') { const c = this.actors[id]?.character; return c ? (head || c.shield ? c.headCenter() : c.chestCenter()) : null; }
    const b = this.boats.get(id); return b ? b.model.group.localToWorld(b.model.target!.getCenter(new THREE.Vector3())) : null;
  }
  project(p: THREE.Vector3): THREE.Vector3 { return p.clone().project(this.cameras.camera); }

  /** Fires if the rules allow it, and shows where the paint goes. */
  fire(round: Round, quiet = false): boolean {
    let ray: Ray | null = null;
    if (!round.shoot(() => (ray = this.cast(round)).target)) return false;
    const r = ray! as Ray, shooter = this.cameras.blend > 0.5 ? this.player : this.arms, from = shooter.muzzle();
    this.playerPose.recoil = 1;
    this.cameras.recoil(); this.cameras.shake(CONFIG.effects.shakeFire);
    this.effects.puff(from);
    if (!quiet) this.sfx.shoot();
    this.effects.pellet(from, r.point, PAINT.player, () => {
      if (r.surface === 'sky') return;
      const pan = this.pan(r.point);
      if (r.surface === 'water') { this.effects.burst(r.point, UP, 0xdff2f5, 12, 2.4, 0.03); if (!quiet) this.sfx.splash(pan); return; }
      const size = r.surface === 'rival' ? 0.26 : r.surface === 'boat' ? 1.3 : 0.34;
      this.effects.splat(r.point, r.normal, PAINT.player, size, r.parent);
      this.effects.burst(r.point, r.normal, PAINT.player, r.surface === 'boat' ? 24 : 14, r.surface === 'boat' ? 6 : 2.6, r.surface === 'boat' ? 0.09 : 0.018);
      if (!quiet) { if (r.surface === 'shield') this.sfx.clang(pan); else this.sfx.splat(pan, r.surface === 'rival' ? 1 : 0.5); }
    }, 0.16);
    return true;
  }

  handle(round: Round, events: GameEvent[], quiet = false): void {
    const play = (f: () => void) => { if (!quiet) f(); };
    for (const e of events) switch (e.type) {
      case 'rivalSpawn': {
        const character = this.pool.get(`${e.rival}${e.spot}`)!;
        character.root.visible = true;
        this.actors[e.spot] = { character, pose: pose(this.cameras.camera.position.clone()), ready: 0, type: e.rival, lastHit: 'body' };
        break;
      }
      case 'rivalAim': { const spot = W.cover[e.spot]!; play(() => this.sfx.glint(this.pan(new THREE.Vector3(spot.x, 1.4, spot.z)), e.rival === 'sharpshooter')); break; }
      case 'rivalFire': this.rivalFire(e.spot, e.result, play); break;
      case 'rivalHit': {
        const a = this.actors[e.spot]; if (!a) break;
        a.pose.hit = 1; a.lastHit = e.zone;
        const p = a.character.headCenter();
        if (e.source === 'barrel') { this.effects.splat(a.character.chestCenter().add(new THREE.Vector3(0, 0, 0.16)), new THREE.Vector3(0, 0, 1), PAINT.barrel, 0.5, a.character.bone('chest')); this.effects.burst(p, UP, PAINT.barrel, 26, 3.4, 0.028); }
        p.y += 0.3; this.hud.popup(this.project(p), e.points, e.zone === 'head' ? 'HEAD' : e.source === 'barrel' ? 'SPLASH' : '', e.risk);
        this.hud.hitMarker(e.downed, e.zone === 'head');
        play(() => this.sfx.hit(round.scoring.streak, e.zone === 'head'));
        break;
      }
      case 'shieldBlock': this.hud.callout('Blocked. Aim for the head', 'bad'); break;
      case 'comboReset': if (e.from >= 1.5) play(() => this.sfx.comboLost()); this.hud.comboLost(); break;
      case 'playerHit': this.hud.playerHit(e.health); break;
      case 'boatSpawn': {
        const list = this.boatPool.get(e.boat)!, b = list.reduce((x, y) => (x.last < y.last ? x : y));
        b.last = this.time; b.model.group.visible = true; if (b.model.flag) b.model.flag.visible = true; if (b.model.targetObject) b.model.targetObject.visible = true;
        this.boats.set(e.id, b);
        const copy = { gold: ['Gold speedboat', '500 points'], barge: ['Paint barge', 'Shoot the barrel'], ferry: ['Rival ferry', 'Hit the flag to stop the drop'] }[e.boat] as [string, string];
        this.hud.alert(copy[0], copy[1], e.boat); play(() => this.sfx.boat(e.boat));
        break;
      }
      case 'boatHit': this.boatHit(e.id, e.boat, e.points, play); break;
      case 'ferryDrop': this.hud.callout('Sharpshooter dropped on the right', 'bad'); this.hop = 1; break;
      case 'phase': this.hud.callout(e.index === 1 ? 'Sharpshooters incoming' : 'Shields up. Aim high', 'info'); break;
      case 'finalPhase': this.hud.callout('Last 10 seconds', 'info'); play(() => this.sfx.final()); break;
      case 'reloadStart': play(() => this.sfx.reload()); break;
      case 'reloadDone': play(() => this.sfx.reloadDone()); break;
      case 'dryFire': play(() => this.sfx.dry()); this.hud.callout('Empty. Duck to reload', 'bad'); break;
      case 'shot': case 'end': break;
    }
  }

  private rivalFire(spot: number, result: 'player' | 'wall', play: (f: () => void) => void): void {
    const a = this.actors[spot]; if (!a) return;
    const from = a.character.muzzle(), color = PAINT[a.type], cam = this.cameras.camera.position;
    a.pose.recoil = 1; this.effects.puff(from); play(() => this.sfx.rivalShot(this.pan(from)));
    if (result === 'player') {
      const to = this.cameras.blend > 0.5 ? this.player.chestCenter() : cam.clone().add(new THREE.Vector3(0, -0.06, -0.2));
      this.effects.pellet(from, to, color, () => {
        this.hurt = 1; this.playerPose.hit = 1; this.cameras.shake(CONFIG.effects.shakeHit); this.hud.visorSplat(color, this.cameras.blend > 0.5);
        if (this.cameras.blend > 0.5) this.effects.splat(this.player.chestCenter().add(new THREE.Vector3(0, 0.05, 0.15)), new THREE.Vector3(0, 0, 1), color, 0.22, this.player.bone('chest'), 6);
        play(() => this.sfx.hurt());
      }, 0.09);
      return;
    }
    // The wall takes it: paint and chips on the edge nearest to where the player is hiding.
    const x = THREE.MathUtils.clamp((Math.random() - 0.5) * 1.7 + from.x * 0.05, -1.7, 0.95), top = Math.random() < 0.65;
    const to = top ? new THREE.Vector3(x, 1.02, -0.62 - Math.random() * 0.2) : new THREE.Vector3(x, 0.75 + Math.random() * 0.22, -0.885);
    const normal = top ? new THREE.Vector3(0, 1, 0.12).normalize() : new THREE.Vector3(0, 0, -1);
    this.effects.pellet(from, to, color, () => {
      this.effects.chip(to.clone().add(new THREE.Vector3(0.05, 0, 0.02)), normal); this.effects.splat(to, normal, color, 0.26); this.effects.burst(to, normal, color, 18, 2.4);
      this.cameras.shake(CONFIG.effects.shakeHit * 0.35); play(() => this.sfx.wall());
    }, 0.14);
  }

  private boatHit(id: number, type: BoatType, points: number, play: (f: () => void) => void): void {
    const b = this.boats.get(id); if (!b) return;
    const p = this.locate('boat', id)!, screen = this.project(p.clone().setY(p.y + 1.5));
    this.hud.hitMarker(true, false);
    if (points) this.hud.popup(screen, points, type === 'gold' ? 'GOLD' : 'DROP STOPPED', false);
    if (type === 'gold') { this.effects.burst(p, UP, 0xffc53a, 60, 9, 0.12); play(() => this.sfx.gold()); this.hud.callout('Gold boat', 'gold'); }
    if (type === 'barge') {
      if (b.model.targetObject) b.model.targetObject.visible = false;
      this.effects.burst(p, UP, PAINT.barrel, 170, 17, 0.22, 11); this.cameras.shake(0.1); play(() => this.sfx.explosion());
      for (let i = 0; i < 16; i++) this.effects.splat(new THREE.Vector3((Math.random() - 0.5) * 20, 0.001, -7 - Math.random() * 6.5), UP, PAINT.barrel, 0.5 + Math.random() * 1.2);
      this.hud.callout('Paint blast', 'gold');
    }
    if (type === 'ferry') { if (b.model.flag) b.model.flag.visible = false; this.effects.burst(p, UP, 0xd3221f, 50, 7, 0.12, 5); play(() => this.sfx.gold()); }
  }

  private pan(p: THREE.Vector3): number { return THREE.MathUtils.clamp(this.project(p).x, -1, 1); }

  update(dt: number, round: Round | null, frozen = false): void {
    this.time += dt;
    const t = this.time, cam = this.cameras.camera;
    this.dusk = round ? THREE.MathUtils.clamp(this.dusk + (round.timeLeft < CONFIG.round.finalPhase ? dt / 5 : -dt), 0, 1) : this.dusk;
    this.hurt = Math.max(0, this.hurt - dt * 2.2);
    this.sky.set(this.dusk); this.sky.update(t);
    this.dock.update(t, this.dusk);
    this.ocean.update(t, this.sky.direction, this.sky.sunColor);

    const peek = round?.player.peek ?? 0;
    this.cameras.update(dt, peek, this.aim, t);

    // Aim point for the player's marker: whatever is under the crosshair, never too close.
    this.raycaster.setFromCamera(this.aim, cam);
    const far = this.raycaster.ray.at(14, new THREE.Vector3());
    this.aimPoint.lerp(far, 1 - Math.exp(-dt * 28));
    const pp = this.playerPose;
    pp.time = t; pp.rise = peek; pp.ready = Math.max(0, peek * 1.15 - 0.15); pp.aim.copy(this.aimPoint);
    pp.recoil = Math.max(0, pp.recoil - dt * 8); pp.hit = Math.max(0, pp.hit - dt * 3.5);
    pp.reload = round?.player.reloading ? 1 - round.player.reloadLeft / CONFIG.player.reloadTime : 0;

    const third = this.cameras.blend > 0.35;
    this.player.root.visible = third; this.arms.root.visible = !third;
    if (third) this.player.pose(pp);
    else {
      const yaw = cam.rotation.y, bob = Math.sin(t * 1.9) * 0.003, low = 1 - peek;
      const offset = new THREE.Vector3(0.09 + low * 0.03, -1.755 + low * 0.05 + bob, -0.2 + pp.recoil * 0.03).applyAxisAngle(UP, yaw);
      this.arms.root.position.copy(cam.position).add(offset); this.arms.root.rotation.y = yaw;
      this.arms.pose({ ...pp, rise: 1, hit: pp.hit * 0.3, ready: pp.reload > 0 ? 0.1 : 0.4 + 0.6 * pp.ready });
    }

    const eye = this.cameras.blend > 0.5 ? this.player.headCenter() : cam.position;
    this.hop = Math.max(0, this.hop - dt * 1.6);
    this.actors.forEach((a, spot) => {
      const rival = round?.director.rivals[spot];
      if (!a) return;
      if (!rival) { a.character.root.visible = false; this.actors[spot] = null; this.effects.glint(spot, null, 0, 1, t); return; }
      const p = a.pose, aiming = rival.state === 'aiming' || rival.state === 'firing';
      p.time += dt; p.rise = rival.state === 'down' ? Math.max(0.55, p.rise - dt * 0.6) : rival.exposure;
      a.ready += ((aiming ? 1 : rival.state === 'rising' ? 0.45 : 0) - a.ready) * (1 - Math.exp(-dt * 13));
      p.ready = a.ready; p.recoil = Math.max(0, p.recoil - dt * 6); p.hit = Math.max(0, p.hit - dt * 3);
      p.down = rival.state === 'down' ? Math.min(1, rival.time / (CONFIG.rivals.downTime * 0.8)) : 0;
      p.aim.lerp(eye, 1 - Math.exp(-dt * 9));
      a.character.root.position.y = spot === CONFIG.rivals.spots ? Math.sin(this.hop * Math.PI) * 0.7 : 0;
      a.character.pose(p);
      const warn = rival.state === 'aiming' ? 0.18 + 0.82 * rival.aimProgress : 0;
      a.character.setLensGlow(warn * 1.4);
      const at = warn > 0 ? a.character.muzzle().lerp(a.character.headCenter(), 0.25) : null;
      this.effects.glint(spot, at, warn, at ? at.distanceTo(cam.position) : 1, t);
    });

    if (round) {
      for (const [id, b] of this.boats) if (!round.boats.find(id)) { b.model.group.visible = false; this.boats.delete(id); }
      for (const boat of round.boats.active) { const b = this.boats.get(boat.id); if (b) this.sail(b.model, b.wake, boat.x, boat.z, boat.direction, t, boat.type === 'gold' ? 1 : 0.2, boat.hit); }
    }
    for (const s of this.sails) {
      s.x += s.speed * dt; const edge = -s.z * 1.05; if (Math.abs(s.x) > edge) s.x = -Math.sign(s.speed) * edge;
      this.sail(s.model, s.wake, s.x, s.z, Math.sign(s.speed) as 1 | -1, t, 0.35, null);
      s.model.group.rotation.x += 0.1;
    }
    for (const g of this.gulls) {
      const a = t * g.speed + g.phase, p = g.mesh.geometry.attributes.position!, flap = Math.sin(t * 6 + g.phase * 3) * (Math.sin(t * 0.7 + g.phase) > 0 ? 0.32 : 0.05);
      g.mesh.position.set(Math.cos(a) * g.r, g.y + Math.sin(a * 2) * 1.2, -46 + Math.sin(a) * g.r * 0.6); g.mesh.rotation.set(0, -a + Math.PI, 0.25);
      for (const i of [2, 4, 6, 9]) p.setY(i, 0.1 + flap * 0.6); for (const i of [8, 10]) p.setY(i, flap * 1.7); p.needsUpdate = true;
    }
    if (!frozen) this.effects.update(dt);
  }

  private sail(m: BoatModel, wake: BoatActor['wake'], x: number, z: number, dir: 1 | -1, t: number, chop: number, hit: number | null): void {
    const g = m.group; g.position.set(x, WATER + Math.sin(t * 1.3 + z) * 0.12 + (chop > 0.9 ? Math.abs(Math.sin(t * 5.2)) * 0.22 : 0), z);
    g.rotation.set(Math.sin(t * 0.9 + z) * 0.03 + (hit !== null && hit < 1 ? Math.sin(hit * 18) * 0.12 * (1 - hit) : 0), dir > 0 ? 0 : Math.PI, chop > 0.9 ? 0.07 + Math.sin(t * 5.2) * 0.025 : Math.sin(t * 0.8 + z) * 0.014);
    g.updateMatrixWorld(); // shots are tested against this before the next draw
    wake.material.uniforms.time!.value = t;
    if (chop > 0.9 && Math.random() < 0.6) this.effects.burst(new THREE.Vector3(x + dir * 1.4, WATER + 0.3, z + 1.1), UP, 0xfff1df, 2, 2.6, 0.07);
    if (m.flag?.visible) {
      const p = m.flag.geometry.attributes.position!;
      for (let i = 0; i < p.count; i++) p.setZ(i, Math.sin(p.getX(i) * 2.1 + t * 7) * 0.2 * Math.min(1, -p.getX(i) / 1.6));
      p.needsUpdate = true;
    }
  }
}

function boxNormal(b: THREE.Box3, p: THREE.Vector3): THREE.Vector3 {
  const c = b.getCenter(new THREE.Vector3()), h = b.getSize(new THREE.Vector3()).multiplyScalar(0.5), d = p.clone().sub(c).divide(h), a = [Math.abs(d.x), Math.abs(d.y), Math.abs(d.z)], i = a.indexOf(Math.max(...a));
  return new THREE.Vector3(i === 0 ? Math.sign(d.x) : 0, i === 1 ? Math.sign(d.y) : 0, i === 2 ? Math.sign(d.z) : 0);
}
