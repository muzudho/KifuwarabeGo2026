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
