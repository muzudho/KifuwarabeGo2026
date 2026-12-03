# UniversalForms v1

必須・任意の両方の項目を扱う、定義 JSON に基づくフォームです。名前は UniversalForms とし、エンジンや通信プロトコルを表す語を含めません。

## プロジェクト境界

- `GameOasis.Shared/UniversalForms`: 定義・JSON 解析・値の検証・編集補助・値 JSON・即時 action 通知。GUI と GTP/USI/CGOS/CSA への依存はありません。
- `GameOasis.Shared.Gui/UniversalForms`: 型に応じた行の描画と生成フォームの入力判定。Shared と StationeryUI.MonoGame を参照し、ホスト GUI を参照しません。
- 既存の GTP 項目型は `ToFormField()` で変換します。エンジン画面は共通の描画・編集補助を使用します。発見・GTP 送信・固有の既定項目・保存先は既存アダプター側に残します。

## 定義 JSON

`GameOasis.Shared/UniversalForms/Examples/server.form.json` が実例です。ルートに `schemaVersion: 1`、`id`、`fields` を持ちます。各項目は一意の `id`、`label`、`type` を持ちます。

型は `boolean` / `integer` / `enum` / `string` / `file` / `action`。`defaultValue` は編集状態に合わせた文字列です。`minimum` / `maximum`、`maximumLength`、`choices`（value / isEnabled / disabledReason）、`required`、`readOnly`、`secret` を指定できます。必須項目の初期値が空でもフォームを開けますが、submit / invoke では検証します。

値 JSON は `{ "schemaVersion": 1, "formId": "server-destination", "values": { "host": "example.org", "port": 4081 } }`。整数・真偽値は JSON の数値・真偽値で返し、未入力の任意整数・真偽値は null とします。読み込みは全項目を検証してから一括反映します。action は値に含めません。

## 生成とイベント

```csharp
var definition = FormDefinition.Parse(File.ReadAllText(path));
var session = new FormSession(definition);
var view = new UniversalFormView(session);
session.Message += message => SendJson(message.ToJson());
view.EditRequested += field => OpenEditor(field, session.GetValue(field.Id));
// エディター確定時に session.SetValue(field.Id, text, out error)。
// ホストの Begin/End の内側で view.Draw(...)、クリック時に view.Click(...)。
```

UniversalFormView はページ単位の行を生成します。Page / PageCount でホストがページ切替 UI を配置できます。真偽値はクリックで切り替え、action は即座に `invoke` メッセージを通知します。文字列・整数・選択肢・ファイルの編集は EditRequested でホストの入力サービスへ委譲します。ライブラリーはネットワーク送信や外部プログラムの起動を行いません。

メッセージは schemaVersion / kind（submit または invoke）/ formId / requestId / actionId / values を持ちます。action は保存・再起動時に再実行せず、クリック１回につきイベント１回です。受信側で requestId に対応する結果・エラーを扱ってください。既存エンジン画面の予約実行は互換アダプター側に残り、即時送信へ変更していません。

secret は表示を伏せ、JSON・通知では既定で除外します。認証のため必要な場合だけ `includeSecrets: true` または `IncludeSecretsInMessages = true` を明示します。その JSON をログへ出さない責任は通信アダプター側にあります。secret は暗号化保存を意味しません。

## ゲーム間で共用する GUI の移行状況

対象は複数のゲームで共用できる GUI のまとまりです。囲碁固有のコミ・ルール・盤サイズ・持ち時間の編集、盤面、棋譜、評価グラフは対象外です。インストーラーの内部管理 UI も今回の対象に含めません。

| GUI | 定義の所有元 | 使用する共通機構 |
| --- | --- | --- |
| CGOS 接続先選択・編集 | OasisGo.Connectors.Cgos.Application/UniversalForms | ServerDestinationList / UniversalFormEditor / 共通の入力検証 |
| CSA 接続先選択・編集 | OasisShogi.Connectors.Csa.Application/UniversalForms | 同じ一覧・生成エディター・入力判定 / FormDraft |
| CGOS 接続時の認証情報 | OasisGo.Connectors.Cgos.Gui/UniversalForms | 資格情報の項目定義と伏字表示 |
| 共通エンジン登録 | GameOasis.Shared/EngineSelector/Forms | JSON から４項目を生成する UniversalFormEditor |
| エンジンオプション | 既存のエンジン定義を ToFormField で変換 | FormRowRenderer / FormEditing（前段階で移行済み） |
| エントリー登録・クライアント認証情報 | GameOasis.Gui/UniversalForms | FormFields / FormChoiceButtons / secret 表示・明示的な表示切替 |
| ゲーム共通のアプリ保存先・設定ファイル | GameOasis.Gui/UniversalForms | パス項目定義と FormFields |

定義 JSON は所有プロジェクトの EmbeddedResource です。FormResources が読み込みます。ホストの座標と書式を FormEditorLayout で渡すことで、CGOS と CSA は同じ生成エディターを使用します。UniversalFormEditor.Hit も同じ定義・配置を使うため、描画とクリックの対応が一致します。キーボード、IME、ファイル・フォルダーのダイアログはホストの入力サービスへ委譲します。

FormDraft は編集中の不完全な文字列を保持します。空欄や途中の数値入力を拒否せず、保存時に一括検証します。CSA の編集中データは FormDraft が所有し、既存 Draft 配列の呼出元にも互換性を保っています。

接続先 ID、既存の保存 JSON 形式、保存場所、ログイン情報、プロトコル起動処理は維持します。ホスト名の空白・制御文字、CSA の認証文字種、Wi-Fi SSID のバイト数などのプロトコル固有検証は所有モジュールに残します。UniversalForms はサーバー接続やエンジン起動を行いません。

UniversalFormsChecks に加え、CommonFormsChecks で両ゲームの定義、同じ生成エディターの入力判定、数値検証、型付き値、伏字と表示切替、CSA の保存互換性と検証失敗時の保存保持を確認します。


## プラットフォームの画面としての提供

接続先選択は部品の共有から進み、GameOasis.Shared.Gui/GameServerSelector の同じ画面と操作処理へ一本化しました。プロパティ部分で UniversalForms を使います。新しいゲームが設定する定義・保存先・接続結果の受取先は [GameServerSelector.md](GameServerSelector.md) を参照してください。

エンジン選択画面も `GameOasis.Shared.Gui/EngineSelector` を使用し、プロパティの定義と値を UniversalForms として渡します。詳細は [EngineSelector.md](EngineSelector.md) を参照してください。
