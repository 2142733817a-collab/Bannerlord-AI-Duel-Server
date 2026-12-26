# Bannerlord AI Duel Server

**English**　·　[简体中文](docs/README.zh-CN.md)　·　[日本語](docs/README.ja.md)　·　[Русский](docs/README.ru.md)　·　[Türkçe](docs/README.tr.md)

**No client mod required.** Join with the standard **Mount & Blade II: Bannerlord** client to duel, team up or practice against AI.

| Mode | How to play |
| --- | --- |
| Duels | Use `!ft 1`, `!ft 2` or `!ft 3` for best of one, three or five. Different choices default to one round. |
| Teams | Hold the A/B ready zones for three seconds. Uneven teams are allowed. The arena locks the roster until cleanup. |
| AI practice | Strike a difficulty prop. Repeat hits add up to ten bots. Easy mirrors your gear, Normal adds skill and health, and Hard varies weapons and tactics. |
| Spectating | Use `!spec` to watch and `!play` to return between matches. |

**AI coach.** A recording-enabled build can collect rounds and learn four sword attack directions from qualifying player wins. The server can retrain from reviewed history. **New server recording is off by default.** Single-player practice sessions are saved locally.

**Hosting.** Set `MB_SERVER_PATH` to your dedicated server root and build with .NET 8. Use `ADIMI_MESSAGE_LANGUAGE=en` for English notices.

```text
dotnet build AdimiDuel_Server/AdimiDuel_Server.csproj -c Release
```

[Releases](https://github.com/2142733817a-collab/Bannerlord-AI-Duel-Server/releases) · [Changelog](CHANGELOG.md) · [AI coach](docs/AI-COACH.md) · [中文服主手册](docs/SERVER-GUIDE.zh-CN.md) · [MIT](LICENSE)
