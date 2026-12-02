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

## 移行状況

今回の切り出しは共通基盤と既存エンジン画面の行描画・編集補助までです。CGOS / CSA の接続先画面、既存 GTP 定義 JSON のフォーマット、プロトコルへの変換は変更していません。次の段階で接続先登録を生成フォームへ移行できます。

UniversalFormsChecks で定義・型付き値の往復、必須・範囲・選択肢検証、読み込み失敗時の原子性、即時 action、秘密値の除外・伏字、既存 GTP 型の変換を検証します。
