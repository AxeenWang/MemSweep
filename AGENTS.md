# MemSweep

## 上層規範

開始工作前，先讀 `../AGENTS.md`（DevSpace）和 `../../AGENTS.md`（Taorbit）。找不到就告訴我，並先照本專案的規則做。

暫存檔只能放在本專案的 `.camp/claude/` 或 `.camp/codex/`，每件工作一個資料夾，不能放在其他地方。

本機小工具放在 `.agent_tools/`，清暫存時保留。`docs/來源資料/` 由我放原始資料，AI 只能讀。這兩個資料夾都不進 Git。

## 本專案的工作方式

專案規範直接用台灣繁體中文撰寫及維護，以 `AGENTS.md` 為準。只有在需要翻譯時才新增其他語系的參考檔，放在 `語系對照/`。

補充上層規範，只適用 MemSweep。

- **分支**：功能用 `feature/`、修正用 `fix/`、重構用 `refactor/`、文件與治理用 `docs/`。文件也走分支。分階段開發時依序進行，每個 Phase 開工才建立分支，完成全部工作後再開 PR。
- **提交**：自己的分支可以直接 commit。遠端是公開的，push 前先問我。訊息用繁體中文，標題不加類型前綴，空一行再寫內容。訊息檔放在自己的 `.camp/<claude 或 codex>/<日期_工作名稱>/`，用 `git commit -F` 提交。推送前先 fetch，確認既有的遠端分支仍在。若已有 PR，確認它仍開啟。
- **合併**：先問我。我同意後才在本機從 `main` 執行 `git merge --ff-only <分支>`，再推送 `main`。無法快轉時停下來告訴我。
- **測試**：所有 `dotnet` 指令都在 `app/` 執行，讓 `global.json` 指定 SDK、MSTest.Sdk 和測試執行器。建置用 `dotnet build`，完整測試用 `dotnet test`，只跑單元測試用 `dotnet test --filter "TestCategory!=Live"`。即時測試只讀取系統資訊，開機自動啟動用假的登錄實作測試。
- **發佈**：我要求才發佈，依 [設計第 3.12 節](docs/design.md#312-發佈) 辦理。版本號只改 `app/Directory.Build.props` 的 `Version`，走 `release/vX.Y.Z` 分支與 PR。合併後在對應的版本提交加上附註標籤 `vX.Y.Z`，只推送該標籤，不建立 GitHub Release。
- **正式版**：驗收版放在 `app/artifacts/publish/MemSweep/`。正式版從標籤對應的提交發佈到全新、空的 `app/artifacts/release/vX.Y.Z/`。每次寫入 `D:\Utility\MemSweep\` 前先取得我的同意，等我結束 MemSweep 後再複製，保留既有的 `data\`。

### 工作交接

- 接手時，讀完上層和本專案的規範，再讀專案根目錄的 `HANDOFF.md`。如果還沒有交接檔，就從目前的 Git 狀態和相關文件確認進度。
- 我要求交接或準備換討論串接續工作時，才建立或更新 `HANDOFF.md`。用繁體中文寫下目前的分支與提交、未提交和未推送的變更、重要決定、驗證結果、待辦事項與下一步。保留仍適用的內容，標明尚未查證的事項。
- 接手時用 Git 核對交接內容。需要我同意的操作，仍依現行規範取得授權。

## 專案規則

MemSweep 是 Windows 11 x64 的唯讀記憶體監看工具。系統匣與程式清單以實體 RAM 為主，命令列、複製報告與尖峰紀錄以 Windows 已認可的記憶體量（commit）為主。使用方式見 [README.md](README.md)。

- **文件**：需求與範圍見 [SPEC](docs/spec.md)，技術選型與階段順序見 [Design](docs/design.md)。新功能與大改動先寫簡短設計，等我同意後再實作。分階段開發時，先核准 SPEC 再寫 Design，核准 Design 後才在各階段開工時寫 `docs/development/phase-NN-<topic>.md`，引用對應條文原文。既有計畫記錄當時的做法，後續作業依現行規範。
- **技術**：C#、.NET 10。桌面版使用 WPF，整個行程固定軟體繪圖，系統匣用 WinForms `NotifyIcon`。Win32 透過 `LibraryImport` 呼叫，記憶體與行程查詢限唯讀。執行時不依賴第三方套件，開發套件只有 MSTest。
- **目錄**：程式與測試都放在 `app/`。`MemSweep.Core` 共用取樣與歸組邏輯，`MemSweep.Desktop` 和 `MemSweep.Cli` 分別產出 `MemSweep.exe` 和 `memsweep-cli.exe`，測試放在 `MemSweep.Core.Tests`。兩支程式共用 .NET 10 Desktop Runtime，以 `win-x64` 發佈到同一個資料夾。建置與發佈產出放在 `app/artifacts/`，不進 Git。
- **語言**：文件、介面文字、程式碼註解與提交訊息用台灣繁體中文。程式識別字、分支與程式檔案名稱用英文。

### 系統安全

- 可以直接唯讀查詢記憶體狀態與行程清單。測試不得改變系統記憶體狀態，也不得實際寫入開機啟動登錄。
- 每次執行會改變系統記憶體狀態的操作前，都要取得我的明確同意，包括修剪其他行程的工作集、清除待命或已修改的分頁清單、清空檔案快取及啟用權杖權限。
- 啟動系統管理員行程或修改分頁檔等系統設定前，先取得我的明確同意。絕不為了釋放記憶體而結束我的行程。
