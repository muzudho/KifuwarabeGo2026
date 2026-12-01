# Kifuwarabe Go 2026 v4.3.1

CSA Connector の登録・起動に対応し、未対応のコネクターを登録したときに GUI が強制終了する問題を修正しました。

- ［コネクター登録］の［REGISTER EXE...］から、CSA Connector の実行ファイルと隣接する connector.json を検証して登録できます。
- 登録するとホームに［CSA コネクター］が現れます。［CONFIG FILE...］で個人設定の *.local.json を選び、［CHECK CONNECTION］で接続確認、［START MATCH］で１対局を開始できます。
- ［STOP］またはアプリ終了で接続を停止します。CSA 通信と USI エンジンの実行は OasisShogi の外部コネクターが担当します。
- 未対応・不正なマニフェストを選んだ場合は画面にエラーを表示し、アプリを終了しません。登録失敗の理由は操作ログにも記録します。

## インストーラーから更新する方へ

既存のインストーラーで［CHECK GUI + ENGINE UPDATES］を実行して、GUI と Engine を v4.3.1 へ更新してください。接続中の場合は先に終了してください。
初回導入では Installer ZIP をすべて解凍し、KifuwarabeGo2026.Installer.exe を起動してください。

CSA Connector は別途 [OasisShogi の CSA Connector v1.0.0](https://github.com/muzudho/OasisShogi/releases/tag/csa-connector-v1.0.0) からダウンロードして解凍してください。接続設定はコネクターの README を参照してください。
この画面は接続の起動と状態表示を担当します。将棋盤 GUI のアタッチメントは今回の更新には含みません。

Installer、旧 Launcher 互換、GameOasis.Gui、旧 Gui 互換、Engine の ZIP と SHA-256 を配布します。個人の接続設定・認証情報は含めません。
