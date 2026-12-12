# ロビーの外部ローカルアプリ

GameOasis.Shared/LocalApplications が local-app.json、登録カタログ、起動要求 JSON の仕様を提供する。
ロビーは登録済みアプリを動的なカードとして表示する。将棋の名前・型・ルール・DLL を本体へ追加しない。

## 登録と起動

ロビーの［ローカルアプリ登録］でパッケージの local-app.json を選ぶ。同じ ID の再登録は配置先を更新する。
カタログは LobbyDataDirectory.Root/local-applications.local.json。別ロビーの設定コピーにも含める。
定義は schemaVersion=1、id、title、caption、パッケージ内の相対 executable を指定する。exe / dll に対応する。
アプリは --game-oasis-launch <request JSON path> を受け付ける。空白を含むパスも ArgumentList で渡し、シェル文字列へ連結しない。

起動要求 LocalApplicationRequest は schemaVersion、requestId、エンジンの登録情報、コンピューターのエントリーとオプションを含む。
ログイン名・パスワード・接続先・アイデンティティは含めない。プロトコル確認履歴は登録の現在の起動設定に有効なものだけ渡す。
エンジンの相対パスはロビーの実行フォルダー基準で絶対化する。アプリ側が対応プロトコルを選別し、起動時に確認する。
JSON は LocalApplications/Sessions/<ロビーID>/<要求ID>.local.json に置く。受信側が読み込んだあと削除できる一時ファイルである。
未消費ファイルは、ロビー内で当該アプリを再起動するとき、または終了済みの子のハンドルを破棄するときに削除する。

同じロビーから同じアプリの重複起動を抑止する。起動したアプリは独立したウィンドウで動き、ロビーを閉じても継続する。
リモート接続の開始・停止や接続状態には影響しない。登録一覧のスナップショットを起動時に渡すため、登録を変えた場合はアプリを開き直す。

## 棋譜保存場所一覧

棋譜を保存する外部プレイルームは、ロビーの［設定］から開く［棋譜保存場所一覧］に、`local-app.json` の任意項目 `gameRecordDirectory` で保存場所を通知できる。絶対パスとマニフェスト基準の相対パスに対応する。固定の場所がない場合は空文字列を指定し、通知しない場合は項目を省略する。ロビーは一覧を開くときに定義を読み直す。

ロビー側の保存候補は `LobbyDataDirectory.Root/play-room-record-folders.local.json` にプレイルーム ID ごとに保存する。保存経路への適用は今後の対応とする。既存の共通 SGF フォルダーは一覧上部から変更できる。

## OasisShogi

OasisShogi の local-app.json が［将棋ローカルマッチ］を定義する。
同リポジトリーの scripts/Publish-LocalMatch.ps1 -Register はアプリ配置と利用者カタログへの登録を行う。
受信したエントリーの引数・作業フォルダー・オプションを共通 EngineSelector に投影する。囲碁専用と確認済みのものは選べない。
将棋のトーナメントルール・画面・USI 対局はすべて OasisShogi が所有する。

## 検証

Portability の --local-applications で登録・再登録・削除、ID 別ロビーカード、実子プロセスへの空白入りパス受け渡し、パッケージ外の実行ファイル拒否を検証する。
OasisShogi の --local-checks は登録情報の投影・オプション・プロトコル選別と既存の対局処理を検証する。
