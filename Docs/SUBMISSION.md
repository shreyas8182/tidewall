# Devpost submission draft

Category 3: Event Mini Game. Deadline: 12 January 2027, 11:00 am Pacific. Aim for 11 January.

## Name and tagline

**Tidewall**: a 90-second paintball cover shooter for the event booth.

## Text description

**The problem.** A booth game has to be learned in seconds, finish before the queue gets bored, look good to people walking past, and give players a reason to come back.

**What it does.** Tidewall is a third-person cover shooter on a storm-lit pier. Hold Space to peek, click to shoot, let go to duck. Rivals shoot back with paint that splats your goggles, and every hit costs health and 2 seconds.

- **A story in 90 seconds.** You roll to new cover at 30 and 60 seconds. With 25 seconds left, the Iron Tide gunboat arrives.
- **A voice in your ear.** Overwatch calls out threats, gives tips and sets short bonus orders, all in subtitles, so it works in a loud hall.
- **A boss fight in two steps.** From a turret, beat the captain. Then shoot the TNT on deck and blow the ship apart.
- **A reason to come back.** There is an all-time top ten and a champion for each day.
- **Something to compare.** Results show rank, reaction time, accuracy, headshots and best combo.
- **It attracts a crowd.** The title screen plays the game by itself.

**How JetBrains tools were used.** The C# project was opened in JetBrains Rider. Seven features were built in Rider, with Claude Code running in Rider's session window: the daily champion, asking for initials when a champion misses the top ten, the booth's daily report, a tip after every round, skill records of the day, a link that challenges a friend to beat your score, and a play style after every round. That covers six rule classes, 83 tests, saving and the screens. Rider's solution-wide analysis was checked before the first task. The rest of the game was written with Claude Code outside Rider. The task files, commits and `.idea` folder are in the repository, and `Docs/BUILD_LOG.md` says which tool did what.

**Built with.** JetBrains Rider, Unity 6, C#, Claude Code, WebGL.

## Methodology write-up

Tidewall starts from the booth, not the genre. A round is at most 90 seconds, so with 30 seconds to swap players one computer can serve about 30 people an hour.

The rules are plain C# with no Unity code. That made it possible to test them (137 tests) and to run thousands of simulated rounds. The simulations showed that first-time players almost never met the boss, so I made it kinder to beginners: new cover gives back health, and rivals aim slower at a hurt player. They then met it in 35% of simulated rounds, up from 1%. (Measured before the turret and backup were added.)

Each change was tested, played and logged, including what was not checked.

## Video

The script, shot list and checks are in [`VIDEO_SCRIPT.md`](VIDEO_SCRIPT.md).

## Still to do

- [ ] Build more of the game in Rider. "How thoroughly and skilfully" JetBrains tools are used is one of five equal scores, and most of the game was still written outside it
- [ ] Check which Rider licence to use. The hackathon's free codes ran out by 29 December 2026
- [x] Public GitHub repository, with the MIT licence: https://github.com/shreyas8182/tidewall
- [x] Web game online: https://shreyas8182.github.io/tidewall/ (keep it up until at least 3 February 2027)
- [ ] Record the video and upload it to YouTube as public
- [ ] Have a few real people play it
- [ ] Listen to every sound
- [ ] Add the video link to `README.md`, and both links to Devpost
- [ ] Read the eligibility rules, then submit
