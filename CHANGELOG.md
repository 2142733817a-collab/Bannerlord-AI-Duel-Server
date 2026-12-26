# Changelog

## 1.1.0 — 2026-12-26

First tagged source release under the **Bannerlord AI Duel Server** name. The dedicated server module and example scenes build on GerGotha's DR Duel. The MIT copyright notice and fork history are preserved.

### Changed in this release

- Renamed the server in the module list and aligned the server manifest and assembly at version 1.1.0. Existing deployments keep the `AdimiDuelServer` module ID, `AdimiDuel_Server.dll` and the same entry class.
- Reduced work in the half-second duel marker update. Each observer now keeps at most eight candidates per priority group and skips unused lists. Teammate visibility and forced hides still take priority over ordinary distance changes. The outgoing limit remains eight changes per observer.
- Reduced temporary allocations while indexing match history and rebuilding the AI policy. The scanner reads complete rows from the input buffer and reuses storage for rows spanning multiple reads. Archive readers still receive independent copies.
- Changed the single-player recorder's default from a machine-specific drive to `%LOCALAPPDATA%\AdimiDuelTraining`. Existing absolute paths, module-relative paths and `ADIMI_LOCAL_TRAINING_PATH` overrides remain supported. Install the matching recorder and settings together. Existing recordings stay where they are.
- Added ignore rules for build output, match journals, rotated episodes, review decisions and compact training archives. Keep player data in a private location outside the checkout.
- Added an [English overview](README.md) and an [AI coach guide](docs/AI-COACH.md). The [Chinese server and map guide](docs/SERVER-GUIDE.zh-CN.md) retains the detailed arena tags, scene setup and operator notes.

### Verification

- Added a reproducible comparison of 400 marker batches, including skipped sends, duplicate targets and roster overrides. A separate case covers 1,000 targets and the 75 m / 80 m boundaries.
- Added synthetic journal tests for UTF-8 headers, CRLF, split reads, truncated input, 16 MiB limits, mixed plain and compressed records, duplicate rounds and recovery after damaged rows. A 4 MiB allocation check guards against full-row copying in the reader.
- Added policy tests for publication at 20 and 25 eligible rounds, the four direction probabilities and the effect of exclusions. Added single-player directory and session isolation tests.
- Added [manually launched offline checks](.github/workflows/server-checks.yml) for 12 test projects. These use synthetic records and engine stand-ins. Native physics, real multiplayer synchronization and a production server build require the matching game installation.

### Upgrade notes

This release contains source code and scene data. Build against your own dedicated server assemblies. Players joining the server can keep the native client. The optional single-player trainer is installed separately. **Server match recording remains disabled in source.** The old `ADIMI_RECORD_MATCHES` variable cannot enable it. The server can still rebuild a direction policy from existing history.

## Earlier development milestones

These entries summarize the untagged work carried into 1.1.0. They describe existing features for players and hosts upgrading from DR Duel.

### December 2026 — Server controls and data safeguards

- Added server-wide English and Chinese notices, plus `!spec` and `!play` for spectators and returning players. Active reservations and unfinished cleanup prevent switching.
- Disabled new AI, duel and team match capture at the source switch. Preserved existing training history, policy rebuilding, scoring and match settlement. Chat and diagnostic logs remain separate.

### November 2026 — AI opponents and training

- Added hit-to-start AI stations. Repeated hits on the selected difficulty increase the opponent count to ten. The last accepted hit starts a three-second countdown. One opponent uses personal series rules. Larger waves require a single-round clear.
- Added Easy loadout mirroring, Normal skill and health bonuses, and Hard infantry with stronger armor, randomized weapons and more defensive decisions. Separate stations cover spears, foot archers and horse archers.
- Tuned footwork for weapon reach, nearby threats and kick recovery. Only one bot can claim a missed kick from a particular player. A successful counter-kick can lead into a follow-up strike.
- Built a coaching pipeline for recorded rounds. The trainer filters eligible victories, weights attack preparations and learns four sword directions. It publishes after 20 qualifying rounds and refreshes every five. A Hard bot using a two-handed sword can consult the distribution on 25% of eligible attack starts.
- Added a separate single-player room for self-play and human practice. Local episode exports can feed an external training program. The optional local policy bridge is off by default.

### November 2026 — Arenas and match design

- Added A/B ready zones, uneven team sizes, roster locking, per-arena friendly fire, barrier synchronization and shared AI/team reservations. A roster change restarts the readiness countdown. Simultaneous team wipes replay the round.
- Added culture selection, class-specific spawns, weapon and ammunition racks, spectator guidance and combat markers. Distance-based duel prompts use separate hide and restore thresholds to avoid flicker.
- Updated the Empire example scene with interactive props and a synchronized windmill mechanism. Competitive archery remains outside the default server behavior set.

### October 2026 and the original project

- Extended the original human duel loop with multi-round series. Current formats are best of one, three or five, selected by the number of wins required.
- The original [DR Duel project](https://github.com/GerGotha/bl_drduel) supplied the Warband-style duel foundation, examples and MIT license in 2024.
