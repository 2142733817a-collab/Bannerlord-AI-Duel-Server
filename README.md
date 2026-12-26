# Bannerlord AI Duel Server

Practice against a copy of your loadout, fight a best-of-five duel, or split into teams in the same arena. This open-source server mod for **Mount & Blade II: Bannerlord** runs the combat rules on the dedicated server. Players use the native multiplayer client. A separate single-player module lets you watch or fight training bots offline.

[Releases](https://github.com/2142733817a-collab/Bannerlord-AI-Duel-Server/releases) · [Changelog](CHANGELOG.md) · [AI coach and match data](docs/AI-COACH.md) · [中文服主与地图手册](docs/SERVER-GUIDE.zh-CN.md) · [MIT license](LICENSE)

> **Recording is off in the server build.** The server can rebuild an attack-direction policy from existing, reviewed rounds. Local practice sessions save to your own PC. Neither a player dataset nor a trained model is included.

## Your first five minutes

| To do this | In the arena |
| --- | --- |
| Fight a player | Challenge another player and wait for acceptance. Set the same first-to target before accepting a series. |
| Pick a format | Use `!ft 1` for one round, `!ft 2` for best of three or `!ft 3` for best of five. On configured maps, hit the mode barrel to cycle through them. |
| Train against AI | Strike a difficulty prop. Each accepted repeat hit on that difficulty adds a bot, up to ten. Bots spawn three seconds after the last accepted hit. |
| Start a team fight | Stand in opposite A and B ready zones. Both rosters must stay unchanged for three seconds. Unequal teams are allowed. |
| Spectate or rejoin | Type `!spec` or `!play` while free. Finish your match and let the arena reset before switching. |
| Change culture | Hit a configured shield stack while free. Hit it again within three seconds to cycle to the next culture. |

**Example.** For a best-of-three mirror duel, type `!ft 2` and hit the Easy prop once with your preferred equipment. For a group drill, land three separate hits at least 0.25 seconds apart before the timer expires. You face three bots in a single round. Your personal first-to setting stays at two.

## What changes between opponents

| Standard difficulty | Opponent | What to practice |
| --- | --- | --- |
| Easy | Copies your selected troop, current equipment, maximum health and armor when you reserve the arena | Spacing against your own weapon reach |
| Normal | Uses the same snapshot with 50 extra effective skill points and double the bot's base health | Sustaining pressure through a longer exchange |
| Hard | Draws infantry from six cultures with reinforced armor, effective skill 330 and double template health. Each bot gets a melee loadout. | Reading unfamiliar weapons, guard changes and counterattacks |

Infantry adjust spacing to weapon reach. A missed kick can draw a counter-kick from one assigned bot. If it connects, the bot can follow with a strike. A failed counter leaves it looking for an incoming blow. The engine resolves the animation and collision. Separate stations support shield infantry with spears, foot archers and horse archers.

### What the AI coach learns

The server can turn eligible player victories into a weighted distribution of up, down, left and right attacks. It publishes the first policy after **20 qualifying rounds** and refreshes it every **5** more. On eligible attacks, a standard Hard bot wielding a two-handed sword has a **25% chance** to consult those weights. Other combat controllers retain priority.

The [coach guide](docs/AI-COACH.md) covers capture safeguards, reviewing and excluding episodes, rebuilding the policy and running the [single-player training room](AdimiDuel_Training). The local recorder exports AI self-play and player-vs-AI sessions separately for offline experiments. The external trainer is a separate project.

## How the arenas work

- **One reservation per arena.** AI challenges and team fights can share a single volume, barriers and rotating ladders. Whichever mode reserves it first keeps it through the series, cleanup and boundary reset. A waiting group starts a fresh countdown when the space reopens.
- **A stable roster.** A player entering, leaving or switching sides resets the countdown even if the headcount stays the same. Friendly fire starts off for teams. Locking the roster also locks the rules. Outsiders cannot join mid-series.
- **Predictable scoring.** Mismatched 1v1 settings fall back to one round. Team wipes award one round to the survivors. A simultaneous team wipe replays the round without a point. Defeat every bot to win a multi-bot challenge.
- **Room for other fights.** Duel prompts hide beyond 80 m and return at 75 m or closer. The gap prevents repeated toggles near the boundary. Each observer gets at most eight changes per update, with match-related changes first.

Map authors can use [the example scenes](ExampleScenes) and [the detailed scene guide](docs/SERVER-GUIDE.zh-CN.md). A minimal AI station pairs a hittable `adimi_ai_trigger` prop and an `adimi_ai_spawn` marker using the same group tag, such as `adimi_ai_group_1`. Add a difficulty tag to the prop and provide walkable navigation near the marker. Team arenas use `adimi_team_area`, `adimi_team_side_a` and `adimi_team_side_b` on native `VolumeBox` objects.

## Build and host

This repository ships source and example scenes. Bring a matching Bannerlord Dedicated Server installation and a .NET 8 SDK. Set `MB_SERVER_PATH` to the server root. From the repository root, build just the server module.

```powershell
$env:MB_SERVER_PATH = 'D:\BannerlordServer'
dotnet build AdimiDuel_Server/AdimiDuel_Server.csproj -c Release
```

1. The default reference folder is `bin/Win64_Shipping_Server`. For Linux server references add `-p:BannerlordReferencePlatform=Linux64_Shipping_Server`. A normal build leaves your installation untouched.
2. With the server stopped, copy [SubModule.xml](AdimiDuel_Server/SubModule.xml) to `Modules/AdimiDuel_Server/` and place `AdimiDuel_Server.dll` under its `bin/<server-platform>/` directory. The build also supports explicit deployment with `-p:DeployToBannerlordServer=True`. The module ID stays `AdimiDuelServer`.
3. Enable the server module and use the Duel game mode. Use matching scene data where required. The example map and any local edits need their own multiplayer collision, navigation and synchronization checks.
4. Set `ADIMI_MESSAGE_LANGUAGE=en` before starting the process for English notices. The default is Chinese. All players on that server share the setting. [Language options](docs/服务器提示语言设置.md)

The optional [single-player module](AdimiDuel_Training) targets .NET Framework 4.7.2 and uses the game client assemblies. Server players do not need to install it.

## Test a change

The [manual checks](.github/workflows/server-checks.yml) exercise the standalone test projects without the game. Run the main rule and recording suites locally with the .NET 8 SDK.

```text
dotnet run --project Tests/MatchRules/MatchRules.Tests.csproj -c Release
dotnet run --project Tests/MatchRecording/MatchRecording.Tests.csproj -c Release -- paused
dotnet run --project Tests/MatchRecording/MatchRecording.Tests.csproj -c Release -- enabled
dotnet run --project Tests/LocalTraining/LocalTraining.Tests.csproj -c Release
```

Both recording runs must reject new records. The `enabled` case checks that the old environment switch cannot bypass the source setting. Before live deployment, verify challenge props, team barriers, respawns and spectator visibility with connected clients.

## Credits and license

This project builds on [GerGotha's DR Duel](https://github.com/GerGotha/bl_drduel) and its Warband-style duel rules. The upstream notes also credit krex's admin tools and takeo's cRPG work for portions of the messaging and reflection code. The [MIT license](LICENSE) retains the original copyright notice. Game assemblies are supplied by your installation.
