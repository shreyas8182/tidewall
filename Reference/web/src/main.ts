import '@fontsource/barlow-condensed/500.css';
import '@fontsource/barlow-condensed/700.css';
import './ui/style.css';
import * as THREE from 'three';
import { Sfx } from './audio/sfx';
import type { App, Scene } from './scenes/App';
import { Boot } from './scenes/Boot';
import { Title } from './scenes/Title';
import { Leaderboard } from './storage/leaderboard';
import { Hud } from './ui/Hud';
import { Assets } from './world/Assets';
import { Cameras } from './world/Cameras';
import { RoundView } from './world/RoundView';
import { SkyLight } from './world/SkyLight';
import { Stage } from './world/Stage';

const ui = document.getElementById('ui')!, canvas = document.getElementById('view') as HTMLCanvasElement;

async function start(): Promise<void> {
  const boot = new Boot(ui);
  try {
    const cameras = new Cameras(), stage = new Stage(canvas, cameras.camera), assets = new Assets();
    await assets.load((k) => boot.progress(k * 0.85));
    await boot.say('Suiting up the players');
    const sky = new SkyLight(stage.scene, stage.renderer), hud = new Hud(ui), sfx = new Sfx();
    stage.onShadowSize = (s) => sky.setShadowSize(s);
    sky.setShadowSize(2048);
    const view = new RoundView(stage.scene, cameras, sky, assets, hud, sfx, 1024);
    boot.progress(1);

    let scene: Scene | null = null;
    const app: App = {
      ui, hud, view, cameras, stage, sfx, board: new Leaderboard(), aim: new THREE.Vector2(), lastInitials: '',
      go(next) { scene?.exit(); scene = next; next.enter(); },
    };
    const resize = () => { cameras.resize(innerWidth / Math.max(1, innerHeight)); stage.resize(); };
    addEventListener('resize', resize); resize();
    addEventListener('contextmenu', (e) => e.preventDefault());
    for (const down of [true, false]) addEventListener(down ? 'keydown' : 'keyup', (e) => { if (scene?.key?.(e, down)) e.preventDefault(); });
    addEventListener('blur', () => scene?.blur?.());
    document.addEventListener('visibilitychange', () => { if (document.hidden) scene?.blur?.(); });
    addEventListener('pointerdown', () => sfx.unlock(), { once: true });

    app.go(new Title(app));
    if (import.meta.env.DEV) Object.assign(window, { tidewall: { app, get scene() { return scene; } } });

    let last = performance.now(), time = 0;
    stage.renderer.setAnimationLoop((now: number) => {
      const real = (now - last) / 1000, dt = Math.min(0.05, Math.max(0, real)); last = now; time += dt;
      scene!.update(dt);
      stage.render(time, view.dusk, view.hurt, 0);
      stage.sample(real);
    });
    boot.done();
  } catch (error) {
    console.error(error);
    boot.fail(error instanceof Error && /webgl/i.test(error.message) ? 'This browser has 3D graphics turned off. Try Chrome or turn on hardware acceleration.' : 'The game could not load. Check the connection and try again.');
  }
}
void start();
