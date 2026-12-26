# Changelog

## 1.1.0 — 2026-12-26

- Renamed the project **Bannerlord AI Duel Server**. The server module ID and DLL name stay the same.
- Reduced temporary allocations in duel marker updates and training log scans. Team visibility still takes priority.
- Moved the default single-player training folder to `%LOCALAPPDATA%\AdimiDuelTraining`. Custom paths still work. Existing data stays in place.
- Added offline tests for match rules, journal recovery, training paths and policy rebuilds.

## Earlier gameplay updates

- Added best-of-one, three and five duels, team ready zones, shared arenas and spectator commands. Players can join without installing a mod.
- Added three AI difficulties, weapon-aware footwork, counter-kicks and specialized training opponents.
- Added an [AI coach](docs/AI-COACH.md) that learns sword attack directions from qualifying player wins. It can retrain from reviewed history. New server recording remains disabled.
