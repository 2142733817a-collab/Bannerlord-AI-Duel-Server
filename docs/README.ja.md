# Bannerlord AI 決闘サーバー

[English](../README.md)　·　[简体中文](README.zh-CN.md)　·　**日本語**　·　[Русский](README.ru.md)　·　[Türkçe](README.tr.md)

**プレイヤーは Mod をインストールする必要がありません。** 『Mount & Blade II: Bannerlord』の標準クライアントで参加し、一騎打ちやチーム戦、AI との練習を楽しめます。

| モード | 遊び方 |
| --- | --- |
| 決闘 | `!ft 1`、`!ft 2`、`!ft 3` で 1 本先取、2 本先取、3 本先取を選択。設定が違う場合は 1 本勝負です。 |
| チーム戦 | 両チームが A と B の待機エリアに入り、メンバーが 3 秒間変わらなければ開始。人数差があっても対戦できます。 |
| AI 練習 | 難易度の像を繰り返し攻撃すると、敵を最大 10 人まで増やせます。初級は装備をコピーし、中級は熟練度と体力が上がり、上級は武器や戦術が変わります。 |
| 観戦 | 試合の合間に `!spec` で観戦し、`!play` で復帰します。 |

**AI コーチ**　記録を有効にしたビルドでは、条件を満たすプレイヤーの勝利から上下左右の攻撃方向の傾向を学習します。確認済みの過去の記録からも再学習できます。**サーバーの新規記録は初期設定で無効です。** シングルプレイの練習記録は自分の PC に保存されます。

**サーバーの構築**　`MB_SERVER_PATH` に専用サーバーのルートを指定し、.NET 8 でビルドします。ゲーム内の案内は標準で中国語です。`ADIMI_MESSAGE_LANGUAGE=en` で英語に切り替わります。

```text
dotnet build AdimiDuel_Server/AdimiDuel_Server.csproj -c Release
```

[リリース](https://github.com/2142733817a-collab/Bannerlord-AI-Duel-Server/releases) · [更新履歴（英語）](../CHANGELOG.md) · [AI コーチ（英語）](AI-COACH.md) · [サーバー設定（中国語）](SERVER-GUIDE.zh-CN.md) · [MIT](../LICENSE)
