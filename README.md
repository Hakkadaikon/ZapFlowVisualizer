# Zap Flow Visualizer

Nostr の Zap（NIP-57）の手順を検証し、どの手順の何が仕様と違うのかを根拠つきで見せる道具です。Unity で作り、ブラウザーで動かします。

**いまは土台（M0）だけです。** 使うライブラリ、リレーへの接続、日本語の表示、コピーがブラウザーで動くかを確かめる画面が開きます。Zap の検証はまだできません。

- [仕様](docs/仕様.md)
- [用語集（ユビキタス言語）](docs/用語集.md)
- [画面イメージ](docs/visual-mock.html)（three.js の試作。値はすべて架空）

## 開き方

Unity 6000.7.1f1 と、その Web Build Support が要ります。Unity Hub を起動してから実行してください。

```powershell
powershell -ExecutionPolicy Bypass -File Tools/unity-ci.ps1 -Step build
powershell -ExecutionPolicy Bypass -File Tools/serve.ps1
```

`http://localhost:8123/` で開きます。

| すること | コマンド |
|---|---|
| Unity なしのテスト（.NET 10 以降） | `bash Tools/test.sh` |
| Unity の中でのテスト | `Tools/unity-ci.ps1 -Step test` |
| シーンとフォントを作り直す | `Tools/unity-ci.ps1 -Step scene` |
| NuGet の DLL を入れ替える | `Tools/NuGet/restore-nuget.ps1` |

シーンとフォントを作り直すときだけ、Windows に入っている Noto Sans JP（`NotoSansJP-VF.ttf`）を読みます。別の場所にあるときは、環境変数 `ZAPFLOW_FONT` で指定します。

## 構成

```
Domain ← Application ← ViewModel ← View
                     ← Infrastructure ← Platform.Web
Bootstrap がすべてを組み立てる
```

Domain、Application、ViewModel、Infrastructure は Unity に頼りません。

## ライセンス

[MIT](LICENSE)。使っているソフトウェアとフォントは [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) にあります。
