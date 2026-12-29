# Tidewall

A 90-second paintball cover shooter for an event booth, made in Unity. Duck behind the wall, peek, splat your rivals, and sink the Iron Tide before the clock runs out.

Built for the Cloud9 x JetBrains Sky's the Limit Hackathon 2026, Category 3: Event Mini Game.

- Play it: _demo link goes here_
- Video: _YouTube link goes here_

## How to play

| Key | Action |
| --- | --- |
| Hold Space | Stand up and peek. Let go to duck |
| Mouse, click | Aim, shoot |
| G | Throw a paint grenade |
| Q | Wipe your goggles and get health back (once a round) |
| R | Reload |
| V | Switch camera |
| M | Sound on or off |
| Esc | Pause |

- You have 5 health. A hit also costs 2 seconds.
- At 30 and 60 seconds your soldier rolls to new cover. Nobody can hit you on the way.
- With 25 seconds left the Iron Tide arrives. Beat the captain for 1,500 points, or light the TNT on deck for 1,000: 5 hits or 2 grenades.
- Beat the top score of the day and you are today's champion.

## Run it

You need Unity 6000.3.31f1 with the Web Build Support module.

1. Open this folder in Unity.
2. Choose **Tidewall > Play Game**.

To build the web version on a Mac with the Unity command-line tool, run `Tools/build-web.sh`. It writes to `Builds/web-check`. Serve that folder with any web server.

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
