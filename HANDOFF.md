# MemSweep 工作交接

更新於 2026-12-30（台灣時間）。**Phase 07 已通過驗收，1.3.0 已發佈並部署。** 16:14 複查時正式版仍在執行且有回應。接手時先查核現況，再等使用者指定下一項工作。

## 工作範圍與 Git 狀態

- 專案根目錄 `D:\Taorbit\DevSpace\MemSweep`，2026-12-30 從 `D:\AxeenNexus\CodeLab\Projects\MemSweep` 整個資料夾搬來。搬遷文件已納入 `main`。本次交接提交前已 fetch，`main` 與 `origin/main` 同指 `5580a03`。依使用者本次指示，保留交接檔修改並切回 `main`，刪除沒有獨有提交的本機分支 `docs/runtime-handoff`。本次授權僅限將這份交接直接提交並推送到 `main`。以下 Git 狀態是搬遷前 1.3.0 收尾時的紀錄。依序讀 [Taorbit 規範](../../AGENTS.md)、[DevSpace 規範](../AGENTS.md)、[專案規範](AGENTS.md) 和本檔。用 Git 核對分支、提交、工作區與遠端狀態。
- 收尾時已成功 `git fetch origin`。本機 `main` 追蹤 `origin/main`，兩者及附註標籤 `v1.3.0` 指向同一筆版本提交 `4553e72c6ffe22d41d19713aa8e703f9e0fa2e39`（將 MemSweep 版本更新至 1.3.0）。領先 0、落後 0，沒有未推送的提交。
- 已暫存與未暫存的已追蹤變更均為零。當時只有專案根目錄的 `HANDOFF.md` 未追蹤，搬遷後依 DevSpace 規範納入 Git。`.camp/` 和 `app/artifacts/` 皆由 Git 忽略。
- [PR #16](https://github.com/AxeenWang/MemSweep/pull/16) 與 [PR #17](https://github.com/AxeenWang/MemSweep/pull/17) 均已從本機 `main` 快轉合併並推送，GitHub 核對為 `MERGED`。規格、功能與發佈分支（`docs/panel-ram-growth`、`feature/panel-ram-growth`、`release/v1.3.0`）的本機及遠端副本均已清理，僅剩 `main`。

## 正式版執行狀態複查

- 2026-12-30 16:14:40（UTC+8）在使用者的互動桌面工作階段確認，只有一個 `D:\Utility\MemSweep\MemSweep.exe`，檔案版本 1.3.0.0，PID 45032，啟動時間 11:21:17，行程有回應。單一執行個體鎖與顯示面板事件均存在，與部署時的行程相符。
- 沙箱內查不到 MemSweep，也查不到同一工作階段的 explorer。日後查到零筆時，先確認查詢能看見桌面行程，再於使用者桌面工作階段唯讀核對執行路徑、啟動時間與 `Local\MemSweep.SingleInstance`、`Local\MemSweep.ShowPanel`。尖峰紀錄只在有變動時寫入，檔案時間無法單獨證明程式已停止。
- 本次只查核執行狀態，沒有重啟、重新部署或重跑建置與測試。使用者尚未指定下一項需求。

## 已核准的行為與證據

- 依 [SPEC 第 14 章](docs/spec.md#14-小面板顯示-ram-增加最多的三個程式)、[Design 第 3.14 節](docs/design.md#314-小面板顯示-ram-增加最多的三個程式phase-07) 與 [Phase 07 計畫及驗證紀錄](docs/development/phase-07-panel-ram-growth.md#驗證紀錄)。小面板沿用同一個比較起點，從目前仍在執行的全部應用程式中選出實體 RAM 淨增加前三組，排除系統列。用量前五名獨立保留，增加榜唯讀，「總覽」維持原摘要。
- `app/MemSweep.Core/PanelGrowth.cs` 與 `RamDelta.cs` 共用差額與排序規則。`app/MemSweep.Desktop/TrayController.cs` 只在開啟或顯示小面板時更新排名，`FlyoutWindow.xaml.cs` 收起時解除資料繫結。畫面在 `FlyoutPanel.xaml`。每 2 秒取樣，每 10 秒保留一筆，最多回看 10 分鐘。
- **提交順序**：`c8a1f8b` 核准規格、設計與開發計畫，`696049d` 實作功能、測試及 README，`d291d9a` 記下自動測試及相容性，`7af96f8` 完成實機驗收紀錄。PR #16 合併到 `7af96f8`。功能提交之後到 1.3.0 僅改驗收文件與版本號。

## Phase 07 驗收結果

- **建置與相容性**：受測提交 `696049d03d0e3be161ecab8ab76f8e2e2ed909ea`。Release 建置 0 警告、0 錯誤，完整測試 395 項通過。與 1.2.0 的固定輸入文字報告、JSON 與兩種 CSV 逐位元組相同，CLI 結束碼相符。背景隱藏模擬 10 分鐘共 301 次更新，排名計數 0，保留歷史 61 筆。證據見 `.camp/codex/2026-12-29_panel-ram-growth/compat2.ps1` 及驗證紀錄。
- **實機操作**：用 `app/artifacts/publish/phase07-2/MemSweep/` 的隔離副本，背景滿 10 分鐘首次開啟，同取樣區間的前三名名稱、排序及增加量和「程式」分頁相符。核對即時換榜、完整清單、總覽、重啟後從頭累積、反覆開關 10 次及 Esc 收起。互動桌面補驗由使用者點到其他視窗，紀錄顯示面板從前景轉為隱藏，原行程仍在，同一視窗可重開並正常退出。證據見 `.camp/codex/2026-12-30_phase07-focus/focus-27776.log`。
- **常駐 1 小時通過**：先前兩輪在讀取畫面及核對失焦時中斷，未計入。完整輪關窗後每分鐘核對同一 PID 與建立時間，第 0～60 分鐘共 61 筆。第 60 分鐘 commit 為 88,915,968 bytes（84.80 MB），低於 104,857,600 bytes 上限，全程最高 93.16 MB，換算時以 1 MB = 1,048,576 bytes 計。原始資料見 `.camp/codex/2026-12-30_phase07-live/phase07-46368.csv`。
- **驗證範圍**：量測時只有 3 組，負載與前版不同。第四名超前、同額排序、睡眠、縮放與佈景等情境由固定輸入或模擬測試涵蓋。複製報告以格式化輸出比對。常駐數字來自隔離驗收版，正式版部署後只做啟動與狀態核對。

## 1.3.0 發佈與正式版部署

- **版本與測試**：PR #17 只將 `app/Directory.Build.props` 的 `Version` 從 1.2.0 改為 1.3.0，快轉到 `4553e72`。在 `app/` 執行 `dotnet build -c Release -m:1 --no-restore` 及 `dotnet test -c Release --no-build`，0 警告、0 錯誤，395 項通過、0 失敗、0 略過。本次收尾重新核對原始紀錄、檔案、Git 及執行狀態，未重跑建置或測試。
- **正式版產物**：依 [Design 第 3.12 節](docs/design.md#312-發佈)，已推送附註標籤 `v1.3.0`（訊息 `MemSweep 1.3.0`），未建立 GitHub Release。從標籤提交將桌面版及 CLI 依序發佈至全新的 `app/artifacts/release/v1.3.0/`，共 12 個檔案、無 `data\`，目標 `win-x64`，需 .NET 10 Desktop Runtime。兩支 exe 的檔案版本均為 `1.3.0.0`，產品版本為 `1.3.0+4553e72c6ffe22d41d19713aa8e703f9e0fa2e39`。開發驗收產物與正式版分開。
- **部署**：使用者已同意並結束舊版。確認桌面版與 CLI 均已退出，單一執行個體鎖已釋放，原有 12 檔與 1.2.0 相符。先備份程式檔，首次替換因備份路徑參數為空而停止，當時 0 檔變動。改用明確的逐檔備份路徑後，更新 10 檔、沿用 2 檔。收尾複查正式目錄 `D:\Utility\MemSweep\` 與發佈產物 12/12 檔 SHA-256 相符。舊版 12/12 檔也符合部署清單。
- **資料與備份**：程式檔備份在 `.camp/codex/2026-12-30_deploy-v1.3.0/previous/`，同層 `files.csv` 記錄新舊程式雜湊，`data-before.csv` 記錄資料檔屬性與雜湊。備份範圍為程式檔，既有 `data\` 留在原處。覆蓋後、啟動前核對三份資料檔的內容與修改時間均相同。啟動後 `settings.json` 與 `peaks-boot.csv` 仍與部署前相符，`peaks-daily.csv` 隨正常取樣更新。部署當時用程式的 CSV 讀取器確認 13 筆開機、60 筆每日紀錄均可讀。
- **執行狀態**：正式版 `D:\Utility\MemSweep\MemSweep.exe` 於 11:21:17（UTC+8）啟動。部署當時 CLI `status --json` 成功且 JSON 可解析。收尾在同一使用者工作階段唯讀複查，只有一個桌面行程（PID 45032），執行路徑、啟動時間和受測版本一致，行程有回應，單一執行個體鎖與顯示面板事件均存在。PID 只代表核對當時，日後請重查。

## 下一步與權限

1. Phase 07、1.3.0 發佈與部署均已完成，沒有已知阻塞或使用者指定的後續開發。接手先重查 Git 與正式版行程，若沙箱看不到桌面行程，依上方複查方式確認，等使用者說明下一項需求。
2. 本次授權只適用本次操作。再次寫入正式版目錄前，先取得使用者明確同意並等使用者結束 MemSweep，保留 `data\`。驗收版與正式版共用單一執行個體，勿在正式版執行時啟動驗收版。保留本機驗收證據與備份，清理前先取得指示。
