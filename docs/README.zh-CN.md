# 骑砍 2 AI 决斗服

[English](../README.md)　·　**简体中文**　·　[日本語](README.ja.md)　·　[Русский](README.ru.md)　·　[Türkçe](README.tr.md)

**玩家无需安装 Mod，使用原版客户端即可加入。** 这款《骑马与砍杀 2：霸主》服务端 Mod 支持单挑、团战和 AI 对练。

| 玩法 | 操作 |
| --- | --- |
| 真人决斗 | 输入 `!ft 1`、`!ft 2`、`!ft 3` 选择单局、三局两胜或五局三胜。双方选择不同时按单局结算。 |
| 多人队战 | 双方分别站入 A、B 准备区，名单稳定 3 秒后开局。人数可以不对等，场地清理完成后才开放下一场。 |
| AI 陪练 | 敲击难度雕像，连击可增加对手，最多 10 名。简单复制你的装备，一般提高熟练度和生命值，困难还会变化武器与战术。 |
| 观战 | 空闲时输入 `!spec` 观战，输入 `!play` 返回。 |

**AI 教练**　启用采集的版本可记录对局，从合格的玩家胜局中学习四个出刀方向的偏好。服务器也可用复核过的历史记录重新训练。**服务端默认关闭新对局采集。** 单机陪练记录仅保存在本机。

**开服**　将 `MB_SERVER_PATH` 设为专服根目录，使用 .NET 8 构建。游戏提示默认中文，设置 `ADIMI_MESSAGE_LANGUAGE=en` 可切换为英文。

```text
dotnet build AdimiDuel_Server/AdimiDuel_Server.csproj -c Release
```

[版本下载](https://github.com/2142733817a-collab/Bannerlord-AI-Duel-Server/releases) · [英文更新日志](../CHANGELOG.md) · [AI 教练说明（英文）](AI-COACH.md) · [服主与地图手册](SERVER-GUIDE.zh-CN.md) · [MIT](../LICENSE)
