# AI coach and match data

[Server overview](../README.md) · [Server recording schema](AI对局采集接口.md) · [Local exchange protocol](本地AI训练接口.md)

A player can practice a move against a bot even when the server has never recorded a round. The optional learning system answers a narrower question. When a hard infantry bot has already decided to swing a two-handed sword, which direction should it try?

| Question | Dedicated server | Single-player training room |
| --- | --- | --- |
| Where do I play? | A multiplayer Duel server with the server module | A separate single-player module with its own scene |
| What can produce data? | AI challenges, human duels and team rounds in a recording-enabled build | AI vs AI and a local player vs AI |
| What happens by default? | New match capture is disabled in source. Existing journals can still be read. | Running a practice session writes local episodes. The external policy bridge is off. |
| What learns from it? | The built-in trainer estimates four melee direction weights | A separate offline trainer can consume the exported episodes. That trainer and its models are outside this repository. |

## How a server round becomes a decision

1. **Capture a round.** With recording enabled, the server collects participant and round metadata, time-stamped observations, positions, movement, health, weapon and action state, combat events and the outcome. The match types are `ai`, `pvp` and `team_pvp`. A round has its own episode ID. Agent indices describe that round. A temporary `PlayerToken` can link behavior within its lifetime.
2. **Commit the record.** A bounded background queue separates capture from file I/O. Each complete line in `episodes.jsonl` represents a round. Plain JSON and `adimi-gzip-json-v1` envelopes can coexist. Check the envelope length and checksum before using decoded data. Each line and its decoded payload are limited to 16 MiB. An overloaded queue or write failure can leave a round unsaved.
3. **Select examples.** The trainer checks the schema, event timing, actor lifetimes, weapons, mounted state, damage and observed attack directions. It can use qualifying player wins in standard Hard challenges and qualifying winners in human duels or team fights. Solo AI wins need clear attribution. PvP needs a shared window of engagement. A `Valid` flag or a victory alone cannot admit a sample.
4. **Weight the examples.** The trainer counts distinct attack preparations in the four directions. Participants contribute according to damage dealt and received. The AI path also compares round duration within similar groups. The PvP path considers shared engagement windows, activity and impact. Movement can influence the weight of a sample. The output remains a distribution over up, down, left and right.
5. **Publish a policy.** The first policy requires 20 eligible rounds. The trainer refreshes it after every five additional eligible rounds. A uniform prior bounds each direction between 12.5% and 62.5%. For example, if every accepted attack pointed up, the distribution is still 62.5% up and 12.5% each for down, left and right.
6. **Apply a suggestion.** An eligible Hard bot in a standard arena needs a live target and a two-handed sword. A fresh, eligible attack has a 25% chance to use the learned distribution. The choice stays fixed for the swing. Counters, feints and other active attack controllers take priority. The engine still determines contact, blocks and damage.

A coach can therefore borrow attack preferences from successful play without copying a player's entire fighting style. This server policy does not initiate swings, learn footwork or predict ranged shots.

## Review and retrain from existing data

The stock build rejects new match records even with `ADIMI_RECORD_MATCHES=1`. To run a deliberately enabled private trial, change [AdimiToolsMatchRecording.Enabled](../AdimiDuel_Server/Duel/AdimiToolsMatchRecording.cs) in your own source build, then rebuild and deploy the server module. Changing the data directory alone leaves recording disabled. The release keeps that safeguard in place.

Before collecting data, tell players what you will store, who can review it, how long you will keep it and how to request exclusion. Use a private directory outside the repository. Temporary tokens and timestamps can still link behavior. Keep raw journals, rotated files, compact samples, review lists and local sessions out of public issues and releases. Chat and error logs have separate controls.

1. Back up the complete training directory. For an offline review, inspect a copy with the writer stopped. Keep archive state, sample files and identity files together. Do not trim the live journal by hand.
2. Set `ADIMI_AI_TRAINING_PATH` to a directory before starting the server. The fallback is `../../Logs/AiTraining` relative to `AppContext.BaseDirectory`. Use a dedicated writable directory even when rebuilding from old data. Startup recovery may preserve an incomplete tail separately.
3. To exclude a round, put its 32-digit hexadecimal episode ID in `reviews.json` next to the journal. Replace the example ID below with an actual episode ID. Keep the other exclusions you still want.

```json
{
  "version": 1,
  "excluded": ["0123456789abcdef0123456789abcdef"]
}
```

4. Replace the review file atomically. The server normally checks it about every five seconds. A change withdraws the prior direction policy while eligible history is replayed. Exclusion leaves the original episode on disk. If a rebuild fails, the AI falls back to its normal behavior and the server retries.
5. Check server logs and `reviews.applied.sha256`. The receipt identifies the review file the server processed. It cannot prove that a particular round qualified or that enough samples remain. For example, excluding six of 25 eligible rounds leaves 19, so a fresh rebuild produces no direction policy. A missing review file means no exclusions.

## Practice and export on one PC

The [training module](../AdimiDuel_Training) runs one-on-one infantry sessions with two-handed swords. Enable it alongside Native, SandBoxCore and CustomBattle. Use **AI 训练 · 观看** to watch self-play or **AI 训练 · 亲自挑战** to play against the AI. Press **Esc** to leave. Single-player and multiplayer use different troop and combat models.

The recorder uses `ADIMI_LOCAL_TRAINING_PATH` first. Otherwise it reads [TrainingSettings.xml](../AdimiDuel_Training/TrainingSettings.xml). The supplied configuration uses the current Windows profile at `%LOCALAPPDATA%\AdimiDuelTraining`. A relative path resolves under the module directory. An invalid file reports an error. Upgrading does not move earlier sessions.

| Session | Relative path |
| --- | --- |
| AI against AI | `selfplay/<session>/episodes.jsonl` |
| Local player against AI | `local_player_ai/<session>/episodes.jsonl` |

Use complete, valid episodes for offline experiments. Separate player sessions from self-play, hold out entire sessions for evaluation and compare against the native baseline. The game does not upload these files to a server. The experimental `ADIMI_LOCAL_POLICY_BRIDGE` can accept local direction suggestions from a compatible external process. Recording a session does not train or install a neural network. Keep local exports separate from the server journal.

## Source and regression tests

- [Server storage and review loop](../AdimiDuel_Server/Duel/AdimiToolsAiLearningStore.cs), [sample selection and weights](../AdimiDuel_Server/Duel/AdimiToolsAiLearningModel.cs) and [attack input](../AdimiDuel_Server/Duel/AdimiToolsAiArenaLearnedAttack.cs)
- [Local episode recorder](../AdimiDuel_Training/TrainingEpisodeRecorder.cs) and [policy session](../AdimiDuel_Training/TrainingPolicySession.cs)
- [Recording and policy tests](../Tests/MatchRecording/Program.cs) and [local folder tests](../Tests/LocalTraining/Program.cs) use synthetic data. They require no live player records.
