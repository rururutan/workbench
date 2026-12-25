# RLauncher の構成と使い方

## ビルド

.NET 10 (またはそれ以降) の SDK が必要です。

```powershell
dotnet build .\RLauncher.slnx -c Release  # 両アプリとテスト
dotnet build .\src\Launcher.csproj        -c Release   # メイン (メニュー)
dotnet build .\src\LauncherTray\LauncherTray.csproj -c Release   # 常駐トレイ
# 実行:
#   src\bin\Release\net10.0-windows\Launcher.exe
#   src\LauncherTray\bin\Release\net10.0-windows\LauncherTray.exe
```

## 実行ファイルのアイコン

両プロジェクトの `ApplicationIcon` は [RLauncher.ico](src/Assets/RLauncher.ico) を参照します。
16、20、24、32、40、48、64、96、128、256 px の画像を収録しています。
通常のビルドには生成済みのファイルを使います。デザインを変更する場合は
[BuildIcon.ps1](src/Assets/BuildIcon.ps1) を編集し、Windows で次のコマンドを実行してから再ビルドしてください。

```powershell
pwsh -STA -File .\src\Assets\BuildIcon.ps1
```

`launcher.ico` と `iconPath` は起動中の表示を変更します。エクスプローラーには exe に埋め込んだアイコンが表示されます。

## テスト

Windows 上で次のコマンドを実行します。テスト専用の実行ファイルを使用し、失敗時は終了コード 1 を返します。

```powershell
dotnet run --project .\src\Tests\Launcher.Tests.csproj -c Release -- .\samples\launcher.json
dotnet run --project .\src\Tests\Launcher.Tests.csproj -c Release -- --ui
```

通常は設定、ホットキー、移動と循環防止、画面配置の計算を検証します。
`--ui` ではテスト用の親・子メニューを表示し、各150項目のスクロール後の挿入位置、カテゴリへの移動、画面端の配置も確認します。
混在DPIの計算テストでは各画面の倍率を指定します。実際のモニター切り替えに伴うWindowsの倍率選択は対象外です。

## 操作方法

| 操作 | 挙動 |
|---|---|
| 項目の **左クリック** | プログラムを起動。成功したらメニューとフライアウトを閉じます |
| 項目の **右クリック** | 再設定ダイアログを開く (既存の値が事前入力済み) |
| カテゴリ行のホバー（全階層） | Windows のメニュー表示待ち時間の後に子メニューを開く。別のカテゴリでは切り替え、通常項目では子メニューを閉じる |
| カテゴリ行の **左クリック** | 子項目一覧の **フライアウト子ウィンドウ** を行の右側に開く (画面端では左側に反転)。OS サブメニュー風: **1 つの行から開いたフライアウトは 1 つまで** (別のカテゴリ行を開くと前のフライアウトは閉じる) |
| カテゴリ行の **右クリック** | カテゴリ設定 (名前変更) ダイアログを開く |
| フライアウト内のカテゴリ行 | 左クリック = ネストしたフライアウト (兄弟は自動的に閉じる)、右クリック = 名前変更 |
| メニュー / フライアウト開いたまま**外側 (デスクトップ等) をクリック** | メニューとフライアウトを閉じる |
| フライアウトの `Esc` | 一階層戻る |
| `↑` / `↓` | 項目の選択移動（端で折り返す） |
| `Enter` | 選択項目を起動 (カテゴリならフライアウトを開く) |
| `Right` (メニュー、カテゴリ選択時) | フライアウトを開く (左クリックと同じ) |
| `Left` (フライアウト内) | フライアウトを閉じて親に戻る (OS コンテキストメニューの操作) |
| `Delete` | 選択項目を削除 (確認ダイアログ付き) |
| `Esc` (メインメニュー) | メニューを閉じる |
| 最下段の空欄を右クリック | 「項目を追加」「カテゴリの追加」から選択。子メニューではそのカテゴリ内に追加 |
| エクスプローラー・デスクトップからファイルをドラッグ | メニューを表示してからドラッグ。通常行は挿入線の位置、カテゴリ行はその中の末尾、最下段の空欄は現在の階層の末尾に登録。複数選択可。ショートカットは .lnk 自体を参照 |
| 項目・カテゴリを左ボタンでドラッグ | カテゴリ上で少し待つと子メニューが開きます。そのまま子メニューへ移動し、青い線の位置で離すと移動します。最下段の空欄は末尾、Esc はキャンセルです。 |

同梱版は LauncherTray の起動時にメニューとアイコンを準備し、閉じた後も非表示で待機します。常駐を終了するにはトレイの右クリックメニューから「終了」を選びます。Launcher.exe を単独で起動した場合はメニューを閉じると終了します。

変更はすべて `launcher.json` に自動保存されます。

「項目を追加」または項目の右クリックで開く設定画面から「インストール済みアプリから選択…」を押すと、Windows のアプリ一覧を名前やアプリ ID で検索できます。「選択」またはダブルクリックで名前・起動先・引数を入力し、「OK」で保存します。アイコン画像欄を空にすると Windows からアイコンを取得します。

## サンプル設定

- [launcher.json](samples/launcher.json) にサービス管理、Windows 設定、電卓の例があります。既存の設定に追加する場合は必要な項目だけを `Items` 配列にコピーしてください。
- [launcher-tray.json](samples/launcher-tray.json) は Ctrl+Alt+L でメニューを表示します。LauncherTray.exe と同じフォルダに置き、常駐版を再起動すると反映されます。

サービス管理は `services.msc`、設定ホームは `ms-settings:` を起動先に指定します。専用 URI がないストアアプリは PowerShell の `Get-StartApps` で AppID を調べ、電卓の例の `shell:AppsFolder\\` に続く部分を置き換えます。JSON 内ではパスの区切りを `\\`、編集画面では `\` と入力します。

## 設定ファイル (launcher.json)

exe と同じフォルダに保存されます。日本語はエスケープなしでそのまま出力されます。

```json
{
  "Items": [
    {
      "Name": "メモ帳",
      "Path": "C:\\WINDOWS\\System32\\notepad.exe",
      "Arguments": null,
      "WorkingDirectory": null,
      "RunAsAdmin": false,
      "IconPath": null
    },
    {
      "Name": "システム ツール",
      "Path": "",
      "Children": [
        {
          "Name": "コマンド プロンプト",
          "Path": "C:\\WINDOWS\\System32\\cmd.exe",
          "RunAsAdmin": false
        }
      ]
    }
  ]
}
```

| 項目 | 説明 |
|---|---|
| `Name` | 表示名 |
| `Path` | 起動対象 (.exe / .bat / .lnk / URL など)。カテゴリのときは空 |
| `Arguments` | 起動引数 |
| `WorkingDirectory` | カレントディレクトリ。空なら実行ファイルのフォルダ |
| `RunAsAdmin` | true で UAC 昇格して起動 (キャンセル時はエラー表示) |
| `IconPath` | アイコン画像のパス。空なら実行ファイルからアイコンを自動抽出 |
| `Children` | 子項目 (カテゴリ)。null で普通項目、配列でカテゴリ |

ルートに `Items` 配列が必要です。名前が空の項目・カテゴリ、起動先が空の通常項目、null の行は無効です。
空のカテゴリや接続されていないドライブのパスは登録できます。
起動時に無効な行がある場合はその行を除いて表示し、JSON 自体を読めない場合は既定設定で起動します。
起動後の再読み込みに失敗した場合は直前のメニューを維持します。
どちらの場合も元のファイルを保護するため保存を停止し、修正後にメニューを開き直すと再読み込みします。

## 機能メモ

- **単一インスタンス**: `Mutex(Local\Launcher_SingleInstance)` で判定。2 重起動時は既存インスタンスに
  名前付きパイプ (`Local\Launcher_Control`) 経由で「メニューを表示して (マウス位置指定があればそれも)」の
  `SHOW [x y]` 命令を送り、新しいプロセスは終了します。
- **テーマ**: メニューウィンドウ / 設定ダイアログ / 削除確認ダイアログは、自前リソース辞書 (ThemeService) で
  Windows のダークモード設定 (レジストリ `AppsUseLightTheme`) に追従し、`WM_SETTINGCHANGE` 監視で実行中の変更にも即時対応します。
  各コントロールの前景/背景色は既定テーマ (Aero2) のスタイルセッターに上書きされないよう、すべて明示的に指定しています。
  併せて .NET 10 の WPF Fluent テーマ (`App.xaml` の `ThemeMode="System"`) も適用済みです。
- **アイコン抽出**: `SHGetFileInfo` (P/Invoke) で実行ファイルのアイコンを取得し、System.Drawing への依存を避けています。
- **長い名称**: 項目 / カテゴリ名の長いものは省略記号付き で表示し、ウィンドウ幅に上限を設けています (ホバーのツールチップで全名を確認できます)。
- **名前変更の自動反映**: `LaunchItem` は `INotifyPropertyChanged` を実装しているため、
  設定ダイアログで項目 / カテゴリの名前 (・アイコン) を変更すると、メニュー / フライアウト (ヘッダー含む) の表示が即時更新されます。
- **ウィンドウ (タスクバー) アイコン**: メニュー / 設定ダイアログのアイコンは、exe 同フォルダの `launcher.ico`
  (なければ exe に埋め込んだアイコン) を使用します。トレイアイコンと**同じ `launcher.ico` が共用**され、
  1 つのファイルに差し替えるだけでトレイ / タスクバー / ダイアログすべてが更新されます。
- **カテゴリのアイコン**: カテゴリ行・フライアウトヘッダーは汎用のフォルダーグリフ
  (Segoe Fluent Icons / Segoe MDL2 Assets) を表示します (項目行の実行ファイルアイコンとは使い分け)。
- **項目の特定**: マウスイベントは `VisualTreeHelper` で発生源から `ListBoxItem` までたどり
  `DataContext` を読む方式なので、右クリック起動やツールチップ下のクリックでも確実に項目を特定できます。

## LauncherTray (常駐トレイプロセス)

標準構成では LauncherTray.exe の 1 プロセスでトレイとメニューを処理します。メニューの外をクリックするか、他のウィンドウへ切り替えると全階層が閉じます。

| 操作 | 挙動 |
|---|---|
| **デスクトップの空所をダブルクリック** | **メニューをマウス付近に表示** (Clauncher / Orchis ランチャー風。アイコン上・ウィンドウ上では反応しない) |
| **トレイアイコンの左クリック** | **メニューをマウス (トレイアイコン) 付近に表示** (起動中ならその位置へ再配置して表示) |
| トレイ右クリック → 「バージョン表示」 | バージョン情報ダイアログを表示 (LauncherTray / Launcher / ランタイム / OS) |
| トレイ右クリック → 「メニューの背景をぼかす（アクリル）」 | 親・子メニューの背景効果を切り替えます。設定は launcher.json の `UseAcrylic` に保存します（既定は有効）。Windows 11 ビルド 22621 以降で利用できます。 |
| トレイ右クリック → 「終了」 | 常駐プロセスを終了 |
| グローバルホットキー (既定: **無効**) | `launcher-tray.json` で有効化すると Launcher を起動 |

### 設定ファイル (launcher-tray.json)

LauncherTray.exe と同じフォルダに置くと有効です (無ければ既定値)。

```json
{
  "launcherPath": "",
  "iconPath": "",
  "hotkey": { "enabled": false, "modifiers": "Ctrl+Alt", "key": "L" }
}
```

| 項目 | 説明 |
|---|---|
| `launcherPath` | Launcher.exe のフルパス。空なら同じプロセス内でメニューを表示 |
| `iconPath` | トレイアイコンの .ico パス。空なら下記「アイコン」の順で解決 |
| `hotkey.enabled` | グローバルホットキーの ON/OFF (既定 `false` = 使用しない) |
| `hotkey.modifiers` | `Ctrl` / `Alt` / `Shift` / `Win` の `+` 組合せ (`enabled: true` のみ有効) |
| `hotkey.key` | 1 文字 (A-Z, 0-9) または `F1`〜`F24` (`enabled: true` のみ有効) |

- グローバルホットキーは既定で無効です。必要なら `launcher-tray.json` で `hotkey.enabled: true` にしてください。
- 有効化して起動時に他アプリで既に使用されている場合は、登録に失敗して警告を表示します (デスクトップ ダブルクリック / トレイからの起動はそのまま利用できます)。

### 仕組み

- **単一インスタンス**: `Mutex(Local\LauncherTray_SingleInstance)` で判定。2 重起動時は新しいプロセスが即用終了します。
- **デスクトップ ダブルクリック** では、低レベルマウスフックで押下・解放位置と時刻を確認します。
  Windows のダブルクリック時間・範囲内で、Explorer の同じデスクトップ一覧上の候補だけを処理します。
  別スレッドで MSAA の `IAccessible.accHitTest` を使い、両押下位置がリスト本体のときだけ起動します。
  アイコン非表示時は Explorer のデスクトップ本体がクリックを受け取り、一覧が非表示であることを確認します。
  判定失敗、時間切れ、別操作の割り込み時は起動を見送ります。
- **ホットキー**: (有効化時のみ) 非表示メッセージウィンドウへの `RegisterHotKey` (Win32)。押下で `WM_HOTKEY` → Launcher 起動。
- **起動連携** 標準構成ではメニューを直接表示します。単体版 Launcher.exe の起動時は常駐版に名前付きパイプで表示を依頼します。
  非表示中に launcher.json の更新日時が変わると次回表示時に読み直します。
  launcherPath で別の実行ファイルを指定した場合は、従来のコマンドライン起動を使います。
- **トレイアイコン**: WinForms `NotifyIcon` (WPF プロジェクトに WinForms を併用)。
  アイコンの解決順: (1) `iconPath` (2) **LauncherTray.exe と同じ場所の `launcher.ico`** (3) exe に埋め込んだアイコン。
  **表示アイコンを変更する際は、`launcher.ico` を置き換えるか `iconPath` を設定してください** (コード修正不要)。
  左クリックの表示位置は `Cursor.Position` (クリック直後のカーソル位置) を使用
  (`NotifyIcon.MouseClick` の e.X/e.Y は 0,0 になる既知の挙動があるため)。
- **同梱 Launcher の自動同期**: LauncherTray プロジェクトが `..\Launcher.csproj` を参照しているため、
  LauncherTray をビルドするだけで同梱の Launcher.dll / Launcher.exe が常に最新になります (手動コピー不要)。
- **設定ファイルは exe ごとに独立**: 各 Launcher は「**自分と同じフォルダ**の `launcher.json`」を読み書きします。
  つまりメインフォルダとトレイフォルダの Launcher では設定が別々になります。
  1 つの設定で共用したい場合は `launcher-tray.json` の `launcherPath` でメインフォルダの Launcher.exe を指定してください
  (その場合、メニュー内の編集はメインフォルダの `launcher.json` に保存されます)。

### Launcher の起動オプション

| オプション | 説明 |
|---|---|
| `--mouse-x <int>` / `--mouse-y <int>` | メニューの表示位置 (物理ピクセル、バーチャルスクリーン座標)。メニューの左上をその位置に配置し、下端にはみ出たら上方向に反転して作業領域内に収める。未指定時は従来どおり画面中央 |

## 既知の制約

- デスクトップ一覧を取得できない環境では、空所からの起動が使えない場合があります。
- ダブルクリックは Windows にも渡します。
- LauncherTray の起動時自動登録 (スタートアップ) は未対応。必要ならタスク スケジューラ / スタートアップフォルダに LauncherTray.exe を登録してください。
