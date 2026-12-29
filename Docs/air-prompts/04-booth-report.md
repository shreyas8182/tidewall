# Task 4: a booth report for the event staff

Tidewall runs at an event booth. After a day, the staff want to know how many people played and how they did. A round that is left paused also blocks the queue forever. Fix both.

## Read first
- `Assets/Tidewall/Rules/DailyBest.cs` and `Assets/Tidewall/Tests/EditMode/DailyBestTests.cs`: how a dated, testable rule is written here
- `Assets/Tidewall/Scripts/Leaderboard.cs`: how scores are saved
- `Assets/Tidewall/Scripts/GameLoop.cs`: `Pause`, `Update`, `Keys`, and where a round ends
- `Assets/Tidewall/Scripts/Hud.cs`: how screens such as `Pause` and `Results` are built
- `Assets/Tidewall/Rules/Round.cs`, `Boss.cs` and `Scoring.cs`: what is known when a round ends

## Build
1. `Assets/Tidewall/Rules/DayReport.cs`: plain C#, no `UnityEngine`. It holds one day's totals: rounds finished, average score, best score, average accuracy, rounds that met the boss, and boss wins split by captain and TNT. It takes today's date as an argument, never from the clock. A new day starts empty. Averages with no rounds are 0.
2. Save it on this device after every finished round, next to the scores. Title demo rounds and rounds that are quit or restarted do not count. Scores already saved must still load.
3. F9 on the title screen opens a "Today at the booth" screen with those totals. F9, Esc or a Close button returns to the title. It must not be mentioned on the title screen. Match the existing style.
4. If a paused round gets no key press or mouse movement for 60 seconds, return to the title screen. Pausing freezes the game's sound, so make sure it is unfrozen.
5. `Assets/Tidewall/Tests/EditMode/DayReportTests.cs`: averages, zero shots, no rounds, captain and TNT wins counted apart, a round that never met the boss, a new day, and saving then loading.

## Limits
- Change only the files named above and `Assets/Tidewall/UI/Tidewall.uss`, and add only the two new ones.
- Collect no names or personal details. Send nothing over the network.
- Do not change game balance, graphics or the scene.
- Do not commit. I will review the changes first.

## Done when
- The project compiles with no new warnings and every test passes.
- You finish with a short summary: files changed, and any choice you made.
