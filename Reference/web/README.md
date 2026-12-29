# Tidewall

A 90-second peek-and-shoot paintball game for an event booth. Hold to peek over your wall, splat the rivals across the pier, and duck before they splat you. Boats crossing behind them change the fight. The best scores go on the booth's top ten.

Runs in a desktop browser. No account, no server, no network once loaded.

## Run it

Needs Node 22 or later.

```bash
npm install
npm run dev
```

| Command | What it does |
| --- | --- |
| `npm test` | Unit tests for the rules, leaderboard and demo player |
| `npm run build` | Type-checks, then writes the static site to `dist/` |
| `npm run preview` | Serves the built site |
| `npm run assets` | Downloads the CC0 assets again (they are already in the repo) |

## Controls

| Input | Action |
| --- | --- |
| Hold Space or right mouse | Peek. Let go to duck |
| Mouse, left click | Aim, shoot (only when fully up) |
| R, or duck with no ammo | Reload in cover |
| V or the VIEW button | First or third person |
| M or the SOUND button | Mute |
| Esc | Pause |
| F9 on the title screen | Staff: clear the leaderboard |

On a touch screen, hold PEEK and tap to shoot.

## Scoring

- Body 100, head 200. Each hit in a row adds 0.25 to the multiplier, up to x3. A miss or taking a hit resets it.
- +50 for hitting a rival while they aim at you.
- Gold speedboat 500. Paint barrel splats every exposed rival. Ferry flag 200, and it stops the Sharpshooter drop.
- Survive the 90 seconds for +100 per health left.

The multiplier applies to rival hits. Boats and bonuses are flat.

## Running a booth

- The title screen plays itself. Press Space or Play to start.
- An abandoned results screen returns to the title after 60 seconds, and losing window focus pauses the round.
- Scores are kept in this browser on this computer. If storage is blocked, the board still works until the page closes.
- Graphics quality steps down by itself if the computer can't hold 60 fps.

## How it is built

TypeScript in strict mode, Three.js 0.188.0 and Vite. Every tunable number is in [`src/config.ts`](src/config.ts).

- `src/game/`: the rules, with no drawing and no browser code. `Round` takes input and time, and emits events.
- `src/world/`: the 3D scene. `RoundView` draws a `Round` and turns its events into paint, motion and sound.
- `src/scenes/`: Boot, Title, Game, Results.
- `src/ui/`, `src/audio/`, `src/storage/`: HUD, synthesised sound, leaderboard.

Characters are sculpted in code as blended shapes, meshed once at load, and posed each frame with inverse kinematics, so feet stay planted and hands stay on the marker. Both camera views share one raycast, so aim and hit areas are identical.

`Ocean.ts` and `SkyLight.ts` patch the stock Three.js shaders. They stop with a clear error if a Three.js upgrade changes the lines they rely on.

## Deploy

`.github/workflows/deploy.yml` tests, builds and publishes to GitHub Pages on every push to `main`. In the repo settings, set Pages, Source to GitHub Actions once.

## Credits and license

Code is [MIT](LICENSE). Assets are CC0 and listed in [CREDITS.md](CREDITS.md).
