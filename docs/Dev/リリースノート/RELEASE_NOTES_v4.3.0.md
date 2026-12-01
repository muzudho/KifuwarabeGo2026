# Kifuwarabe Go 2026 v4.3.0

コネクター登録を追加し、CGOS接続を同梱・外部配布のコネクターとして管理できるようにしました。

- ホームの［コネクター登録］でCGOSコネクターを追加・削除できます。除外した状態は再起動後も保持し、再追加できます。
- ［REGISTER EXE...］で解凍したコネクターの.exeを選ぶと、隣のconnector.jsonを検証して登録します。同じIDの再登録は実行先の更新になります。
- CGOSの接続開始には登録された実行ファイルを使用します。登録時のプログラム実行は行いません。
- コネクターを削除しても接続先・エントリー・認証設定は残ります。接続中の登録変更は防止します。
- CGOS Connector単体と、囲碁GUI・エンジン・ランタイムをまとめた一体型ZIPの配布手順を追加しました。

## インストーラーから更新する方へ

既存のインストーラーで［CHECK GUI + ENGINE UPDATES］を実行して、GUIとEngineをv4.3.0へ更新してください。CGOS接続中の場合は先に接続を終了してください。
初めて導入する場合は、Installer ZIPをすべて解凍して KifuwarabeGo2026.Installer.exe を起動してください。
Installer、旧Launcher互換、GUI、旧Gui互換、EngineのZIPとSHA256ファイルを配布します。
利用者の認証情報や既存設定は配布物に含めません。

CGOS Connectorの単体・囲碁一体型パッケージは、独立したCGOS Connector v1.0.0のReleaseからも取得できます。