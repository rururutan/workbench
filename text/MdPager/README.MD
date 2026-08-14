# MdPager

MdPagerは、MarkdownファイルをMicrosoft Edge WebView2で表示するシンプルなWindows向けビューアーです。

Markdownファイルの変更を監視して自動的に再表示するため、エディターで文書を書きながらプレビューする用途にも利用できます。

## 主な機能

- MarkdigによるMarkdown表示
- Markdownファイル更新時の自動再読み込み
- ライト／ダーク／Windows設定連動の表示テーマ
- ローカル画像の表示
- 外部リンクを既定のブラウザーで表示
- キーボードによるスクロール、検索、終了
- ウィンドウの位置とサイズの復元・保存

## 必要環境

- Windows
- .NET 10 SDK（ソースからビルドする場合）
- Microsoft Edge WebView2 Runtime

## 使い方

Markdownファイルのパスを引数に指定して起動します。

```powershell
MdPager.exe README.md
```

実行ファイルへMarkdownファイルをドラッグ＆ドロップして起動することもできます。

## キーボード操作

| キー | 動作 |
|---|---|
| `J` | 下へスクロール |
| `K` | 上へスクロール |
| `/` | 検索文字列を入力して検索 |
| `N` | 次を検索 |
| `Shift+N` | 前を検索 |
| `Esc` / `Enter` / `Q` | 終了 |

## 設定

実行ファイルと同じフォルダーにある `MdPager.json` で設定します。

```json
{
  "width": 800,
  "height": 600,
  "restoreWindowPosition": false,
  "x": 100,
  "y": 100,
  "saveWindowBoundsOnExit": false,
  "darkMode": "Auto"
}
```

| 項目 | 説明 |
|---|---|
| `width` | ウィンドウの幅 |
| `height` | ウィンドウの高さ |
| `restoreWindowPosition` | `true`の場合、起動時に`x`、`y`の位置へウィンドウを移動 |
| `x` | ウィンドウ左端のX座標 |
| `y` | ウィンドウ上端のY座標 |
| `saveWindowBoundsOnExit` | `restoreWindowPosition`も`true`の場合、終了時の位置とサイズを保存 |
| `darkMode` | `Auto`、`Light`、`Dark`から表示テーマを選択 |

## ビルド

リポジトリのルートで次のコマンドを実行します。

```powershell
dotnet build MdPager.slnx -c Release
```

発行する場合は次のコマンドを使用します。

```powershell
dotnet publish MdPager/MdPager.csproj -c Release -r win-x64
```

## 使用ライブラリ

- [Markdig](https://github.com/xoofx/markdig)
- [Microsoft Edge WebView2](https://developer.microsoft.com/microsoft-edge/webview2/)
