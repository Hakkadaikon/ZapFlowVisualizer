# Zap Flow Visualizer

Nostr の Zap（NIP-57）を検証して3Dで見せる Unity + C# の Web アプリ。返信・コメント・コミット文は日本語で書く。

## 必ず守ること

- **言葉は用語集に合わせる**: 画面、仕様、コードの名前は `docs/用語集.md` が正。「使わない表記」はテストで弾く。表に無い語が要るときは、先に表へ足す。
- **利用者の鍵を扱わない**: `nsec` の受け取り・保存・送信・署名をしない。署名は `EphemeralSigner`（使い捨ての鍵）だけ。
- **確かめられないことを違反と言わない**: 通信の失敗や CORS は「判定不能」。
- **外部のデータを信用しない**: リレーの URL は `RelayUrl` を通す。
- **Web で動かないものを使わない**: `Task.Run`、`Task.Delay`、`ConfigureAwait(false)`、`ClientWebSocket`、`System.Net.Http`、スレッド。待つときは `IDelay`。
- **層**: Domain、Application、ViewModel、Infrastructure は Unity に頼らない。View は通信も解析もしない。
- **TDD**: Unity に頼らない層は、失敗するテスト → 実装 → 整理。
- **個人情報を入れない**: 個人情報、作業した PC の情報、鍵やトークンを、コード・文書・コミット・配布物に入れない。
- 終わったと言う前にテストを実行し、確かめていないことは「未確認」と書く。

## つまずきやすい所

- `ZapFlow.Application` という名前空間があるので、Unity の方は `UnityEngine.Application` と書く。
- 文言を足したら、`SceneBuilder.Build` でフォントを焼き直す。しないと新しい漢字が四角になる。
- シーンは手で直さず、`SceneBuilder` を直して作り直す。

決まりは `docs/仕様.md`。変えたら仕様も直す。コミットは Conventional Commits の接頭辞 ＋ 短い日本語の要約。公開（push、Pages）は頼まれたときだけ行う。
