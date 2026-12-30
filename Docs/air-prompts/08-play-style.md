# Task 8: your play style

At an esports event, people want to know what kind of player they are. After a round, turn the numbers the game already has into three skills and one play style, the way teams talk about roles.

## Read first
- `Assets/Tidewall/Rules/Coach.cs` and its tests: `RoundSummary`, and how a small, testable rule is written here
- `Assets/Tidewall/Rules/Rank.cs`: how a round is graded now. The new skills must not contradict it
- `Assets/Tidewall/Rules/Scoring.cs`: what counts as a shot, a hit and a timed reaction
- `Assets/Tidewall/Scripts/Hud.cs`: `Summarize`, `Board`, `Results`
- `Assets/Tidewall/UI/Tidewall.uss`: `.results`, `.board`, `.stat`

## Build
1. `Assets/Tidewall/Rules/PlayStyle.cs`: plain C#, no `UnityEngine`. From a `RoundSummary` it gives three skills, each a whole number from 0 to 100, a style name and one short line about it.
   - **Aim**: accuracy, with a smaller part for the share of hits that were headshots
   - **Speed**: average reaction time, where faster is better
   - **Nerve**: surviving, and few hits taken
2. Be fair about missing numbers. With fewer than 8 shots Aim is unknown. With no timed reaction Speed is unknown. An unknown skill is never shown as 0. Nerve must not reward hiding: with fewer than 8 shots it is unknown too.
3. The style:
   - Aim highest: "Sniper"
   - Speed highest: "Entry"
   - Nerve highest: "Anchor"
   - All three known, at least 50, and within 10 points of each other: "All-rounder"
   - Any skill unknown: "Still warming up"
   - A tie goes in the order Aim, Speed, Nerve, so the same round always gives the same style.
4. The line is friendly and says what the style means, such as "First to shoot, first to score." Under 45 characters. Never blame the player.
5. Results screen: in the right-hand box, in the empty space under the top ten, show "Your play style", the name, the line, and the three skills as labelled bars with their numbers. An unknown skill shows a dash and an empty bar. Saving initials draws this screen again, so it must stay the same.
6. `Assets/Tidewall/Tests/EditMode/PlayStyleTests.cs`: each style, the tie order, each unknown case, the 8-shot limit on both sides, 0 and 100 never passed, a perfect round, a very poor round, better play never lowering a skill, and every line short enough.

## Limits
- Change only `Hud.cs` and `Assets/Tidewall/UI/Tidewall.uss`, and add only the two new files (Unity adds a `.meta` for each).
- Use the numbers in `RoundSummary` as they are. Do not change it, `Coach.cs`, `Rank.cs` or `Scoring.cs`.
- Do not change the score, the rank, saving, game balance, graphics or the scene.
- Do not use the names of real teams, players or games.
- Do not make a web build and do not commit. I will do both after the review.

## Done when
- The project compiles with no new warnings and every test passes. Unity may be in Play: stop it before the tests and start it again afterwards.
- At 1280 x 720 the results screen still fits with a challenge line, the initials box, all the buttons and a full top ten showing. The left side must not move.
- You have worked out the three skills for a weak, an average and a strong round, and they look sensible.
- You finish with a short summary: files changed, the three worked examples, and any choice you made.
