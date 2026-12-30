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

## 29 December 2026: a more realistic look and more to do

The first Unity version is kept as the git tag `original-v1`. A gameplay video I supplied, of a third-person cover shooter, was the reference for this pass. Nothing was copied from it.

- Claude Code: over-the-shoulder camera, storm sky, smoke, wet planks, sandbags and barricades, camouflage, colour grading, tracers and shell cases.
- Claude Code: paint grenades (G), one goggle wipe that restores health (Q), rivals with health bars, and runs to new cover at 30 and 60 seconds.
- Fixed after playing it: black tracers, a foreground that was too dark, hits landing back to back (rivals now hold fire for 1.1 s after one lands), and an initials box that ignored typing.
- Checked: rule tests 29 of 29, scripted rounds in the web build, 60 fps at 1920x1080 on the development Mac.
- Not checked yet: sound by ear, touch, the title screen in a tall window.

## 29 December 2026: time penalty, steady aim, second graphics pass

- My ideas: a hit should also cost 2 seconds, and the aim must not move when you peek.
- Claude Code: added the penalty, and made the camera hold the point under the crosshair while standing up and ducking. Before, it slid up to 1.3 m off a rival. Now it does not slide when standing up (`WorldBuilder.AimCheck` measures it).
- Claude Code: contact shadows, softer camouflage with cloth folds, weathered wood and boats, hills with ridges and haze, torn clouds, a smaller sun, drifting ash.
- Fixed after playing it: the view creeping downwards over several peeks, a squashed timer, a collapsed initials box.
- Checked: rule tests 30 of 30, a scripted round in the web build. 60 fps at 1920x1080 on the development Mac, measured on the paused screen with the scene still drawing.

## 29 December 2026: realistic soldiers, a final boss, stats

- My ideas: better soldiers, a final boss, player stats.
- Soldiers: two models from Microsoft Rocketbox (MIT licence, kept in `Art/Soldiers` and shipped with the web game as `THIRD-PARTY.txt`). Claude Code painted out flags, unit patches, ranks and names (`Tools/prepare-soldiers.py`), refitted them to the game's skeleton and added team armbands and goggles (`Editor/Soldiers.cs`).
- Final boss: the Iron Tide, an armoured gunboat built in code. It arrives with 20 seconds left, spins its gun up before each burst, and sinks for 1,500 points. The other rivals pull back to one escort.
- Results: a rank from S to D, reaction time, rivals out, best combo, and how fast the boss sank.
- Claude Code: `Pace.cs` lowers the 3D resolution while a computer cannot keep up.
- Checked: rule tests 35 of 35; scripted rounds in the web build, one lost and one with the boss sunk; no console errors.
- Frame rate at 1920x1080 on a double-density screen, with another game using the Mac: 9.6 fps before `Pace.cs`, about 15 after, and 15 to 17 for `original-v1`. 60 fps has not been confirmed for this version.
- Not checked yet: sound by ear, touch, the title screen in a tall window, the frame rate on an idle Mac.

## 29 December 2026: boss balance, water, sandbags, movement

- I asked for a tuned boss and more realism. Claude Code did the work in this entry.
- Boss: measured with simulated players at four skill levels (700 rounds each), not with real people yet. It now arrives with 25 seconds left and has 24 health instead of 20. Average players meet it in 96% of rounds, up from 79%. Good players need about 14 seconds to sink it, up from 8.
- Easier for beginners: new cover gives back 2 health, and rivals aim slower at a player with 2 health or less. Simulated first-time players still reach the boss in only 35% of rounds, up from 1%, and never sink it.
- Runs now follow the clock on screen, so the boss always comes after the last one.
- Look: rolling water with broken crests, sagging sandbags with a finer weave, mirrored goggles with a dark frame. Rivals sway, look about, twist and fall to the side they were hit, and feet bend when running.
- Checked: rule tests 38 of 38, the steady aim check, one scripted round in the web build with no console errors.
- Not checked yet: balance with real players, sound by ear, touch, frame rate on an idle Mac.

## 29 December 2026: daily champion, built in JetBrains Rider

- I ran this task in JetBrains Rider, with Claude Code running in Rider's own session window. The prompt is `Docs/air-prompts/02-daily-champion.md`; Claude Code outside Rider drafted it.
- Built in Rider: `DailyBest.cs` and its 5 tests, saving it with the top ten, and the "Today's champion" line on the title and results screens. No changes were needed after review.
- Rider's solution-wide analysis was opened before this task and showed no problems.
- Reviewed and checked outside Rider: tests 43 of 43, and a web build where old scores loaded, the empty line showed, and a saved score became the champion.
- Found in review: a day's best score that misses a full top ten is never asked for initials. Next task: `Docs/air-prompts/03-champion-outside-top-ten.md`.

## 29 December 2026: champion outside the top ten, built in JetBrains Rider

- Second task run in Rider's Claude Code session, from `Docs/air-prompts/03-champion-outside-top-ten.md`.
- Built in Rider: `DailyBest.Beats` with 5 tests, asking for initials when a score beats today's best but misses the top ten, and the matching text on the results screen.
- Reviewed outside Rider. No changes were needed.

## 29 December 2026: combat roll, TNT, the ship blows apart

- I reported that changing cover felt like being hit, and asked for an army roll, TNT on the boss ship and a realistic explosion. Claude Code did the work in this entry, outside Rider.
- Moving: the soldier tucks and rolls below the wall. Hits were already blocked during a move, but paint blasts, a screen flash and camera shake made it look like damage. Those are gone, and shots now hit the wall or pass overhead. A hit's 2 second penalty no longer starts a move at once.
- TNT: a crate on the Iron Tide's deck. Five hits or two grenades light a one second fuse. It pays 1,000 points; sinking the captain still pays 1,500.
- Explosion: fireball, second blast, 21 torn hull pieces that splash and sink, smoke, and a burning bow and stern that flood and go down.
- Fixed while playing: grenades aimed at the TNT could go to the captain instead, the smoke was a solid black ball, and the white flash hid the blast.
- Checked: rule tests 53 of 53, a roll in the Unity editor with no health lost, two thrown grenades sinking the ship in the editor, and the title demo shooting the TNT and blowing up the ship in the web build. No console errors.
- Boss balance, simulated players, 700 rounds per level, half of them going for the TNT and assumed to hit it 62% as often as the captain. Boss beaten: first-timers 5% of the rounds that reach it, average 51%, good 90%, experts 100%. Of the average players' wins, 81% came from the TNT.
- Not checked yet: balance with real players, sound by ear, frame rate during the blast on an idle Mac.

## 29 December 2026: submission draft

- Claude Code, outside Rider: wrote `README.md`, `AI_SHOWCASE.md`, `Docs/SUBMISSION.md` and the next Rider task, `Docs/air-prompts/04-booth-report.md`.
- The TNT stays at 5 hits or 2 grenades.

## 29 December 2026: booth report, built in JetBrains Rider

- Third task run in Rider's Claude Code session, from `Docs/air-prompts/04-booth-report.md`.
- Built in Rider: `DayReport.cs` with 7 tests, saving each finished round in the day's totals, the "Today at the booth" screen (F9 on the title), and a paused round going back to the title after 60 idle seconds.
- Reviewed outside Rider. No changes were needed.
- Checked: rule tests 60 of 60, and in the Unity editor the empty report screen opened and an abandoned pause returned to the title with the sound back on. The totals with real rounds have only been checked by the tests.

## 29 December 2026: cover-shooter roll, Overwatch, backup, turret, bigger blast

- I said the roll looked bad, the purple sharpshooters were too hard at the last wall, and 90 seconds got boring. I asked for a roll like the big cover shooters, a voice with film-style subtitles, backup, a turret for the boss and a better ship explosion. Claude Code did the work in this entry, outside Rider.
- Moving: a low sprint, one roll over the shoulder with a hand planted on the deck, back up, and a slide in behind the wall. It replaces a chain of ball rolls. All poses are made in code. The first move now takes 2.1 seconds and the second 2.9.
- Overwatch (`Radio.cs`): one short subtitle at a time, with radio clicks. Urgent lines cut in and tips wait for quiet. There is no spoken voice.
- Orders (`Orders.cs`): three short jobs a round, for 250 to 400 bonus points. Missing one costs nothing.
- Backup: a teammate runs in at the last wall and shoots sharpshooters before they fire. Rivals also aim a little slower from 30 seconds on.
- Turret: takes over when the Iron Tide arrives. Hold to fire; it overheats, and cools faster in cover. The boss now has 120 health and the TNT takes 40 hits or 2 grenades.
- Blast: white-hot flash, shock rings, a moment of slow motion, four more blasts along the hull and a smoke column. Beating the captain now sets off a chain of explosions too. Fires burn on the pier from the second wall on.
- Fixed while testing: the turret hid the whole view in first person, a boss warning was dropped when another line was on air, the blast's flash washed out the screen, and the booth report never closed by itself.
- Checked: 66 of 66 rule tests. Scripted fights in the Unity editor won both ways (captain and TNT). One full scripted round in the web build with real page key and mouse events: order cards, backup, holding to fire, grenades on the TNT, the blast and the results screen.
- Not checked: real players. The new boss, turret and backup numbers were reasoned, not measured in simulated rounds. Nobody has listened to the new sounds yet.

## 29 December 2026: smoother turret, captain first, clearer display

- I played it and said the turret lagged, the overheat bar could not be seen, the TNT did not blow and I never found Overwatch. I asked for the captain to come first, then the ship. Claude Code did this work, outside Rider.
- Lag: at a large window the picture cost about 22 ms, so the automatic resolution kept changing in the fight, and each change is a hitch. It now starts lower and never goes up mid-round. Contact shading is cheaper, the muzzle light stays on, and each turret shot shakes the view far less. The turret also fires on an even beat.
- Measured in the editor with a scripted fight: firing costs no more than not firing. With a 120 limit, 1.2% of frames were slower than 25 ms, against 10.6% with a 60 limit.
- Boss: beat the captain (1,000 points, 70 health), then the TNT unlocks (1,500 points, 14 turret hits or 1 grenade). A label on the ship shows what to shoot. Shooting the TNT too early says "Captain first".
- Heat bar under the crosshair, turning red, with "TOO HOT! DUCK TO COOL".
- Overwatch now has a dark panel with a moving sound wave.
- Checked: 66 of 66 rule tests. In the editor, a scripted fight beat the captain and then blew up the ship. In the web build, a scripted round with real page input showed the turret, heat bar, labels, "Captain first" and Overwatch. That script sprayed without ducking, did 54% damage at 90 health and never reached the TNT, so the captain's health was cut to 70 and Overwatch stopped announcing other boats during the boss. Those last two changes were tested by the rule tests only.
- Not checked: the new blast order in the web build, real players, and the sounds.

## 29 December 2026: sharper picture, no black specks

- I said the picture was already poor and must not get worse, asked what the black particles were, and said it still lagged. The boss difficulty is fine. Claude Code did this work, outside Rider.
- Black specks: this was drifting ash. Removed. The speckled grain on walls came from the cheaper shading in the previous change, so the better shading is back. Smoke from fires and blasts is thinner, and the dark splinters in the ship blast are now wood coloured.
- Sharpness: Unity's Game window was drawing 1470 x 822 and stretching it on a Retina screen. Entering Play now picks 1920 x 1080 and turns on screen sync.
- Speed: clouds, dirt, puddles and camouflage worked out their random patterns with dozens of sines per pixel. They now read one small texture, and surfaces without camouflage, dirt or water skip that work.
- The boat, wreck and blast are drawn once, hidden, while the game loads.
- When another app is in front, the editor drops to 5 pictures a second to spare the computer.
- Unity crashed once. The fault was in a measuring script outside the project, not in the game. That script is no longer used.
- Checked: 66 of 66 rule tests. A scripted boss fight in the editor at 1920 x 1080 ran at 60 pictures a second in the typical frame. Earlier runs on the same day had freezes of 0.5 to 2.7 seconds at varying moments. The last run had none that long; its worst was 0.44 seconds. The cause was not found. The computer was short of memory at the time.
- Not checked: the web build with these changes, and play by a person.

## 29 December 2026: a tip after every round, built in JetBrains Rider

- Fourth feature built in Rider's Claude Code session, from `Docs/air-prompts/05-coach-tip.md`.
- Built in Rider: `Coach.cs` with 13 tests, and the "Next time" tip under the rank on the results screen. It picks one tip from how the round went, starting with ducking.
- Reviewed outside Rider by Claude Code, which changed three things. The headshot tip said one hit always wins, but shields take two. The wipe tip could go to a player who was never hit. A player who threw one grenade early could be told to try one, because new walls hand out more, so throws are now counted. Two tests were added.
- Checked: 81 of 81 rule tests, and the results screen in the Unity editor with the initials box open. Not checked: the web build, and tips after rounds played by a person.
- I then played a full round in Unity and said it felt smooth.

## 29 December 2026: skill records of the day, built in JetBrains Rider

- Fifth feature built in Rider's Claude Code session, from `Docs/air-prompts/06-skill-records.md`.
- Built in Rider: `DayRecords.cs` with 19 tests, saving, a title board that swaps between the top ten and today's records, and gold "Record today" marks on the results screen.
- Reviewed outside Rider by Claude Code, which changed one thing. A shot fired just as a rival appeared could count as a reaction of a few hundredths of a second, a record nobody could beat. Hits under 0.1 seconds are no longer timed. One test was added.
- Checked: 101 of 101 rule tests. In the Unity editor, the title board swapped by itself at the same size, and the results screen fitted with three marks and the initials box open, using made-up numbers. Not checked: the web build, and records set by a person.

## 29 December 2026: web version for friends to test

- I asked for everything to be made ready to share with friends. Claude Code did this work, outside Rider.
- Remade the web build with the sharper picture, the speed work, the tips and the records.
- Fixed while testing: brown and black balls thrown up by grenades and the ship blast are gone, and the gunboat's searchlight, which looked like a black ball in the air, has a stand and a lens. A player who never fires now gets the tip "Hold Space to peek, then click to shoot."
- Added `Tools/publish-web.sh`, which puts the web build on the `gh-pages` branch, and questions for testers in `README.md`. Unity's own command-line help files are no longer in the repository.
- Checked: 102 of 102 rule tests, and the ship blast in the Unity editor. In a web build with the same rules, scripted rounds with real page input showed the turret, boss, results and tips, 45 to 73 pictures a second, sound at a healthy level, initials typed and saved, and no requests to other sites.
- Not checked: the ship blast in the web build (the script reached 89% of the captain's health), other computers and browsers, and phones.
- The final web build then ran one more scripted round with Unity closed: 74 to 105 pictures a second and no errors.
- Published: the code at https://github.com/shreyas8182/tidewall and the game at https://shreyas8182.github.io/tidewall/. Every online game file matches the tested build, and a round starts there.

## Friends said the web version lagged

- Written by Claude Code, outside Rider.
- Measured in Chrome at 1920 x 1080: the processor needed about 1 ms a frame, the graphics chip about 10 ms, on an Apple M5. A laptop's built-in graphics would need several times longer.
- Cause: Unity's soft shadow filter runs very slowly in browsers, at every quality setting. It took about three quarters of the frame.
- Fix: `TidewallShadow.hlsl`, the same 16-sample filter written without arrays. Same soft edges. In back-to-back runs the full picture went from 45 to 122 to 126 frames a second on the title screen, and from 105 to 220 in a round.
- `Pace.cs` now has five levels of picture. It starts lower on graphics chips known to be weak, steps down while the game cannot keep up, remembers the level, and gives the picture back if stepping down did not help. `?look=0` to `?look=4` in the address holds one level.
- The page now says so when a browser is not using the graphics chip at all.
- Checked: 102 rule tests; pretend slow computers (a weak chip reached 60 frames a second about 3 seconds in, a 30-frame battery saver got its full picture back, no graphics chip showed the message but still ran at 7); the boss fight at two levels.
- Not checked: a real slow laptop.

## Beat my score, built in Rider

- Sixth feature built in Rider's Claude Code session, from `Docs/air-prompts/07-beat-my-score.md`. It kept to its file list and did not commit.
- Added: `Challenge.cs` with 15 tests, `ShareLink.cs`, `ShareLink.jslib`, and lines on the title, round and results screens.
- Fixed in review, outside Rider: a "?" after the "#" in an address was read as a challenge (1 more test), the copied note now sits beside the button so the results still fit at 1280 x 720, and the title line is larger.
- Checked: 118 rule tests; rounds played by a script in Chrome from challenge links, won and missed; the link copied; a browser that refuses to copy shows the link instead.
- Not checked: Safari, Firefox and phones.

## Your play style, built in Rider

- Seventh feature built in Rider's Claude Code session, from `Docs/air-prompts/08-play-style.md`. It kept to its file list and did not commit.
- Added: `PlayStyle.cs` with 18 tests, and the style with three skill bars on the results screen.
- Fixed in review, outside Rider: Speed gave full marks only for a reaction time of zero, so quick players came out as Sniper or Anchor instead of Entry. Full marks are now at 0.5 seconds on average (1 more test).
- Checked: 136 rule tests; a round played by a script in Chrome, with the results at 1280 x 720 before and after saving initials.
- Not checked: how often real players get each style. A splatted player always shows 0 for Nerve.

## The round music was broken

- Written by Claude Code, outside Rider. Found while recording clips for the video: the sound of a round was far too loud and distorted.
- Cause: the hi-hat in the round and final music is hiss at 7000 Hz, and the filter that makes it runs away at notes that high. Each of the two tracks had 41,736 broken samples out of its loop and peaked at 2.86, where 1 is full volume.
- Fix: the filter now uses less damping for very high notes. The two tracks peak at 0.78 with no broken samples. The other sounds are the same or almost the same.
- `SoundTests.cs` checks every sound and track for broken samples and for level. It fails on the old code and passes on the new.
- Checked: 137 tests; a full round recorded in Chrome, where the average level fell from about 0.40, with 15% of samples clipped, to about 0.07, with almost none.
