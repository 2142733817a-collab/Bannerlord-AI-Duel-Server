# AI coach

[Overview](../README.md) · [Server data format](AI对局采集接口.md) · [Local training](AI单机训练使用说明.md)

The server learns how often successful players prepare attacks from above, below, left and right. Footwork, counter-kicks and blocking use separate combat rules.

## From matches to training

1. **Record.** New server capture is disabled in [the source switch](../AdimiDuel_Server/Duel/AdimiToolsMatchRecording.cs). Enabling it requires a deliberate code change, rebuild and deployment. `ADIMI_RECORD_MATCHES=1` has no effect. In an enabled build, AI challenges, duels and team rounds can record movement, health, actions, hits and results.
2. **Review.** The [trainer](../AdimiDuel_Server/Duel/AdimiToolsAiLearningModel.cs) filters for eligible player victories, checking two-handed swords, mounted state, engagement and damage. It publishes a policy after 20 qualifying rounds and refreshes it every five more.
3. **Apply.** A standard Hard bot wielding a two-handed sword has a 25% chance to use the learned distribution on an eligible attack. Each direction stays between 12.5% and 62.5%. The game handles contact and damage.

## Retrain from existing history

Set `ADIMI_AI_TRAINING_PATH` to a private directory containing `episodes.jsonl` before starting the server. Back up the complete directory first. In `reviews.json`, list any episode IDs to skip. Replace this example ID with your own.

```json
{"version":1,"excluded":["0123456789abcdef0123456789abcdef"]}
```

The server rebuilds on startup and after review changes. Exclusions leave the original records intact. If six of 25 qualifying rounds are excluded, only 19 remain and the bot returns to normal behavior.

Tell players before recording. Keep temporary player tokens, journals and training archives private. The optional [single-player module](../AdimiDuel_Training) writes self-play and player sessions separately under `%LOCALAPPDATA%\AdimiDuelTraining`. `ADIMI_LOCAL_TRAINING_PATH` overrides that location. Its [external trainer interface](本地AI训练接口.md) is optional and off by default. Local sessions stay on the PC.
