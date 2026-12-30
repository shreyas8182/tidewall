# Task 5: one tip after every round

At a booth, people play again when they know what to do better. The results screen shows numbers but gives no advice. Add one short, friendly tip chosen from how the round really went.

## Read first
- `Assets/Tidewall/Rules/Rank.cs`: how a plain rule reads a finished round
- `Assets/Tidewall/Rules/Round.cs`, `Scoring.cs`, `Boss.cs`, `Orders.cs`, `Player.cs` and `Config.cs`: what is known when a round ends
- `Assets/Tidewall/Tests/EditMode/DayReportTests.cs` and `RoundTests.cs`: how tests are written here
- `Assets/Tidewall/Scripts/Hud.cs`: `Results`

## Build
1. `Assets/Tidewall/Rules/Coach.cs`: plain C#, no `UnityEngine`. Give it a finished round and it returns one tip. Keep the choosing separate from `Round`, for example a small struct of the numbers it needs, so each case is easy to test.
2. Pick the tip that would have helped most. Cover at least: splatted out, many hits taken, low accuracy, few headshots, slow reactions, captain not beaten, captain beaten but the TNT left, grenades or wipes never used, and a great round with nothing to fix.
3. The order matters: a player who was splatted out needs to hear about ducking before headshots. Ignore numbers that mean nothing yet, such as accuracy after two shots or a boss the player never met.
4. Tips are at most 12 words, simple English, kind, and name the key when there is one (Space, G, Q). Check each one against how the game really works. No tip may blame the player.
5. Show it on the results screen under the rank, with the small label "Next time". Match the existing style. Saving initials redraws this screen, so the tip must stay the same.
6. `Assets/Tidewall/Tests/EditMode/CoachTests.cs`: one test per case, the order when several apply, too few shots, a boss never met, and the 12-word limit for every tip.

## Limits
- Change only `Assets/Tidewall/Scripts/Hud.cs` and `Assets/Tidewall/UI/Tidewall.uss`, and add only the two new files.
- Collect no names or personal details. Send nothing over the network.
- Do not change game balance, graphics or the scene.
- Do not commit. I will review the changes first.

## Done when
- The project compiles with no new warnings and every test passes.
- You finish with a short summary: files changed, the order you chose, and why.
