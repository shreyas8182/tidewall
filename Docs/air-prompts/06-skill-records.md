# Task 6: skill records of the day

Only one person at a time can be today's champion, so most players at a booth have nothing left to win. Give them three more things to beat each day: fastest reaction, best accuracy and longest combo.

## Read first
- `Assets/Tidewall/Rules/DailyBest.cs`, `DayReport.cs` and their tests: how a dated, testable rule is written here
- `Assets/Tidewall/Rules/Scoring.cs`: `Accuracy`, `Shots`, `BestReaction`, `Reactions`, `BestStreak`, and the comments on what counts
- `Assets/Tidewall/Scripts/Leaderboard.cs`: how today's numbers are saved and loaded
- `Assets/Tidewall/Scripts/GameLoop.cs`: where `AddRound` is called, and `ShowResults`
- `Assets/Tidewall/Scripts/Hud.cs`: `Board`, `Title`, `Results`

## Build
1. `Assets/Tidewall/Rules/DayRecords.cs`: plain C#, no `UnityEngine`. It holds one day's three records and says which of them a finished round broke. It takes today's date as an argument, never from the clock. A new day starts empty.
2. Be fair. Accuracy counts only after at least 12 shots. Reaction counts only if at least one was timed, and lower is better. A combo needs at least 2 hits in a row. Equalling a record does not break it. The first valid result of the day does set the record.
3. Save the records on this device after every finished round, next to the scores. Title demo rounds and rounds that are quit or restarted do not count. Scores and totals already saved must still load.
4. Title screen: the board box takes turns, about 8 seconds each, between "Top ten" and "Today's records". Today's champion stays visible all the time. A record nobody has set yet shows a dash. The box must not change size when it swaps, and must swap while nobody touches anything.
5. Results screen: mark each stat row that broke a record with a small gold "Record today". Saving initials draws this screen again, so the marks must stay. The board there always shows the top ten.
6. `Assets/Tidewall/Tests/EditMode/DayRecordsTests.cs`: each record set, beaten, equalled and not beaten, too few shots, no timed reaction, several broken in one round, a new day, and restoring saved values.

## Limits
- Change only `Leaderboard.cs`, `GameLoop.cs`, `Hud.cs` and `Assets/Tidewall/UI/Tidewall.uss`, and add only the two new files.
- Records hold numbers only: no initials, names or personal details. Send nothing over the network.
- Do not change game balance, graphics or the scene.
- Do not commit. I will review the changes first.

## Done when
- The project compiles with no new warnings and every test passes. Unity may be in Play: stop it before the tests and start it again afterwards.
- You have checked each number against how the game really counts it, for example that turret shots leave accuracy and combo alone.
- You finish with a short summary: files changed, and any choice you made.
