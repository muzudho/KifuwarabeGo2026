# Kifuwarabe Go 2026 v4.5.2

- 共通 EngineSelector による一覧・プロパティ・USE のエンジン選択を提供します。
- コネクター GUI を外部パッケージから読み込む共通 API v1 を追加しました。メニュー・入力・描画・接続一覧・別ロビーへの設定コピーを共通サービスとして提供します。
- CSA / 将棋の画面と接続処理を OasisShogi リポジトリーへ移しました。本体のビルド・配布物には将棋 DLL を含めません。囲碁は引き続き同梱します。
- CSA Connector v1.5.0 は共通 EngineSelector を使い、左右ボタンによる切替を SELECT ENGINE... に置き換えます。

## 更新方法

本体はインストーラーから v4.5.2 へ更新し、CSA Connector はコネクター登録の「バージョン更新」から v1.5.0 へ更新してください。両方を更新し、ロビーを再起動してください。
GUI情報のない旧CSAパッケージを使う場合は、対応パッケージへの更新案内が表示されます。旧本体も更新してください。
CSA Connector: https://github.com/muzudho/OasisShogi/releases/tag/csa-connector-v1.5.0

Installer / Launcher（旧クライアント互換）/ GUI / Engine とSHA-256を添付します。CGOS Connector v1.2.0 と、更新済み本体を含む囲碁一体型ZIPも添付します。

## 検証

Release ビルド、既存のリリース用スモークテスト、外部 GUI パッケージの実ロードと共通選択画面、汎用コネクター登録、独立ロビー・個人設定コピーを検証しました。本体の配布物に将棋 DLL がなく、CSAパッケージに GUI が含まれることを確認しました。
個人設定・認証情報・ログを配布物に含めません。公開対局サーバーへの試験接続は行いません。