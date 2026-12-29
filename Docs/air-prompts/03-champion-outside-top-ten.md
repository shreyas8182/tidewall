# Task 3: let a daily champion save outside the top ten

The daily champion from task 2 is only recorded when a score also reaches the all-time top ten. On day two of an event the top ten is full of day one's scores, so someone can have the best score of the day and never be asked for initials.

## Read first
- `Assets/Tidewall/Scripts/Leaderboard.cs`: `Qualifies` and `Add`
- `Assets/Tidewall/Scripts/GameLoop.cs`: where a finished round decides whether to ask for initials
- `Assets/Tidewall/Scripts/Hud.cs`: `Results`
- `Assets/Tidewall/Rules/DailyBest.cs` and `Assets/Tidewall/Tests/EditMode/DailyBestTests.cs`

## Build
1. Ask for initials when a score reaches the top ten or beats today's champion.
2. Saving a score that only beats today's champion records the champion and leaves the top ten unchanged.
3. On the results screen, the prompt says "You are today's champion. Enter your initials" when the score beats today's best. Otherwise it keeps "You made the board. Enter your initials". After saving, the heading says "Today's champion" if the score did not place in the top ten.
4. Put the "does this beat today's best" check in `DailyBest.cs` and test it: a first score of the day, a higher score, a tie, zero, and a new day.

## Limits
- Change only the files named above. Do not change game balance, graphics or the scene.
- Do not commit. I will review the changes first.

## Done when
- The project compiles with no new warnings and every test passes.
- You finish with a short summary: files changed, and any choice you made.
