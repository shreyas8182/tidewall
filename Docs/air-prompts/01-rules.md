# Task 1: port the game rules to C#

Tidewall is a 90-second peek-and-shoot paintball booth game. A finished web version is in `Reference/web`. We are rebuilding it in Unity. This task covers only the rules: no scene, no graphics, no input.

## Read first
- `Reference/web/src/config.ts`: every tunable number
- `Reference/web/src/game/`: the rules simulation
- `Reference/web/tests/round.test.ts` and `bot.test.ts`: the behaviour to keep

Never edit anything under `Reference/`.

## Build
1. `Assets/Tidewall/Rules/`, with an assembly definition `Tidewall.Rules` that has `noEngineReferences: true`. Plain C# only, so no `UnityEngine`.
2. Port config, types, seeded random, Scoring, Player, Rival, SpawnDirector, Boats, Round and Bot. One class per file, namespace `Tidewall.Rules`.
3. Keep the fixed step of 1/120 s and the event list the renderer reads. Use clear C# types for the events.
4. Port the seeded generator with `uint` arithmetic so a seed gives the same sequence as the web version.
5. `Assets/Tidewall/Tests/EditMode/`, with an assembly definition `Tidewall.Rules.Tests` for Unity's Test Framework (NUnit). Port every test in the two files above.

## Must stay true
- No rival shot lands within 0.35 s of the player starting to peek.
- Never more than 2 rivals aiming at once.
- Reload works only while ducked.
- A Shield rival can be hurt only by head hits.
- The combo rises by 0.25 per hit, up to x3.

## Done when
- The project compiles with no errors or new warnings.
- Every ported test passes. Do not weaken or skip a test to make it pass.
- You finish with a short summary: files added, and anything that differs from the web version and why.

Do not commit. I will review the changes first.
