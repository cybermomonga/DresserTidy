<img src="https://raw.githubusercontent.com/cybermomonga/DalamudPlugins/main/images/DresserTidy.png" width="96" align="right" alt="DresserTidy icon">

# DresserTidy

いっぱいになったミラージュドレッサーを整理する Dalamud プラグインです。

愛蔵品キャビネットに入れられる装備を移し、パーツの揃った装備を「まとめて幻影化」でセットにして、ドレッサーの空きを作ります。

## 主な機能

- **キャビネットへ**: ミラージュドレッサー・鞄・アーマリーから、愛蔵品キャビネットに収納できる装備を移します。
- **セット化**: パーツが揃っている装備を「まとめて幻影化」でセットにします。HQ のパーツは品質を下げてから使います。
- **ドレッサーへ**: 鞄やアーマリーに残っているセットのパーツをドレッサーに戻します。

スキャン結果は一覧で表示され、チェックを入れたものだけを実行します。

## 使い方

| コマンド | 内容 |
|---|---|
| `/tidy` | ウィンドウを開く / 閉じる |

1. 宿屋などで、ミラージュドレッサーと愛蔵品キャビネットを一度ずつ開きます。
2. `/tidy` でウィンドウを開き、「スキャン」を押します。
3. 「キャビネットへ」「セット化」「ドレッサーへ」の各タブで、実行したいものにチェックを入れます。
4. 「実行」を押します。

## 必要なもの

- セット化には、まとめて幻影化に必要な数の幻影のプリズムが要ります。
- 鞄に空きが必要です。

## インストール

1. [XIVLauncher](https://github.com/goatcorp/FFXIVQuickLauncher) でゲームを起動し、Dalamud を有効にしておきます。
2. チャットで `/xlsettings` と入力して Dalamud の設定を開きます。
3. 「試験的機能 (Experimental)」タブを開きます。
4. 「カスタムプラグインリポジトリ (Custom Plugin Repositories)」に以下の URL を貼り付け、＋ボタンで追加します。
   ```
   https://raw.githubusercontent.com/cybermomonga/DalamudPlugins/main/repo.json
   ```
5. 「保存して閉じる」を押します。
6. `/xlplugins` でプラグインインストーラーを開き、「すべてのプラグイン」から検索してインストールします。

## 注意事項

> [!WARNING]
> Dalamud を含むサードパーティツールの使用は、FINAL FANTASY XIV の利用規約に違反します。
> このプラグインの使用は自己責任でお願いします。
> 実行中はゲームを操作しないでください。HQ のパーツの品質を下げると元には戻せません。

## サポート

不具合の報告や要望は [Issues](https://github.com/cybermomonga/DresserTidy/issues) へどうぞ。

## クレジット

- [ECommons](https://github.com/NightmareXIV/ECommons) (MIT License)
- アイコン: [Noto Emoji](https://github.com/googlefonts/noto-emoji) (Apache License 2.0)
