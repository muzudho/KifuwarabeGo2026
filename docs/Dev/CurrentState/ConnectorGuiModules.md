# 外部コネクター GUI の境界

プラットフォームの本体・ソリューション・配布物は OasisShogi のプロジェクトや DLL を参照しません。囲碁は従来どおり同梱ですが、将棋のCSA画面・接続処理・USI切替ラッパー・専用テストは隣の OasisShogi リポジトリーで管理します。CSA/USI の空のアダプター枠も移動しました。

## 依存方向

- GameOasis.Shared/Connectors: コネクターごとに別ロビーへコピーするファイルの契約。
- GameOasis.Shared.Gui/Connectors: IConnectorGuiModule、ホストが渡す汎用サービスと値、パッケージのロード。特定のゲーム・プロトコル・ホストGUIを参照しません。
- GameOasis のホスト: 登録済みパッケージからメニューを作り、選択画面・入力・描画・接続一覧・設定コピーをサービスとして提供します。将棋クラスを直接呼びません。
- OasisShogi: CSAの接続先・資格情報・エントリー選択・USI設定・棋譜表示を所有し、共有の GameServerSelector / EngineSelector / UniversalForms を利用します。

## マニフェスト

connector.json へ次の任意項目を追加します。assembly は同じフォルダーのDLL名、type は引数なしコンストラクターを持つ IConnectorGuiModule 実装です。

```json
"guiModule": {
  "apiVersion": 1,
  "assembly": "SampleConnector.Gui.dll",
  "type": "SampleConnector.Gui.ConnectorModule"
}
```

GUIは明示登録したコネクターパッケージから読み込みます。API版・DLL名・実装インターフェース・コネクターIDを検証します。パスによるパッケージ外参照を拒否します。各モジュールのロードコンテキストは分離し、プラットフォーム契約・MonoGame・StationeryUIはホストと同じアセンブリーを共有します。これは実行権限の隔離ではありません。
登録のプロトコル名を列挙型に固定せず、transportは `game-oasis.<protocolの小文字>-stdio.v<整数>` と対応させます。

GitHub Releases から更新するパッケージは、`connector.json` の `updateSource` に `repository`（所有者/リポジトリ）、`tagPrefix`、`packageName` を指定します。ロビーは初回登録時にその配布元を保存し、自動更新では同じ配布元を使います。配布元を変えるときは手動で登録し直します。項目を持たない既存の CGOS・CSA パッケージには旧配布元の互換データを使います。

## ライフサイクル

Initialize はGUIサービスと接続一覧の読取/停止/破棄コールバックを登録します。画面の Open / Hide と接続の寿命は別です。ロビーへ戻っても接続は続きます。実行開始時はホストの CanStart と Started を使い、既存の run ID による停止対象の保護を維持します。
接続状態 Phase は Ready / Waiting / Playing / Stopping / Finished / Disconnected / Error。認証情報はUIメタデータに入れず、必要なサービス値として渡します。ConnectorIdentity の診断文字列は秘密値を含めません。
ProfileFiles が列挙する個人設定だけを別ロビーへコピーします。セッション・ログ・実行ファイルをコピーせず、コピー先がロビーのフォルダーから外れる指定は拒否します。

## 配布・互換

本体のリリースに将棋DLLを入れません。CSA Connector は OasisShogi 側でGUI DLLを含む一式を publish して配布します。新しい本体でCSA画面を使うには、guiModule を含む対応パッケージが必要です。GUI情報のない登録は、対応パッケージへの更新案内になります。
ロビーは、更新したコネクターの GUI だけを動作中に差し替えます。対象コネクターの接続終了後に画面と接続コールバックを外し、旧 DLL のアンロードを開始して新版を読み込みます。更新の保存または新版の初期化に失敗した場合は、登録を保持して旧 GUI の再読み込みを試みます。ほかのコネクターの接続はそのまま続きます。

CGOS の配布パッケージは通信 EXE と画面 DLL を含みます。ロビーはパッケージのマニフェストから CGOS の描画とボタンを読み込みます。画面を含まない旧パッケージには同梱の CGOS 画面 DLL を使います。現行の Go セッションが画面の遷移、入力の処理、接続の状態を渡します。

## 検証

本体ソリューション単独のビルドと将棋DLLを含まないpublish、ロビー・汎用登録・共通フォーム・共通エンジン/サーバー選択・独立ロビーの検証を実施します。
CSA固有の検証は OasisShogi.Tests.GameOasis へ移しました。完成したCSAパッケージの実ロードから、サーバー選択、EngineSelector、USE、Escape、入力の終了、画面を閉じても接続を起動しないこと、API/パス検証、個人設定の分離を検証します。GPU描画と実サーバーへの接続はこの移設テストでは行いません。
## 登録変更の接続判定

コネクター登録の更新・削除・登録先差替えは、対象の登録IDに属する接続だけで可否を判定します。外部GUIの RegisterConnection はホストが所有者IDへ関連付け、同じコネクターの複数接続をまとめて保護します。CGOSの本接続・練習・管理接続も同様です。
別コネクターの接続は変更を妨げません。切断処理の完了前は Running が先に false になっても変更を許可しません。更新のダウンロード完了時にも対象IDを確認し、途中で対象が再接続していたら登録先を切り替えません。実行ファイルからの登録は、読み取ったマニフェストのIDを確認して既存の使用中登録への差替えを防ぎます。
