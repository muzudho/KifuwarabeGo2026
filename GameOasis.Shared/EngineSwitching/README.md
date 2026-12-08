# EngineSwitching

ゲームと通信プロトコルに依存しない、外部制御可能なエンジン系統切替です。
`EngineSwitchController` が選択・要求受付・プロセス起動・状態記録を担当し、標準入出力の解釈、オプション、対局開始の判断、終了処理は呼び出し側が担当します。

## 境界

- 共通実装: `GameOasis.Shared/EngineSwitching`。囲碁・将棋・GTP・USI の型やコマンドには依存しません。
- GTP 用アダプター: `OasisGo.Tools.GtpEngineSwitch`。EngineSlot の公開、子のオプション合成、仮起動から本起動への切替、GTP 応答の中継を担当します。
- USI 用アダプター: 隣の `OasisShogi` リポジトリーの `OasisShogi.Tools.UsiEngineSwitch`。共通の `EngineSwitchController` と JSON 契約を利用し、USI の初期化・EngineSlot の公開・オプション転送・応答中継・子プロセス終了を担当します。 [実装](https://github.com/muzudho/OasisShogi/tree/main/OasisShogi.Tools.UsiEngineSwitch)

## 利用例

```csharp
var controller = new EngineSwitchController(wrapperDirectory, Console.Error.WriteLine);
var preview = controller.Start(consumeRequest: false);
// プロトコルを使って能力を確認し、呼び出し側で preview.Process を終了・破棄する。
// 終了コードを取得できたら preview.WriteStatus("stopped", exitCode) を呼ぶ。

var selected = controller.Start(); // 外部要求を受け付けて起動するタイミングを呼び出し側が決める。
// selected.Process.StandardInput / StandardOutput で、そのエンジンのプロトコルを扱う。
```

`Start(fixedPrimary: 1)` はその起動だけを固定し、共通の primary と未処理要求を変更しません。仮起動も同様です。
`EngineLaunch` は Process、Primary、Executable、StatusPath と WriteStatus を公開します。子プロセスを自動停止しないので、呼び出し側で終了・破棄してください。状態記録の失敗は指定した診断コールバックへ通知します。診断先は省略できます。
同じルートの稼働状態は従来どおりラッパー PID ごとの記録であり、同一ラッパープロセス内で複数の子を独立追跡する仕組みではありません。

## 外部アプリとの互換契約

ルートはコンストラクターで明示します。既存の GTP アダプターは自身の配置フォルダーを渡します。

| ファイル | 役割 |
| --- | --- |
| engine-switch.json | primary（1～9）、engines（最大9個）の path と arguments |
| request-primary.json | 次回採用要求: `{"request-primary":2,"request-id":"update-001"}` |
| request-primary-result.json | requestId、accepted/rejected、選択結果 |
| switch-requests/ | 確保した要求と受付結果の履歴 |
| engine-status/<wrapperPid>.json | running/stopped、runningPrimary、enginePid、実行パス |
| engine-switch.lock | 同一ルートでの要求確保・設定更新の排他 |

JSON のフィールド、ファイル名、要求の確保、原子的な保存、未知の設定項目の保持は従来仕様を維持しています。外部要求の不正・対象ファイル不足・プロセス作成失敗では要求を拒否して従来系統を起動します。固定指定先の失敗では他の系統へ戻りません。
`accepted` は設定更新とプロセス作成の成功までで、通信応答やエンジンの健全性は保証しません。稼働状態には古い記録が残り得るため、利用時はプロセスも確認してください。

現在は従来の .NET 配布形式を維持し、指定 path の実行ファイルと同名の DLL / deps.json / runtimeconfig.json を必須とします。作業フォルダーは実行ファイルの所在フォルダーです。
このライブラリーは要求を定期監視せず、Start を呼んだときだけ読み取ります。対局途中か次局開始かの判断はアダプター側の責任です。

## GTP ラッパーの配布

ソースのプロジェクト名は OasisGo に移しましたが、既存登録との互換性のため EXE 名は `KifuwarabeGo2026.Tools.GtpEngineSwitch.exe` を維持しています。
更新時は dotnet publish の出力を一式配布してください。新たな依存ファイル `GameOasis.Shared.dll` も必要です。既存の設定・要求・状態ファイルを上書きする必要はありません。

## USI ラッパーの動作と配布

`usi` での能力確認は `consumeRequest: false` の仮起動で、未処理の切替要求を消費しません。`isready` を受けたときに仮プロセスを終了し、選択系統を本起動します。対局開始の境界はアダプターが決めています。

USI の `EngineSlot` は `auto` と `1`～`9` の combo です。`auto` は本起動時に外部要求を処理し、固定指定は共通の primary と未処理要求を変更しません。`isready` 後の変更は拒否します。実際に選ばれた子の `id name` 等を親へ返し、終了時は `quit`・終了待機・必要時の子プロセス停止と `stopped` の状態記録をアダプターが行います。

実行入口は `OasisShogi.Tools.UsiEngineSwitch.exe` です。GTP 用と同様に publish 出力を一式配布し、`GameOasis.Shared.dll` も含めてください。共通コントローラー自身が USI のコマンドを解釈するわけではありません。

## ローカル連続対局で使う場合

利用側は外部対局サーバーへのコネクターに限定されません。ローカル対局ランナーから、プロトコルに対応した切替ラッパーをエンジンとして起動する構成にも利用できます。ランナーが対局進行とルール判定を担当し、ラッパーが選択した子エンジンとの通信を中継します。

黒番・白番を同時に起動する場合は、それぞれ別のラッパープロセスにしてください。同一ルートでも `engine-status/<wrapperPid>.json` が分かれます。同じラッパープロセス内でコントローラーを二つ使うと状態記録先の PID が重なるため、黒白の独立管理には使えません。

エンジン本体の共有と、制御ルートの共有は別です。黒白などインスタンスごとに主系を独立させる場合は、各インスタンスに別の制御ルートを渡し、各 `engine-switch.json` の primary・切替要求・受付結果を分けてください。engines の path は同じ1～9系の配置先を参照できます。同一ルートを使う場合の primary と未処理要求は共通なので、独立した主系にはなりません。

外部要求を自動採用するタイミングは各ラッパーの本起動時です。対局中の子を交換せず、次局開始時に新しいラッパーと子を起動します。黒白で同じ系統を使う必要がある場合や、旧版と新版を比較する場合の系統固定・局単位の採用方針は、利用側で明示的に決めてください。

連珠へ導入する場合は `renju-json-v1` を扱うアダプターが別途必要です。この共通ライブラリーだけで連珠の hello/go や対局開始の境界が追加されるわけではありません。
