# コネクターのモジュール境界

## CGOS（OasisGo）

| プロジェクト | 所有するもの |
| --- | --- |
| OasisGo.Connectors.Cgos.Application | 接続先プロフィール、正規化、一覧操作、保存インターフェース、画面のフロー型 |
| OasisGo.Connectors.Cgos.Gui | 接続先登録・接続の２画面、描画、ボタン配置、ICgosScreenState |
| OasisGo.Connectors.Cgos.Protocol | CSA と独立した CGOS 通信、通知、状態機械 |
| OasisGo.Connectors.Cgos.Host | 外部プロセスとしての CGOS コネクター |

CGOS の画面はホスト GUI を参照しません。ホストの GoAppSession が ICgosScreenState を実装し、エントリー編集・エンジン選択などの共通 UI は CgosSharedUi のコールバックで渡します。
接続先の既存保存先は、ホストの ApplicationSettingsCgosConnectionStore が保存インターフェースへ適合させます。登録 ID、保存キー、connector.json と公開済み実行ファイル・DLL 名は維持しています。
共通アプリケーション層は CGOS モジュールを参照しません。囲碁の組み立てを担当するロビー・ホスト側が明示的に参照します。
囲碁盤・ルール・対局進行の Reference.* プロジェクトは今回の CGOS 切り出しとは別に、既存配置で維持しています。

## CSA（OasisShogi）

| 所在 | 所有するもの |
| --- | --- |
| ゲームオアシス内の OasisShogi.Connectors.Csa.Application | 接続先一覧・編集状態・エントリー解決・外部コネクター起動制御 |
| ゲームオアシス内の OasisShogi.Connectors.Csa.Gui | 接続先登録と接続の画面 |
| OasisShogi リポジトリーの connectors/CsaConnector | CSA 通信と USI エンジン起動の実装、.exe と connector.json |

初回は Floodgate（wdoor.c.u-tokyo.ac.jp:4081、ログイン名 KifuwarabeMaple）を登録します。専用のパスワードを生成し、他サービスと共用しません。
接続先一覧の保存先は `%LOCALAPPDATA%/OasisShogi/CsaConnector/connections.local.json` です。削除した接続先は再起動しても復活させません。

### 使い方

1. コネクター登録で CSA コネクターを登録して、ホームの CSA コネクターを開きます。
2. 接続先登録で ADD / EDIT / DUPLICATE / DELETE を操作します。DELETE は確認してから実行します。IMPORT JSON... では旧 *.local.json を取り込めます。
3. CONNECT... から接続画面へ進み、登録済みコンピューターエントリーを PREV / NEXT で選びます。
4. CHANGE IDENTITY で、そのエントリーに属するクライアント ID を選べます。接続先 ID が空か、選択中の接続先と一致するものだけを候補にします。接続先に保存したログイン情報も選べます。
5. CHECK CONNECTION はエンジンを起動せずログイン・ログアウトのみ行います。START MATCH は選択したエントリーのエンジンで１局対局します。
6. STOP かアプリ終了で接続を停止します。BACK で画面を離れただけでは停止しません。

エントリーのエンジン ID から実行ファイル・引数・作業フォルダーを取得します。共通登録時には GTP/USI を調べず、CSA 対局の開始時に USI エンジンとして起動します。囲碁の登録既定オプションを USI へ流用しません。
旧 JSON に書かれたエンジンは取込後も明示的な選択肢として残ります。
実行時には専用の Sessions/*.local.json を生成し、完了後にこの GUI が生成したファイルだけを削除します。認証情報やパスワード入力を操作ログに記録しません。
CSA Connector 1.0.0 でも、引数なし・実行ファイルのフォルダーを作業場所とする通常の起動は可能です。独自の引数・作業フォルダー・USI オプションには 1.1.0 の engine-launch-settings capability が必要です。未対応時は画面にエラーを表示します。

### 検証

ConnectorModuleChecks はホスト GUI への逆参照がないこと、Floodgate 初期登録、削除保持、繰り返し CRUD、旧設定取込、エントリー・認証解決を確認します。
OasisShogi 側の UsiLaunchChecks は、JSON から引数・相対作業フォルダー・USI オプションを読み込み、実際の子プロセスへ渡ることを確認します。

## 接続の寿命と複数ロビー

共通の RemoteConnectionRegistry が、表示中の画面とは別に CGOS（通常・練習・管理）と CSA の接続を保持します。CGOS の受信状態はロビーや CSA 画面でも更新されます。背景の対局開始・終了通知は表示中の画面を切り替えません。

- 接続画面の LOBBY で、接続したままホームへ戻れます。
- ホームの「接続状況」から接続先・エントリー・状態・手数を確認し、接続画面または観戦へ戻れます。CSA の WATCH GAME は読み取り専用の将棋盤です。
- DISCONNECT は選択した接続だけを、確認後に終了します。このロビーを閉じると、このロビーが起動したコネクターを終了します。他のロビーの接続は終了しません。
- 現在は通常 CGOS と CSA を各１接続、従来の CGOS 練習・管理接続を別枠で管理します。

ホームの「別のロビーを開く」は、現在の登録情報をコピーした別設定のプロセスを起動します。接続は自動開始しません。コピー先は `%LOCALAPPDATA%/KifuwarabeGo2026/LobbyInstances/<固有ID>` で、エンジンの実行ファイルと作業フォルダーの参照を維持します。認証情報はこの個人用設定フォルダーにコピーします。稼働中のセッションファイルと既存ログはコピーしません。ログ・棋譜・スクリーンショットの保存先も別になります。

開発用起動では `--data-directory <絶対パス>`、または `GAMEOASIS_DATA_DIRECTORY` で設定ルートを指定できます。指定したロビーの CSA 接続先は `<設定ルート>/CsaConnector/connections.local.json` に置きます。引数指定は環境変数より優先します。

同じ設定を使って直接２重起動した場合も、設定保存にはファイル単位の競合検出を行います。他のロビーが変更した内容を古い内容で上書きしません。競合時は設定を再読み込みしてから編集します。通常の開発には、設定を分離する「別のロビーを開く」を使います。

RemoteSessionChecks は２接続の状態更新、片方だけの切断、古い切断操作の無効化、別ロビー用設定の複製、保存競合検出、および実際の２子プロセスの独立した終了を検証します。画面の描画確認用データは模擬データです。実サーバーへの新しい対局申込は検証に含めません。
