# ゲームオアシスのゲームサーバー選択画面

ゲームごとの画面を用意せず、プラットフォームの同じ画面・同じ操作処理を使用します。

## 所在と境界

| 所在 | 責務 |
| --- | --- |
| GameOasis.Shared/GameServerSelector | データ契約、選択・一覧ページ・追加・編集・複製・削除確認・並べ替えの状態 |
| GameOasis.Shared.Gui/GameServerSelector | 共通画面、ボタン、マウス・キーボード入力、clipboard の secret 保護、プロパティのページ切替 |
| GameOasis.Shared.Gui/UniversalForms | JSON 定義に応じたプロパティ入力欄の生成・描画・入力判定 |
| GameOasis.Storage/GameServerSelector | 汎用 JSON 保存。新しいゲームが固有の保存コードを書かないための JsonGameServerCatalog |
| OasisGo / OasisShogi の Application/GameServerSelector | 既存の保存形式と ID を保つデータアダプター。GUI は含めない |
| GameOasis.Gui/Integration/GameServers | ロビーから共通画面を開き、選択した ID をコネクターの接続画面へ渡す |

CGOS / CSA のロビー入口、接続画面から接続先一覧へ戻る操作は共通画面へ遷移します。SELECT は選択の確定だけです。ネットワーク接続やエンジン起動は行わず、その後の各コネクターの接続画面で明示的に操作します。接続中の背景対局は維持し、そのコネクターの接続先編集を禁止します。

## 新しいゲームの設定

`GameOasis.Shared/GameServerSelector/Examples/server-selector.json` が定義例です。定義の title と properties を設定し、UniversalForms の項目を記述します。標準の一覧列は DisplayName / Host / Port で、異なる ID を使う場合は nameField / hostField / portField で対応づけます。一覧列に secret を割り当てることはできません。

```csharp
var definition = GameServerCatalogDefinition.Parse(File.ReadAllText(definitionPath));
var catalog = new JsonGameServerCatalog(definition, privateCatalogPath);
var state = new GameServerSelectorSession(catalog);
var screen = new GameServerSelectorController(state);
screen.Accepted += server => OpenConnectorConnection(server);
screen.Closed += ReturnToLobby;
// 描画・入力は共通コントローラーへ委譲する。
```

接続先データは利用者の AppData 配下の *.local.json に置きます。定義 JSON と個人の値を同じファイルにしません。共通 JSON 保存では secret を含む値を保存するため、そのファイルを GitHub や配布 ZIP に含めないでください。定義例に個人のパスワードは含みません。

新しいゲームは同形式の保存を使えば、定義 JSON・保存先・選択結果の受取先を指定するだけで、独自のサーバー選択画面と編集処理を実装する必要はありません。既存形式を維持する場合だけ IGameServerCatalog を実装します。通信プロトコルと実際の接続処理は引き続きコネクターの責務です。

## 共通画面の操作

一覧は５件ずつ、プロパティは８項目ずつ表示します。ADD / EDIT / DUPLICATE / DELETE（確認あり）/ UP / DOWN / SELECT / LOBBY を共通化しています。IMPORT JSON はアダプターが対応している場合に表示します。CGOS の最低１件を残す制約、CSA の初期 Floodgate と空リスト保持は従来どおりです。

編集中の値は FormDraft が保持し、保存時に検証します。Tab / Shift+Tab で欄を移動し、Escape は編集中の欄を取り消し、次は編集画面を破棄します。secret 欄のコピー・切り取りを無効にし、表示は伏字にします。action 欄は直ちに ActionRequested を通知し、永続値には含めません。

保存先と接続先 ID を変更せず、エントリーやクライアント ID との関連を維持します。CSA の旧 JSON から取り込んだエンジン実行ファイル・引数・作業フォルダーは、接続先の編集・複製でも保持します。保存競合時は登録データを上書きせず、編集内容を残してメッセージを表示します。

旧コネクター画面の描画 API は互換性のため残っていますが、アプリの接続先選択の経路では呼びません。

## 検証

GameServerSelectorChecks は、ゲーム固有 GUI を持たない架空ゲームの JSON 定義からの利用、CRUD、複製、並べ替え、削除確認、選択イベント、接続中の変更禁止、ページ切替、保存競合、CGOS / CSA の互換アダプター、秘密値の扱い、即時 action を検証します。


## CGOS の既存レイアウトの継承

共通画面は調整済みの CGOS 接続先選択画面を基準とします。外枠 (230,126,1460,820)、左の LIST (270,242,650,560)、右の PROPERTIES (950,270,700,532)、右上の CANCEL / SELECT、左下の ADD / EDIT / DUPLICATE / DELETE / ORDER の位置を維持します。CSA も同じ配置を使います。

右のプロパティには選択中のサーバーを表示し、secret は伏字にします。６項目を超える場合は右側だけページ切替します。編集は CGOS と同じ中央の下線付きモーダルで UniversalForms を表示します。ORDER は編集を一時保持し、SAVE で確定、DISCARD で元に戻します。変更していない編集画面では CLOSE を表示し、保存せず閉じます。
