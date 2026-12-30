# Task 7: beat my score

The game is online now, but every browser keeps its own scores, so friends cannot compete. Let a player copy a link that carries their score. Whoever opens it plays to beat that number.

A link looks like `https://shreyas8182.github.io/tidewall/?beat=12400`.

## Read first
- `Assets/Tidewall/Rules/DailyBest.cs`, `DayRecords.cs` and their tests: how a small, testable rule is written here
- `Assets/Tidewall/Scripts/GameLoop.cs`: `Start`, `ShowTitle`, `Play`, `ShowResults`
- `Assets/Tidewall/Scripts/Hud.cs`: `Title`, `Tick`, `ResetRound`, `Callout`, `Results`
- `Assets/WebGLTemplates/Tidewall/index.html`: the page the game runs in

## Build
1. `Assets/Tidewall/Rules/Challenge.cs`: plain C#, no `UnityEngine`. It reads the score to beat from a page address, makes the link for a score, and says whether a score beats the challenge and by how much. Equalling it does not beat it.
2. Treat the address as untrusted. Accept only `beat` with 1 to 6 plain digits and a value above zero. For anything else there is no challenge, and never an error. The new link keeps the page's own address and drops its old `?` and `#` parts.
3. `Assets/Tidewall/Scripts/ShareLink.cs` with `Assets/Tidewall/Plugins/WebGL/ShareLink.jslib`: gives the page address and copies text to the clipboard. The browser copies in the background and may refuse, so report waiting, copied or failed. In the editor, use `GUIUtility.systemCopyBuffer`, and read the address from `SessionState` key `tidewall.address`, or the public address above if it is empty, so a challenge can be tried without a web build.
4. Title screen: with a challenge, show one clear line, such as "Your friend scored 12,400. Beat it!" Without one, the screen looks exactly as it does now.
5. During a round with a challenge: show the score to beat in small text by the score, and one "Challenge beaten" callout the moment it is passed. Not in the title demo.
6. Results screen: with a challenge, say whether it was beaten and by how many points. Always add a "Challenge a friend" button when the score is above zero. After a press, show "Link copied". If the browser refused, show the link itself so it can be copied by hand. Saving initials draws this screen again, so everything must still be right.
7. `Assets/Tidewall/Tests/EditMode/ChallengeTests.cs`: a good link, no `beat`, empty, letters, a minus sign, zero, too many digits, other parts before and after it, a `#` part, a null address, making a link from an address that already has a challenge, reading back a link just made, and beaten, equalled and missed.

## Limits
- Change only `GameLoop.cs`, `Hud.cs` and `Assets/Tidewall/UI/Tidewall.uss`, and add only the four new files (Unity adds a `.meta` for each).
- The link holds the score and nothing else: no initials, names or device details. The game itself sends nothing over the network.
- A challenge must not change the round, the score, the top ten, today's champion or the records.
- Do not change game balance, graphics or the scene.
- Do not make a web build and do not commit. I will do both after the review.

## Done when
- The project compiles with no new warnings and every test passes. Unity may be in Play: stop it before the tests and start it again afterwards.
- The results screen still fits at 1280 x 720 with the challenge line, the initials box and all the buttons showing.
- You finish with a short summary: files changed, any choice you made, and what could not be checked without a web build.
