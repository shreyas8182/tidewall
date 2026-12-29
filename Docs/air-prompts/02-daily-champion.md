# Task 2: daily champion for the event booth

Tidewall is a 90-second paintball booth game made in Unity (C#). At an event, people come back when they can win the day. Add a daily top score next to the all-time top ten.

## Read first
- `Assets/Tidewall/Scripts/Leaderboard.cs`: the saved top ten
- `Assets/Tidewall/Scripts/Hud.cs`: `Board`, `Title` and `Results` draw it
- `Assets/Tidewall/Scripts/GameLoop.cs`: where a score is saved
- `Assets/Tidewall/Tests/EditMode/RoundTests.cs`: how tests are written here

## Build
1. `Assets/Tidewall/Rules/DailyBest.cs`: plain C#, no `UnityEngine`. It holds a date, initials and a score. It takes today's date as an argument, never from the clock, so it can be tested. A new day starts empty. A tie keeps the first player.
2. Save it with the top ten in `Leaderboard.cs`. Scores already saved must still load.
3. Show one line above the top ten on the title and results screens: "Today's champion", the initials and the score. With no score yet today, show "No champion yet today". Match the existing style in `Assets/Tidewall/UI/Tidewall.uss`.
4. `Assets/Tidewall/Tests/EditMode/DailyBestTests.cs`: a higher score wins, a lower score does not, a tie keeps the first player, a new day starts empty.

## Limits
- Change only the files named above, and add only the two new ones.
- Do not change game balance, graphics or the scene.
- Do not commit. I will review the changes first.

## Done when
- The project compiles with no new warnings and every test passes.
- You finish with a short summary: files changed, and any choice you made.
