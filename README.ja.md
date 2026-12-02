# VirtualQHDMirror

**言語:** [English](README.md) · [한국어](README.ko.md) · **日本語**

VirtualQHDMirrorは、Windowsの**仮想QHD（2560×1440）デスクトップを物理FHD（1920×1080）ディスプレイにミラー表示**し、マウス操作を仮想画面へ転送するアプリケーションです。

## v0.23.0 · [リリースノート](RELEASE_NOTES_v0.23.0.ja.md)

**対応環境: Windows 11 x64。** [GitHub Releases](https://github.com/Arktis-P/VirtualQHDMirror/releases)でポータブルZIPとSHA-256チェックサムを提供します。ZIPを展開し、3つのEXEを同じフォルダーに保持して`VirtualQHDMirror.exe`を実行してください。.NET 8ランタイムを内包しています。未署名アプリのためWindowsの発行元警告が表示される場合があります。

今回のv0.23.0初回配布はZIPのみです。以前の[v0.22.0リリース](https://github.com/Arktis-P/VirtualQHDMirror/releases/tag/v0.22.0)のアプリインストーラーとポータブル版も引き続き利用できます。

## 初期設定

1. アプリを起動し**Virtual Display Setup**で仮想ディスプレイの状態を確認します。
2. 仮想QHDがない場合は**Get driver**で外部の[ge9/IddSampleDriver Releases](https://github.com/ge9/IddSampleDriver/releases)を開き、導入方法・署名・セキュリティ上の注意点を確認します。
3. 互換ドライバーで2560×1440の仮想モニターを設定します。
4. **Recheck**を押して仮想ソースと物理出力先を選び、**Start Mirror**を押します。ドライバー設定の変更前にはミラーリングを停止してください。

互換性のある外部仮想QHDドライバーが別途必要です。VQMはドライバーの同梱・自動インストール、証明書の登録、Secure Bootの無効化、テスト署名モードの有効化を行いません。

## 主な機能

- QueryDisplayConfigによる物理・仮想ディスプレイ検出、セットアップ案内、Recheck。
- D3D11 Desktop Duplicationと出力先VSyncに基づくミラー表示、GDIフォールバック。
- Portal入力、論理カーソル制御、クリップ復旧、ディスプレイ間ドラッグ。
- 一時的な障害やWindowsのデスクトップ切り替え後のキャプチャ・描画自動復旧。
- Windows画面キャプチャ中の入力切り替えと終了後のPortal復元。
- Windowsログイン時の自動起動オプション。

| ショートカット | 動作 |
| --- | --- |
| Win+Shift+S | Windows画面キャプチャ |
| Ctrl+Alt+F10 | キャプチャ入力の手動切り替え（使用後に再度押す） |
| Ctrl+Alt+F9 | 描画モード切り替え |
| Ctrl+Alt+F12 | ミラーリング終了 |

## ソースからビルド・起動

Windowsに.NET 8 SDKをインストールし、リポジトリのルートで実行します。

```powershell
.\build.cmd
.\run.cmd
```

配布用パッケージのビルド・起動:

```powershell
.\build-release.cmd
.\run.cmd release
```

`build.cmd release`も同等のビルドコマンドです。v0.23.0の出力先は`artifacts/release/v0.23.0/win-x64/`で、親フォルダーにZIPとSHA-256チェックサムが生成されます。`VirtualQHDMirror.exe`、`VirtualQHDMirror.Session.exe`、`VirtualQHDMirror.ElevatedHelper.exe`は同じフォルダーに置いてください。

`run-legacy.cmd`は直前の安定版を再ビルドせずに起動します。既存パッケージがない場合はv0.22のZIPを`artifacts/release/v0.22/win-x64/`に展開してください。切り替え前に既存アプリとミラーリングを停止します。起動スクリプトは自動ビルドしません。バージョン設定は`scripts/versions.json`で管理し、ソース変更の確認時には明示的に再ビルドします。`artifacts/`はGitの管理対象外です。

## 制限事項と関連資料

QHD（2560×1440）の仮想ソースと物理出力先を1組選びます。4K対応は今後の開発に延期しました。一部のディスプレイ構成変更やサードパーティ製キャプチャオーバーレイでは手動復旧が必要な場合があります。VQM独自IDDは未署名の研究用ソースで、配布アプリには含まれません。旧バージョンは`archive/`に保管し、明示的な承認なくGitHub Actionsは使用しません。

[ドライバー方針](docs/DRIVER_RELEASE_STRATEGY.md) · [以前のリリースノート](RELEASE_NOTES_v0.22.ja.md) · [第三者ライセンス](THIRD_PARTY_NOTICES.md)

[English notes](RELEASE_NOTES_v0.23.0.md) · [한국어 출시노트](RELEASE_NOTES_v0.23.0.ko.md) · [日本語リリースノート](RELEASE_NOTES_v0.23.0.ja.md)
