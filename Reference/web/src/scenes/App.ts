import type * as THREE from 'three';
import type { Sfx } from '../audio/sfx';
import type { Leaderboard } from '../storage/leaderboard';
import type { Hud } from '../ui/Hud';
import type { Cameras } from '../world/Cameras';
import type { RoundView } from '../world/RoundView';
import type { Stage } from '../world/Stage';

export interface Scene {
  enter(): void;
  exit(): void;
  update(dt: number): void;
  /** Return true if the key was used. */
  key?(event: KeyboardEvent, down: boolean): boolean;
  blur?(): void;
}
/** Shared services handed to every scene. */
export interface App {
  ui: HTMLElement;
  hud: Hud;
  view: RoundView;
  cameras: Cameras;
  stage: Stage;
  sfx: Sfx;
  board: Leaderboard;
  aim: THREE.Vector2;
  /** Initials from the last entry, offered again on the next. */
  lastInitials: string;
  go(scene: Scene): void;
}
