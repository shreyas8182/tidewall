# Tidewall

A 90-second paintball cover shooter for an event booth, made in Unity. Duck behind the wall, peek, splat your rivals, and sink the Iron Tide before the clock runs out.

Built for the Cloud9 x JetBrains Sky's the Limit Hackathon 2026, Category 3: Event Mini Game.

- Play it: **https://shreyas8182.github.io/tidewall/** (Chrome or Edge on a computer)
- Video: _YouTube link goes here_

## How to play

| Key | Action |
| --- | --- |
| Hold Space | Stand up and peek. Let go to duck |
| Mouse, click | Aim, shoot. Hold the click on the turret |
| G | Throw a paint grenade |
| Q | Wipe your goggles and get health back (once a round) |
| R | Reload |
| V | Switch camera |
| M | Sound on or off |
| Esc | Pause |
| F9 | On the title: today's totals for booth staff |

- You have 5 health. A hit also costs 2 seconds.
- Overwatch talks you through it in subtitles: threats, tips, and short orders that pay a bonus.
- At 30 and 60 seconds your soldier sprints, rolls and slides to new cover. Nobody can hit you on the way.
- At the last wall a teammate joins you and goes for the purple sharpshooters.
- With 25 seconds left the Iron Tide arrives and you get a turret. It never runs dry, but it overheats. Beat the captain first for 1,000 points. Then set off the TNT on deck for 1,500: 14 turret hits or 1 grenade.
- Beat the top score of the day and you are today's champion.

## Testing it for us?

Play one full round in Chrome or Edge on a computer, with sound on. The first load is about 45 MB. Then tell us:

1. Did it ever stutter or freeze, and when?
2. Was there a moment when you did not know what to do?
3. Did you beat the captain? Did you blow up the ship?
4. Did you want to play again?

Scores and records stay in your own browser. The game sends nothing anywhere.

## Run it

You need Unity 6000.3.31f1 with the Web Build Support module.

1. Open this folder in Unity.
2. Choose **Tidewall > Play Game**.

To build the web version on a Mac with the Unity command-line tool, run `Tools/build-web.sh`. It writes to `Builds/web-check`. Serve that folder with any web server. `Tools/publish-web.sh` then puts it on the local `gh-pages` branch for GitHub Pages.

Tests: **Window > General > Test Runner > EditMode**.

## Where things are

| Folder | What is in it |
| --- | --- |
| `Assets/Tidewall/Rules` | The game rules in plain C#, with no Unity code |
| `Assets/Tidewall/Scripts` | Everything you see and hear |
| `Assets/Tidewall/Editor` | Code that builds the scene |
| `Assets/Tidewall/Tests` | Rule tests |
| `Docs/BUILD_LOG.md` | Which tool did what, and what has not been checked |
| `AI_SHOWCASE.md` | How JetBrains Rider and Claude Code were used |

## Credits

Tidewall's own code is under the [MIT licence](LICENSE). Other parts keep their own:

- Soldiers: [Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox), MIT, changed for this game
- Textures and small props: [Poly Haven](https://polyhaven.com), CC0. Full list in `Reference/web/CREDITS.md`
- Font: Barlow Condensed, SIL Open Font License 1.1

Boats, buildings, effects, sounds and music are made in code. The game uses no team or game-publisher logos, names or art.
