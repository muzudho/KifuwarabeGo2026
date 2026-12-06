# Kifuwarabe Go 2026 v4.6.0

- トーナメントルールの選択・追加・編集・複製・削除・並べ替えを GameOasis.Shared / GameOasis.Shared.Gui へ共通化しました。ゲーム固有の入力欄は Universal Forms 定義から表示します。
- 囲碁の設定型・JSON互換処理・フォーム定義・初期ルール３件を OasisGo.TournamentRules に分離しました。既存の設定ファイル・ID・持ち時間・並び順を引き継ぎます。
- ロビーに［ローカルアプリ登録］を追加しました。外部の local-app.json を登録すると、アプリごとのカードが現れます。
- OasisShogi Local Match v1.0.0 を登録すると、ロビーから［将棋ローカルマッチ］を起動できます。登録済みエンジン・コンピューターのエントリー・オプションを渡します。ログイン名やパスワードは渡しません。
- 外部アプリは独立したウィンドウで動き、同じロビーからの重複起動を抑止します。既存のリモート接続はそのまま続行できます。

## 更新方法

先にインストーラーでゲームオアシス本体を v4.6.0 に更新し、接続を終了してからロビーを再起動してください。
将棋ローカルマッチは別途 ZIP を解凍し、［ローカルアプリ登録］で local-app.json を選びます。将棋の処理・DLL は本体へ同梱しません。
OasisShogi Local Match: https://github.com/muzudho/OasisShogi/releases/tag/local-match-v1.0.0
CGOS Connector は v1.4.0、CSA Connector は v1.6.0 をそのまま利用できます。

Installer / Launcher（旧互換）/ GUI / Engine と SHA-256、CGOS Connector v1.4.0、更新済み本体を含む囲碁一体型 ZIP を添付します。

## 検証

Release ビルド、リリース用スモークテスト、旧囲碁設定との互換性、共通画面と独立ロビー、外部アプリ登録・カードID別起動・実子プロセスとのJSON受け渡しを検証しました。配布ZIPのSHA-256、同梱バージョン、個人設定・認証情報・ログおよび将棋DLLの非同梱を確認しました。