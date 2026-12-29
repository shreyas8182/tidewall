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
