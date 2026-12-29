# Build log

Which tool did what. Fill in the JetBrains rows honestly as the work happens.

| Date | Tool | What it did | What I decided or changed |
| --- | --- | --- | --- |
| 2026-12-28 | Claude Code (outside JetBrains) | Built the first web version in `Reference/web`, installed Unity, created this project, drafted the Air prompts | Chose to rebuild in Unity |
| 2026-12-29 | Claude Code | Ported the rules and their tests to C#. Wrote the Unity scene builder, shaders, characters, effects, sound, HUD and game loop, reusing models exported from the web version. | |

## 29 December 2026: first full rounds

- Claude Code: redrew the paint splats, fixed menu scaling and the see-through results card, cleared goggle paint when a round ends, and added `Tidewall > Play Game` plus `Tools/build-web.sh`.
- Checked in the web build with a scripted player: a round to "Splatted out" and a round to full time. Rule tests 24 of 24.
- The game also runs in the Unity editor's Play mode.
- Not checked yet: saving initials, sound, touch, the title screen in a tall window after the scaling change.

## 29 December 2026: a more realistic look and more to do

The first Unity version is kept as the git tag `original-v1`. A gameplay video I supplied, of a third-person cover shooter, was the reference for this pass. Nothing was copied from it.

- Claude Code: over-the-shoulder camera, storm sky, smoke, wet planks, sandbags and barricades, camouflage, colour grading, tracers and shell cases.
- Claude Code: paint grenades (G), one goggle wipe that restores health (Q), rivals with health bars, and runs to new cover at 30 and 60 seconds.
- Fixed after playing it: black tracers, a foreground that was too dark, hits landing back to back (rivals now hold fire for 1.1 s after one lands), and an initials box that ignored typing.
- Checked: rule tests 29 of 29, scripted rounds in the web build, 60 fps at 1920x1080 on the development Mac.
- Not checked yet: sound by ear, touch, the title screen in a tall window.

## 29 December 2026: time penalty, steady aim, second graphics pass

- My ideas: a hit should also cost 2 seconds, and the aim must not move when you peek.
- Claude Code: added the penalty, and made the camera hold the point under the crosshair while standing up and ducking. Before, it slid up to 1.3 m off a rival. Now it does not slide when standing up (`WorldBuilder.AimCheck` measures it).
- Claude Code: contact shadows, softer camouflage with cloth folds, weathered wood and boats, hills with ridges and haze, torn clouds, a smaller sun, drifting ash.
- Fixed after playing it: the view creeping downwards over several peeks, a squashed timer, a collapsed initials box.
- Checked: rule tests 30 of 30, a scripted round in the web build. 60 fps at 1920x1080 on the development Mac, measured on the paused screen with the scene still drawing.
