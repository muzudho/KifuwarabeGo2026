# トーナメントルールの共通モジュール

`GameOasis.Shared/TournamentRules` はゲームに依存しない定義、値、カタログ契約、編集セッションを提供する。
`GameOasis.Shared.Gui/TournamentRules` は一覧・選択・追加・編集・複製・削除・並べ替えと Universal Forms による入力を担当する。
選択画面は従来の一覧とプロパティの二列配置・六行の一覧を引き継ぐ。選択結果は `TournamentRuleController.Accepted` から呼び出し元へ返す。

## ゲーム側が提供するもの

`ITournamentRuleCatalog` に定義 (`TournamentRuleDefinition`)、読込、初期値、保存、必要な固有検証を実装する。
`Properties` は Universal Forms の `FormDefinition`。共通側は項目名やゲームルールの意味を解釈しない。
値は `TournamentRuleEntry` の ID と文字列辞書で受け渡せるため、標準 JSON シリアライザーで転送できる。
保存は一式で渡す。失敗時は例外を返し、編集画面を保持する。編集中に他から変更され得るストアは競合検出を実装する。
`StorageRequested` はファイルを開く要求、`ActionRequested` は Universal Forms の即時アクション通知。実際の処理は呼び出し元が担当する。

## 囲碁の実装

`OasisGo.TournamentRules` が囲碁の型・JSON 変換・既定値と `Forms/go-tournament.form.json` を所有する。
ルール種別、盤サイズ、コミ、持ち時間、手数上限を定義する。コミの 0.5 刻みなどの意味を伴う検証も囲碁側で行う。
`GoTournamentRuleCatalog` は保存処理を注入して利用する。ホストの ApplicationSettings、GoAppSession、描画型には依存しない。
初期ルール三件は `Defaults/tournament-rules.json` から提供する。古い `default-settings.json` に含まれる `TournamentRuleSettings` の上書き指定は引き続き読める。

既存の利用者設定は移動・書き換えず、同じ ApplicationSettings ファイルの TournamentRules 配列を使う。
ID・順序・表示名、旧 MainTimeMinutes/MainTimeSeconds と現行 TimeControl.Main の読込互換性を維持する。
一覧を開いただけでは保存も選択反映もしない。SELECT で適用する。追加などを保存したあと CANCEL した場合は元の選択 ID を維持し、削除済みなら先頭へ戻す。
囲碁の盤面へ適用する橋渡しは `Integration/TournamentRules/Game1.TournamentRules.cs` に置く。
準備画面のインライン編集とその旧補助型は囲碁アダプターとして残るが、トーナメント選択からの追加・編集・削除・並べ替えは共通画面を使う。

将棋側は OasisShogi.LocalMatch が同じ契約へ独自のフォームと保存先を渡す。ロビーとの接続は LocalApplications.md を参照。新しい時間方式を囲碁へ追加する変更は別途行う。

## 検証

Portability テストの `--tournament-rules` は共通操作、囲碁の旧 JSON・時間・ID の互換性、コミ検証、保存競合を確認する。
囲碁の項目を持たない将棋用テスト定義でも、同じセッションとコントローラーを利用する。
