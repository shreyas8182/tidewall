# How Tidewall was built with JetBrains Rider and AI

Most of Tidewall was written by Claude Code from my ideas and feedback. Seven features were built inside JetBrains Rider, with Claude Code running in Rider's session window. This page keeps the two apart. The full record is in [`Docs/BUILD_LOG.md`](Docs/BUILD_LOG.md).

## The way of working

1. **Write a small task file.** It names the files to read, the files that may change, the limits, and what "done" means.
2. **Run it in Rider.** Rider has the C# project open, and the agent works from the task file.
3. **Review the change.** The task tells the agent not to commit.
4. **Test and play it.** Run every rule test, then try the feature in a web build.
5. **Log it.** Write down which tool did what, and what was not checked.

## Built in Rider: today's champion

At an event, a top ten fills up early and later players have nothing to chase. A daily champion gives each day its own race.

- **Task:** [`02-daily-champion.md`](Docs/air-prompts/02-daily-champion.md)
- **Result:** `DailyBest.cs`, 5 tests, saving, and a line on the title and results screens
- **Before starting:** Rider's solution-wide analysis showed no problems

## Built in Rider: a champion outside the top ten

Reviewing the first task turned up a gap. If your score was the best of the day but missed a full top ten, the game never asked for your initials.

- **Task:** [`03-champion-outside-top-ten.md`](Docs/air-prompts/03-champion-outside-top-ten.md)
- **Result:** `DailyBest.Beats`, 5 more tests, and a fixed results screen

## Built in Rider: today at the booth

Whoever runs the booth wants to know how the day is going, and an abandoned round should not block the next player.

- **Task:** [`04-booth-report.md`](Docs/air-prompts/04-booth-report.md)
- **Result:** `DayReport.cs`, 7 tests, a totals screen on F9, and a paused round that returns to the title by itself

## Built in Rider: a tip after every round

The results screen showed numbers but gave no advice. One short tip gives the next try a goal.

- **Task:** [`05-coach-tip.md`](Docs/air-prompts/05-coach-tip.md)
- **Result:** `Coach.cs`, 13 tests, and one "Next time" tip on the results screen
- **Review:** three tips did not match how the game works, such as telling a player who had thrown a grenade to try one. Fixed outside Rider, with 2 more tests

## Built in Rider: skill records of the day

Only one person can be today's champion. Three daily records give everyone else something to beat.

- **Task:** [`06-skill-records.md`](Docs/air-prompts/06-skill-records.md)
- **Result:** `DayRecords.cs`, 19 tests, saving, a title board that takes turns, and "Record today" marks on the results screen
- **Review:** a lucky shot could set a reaction record nobody could beat. Fixed outside Rider, with 1 more test

## Built in Rider: beat my score

The game went online, but every browser keeps its own scores, so friends could not compete. A link now carries a score for the next player to beat.

- **Task:** [`07-beat-my-score.md`](Docs/air-prompts/07-beat-my-score.md)
- **Result:** `Challenge.cs`, 15 tests, a "Challenge a friend" button that copies the link, and the score to beat on the title, in the round and on the results
- **Review:** an address with its parts in an odd order was misread, and the "Link copied" note would have pushed the results off a small screen. Fixed outside Rider, with 1 more test

## Built in Rider: your play style

At an esports event, people want to know what kind of player they are. The results screen now names a play style from three skills: Aim, Speed and Nerve.

- **Task:** [`08-play-style.md`](Docs/air-prompts/08-play-style.md)
- **Result:** `PlayStyle.cs`, 18 tests, and the style with three bars under the top ten
- **Review:** full marks for Speed needed a reaction time of zero, so almost nobody could be an "Entry". Fixed outside Rider, with 1 more test

## What helped

- **Rules without Unity code.** The rules are plain C#, so tests run in seconds and the agent can check its own work.
- **A short list of files it may touch.** Both changes stayed small enough to read in full.
- **Playing it.** Tests passed while a move between cover still felt like being shot. Only playing showed that.
- **Simulated players.** They showed first-timers almost never met the boss, 1% of rounds. After tuning it was 35%. Real players may differ.
