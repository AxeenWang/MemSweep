# MemSweep Design

> 狀態：已核准（含第 3.14 節與 Phase 07）。
> 修訂：2026-12-29 依 SPEC 第 14 章核准第 3.14 節與第 5 章 Phase 07「小面板 RAM 增加前三名」，補充第 3.6、3.13 節與第 4 章。
> 修訂：2026-12-28 核准第 3.13 節與第 5 章 Phase 06「近 10 分鐘 RAM 增減」。
> 日期：2026-10-26
> 修訂：2026-10-26 依 Phase 01 實測修訂 1 的 JSON 列、3.3（公司名稱比對方式、殼層與系統清單）、3.11 文字摘要範例與第 6 章風險 1（隨 Phase 01 計畫核准）；2026-10-26 依 Phase 01 整體審查補上 3.3 的孤兒輔助行程規則與輔助行程清單；2026-10-26 隨 Phase 02 計畫修訂 3.3 步驟 6 用字、3.6 小面板的建立時機與位置、3.7 前景許可、3.11 結束碼 3、第 4 章 A-07 清單與第 6 章風險 3；2026-10-26 隨 Phase 03 計畫修訂第 3 章架構圖、3.1 元件表、3.6 完整視窗、程式圖示與自訂標題列、3.9 停用條件與寫入失敗、3.10 重新啟動時接續、第 5 章 Phase 03 列與第 6 章風險 3；2026-10-27 隨 Phase 04 計畫修訂 3.1 元件表、3.6 設定視窗、3.8 儲存與失敗處理、3.9 設定檔格式、紀錄檔範圍檢查、資料夾重建與保留天數生效時機，新增 3.12 發佈；2026-10-27 依 Phase 04 整體審查補上 3.8 登錄操作失敗後的重試；2026-10-27 定為 1.0.0：3.12 新增版本號、發佈新版本與正式版位置，第 2 章與第 5 章同步補充；2026-10-27 畫面改以實體 RAM 為主（SPEC 1.4，1.1.0）：修訂 3.1、3.2、3.5、3.6、3.11、第 4 章，第 5 章新增 Phase 05，第 6 章新增風險 5
> 依據：[SPEC](spec.md)（含已核准的第 13 章）。條文編號（F-、R-、A-、X-）沿用 SPEC。
>
> 標示「〔使用者決定〕」的是使用者在討論中明確選擇的項目，其餘是 Claude 的提案，核准本文件即視為採用。

## 1. 技術選型

| 項目 | 選擇 | 理由 |
| --- | --- | --- |
| 語言與框架 | C#、.NET 10 | 使用者熟悉 C#〔使用者決定〕。.NET 10 是目前的 LTS，支援到 2028 年 11 月；本機已有 SDK 10.0.401 與 Desktop Runtime 10.0.12 |
| 介面 | WPF，整個行程固定使用軟體繪圖 | 〔使用者決定〕依 1.1 的量測選定 |
| 系統匣 | .NET 內建的 WinForms `NotifyIcon`（專案同時開 `UseWPF`、`UseWindowsForms`） | 不需第三方套件 |
| Win32 呼叫 | `LibraryImport`（專案需開 `AllowUnsafeBlocks`） | 編譯時產生封送程式碼，與裁剪相容 |
| JSON | `System.Text.Json`：報告以 `Utf8JsonWriter` 逐欄寫出，設定檔用原始碼產生 | .NET 內建 |
| CSV | 自行撰寫的簡單寫入與讀取 | 欄位固定，不值得引入套件 |
| 命令列參數 | 自行解析 | 只有三種指令，不引入 `System.CommandLine` |
| 測試 | MSTest（`MSTest.Sdk`） | 微軟官方，只在開發時使用 |
| 方案檔 | `MemSweep.slnx` | .NET 10 預設格式，本機 Visual Studio 2026（18.10）可開啟 |
| 發佈 | framework-dependent、win-x64，兩支 exe 發佈到同一個資料夾 | exe 只有幾 MB |

執行時期不依賴任何第三方套件。開發時期唯一額外的套件是 MSTest。

### 1.1 介面技術的量測依據

2026-10-26 以拋棄式原型（WPF 應用程式 + `NotifyIcon`，開啟一個含 50 筆項目的清單視窗後關閉）量測行程本身的私有 commit：

| 做法 | 只有系統匣 | 開過視窗後 |
| --- | --- | --- |
| WPF 預設硬體加速 | 13 MB | 140~160 MB，關閉視窗後不會下降 |
| WPF 軟體繪圖 | 13 MB | 約 77 MB |
| WinForms 視窗 | 13 MB | 約 17 MB |

硬體加速時，顯示卡驅動程式（本機為 Intel 內顯與 RTX 5070 Ti）會在行程內配置記憶體，超過 X-1 的 100 MB 目標。MemSweep 每 2 秒只更新少量數字與一張表，軟體繪圖足以應付。77 MB 是空白清單的量測值，真實介面可能更高，因此每個含介面的 Phase 都要量 A-03（見第 6 章風險 3）。

## 2. Repo 目錄版面

```text
MemSweep/                      repo 根目錄
├─ AGENTS.md、CLAUDE.md、README.md
├─ .gitignore、.gitattributes
├─ .camp/                      AI 暫存，不進版控
├─ .agent_tools/               可重複使用的本機小工具，不進版控
├─ docs/
│  ├─ 來源資料/                 使用者提供的原始資料，唯讀，不進版控
│  ├─ spec.md
│  ├─ design.md
│  └─ development/             每個 Phase 一份實作計畫，開工時才寫
└─ app/                        所有程式碼、測試與建置產出
   ├─ MemSweep.slnx
   ├─ global.json              固定 SDK 10.0.x
   ├─ Directory.Build.props    共用設定：TargetFramework、Nullable、artifacts 輸出、版本號
   ├─ MemSweep.Core/           類別庫：系統讀取、歸組、尖峰、報告、設定
   ├─ MemSweep.Desktop/        WPF 常駐程式，產出 MemSweep.exe
   ├─ MemSweep.Cli/            主控台程式，產出 memsweep-cli.exe
   ├─ MemSweep.Core.Tests/     單元測試與即時系統測試
   └─ artifacts/               建置與發佈產出，不進版控
```

- 程式碼資料夾用 `app/`。專案名稱用 `MemSweep.Desktop` 而不是 `MemSweep.App`，避免 `app/MemSweep.App` 意思重複；exe 名稱由 `AssemblyName` 指定。
- 建置產出統一放在 `app/artifacts/`（`UseArtifactsOutput`），各專案資料夾內不會出現 `bin/`、`obj/`。
- Phase 01 在 `.gitignore` 加入 `/app/artifacts/`、`.vs/`、`*.user`。
- Development 計畫命名為 `docs/development/phase-NN-<主題>.md`。

## 3. 架構

```text
MemSweep.Core
  SystemReader ──▶ SystemSnapshot ──▶ AppGrouper ──▶ GroupedSnapshot ──┬──▶ ReportFormatter（文字／JSON）
  ProcessInfoCache（每個行程只查一次路徑、檔案描述、公司）                ├──▶ HeadroomCheck（check 結束碼）
                                                                        └──▶ PeakRecorder ──▶ PeakTracker、PeakStore（CSV）
  SettingsStore（JSON）

MemSweep.Desktop：每 2 秒取樣 ──▶ 系統匣圖示、小面板、完整視窗；PeakTracker；單一執行個體；開機啟動
MemSweep.Cli：單次取樣 ──▶ status／status --json／check
```

### 3.1 MemSweep.Core 元件

| 元件 | 職責 | SPEC |
| --- | --- | --- |
| `Native/` | 所有 `LibraryImport` 宣告，只放唯讀查詢 | E-5、A-07 |
| `SystemReader`（介面 `ISystemReader`） | 產生 `SystemSnapshot`：時間、開機時間、commit 已用／上限／尖峰、實體 RAM、分頁檔大小、所有行程（PID、父 PID、建立時間、映像名稱、私有 commit、私用工作集） | F-02、F-05、F-11、F-23 |
| `ProcessInfoCache` | 以（PID、建立時間）為鍵，快取執行檔路徑、檔案描述、公司名稱與 node 套件標籤；行程結束後移除 | 第 8 章 |
| `AppGrouper` | 依 3.3 的演算法，把快照轉成應用程式清單與「系統（不屬於任何程式）」。每個應用程式與明細都有 commit 與 RAM 兩種合計，「系統」也有兩種計法（3.2）。清單依 commit 排序，供命令列、報告與尖峰紀錄使用；畫面自行改依 RAM 排序（3.6） | 第 8 章、F-11、F-23 |
| `ReportFormatter` | 文字摘要與 JSON | F-40、F-41、F-12 |
| `HeadroomCheck` | 計算剩餘 commit，回傳結束碼與輸出內容 | F-42 |
| `PeakTracker` | 追蹤開機尖峰與每日尖峰，保存全部尖峰紀錄並做保留天數清理 | F-30～F-33 |
| `PeakCsv`、`PeakStore` | CSV 格式；`data\` 裡紀錄檔的讀寫 | F-34、F-52 |
| `PeakRecorder` | 以每次取樣更新 `PeakTracker`，依 3.9 的時機寫入 `PeakStore`；取樣執行緒與結束時共用 | F-33、F-34 |
| `AppSettings`、`SettingsStore` | 設定值、預設值與驗證；讀寫 `settings.json` | F-50、F-52 |
| `SettingsForm` | 設定視窗的輸入內容與檢查 | F-50 |

### 3.2 使用的 Win32 API

全部是唯讀查詢，一般使用者權限即可。

| 用途 | API |
| --- | --- |
| commit 已用、上限、開機以來尖峰；實體 RAM | `K32GetPerformanceInfo` |
| 開機時間 | `NtQuerySystemInformation(SystemTimeOfDayInformation)` |
| 所有行程的 PID、父 PID、建立時間、映像名稱、私有 commit、私用工作集 | `NtQuerySystemInformation(SystemProcessInformation)` |
| 分頁檔大小 | `NtQuerySystemInformation(SystemPageFileInformation)` |
| 執行檔完整路徑 | `OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION)` + `QueryFullProcessImageNameW` |
| 檔案描述與公司名稱 | `System.Diagnostics.FileVersionInfo`（以路徑快取） |
| node 套件標籤 | `NtQueryInformationProcess(ProcessCommandLineInformation)` |

- 行程 commit 採用 `SYSTEM_PROCESS_INFORMATION` 的 `PagefileUsage`（即 `PrivateUsage`），預期與工作管理員「認可大小」一致；Phase 01 以 A-02 驗證。
- 受保護的行程開不了控制代碼時，路徑、描述、公司視為取不到，不重試。
- 行程 RAM 採用同一筆 `SYSTEM_PROCESS_INFORMATION` 的 `WorkingSetPrivateSize`（私用工作集），不新增 API；預期與工作管理員「詳細資料」頁的「記憶體」欄一致，Phase 05 以 A-11 驗證。原本的工作集（`WorkingSetSize`，含共用的 DLL 等）只用在 F-23 的「實際 RAM」欄，Phase 05 起不再顯示；`SystemReader` 仍讀取它，供即時測試核對私用工作集不大於工作集（第 4 章）。
- RAM 已用 = `K32GetPerformanceInfo` 的實體 RAM 總量 − 可用量（換算成 bytes），RAM 使用率依此計算；預期與工作管理員「處理程序」頁「記憶體」欄標題的百分比一致，Phase 05 以 A-10 驗證。
- 「系統（不屬於任何程式）」以 commit 計 = commit 已用 − 所有行程 `PagefileUsage` 的總和；以 RAM 計 = RAM 已用 − 所有行程 `WorkingSetPrivateSize` 的總和。兩者小於 0 時都以 0 計。

### 3.3 應用程式歸組演算法（實作 SPEC 第 8 章）

**清單**（R-7，實作時可依實測調整）：

- 殼層與系統行程（往上追到它們就停止）：`Idle`、`System`、`Secure System`、`Registry`、`Memory Compression`、`smss.exe`、`csrss.exe`、`wininit.exe`、`winlogon.exe`、`services.exe`、`svchost.exe`、`userinit.exe`、`explorer.exe`、`sihost.exe`。
- 輔助行程（R-2，一律歸屬啟動者）：`cmd.exe`、`conhost.exe`、`OpenConsole.exe`、`pwsh.exe`、`powershell.exe`、`bash.exe`、`sh.exe`、`node.exe`、`node_repl.exe`、`bun.exe`、`python.exe`、`pythonw.exe`、`uv.exe`、`uvx.exe`、`msedgewebview2.exe`。

**「獨立應用程式」的判斷**（R-1 第三點）：行程不是輔助行程，而且它和父行程的執行檔公司名稱（`FileVersionInfo.CompanyName`）第一個單字不同，或任一方取不到公司名稱。第一個單字是去頭尾空白後，開頭連續的字母或數字，比較時不分大小寫。

| 範例 | 判斷結果 |
| --- | --- |
| Steam（Valve Corporation）啟動的遊戲 | 第一個單字不同，遊戲自成一列 |
| 終端機（Microsoft Corporation）裡的 pwsh（輔助）啟動的 Claude Code（Anthropic PBC） | 自成一列 |
| IDE 偵錯啟動、沒有公司名稱的修改器 | 取不到公司，自成一列 |
| Codex 桌面版（OpenAI OpCo, LLC）啟動、沒有公司名稱的 `codex.exe` | 取不到公司，自成一列〔使用者決定〕 |
| Claude 桌面版（Anthropic）啟動的工作階段（Anthropic PBC） | 第一個單字相同，併入 Claude |
| Claude 工作階段啟動的 node MCP | 輔助行程，併入 Claude |

**步驟**：

1. 父行程存在且建立時間不晚於子行程，才視為有效父行程（R-3）。
2. 對每個行程往上追：沒有有效父行程、父行程在殼層與系統清單中、父行程是孤兒輔助行程、或目前行程符合「獨立應用程式」，就以目前行程為最上層；否則改看父行程，繼續往上。結果以 PID 記憶，避免重算。
3. 以最上層行程的執行檔路徑（取不到時用映像名稱）為分組鍵，路徑相同的最上層行程自然合併成一列（R-5）。
4. 最上層執行檔位於 `%SystemRoot%` 之下，或取不到路徑而名稱在殼層與系統清單中的，全部併入「Windows（系統與服務）」（R-6）。
5. 名稱取最上層執行檔的檔案描述，取不到時用執行檔名稱（R-4）。
6. 展開明細（F-23）依執行檔名稱合併計數；node 行程再依命令列取出的套件標籤分開，例如命令列含 `@playwright/mcp` 就標為「node：@playwright/mcp」，取不到時維持執行檔名稱「node.exe」。

**實測**（2026-10-26）：Claude 桌面版的公司名稱是 `Anthropic`，工作階段（Claude Code）是 `Anthropic PBC`。原本「完整名稱相同」的判斷會把工作階段拆出去，因此改比第一個單字。`Idle`、`Secure System`、`Memory Compression` 沒有執行檔路徑，加進殼層與系統清單後，才會依 R-6 併入「Windows（系統與服務）」。

**孤兒輔助行程**（R-1 第二點「父行程已不存在」的解讀）：輔助行程不是應用程式。一個輔助行程往上都是輔助行程，最後父行程不存在或是殼層與系統行程時，代表啟動它的應用程式已不存在，它就是孤兒輔助行程，它的子孫各自成為最上層。例如 Claude 或 Codex 結束後留下的 `cmd.exe → node.exe`，node 依 R-5 併入 node 那一列，不會跟著 `cmd.exe` 進入「Windows（系統與服務）」；從檔案總管開啟的 pwsh 底下的程式也各自成列。這條規則與 `bash.exe`、`sh.exe`、`node_repl.exe` 是 Phase 01 整體審查後補上的：MCP 常以 `cmd /c npx` 啟動，而 `node_repl.exe` 在 2026-10-26 的實機上有 12 個。

### 3.4 取樣（MemSweep.Desktop）

- 背景執行緒以 `PeriodicTimer` 每 2 秒取樣一次（F-04），完成後透過 `Dispatcher` 交給 UI 更新，避免查詢新行程的資訊時卡住介面。
- 每次取樣：`SystemReader` → `AppGrouper` → `PeakTracker`，結果發布給系統匣圖示與開著的視窗。
- 取樣迴圈因程式錯誤結束時，以 `Dispatcher.BeginInvoke` 在 UI 執行緒重新拋出，讓程式明顯結束。不可用 `Dispatcher.InvokeAsync`：它會把例外收進回傳的 Task，沒有人觀察就消失，圖示會停在舊數字（Phase 02 整體審查發現）。
- 系統匣與視窗的更新、顯示小面板的要求與主題切換，同樣以 `Dispatcher.BeginInvoke` 交給 UI 執行緒，出錯時才會明顯結束，而不是悄悄停在舊資料（Phase 03 整體審查發現）。

### 3.5 系統匣圖示

- 以 `System.Drawing` 依目前 DPI 的小圖示尺寸繪製數字圖示（F-02、F-03）。使用率 100% 時以較小字型畫出「100」。Phase 05 起數字與顏色都依 RAM 使用率（SPEC 1.4），門檻設定與繪製方式不變。
- 每次更新後釋放舊圖示的 `HICON`，避免控制代碼累積。
- 提示文字（F-05）範例：`MemSweep` / `RAM 16.5 / 31.4 GB（52%）` / `Commit 27.4 / 63.4 GB（43%）`。
- 右鍵選單（F-07）的項目隨 Phase 逐步出現：Phase 02 有「開啟小面板」「結束 MemSweep」，Phase 03 加「完整清單…」，Phase 04 加「設定…」。

### 3.6 視窗

- `App.OnStartup` 在建立任何視窗前設定 `RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly`。
- 小面板（F-10～F-12）：無邊框、不顯示在工作列、最上層；出現在主螢幕工作區的右下角（Windows 11 的通知區域固定在主螢幕底部的工作列）；失去焦點或按 Esc 時隱藏。視窗在第一次開啟時才建立，之後以顯示／隱藏切換（量測顯示關閉視窗也不會釋放記憶體，隱藏可讓重開更快）。Phase 02 實測：只掛在系統匣時行程約 18 MB，若啟動時就建立小面板約 58 MB，開過小面板後約 80 MB。
- 小面板開著時點系統匣圖示，焦點會先移走讓小面板隱藏；隱藏後 400 毫秒內的同一次點擊不再把它打開，所以點圖示可以開關小面板。
- 小面板與「總覽」的內容（F-11、F-22，Phase 05 起）：RAM 量表在前，依門檻變色；commit 量表在後，固定使用目前 RAM 量表的中性色。前五名依 RAM 由大到小；「系統（不屬於任何程式）」列以 RAM 計，不參與排序，固定在前五名之後（F-11）。數值與相對長條都是 RAM。尖峰那一行維持「開機以來 commit 尖峰」。
- 完整視窗（F-20～F-24）：一般視窗，三個分頁。第一次開啟時才建立，只在顯示時更新。關閉時真正關閉，並在 UI 空閒時以 `GCCollectionMode.Aggressive` 回收 MemSweep 自己的記憶體，下次開啟再建立：隱藏的視窗會保留整個畫面樹，Phase 03 原型實測隱藏後仍約 109 MB，關閉並回收後穩定在約 86 MB。「程式」分頁用 `ItemsControl`，每 2 秒原地更新各列而不整份重建；展開狀態保存在顯示模型，關閉再開仍在。Phase 05 起「程式」分頁依 RAM 由大到小排序，欄位依序為名稱、行程數、RAM、commit；展開的明細也依 RAM 排序並顯示 RAM 與 commit；「系統」列兩欄分別是以 RAM 計與以 commit 計的數值。RAM 比 commit 變動頻繁，數值相近的兩列可能隨更新互換位置，這是預期行為。
- 程式圖示（F-62）：`MemSweep.Desktop/Assets/MemSweep.ico`，深藍圓角方塊上的 240 度 commit 量表，綠、橘、紅三段依預設門檻 70%、85% 分段（配色同深色主題），白色指針指向 80%。含 16、20、24、32、40、48、64、256 px 八格，每格都是 PNG。兩支 exe 以 `ApplicationIcon` 內嵌，自訂標題列依 DPI 取用最接近的一格；系統匣仍顯示數字（F-02）。
- 自訂標題列（F-62）：視窗以 `WindowChrome` 取代系統標題列（`CaptionHeight` 32、`GlassFrameThickness` 0），拖曳、雙擊最大化、邊緣調整大小、右鍵系統選單與貼齊仍由系統處理。`TitleBar` 顯示圖示、視窗標題與最小化、最大化（還原）、關閉三個按鈕（Segoe Fluent Icons 字型），顏色跟著深淺色，滑過關閉按鈕時為紅底白字，視窗不在前景時標題變淡。最大化時內容往內縮 `SM_CXSIZEFRAME` + `SM_CXPADDEDBORDER`（WPF 的 `SystemParameters` 不含邊框間距），標題列才不會超出螢幕。不提供 Windows 11 滑過最大化按鈕時的貼齊版面選單，可用 Win+Z 或拖曳到螢幕邊緣。完整視窗的捲軸也改成跟著深淺色的細捲軸。設定視窗（Phase 04）沿用同一個 `TitleBar`。
- 設定視窗（F-50）：橘色門檻、紅色門檻、開機自動啟動、保留天數。驗證規則：1 ≤ 橘色 < 紅色 ≤ 100；保留天數 1～3650。Phase 05 起門檻那一區的標題由「commit 使用率的顏色」改為「RAM 使用率的顏色」，`settings.json` 的欄位與驗證規則不變。
  - 數字用輸入框，關閉輸入法，注音模式下也直接打出半形數字；貼上的全形數字也接受。按「儲存」（Enter）時才檢查，不合法時在按鈕上方顯示第一個錯誤，視窗不關閉；「取消」（Esc）不儲存就關閉。
  - 固定大小，沿用 `TitleBar`，只顯示關閉按鈕：`TitleBar` 依視窗的 `ResizeMode` 隱藏最小化與最大化按鈕。
  - 和完整視窗一樣，第一次開啟時才建立，關閉時真正關閉並在 UI 空閒時回收記憶體；開著時再選「設定…」只會把它帶到前面。
  - 儲存成功後立即套用：系統匣圖示、小面板與完整視窗以最近一次取樣改用新的門檻；保留天數從下一次取樣開始生效（3.9）。
- 深淺色（F-61）：自備淺色與深色兩組 `ResourceDictionary`，依 `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize` 的 `AppsUseLightTheme` 切換，並監聽 `SystemEvents.UserPreferenceChanged`。不使用 WPF 仍在實驗階段的 `ThemeMode`。
- 「複製報告」（F-12）使用 `ReportFormatter` 的文字摘要。

### 3.7 單一執行個體（F-60）

- 以具名 Mutex `Local\MemSweep.SingleInstance` 判斷是否已有執行個體。
- 第二個執行個體設定具名事件 `Local\MemSweep.ShowPanel` 後立即結束；第一個執行個體收到事件就顯示小面板。
- 第二個執行個體是使用者剛啟動的前景行程，設定事件前先呼叫 `AllowSetForegroundWindow(ASFW_ANY)` 把前景許可讓出，第一個執行個體的小面板才拿得到焦點。

### 3.8 開機自動啟動（F-51）

- 開啟時在 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 寫入值 `MemSweep`，內容是加上引號的 `MemSweep.exe` 完整路徑；關閉時刪除該值。
- 設定為開啟時，每次啟動都檢查路徑；exe 被移動過就更新。
- 登錄操作包在 `IAutoStartRegistry` 介面後面。測試使用假的實作；開發期間不在使用者電腦上實際切換（AGENTS.md「系統安全」）。
- 儲存設定時先寫入 `settings.json`，成功後才套用新設定；開機自動啟動的開關有改變時才寫入或刪除登錄值，只改其他設定時不動登錄（例如另一份 MemSweep 登記的值）。上一次登錄操作失敗時，下一次儲存也會重試，不會因為開關沒有改變就回報成功（Phase 04 整體審查發現）。
- 寫入 `settings.json` 失敗時設定維持不變，設定視窗顯示「無法寫入 settings.json，設定沒有儲存」。登錄操作失敗時新設定照樣生效，設定視窗顯示「設定已儲存，但無法變更開機自動啟動」。啟動時的路徑檢查失敗不顯示，下次啟動再試。

### 3.9 資料檔（F-34、F-52）

所在位置：`MemSweep.exe` 所在資料夾下的 `data\`，不存在時自動建立。無法寫入時，小面板顯示「data 資料夾無法寫入，尖峰紀錄已停用」，其他功能照常。

既有的紀錄檔無法讀取或格式不符時（例如在 Excel 另存成其他編碼），同樣停用尖峰紀錄，小面板顯示「peaks-daily.csv 無法讀取，尖峰紀錄已停用」（依實際檔名），而且不覆寫該檔。停用時仍在記憶體中追蹤，小面板與完整視窗照常顯示本次執行期間的尖峰。時間換算成 UTC 會超出範圍（例如台北時間 0001-01-01 凌晨）或 GB 數值大於 1048576（1 PB）時，也視為格式不符，不讓 MemSweep 啟動時當掉。

`settings.json`：

```json
{
  "orangeThreshold": 70,
  "redThreshold": 85,
  "autoStart": false,
  "retentionDays": 90
}
```

檔案不存在或內容不合法時使用預設值，並在下次儲存時覆寫。四個欄位都必須存在且型別正確，任何一項不符合或違反 3.6 的驗證規則，就整份使用預設值；不認得的欄位略過。檔案是不含 BOM 的 UTF-8、CRLF 換行，和紀錄檔一樣先寫暫存檔再取代。

尖峰 CSV：含 BOM 的 UTF-8、CRLF 換行。欄位名稱用中文，方便在 Excel 閱讀；記憶體以 GB 表示，保留兩位小數。

| 檔案 | 欄位 |
| --- | --- |
| `peaks-boot.csv` | 開機時間、尖峰時間、commit已用GB、commit上限GB、第1名…第5名、第1名GB…第5名GB |
| `peaks-daily.csv` | 日期、尖峰時間、commit已用GB、commit上限GB、第1名…第5名、第1名GB…第5名GB |

- 時間格式為本機時間 `yyyy-MM-dd HH:mm:ss`；未知時填「未知」。
- 寫入時機：尖峰有變動就標記，最多每 60 秒寫一次，正常結束時再寫一次。先寫暫存檔並寫入磁碟後再取代原檔，異常結束最多遺失 60 秒內的更新；只寫進系統快取就取代的話，斷電後原檔可能整份是 0 而無法讀取（Phase 03 整體審查發現）。
- 寫入失敗（例如 Excel 開著檔案）時不顯示警告，保留變動，到下一個寫入時機再試。寫入時 `data\` 不存在（例如執行中被刪除）就重新建立。
- 保留天數清理：啟動時與跨日時執行，刪除尖峰時間（或日期）早於保留天數的列（F-33）。在設定視窗改了保留天數時，下一次取樣就依新的天數清理。

### 3.10 尖峰追蹤（F-30～F-32）

- **開機尖峰**：以開機時間識別。每次取樣讀取 Windows 的開機以來尖峰：
  - 數值比目前紀錄高，代表尖峰發生在上次取樣之後（最多 2 秒前），就以本次取樣的時間與前五名作為該筆紀錄。這是近似值。
  - MemSweep 啟動時，如果 Windows 的尖峰高於這次開機已有的紀錄（或還沒有紀錄），代表尖峰發生在 MemSweep 未執行期間，發生時間與前五名都記為「未知」（F-31）。
- **每日尖峰**：只看取樣到的 commit 已用；跨過本機午夜就開新的一筆（F-32）。
- Windows 的「快速啟動」會讓「關機再開機」沿用同一次開機，所以一筆開機尖峰可能跨好幾天。介面一律顯示開機時間，方便辨認。
- MemSweep 在同一次開機或同一天內重新啟動時，接續 CSV 裡的紀錄：開機時間相差 60 秒以內視為同一次開機；Windows 的尖峰比紀錄高出不到 0.005 GB（CSV 兩位小數的一半）視為同一個尖峰，沿用發生時間與前五名。

### 3.11 命令列（F-40～F-43）

| 指令 | 行為 |
| --- | --- |
| `memsweep-cli status` | 文字摘要 |
| `memsweep-cli status --json` | JSON |
| `memsweep-cli check --need <GB>` | 剩餘 commit ≥ 指定值時結束碼 0；不足時結束碼 1，並輸出剩餘量與前五名 |
| 無參數、`--help` | 用法說明，結束碼 0 |
| 參數錯誤 | 錯誤訊息與用法，結束碼 2 |
| 無法取得系統記憶體資訊 | 錯誤訊息寫到 stderr，不印堆疊，結束碼 3 |

- 畫面改以 RAM 為主（SPEC 1.4）後，文字摘要、JSON 與 `check` 的輸出都不變，前五名與「系統（不屬於任何程式）」仍以 commit 計（SPEC 7.5）。「複製報告」沿用文字摘要（3.6）。
- `<GB>` 可帶小數，必須大於 0。全工具的 1 GB 都是 1024³ bytes，與工作管理員一致。
- 輸出使用 UTF-8。
- 文字摘要範例：

  ```text
  MemSweep  2026-10-26 14:35:02
  Commit  31.4 / 39.4 GB（80%），剩 8.0 GB
  RAM     20.5 / 31.4 GB（65%）
  尖峰    36.8 GB（開機以來）
  前五名
    Claude  36 個行程  3.2 GB
    ChatGPT  13 個行程  2.2 GB
    …
  系統（不屬於任何程式）  6.9 GB
  ```

  中文字在終端機裡佔兩格，對不齊欄位，所以名稱與數字之間固定隔兩個空格，不做欄位對齊。

- JSON 內容與文字摘要相同（前五名，不是全部應用程式），記憶體以 bytes 整數表示：

  ```json
  {
    "timestamp": "2026-10-26T14:35:02+08:00",
    "commit": { "usedBytes": 0, "limitBytes": 0, "freeBytes": 0, "peakBytes": 0 },
    "physical": { "usedBytes": 0, "totalBytes": 0 },
    "topApps": [ { "name": "Claude", "processCount": 36, "commitBytes": 0 } ],
    "unattributedBytes": 0
  }
  ```

- 不讀寫 `data\`（F-43）。

### 3.12 發佈

- 在 repo 根目錄執行：

  ```bash
  (cd app && dotnet publish MemSweep.Desktop -c Release -r win-x64 --self-contained false -o artifacts/publish/MemSweep)
  (cd app && dotnet publish MemSweep.Cli -c Release -r win-x64 --self-contained false -o artifacts/publish/MemSweep)
  ```

- 兩支 exe、共用的 `MemSweep.Core.dll` 與除錯符號（pdb）都在 `app/artifacts/publish/MemSweep/`，整個資料夾複製到使用者有寫入權限的位置就能使用（E-3）。不做安裝程式（N-6），也不做單一檔案發佈：兩支 exe 共用同一份 Core。
- README 說明需求、建置與發佈、安裝、使用、命令列、資料檔與移除步驟。移除前要先關閉開機自動啟動，否則 Run 機碼會留下指向已刪除 exe 的值。

#### 版本號

- 格式為「主版本.次版本.修訂」，只在 `app/Directory.Build.props` 的 `Version` 設定一次，兩支 exe 共用。四個 Phase 完成後的 `main` 定為 1.0.0〔使用者決定〕。
- 修正而不改 SPEC：修訂加一（例如 1.0.1）。要改 SPEC 的新功能：次版本加一（1.1.0）。不相容的改動：主版本加一（2.0.0），包括 CLI 的參數、結束碼或 JSON 欄位改變，以及舊版寫的 CSV 或 `settings.json` 無法讀取。
- `Product` 設為 `MemSweep`，兩支 exe 的產品名稱一致。公司名稱維持預設的組件名稱，因為 3.3 的歸組會比對公司名稱。
- 版本只出現在 exe 的檔案內容（檔案總管的「內容 → 詳細資料」）：檔案版本為 `1.0.0.0`，產品版本為 `1.0.0+<commit 雜湊>`。雜湊由 SDK 自動附加，任何一支 exe（包括分支上的驗收版）都看得出建置自哪個 commit。不提供 `--version` 參數：SPEC 沒有這項功能。

#### 發佈新版本

- 何時發佈新版本由使用者決定。改版本號是程式碼變更，走 `release/vX.Y.Z` 分支與 PR。
- 經使用者同意快轉合併後，在 `main` 上該次發佈的版本提交打上附註 tag `vX.Y.Z`（訊息為「MemSweep X.Y.Z」）並推送。不建立 GitHub Release〔使用者決定〕；之後需要時可從 tag 補做。
- 從該 commit 發佈到全新的 `app/artifacts/release/vX.Y.Z/`（上面兩個指令的輸出資料夾改為這裡），確保裡面沒有 `data\` 或之前留下的檔案。

#### 正式版與驗收版

- 正式版放在 `D:\Utility\MemSweep\`〔使用者決定〕，只在發佈新版本時更換。`app/artifacts/publish/MemSweep/` 只用於開發中的驗收。兩者不會同時執行（3.7）。
- 更換正式版前，先由使用者結束執行中的 MemSweep，再把 `app/artifacts/release/vX.Y.Z/` 的檔案複製過去，保留既有的 `data\`。第一次安裝（1.0.0）時，把驗收版的 `data\` 一起複製過去，讓尖峰紀錄與設定接續。
- `data\` 跟著 exe（F-52）。換位置時，開機自動啟動已開啟的話，新位置第一次啟動就會更新 Run 值（3.8）；沒有開啟的話，要從新位置的設定視窗勾選。

### 3.13 近 10 分鐘 RAM 增減（Phase 06）

對應 [SPEC 第 13 章](spec.md#13-近-10-分鐘-ram-增減)。本節補充 3.1、3.3、3.4、3.6 及第 4 章。使用者看到系統匣的 RAM 使用率升高後，打開「程式」，點增減欄就能找出這段時間增加最多的程式。數字表示兩次取樣的淨差，期間先漲再降可能相抵。

#### 取樣與比較起點（F-25、F-27）

`MemSweep.Desktop` 在 `App.StartSampling` 建立一份 `RamHistory`（放在 Core），由背景取樣迴圈單獨維護。沿用 `MemorySampler.Sample()` 產生的歸組結果。每次成功取樣都更新目前值，每 10 秒保留一筆作為歷史紀錄。關閉完整視窗後照常累積，程式結束時釋放。歷史只存於記憶體。

1. 用 `SystemSnapshot.Timestamp` 的 UTC 時間計算經過多久。以第一次成功取樣為第 0 秒，之後每 10 秒為一區間，每區間只記第一筆成功取樣，保留實際時間。取樣失敗時沿用上一次成功的畫面。跳過的區間留空，下一次成功時直接計算實際間隔。例如第 10 秒失敗、第 12 秒成功，就記第 12 秒，下一區間仍從第 20 秒開始。
2. 每次成功取樣先移除距今**超過** 600 秒的紀錄，再取最早且早於本次的紀錄當起點。剛好 600 秒仍有效。最後才判斷本次是否要存入。這樣第一筆紀錄可以從下一次取樣起使用，也能避免拿本次跟自己比較。
3. 睡眠期間照算經過時間。喚醒後第一次成功取樣就淘汰過期紀錄。若沒有可用起點，以這次為新起點，先顯示「—」。系統時間倒退時清空歷史重新開始；相同時間戳只保留第一筆。重啟程式一律從頭記錄。

| 成功取樣時間 | 比較起點 | 欄名 | 說明 |
| --- | --- | --- | --- |
| 0 秒 | 無 | RAM 增減 | 全部顯示「—」 |
| 2 秒 | 0 秒 | 近 2 秒 RAM 增減 | 目前值已更新，歷史仍只有一筆 |
| 180 秒 | 0 秒 | 近 3 分鐘 RAM 增減 | 背景累積期間也能查 |
| 600 秒 | 0 秒 | 近 10 分鐘 RAM 增減 | 包含剛好 10 分鐘的起點 |
| 602 秒 | 10 秒 | 近 10 分鐘 RAM 增減 | 0 秒已過期，592 秒四捨五入為 10 分鐘 |
| 休眠 11 分鐘後首次取樣 | 無 | RAM 增減 | 等下一次成功取樣才有差額 |

`App` 將本次歸組結果、尖峰狀態和比較起點的唯讀參考一起交給 `Dispatcher`。`TrayController` 保留最新一組，開窗、改設定或重新排序都重用這組資料。UI 只讀取已完成的起點資料，背景覆寫歷史時只替換參考，避免 UI 讀到一半被改寫。完整視窗顯示時才計算「程式」分頁各列的差額。小面板另依 3.14 節計算前三名。關窗後由 `TrayController` 保留最新一組，顯示模型釋放起點參考。

#### 如何判斷是同一個程式（F-28、A-13）

`AppGrouper` 將現有的歸組鍵傳給 `AppGroup`。歷史查找和 `FullWindowModel.Place` 共用這個鍵，沿用 `OrdinalIgnoreCase` 比對。顯示名稱只用來顯示和排序。歸組鍵只在程式內使用，避免把路徑寫進命令列輸出、複製報告或紀錄檔。

- 依 3.3 使用最上層執行檔路徑；取不到時沿用映像名稱的備用鍵。Windows 群組與「系統（不屬於任何程式）」各有專用鍵。兩個同名程式有不同路徑時各自比較；只能取得相同映像名稱時，維持現有合併方式。
- 只走訪目前的應用程式。用各組目前的私用工作集合計減去起點合計。同一路徑的程式重開、群組內的子行程增減，都以兩端的合計為準。起點查無該鍵才以 0 計並標示「新出現」，起點確實為 0 的既有程式照常算差額。缺少整筆起點時所有列顯示「—」。
- 「系統」用兩次快照各自算出的 `UnattributedRamBytes` 相減。已結束程式不在畫面上，所以可見列的增減合計可能與全機差額不同。

#### 儲存空間（F-25、A-15）

歷史用固定 61 格的環狀陣列，容納 600 秒內含兩端的紀錄。每格只有時間、系統 RAM 和依歸組鍵排列的「鍵參考、RAM 位元組數」陣列。只在寫入時排序，以相同的比較方式二分搜尋。直接保留歸組鍵的參考，過期就解除整格參考。歷史不保留行程快照、展開明細或圖示，也不另建永久的路徑字典。

以 500 個應用程式群組為例，64 位元環境每個元素以 8 bytes 的鍵參考及 8 bytes 的用量值計，61 × 500 × 16 = 488,000 bytes，約 0.47 MB。這只估算陣列元素，另有字串、陣列標頭及介面等成本。61 格限制紀錄筆數，每筆大小隨當時的群組數變動。實際常駐用量依下方量測判定。 例如短時間內大量程式輪流啟動時，需要留意過期之前仍被引用的路徑字串。

#### 「程式」分頁（F-26～F-28）

`AppsView.xaml` 的欄位依序為名稱、行程數、RAM、RAM 增減、commit。RAM 與增減欄標題可用滑鼠或鍵盤操作，當前排序欄顯示向下箭頭。增減欄的提示文字顯示起訖時間及「目前 RAM 減去起點 RAM」。未滿 60 秒顯示整秒，滿 60 秒按最近整分鐘顯示，正好半分鐘往上取整。沒有起點時只顯示「RAM 增減」。

| 程式 | 行程數 | RAM | 近 10 分鐘 RAM 增減 ↓ | commit |
| --- | ---: | ---: | ---: | ---: |
| 甲 | 3 | 1.5 GB | +1200 MB | 1.8 GB |
| 丙（新出現） | 1 | 0.5 GB | +512 MB | 0.7 GB |
| 乙 | 5 | 5.7 GB | −200 MB | 6.1 GB |
| 系統（不屬於任何程式） | | 3.0 GB | +40 MB | 4.2 GB |

- `AppListRow` 保存可為空的帶正負號差額（`long?`，單位 bytes），「新出現」在名稱旁獨立顯示，避免改到原本的程式名稱和圖示查找。以 1024 進位，絕對值滿 1 MB 用整數 MB，較小用整數 KB，四捨五入、半值遠離零。零顯示 `0 MB`，非零但未滿 1 KB 顯示 `+<1 KB` 或 `−<1 KB`。展開明細的增減欄留白，RAM 和 commit 欄與主列對齊。
- `FullWindowModel` 預設沿用 `AppsByRam`。點增減欄立即按原始差額由大到小排，負值中較接近零的在前。差額相同時依目前 RAM 由大到小、名稱升冪、歸組鍵升冪排列。無值列排在有值列之後，系統列始終最後。點 RAM 回復預設。點欄名時用現有列的數值重新排列，不必等下次取樣。排序只作用於「程式」分頁，明細依舊按 RAM 排列。
- 排序狀態保存在顯示模型。每次更新以歸組鍵配對，用 `Place` 移動既有列，保留展開狀態。關閉再開時以最新取樣更新。欄名分兩行，第一行顯示期間，第二行顯示「RAM 增減」。在最小寬度下，名稱可用省略號並提示全名，保留「新出現」、數值與單位。

#### 驗證（A-12～A-15、A-03）

- **時間與容量（A-14、A-15）**：用合成快照指定時間，核對上表、失敗重試、漏掉多次取樣、90 秒顯示 2 分鐘、時間倒退、喚醒和重啟。連跑模擬 24 小時，確認最多 61 筆，逾時的程式鍵都能釋放。重播相同資料（改設定、排序、開窗）不得增加紀錄。
- **清單與畫面（A-12～A-14）**：重現 A-12 的數字與排序，涵蓋同名不同路徑、路徑大小寫、同組增減、正負值、零與缺值、系統列、排序切換及展開狀態。背景執行 10 分鐘後第一次開窗、關閉再開都要能比較。驗收最小寬度、深淺色、鍵盤操作和縮放。比對命令列、報告及尖峰紀錄的既有測試結果。
- **常駐成本（A-03、A-15）**：同機、相近的程式數與負載下，分別跑修改前與修改後的 Release 驗收版，各跑 1 小時。兩次都先開過相同視窗與明細再全部關閉，每分鐘從外部記錄 MemSweep 的私用工作集與 commit。列出第 10、30、60 分鐘、最後 10 分鐘中位數、全程最高值及兩版差距。另測反覆開關程式及完整視窗，檢查過期資料與關窗後的用量。記錄取樣時的群組數，若量測期間負載明顯不同，重新對照。常駐滿 1 小時 commit 上限為 100 MB。 若超標，先比對歷史筆數、保留的鍵和關窗後的物件，再依結果調整設計。

### 3.14 小面板顯示 RAM 增加最多的三個程式（Phase 07）

對應 [SPEC 第 14 章](spec.md#14-小面板顯示-ram-增加最多的三個程式)。小面板保留目前 RAM 前五名，在系統列與按鈕之間另列最近淨增加最多的三組。兩份清單各自排名，同一個程式可以同時上榜。

#### 取樣與更新（F-13、F-15）

- 沿用 3.13 的 `RamHistory`。每次成功取樣，`TrayController.Update` 已收到同一次發布的 `GroupedSnapshot`、`PeakState` 和可為空的 `RamBaseline`。開啟小面板時，`BuildPanel` 直接使用最新一組。尚無取樣時沿用 `ShowFlyout` 等待第一筆成功結果的行為。
- 小面板顯示時，每次成功取樣都用這一組資料重建畫面。取樣失敗時保留上次成功的內容與期間。改設定或重開只重算畫面，歷史仍由背景迴圈寫入。隱藏時略過排名，解除 `PanelView.DataContext` 對舊資料的參考。系統匣數字、完整視窗、命令列與報告沿用原有更新流程。
- `PanelModel` 新增可省略的 `Growth` 顯示資料，包含標題、提示文字與最多三列的名稱、是否新出現、已格式化的增加量。只有 `TrayController.BuildPanel` 要求建立這份資料。`FullWindowModel.Overview` 呼叫原本的 `PanelModel.Build`，即使兩個視窗同時顯示，「總覽」也只建立 F-11 的摘要。

#### 如何選出前三名（F-14）

1. 在 Core 將 `AppListRow` 的差額與「新出現」判定抽成共用計算，讓兩個畫面都以 `RamBaseline.Lookup(app.GroupKey)` 查起點。整筆起點缺失時直接顯示累積提示。起點存在但查無該鍵才從零計並標示「新出現」。起點用量恰好為零的既有群組照常計算。
2. 走訪目前的 `GroupedSnapshot.Apps` 全部群組。每組以目前私用工作集合計減去起點合計，僅保留差額大於零的候選者。系統用量在 `UnattributedRamBytes` 另計，自然排除。例如目前用量第六名的程式也能以增加量第一名入榜。
3. 沿用 `FullWindowModel.PlaceRows` 的增減排序，兩處共用同一個比較函式。依序比較差額 bytes 降冪、目前 RAM bytes 降冪、名稱升冪（`Ordinal`）、歸組鍵升冪（`OrdinalIgnoreCase`）。小面板逐組比較時只保留前三名，找到更前面的候選者就依序後移，捨棄第四名。全程只保留最多三組候選資料，最後才用 `RamDelta.Format` 產生文字。顯示列只留畫面需要的值，不保留路徑、行程明細或歷史快照。
4. 例如甲、乙、丙暫居前三，丁比丙多增加 1 byte，兩者畫面都顯示 `+8 MB`。即使丙目前用量較高，第三名仍是丁。兩者原始差額完全相同才比較目前用量。

每組只查一次起點，沿用 3.13 的二分搜尋。找到差額後最多與三組候選者比較。即使執行中的程式變多，挑選前三名所需的暫存位置仍固定為三格。

#### 小面板呈現（F-13、F-15）

在 `FlyoutPanel.xaml` 的 `SummaryView` 和原有按鈕列之間加入唯讀區塊。`SummaryView` 由小面板和「總覽」共用，維持原樣。每次替換顯示模型時，以 `OneTime` 繫結同時更新標題與內容，提示和清單只顯示其中一種。

| 比較狀態 | 標題 | 內容範例 |
| --- | --- | --- |
| 沒有有效起點 | RAM 增加最多 | 正在累積紀錄 |
| 有起點，沒有正差額 | 近 30 秒 RAM 增加最多 | 這段期間沒有程式增加 RAM |
| 有起點，兩組增加 | 近 3 分鐘 RAM 增加最多 | 瀏覽器　+320 MB<br>編輯器（新出現）　+800 KB |

- 標題用 `RamDelta.Period` 顯示兩筆資料的實際間隔，最多近 10 分鐘。睡眠後起點過期時，第一筆成功取樣即清掉舊列並顯示累積提示。
- 沿用面板寬度 330 與深淺色樣式。每列右側為靠右對齊的數值和單位，「新出現」獨立顯示。名稱使用剩餘寬度，過長時以省略號截斷並提示全名。清單依實際列數調整高度，沿用 `FlyoutWindow.SizeChanged` 將右下角對齊工作區。高度不足時限制內容區高度並允許垂直捲動，底部三個按鈕固定可用。

#### 驗證（A-16～A-19、A-03）

- **排名（A-16、A-17）**：重播 A-16，另讓目前 RAM 第六名的程式增加最多。同一組快照及起點交給小面板和「程式」分頁，從後者依增減排序的結果排除系統與非正值，逐列比對前三名。涵蓋同名不同鍵、同組多行程、起點為零、剛出現與結束、同額跨第三名、差 1 byte 及不足 1 KB。
- **更新與版面（A-18、A-19）**：模擬首筆、30 秒、3 分鐘、10 分鐘、取樣失敗、睡眠超時及恢復。驗證有排名、無增加與累積中互相切換時舊列會消失。WPF 測試與實機核對背景滿 10 分鐘首次開啟、第四名超前、隱藏再開、長名稱、尖峰警告、深淺色、100% 與 150% 縮放及小工作區。確認按鈕、Esc 和失焦收起可用，核對「總覽」、複製報告及命令列輸出。
- **常駐成本（A-19、A-03）**：1.2.0 驗收版第 60 分鐘 commit 為 97.72 MB。核對面板隱藏時不執行排名，重新開啟不增加歷史筆數。用新版 Release 驗收版反覆開關小面板，讓名單在三列與提示間切換，再關閉所有視窗常駐 60 分鐘。依 3.13 的量測口徑記錄第 0～60 分鐘的私用工作集、commit 與群組數，另列最高值。滿 1 小時 commit 須 ≤ 104,857,600 bytes。超標時先檢查隱藏視窗是否仍引用舊資料，以及每次更新產生的物件。

## 4. 測試策略

- **單元測試**（`MemSweep.Core.Tests`，用合成快照，不碰真實系統）：
  - `AppGrouper`：R-1～R-6 每一條與 A-09 的五個範例；Phase 05 起加上 RAM 合計與兩種計法的「系統」。
  - 系統匣數字、顏色與提示文字，小面板與「程式」分頁的 RAM 排序（Phase 05）。
  - `PeakTracker`：開機尖峰、每日尖峰、跨日、「未知」的情況。
  - `PeakStore`：CSV 往返、BOM、CRLF、保留天數清理。
  - `SettingsStore`：預設值、不合法內容、門檻驗證。
  - `ReportFormatter`、`HeadroomCheck`（A-04）、命令列參數解析。
- **即時系統測試**（標記 `Live` 類別，唯讀）：`SystemReader` 取得的數值合理；commit 已用與 `Win32_OperatingSystem` 的數值相差在容許範圍內，作為 A-01 的自動化替代。Phase 05 起加上：各行程的私用工作集不大於工作集；RAM 使用率與 `GlobalMemoryStatusEx` 的 `dwMemoryLoad` 相差不超過 1 個百分點，作為 A-10 的自動化替代。
- **A-07 自動檢查**：以反射列出 Core、Desktop、Cli 組件中所有 P/Invoke 進入點，確認沒有 `EmptyWorkingSet`、`SetProcessWorkingSetSize`、`SetProcessWorkingSetSizeEx`、`NtSetSystemInformation`、`SetSystemFileCacheSize`、`AdjustTokenPrivileges`、`TerminateProcess`、`NtTerminateProcess`、`NtSetInformationProcess`、`VirtualFreeEx`。這項檢查只涵蓋以 `DllImport`／`LibraryImport` 宣告的呼叫。
- **人工驗收**（各 Phase 結束時）：A-01 對照工作管理員、A-02、A-03 常駐 1 小時量測、A-05 以 Excel 開啟、A-06、A-08；Phase 05 加上 A-10、A-11 對照工作管理員。
- 任何測試都不得改變系統記憶體狀態或實際寫入開機啟動登錄（AGENTS.md「系統安全」）。

## 5. Phase 切分

各 Phase 嚴格依序進行。每個 Phase 開工時才建立分支並撰寫 Development 計畫，完成後開一個 PR。

| Phase | 分支 | 內容 | 涵蓋的 SPEC 條文 |
| --- | --- | --- | --- |
| 01 核心與命令列 | `phase-01-core-cli` | 建立 `app/` 方案與共用設定、更新 `.gitignore`；Core 的 `SystemReader`、`ProcessInfoCache`、`AppGrouper`、`ReportFormatter`、`HeadroomCheck`；`memsweep-cli` 三種指令；單元、即時與 A-07 測試；確定建置與測試指令並寫入 AGENTS.md | F-40～F-43、第 8 章、A-01、A-02、A-04、A-06、A-07、A-09 |
| 02 系統匣與小面板 | `phase-02-tray-flyout` | MemSweep.Desktop：軟體繪圖、數字圖示與提示、右鍵選單（開啟小面板、結束）、小面板、複製報告、單一執行個體、深淺色；`PeakTracker`（只在記憶體中，供小面板顯示開機尖峰）；門檻先用預設值 | F-01～F-07（選單部分）、F-10～F-12（不含「完整清單…」）、F-31、F-60、F-61、A-03、A-08 |
| 03 尖峰紀錄與完整視窗 | `phase-03-peaks-window` | `PeakStore` 與 CSV、寫入節流、保留天數清理（先用預設 90 天）；完整視窗三個分頁；選單與小面板加「完整清單…」；程式圖示與自訂標題列 | F-20～F-24、F-30～F-34、F-52（尖峰紀錄部分）、F-62、A-03、A-05 |
| 04 設定與發佈 | `phase-04-settings-release` | `SettingsStore` 與設定視窗、門檻與保留天數改讀設定、開機自動啟動、選單加「設定…」；發佈指令與 README 使用說明；完整驗收 A-01～A-09 | F-50～F-52、F-07（設定）、A-01～A-09 |
| 05 以 RAM 為主 | `phase-05-ram-first` | SPEC 1.4：`SystemReader` 改讀私用工作集；`AppGrouper` 加上 RAM 合計與兩種計法的「系統」；系統匣數字、顏色與提示改依 RAM；小面板、「總覽」與「程式」分頁改依 RAM 排序與顯示；設定視窗門檻標題；README 使用說明；命令列與尖峰紀錄不變 | F-02、F-03、F-05、F-11、F-12、F-22、F-23、A-03、A-10、A-11 |
| 06 近 10 分鐘 RAM 增減 | `feature/ram-delta` | 沿用歸組鍵，背景保留 RAM 紀錄，在「程式」分頁顯示差額並支援排序，驗證常駐成本 | F-23、F-25～F-28、A-03、A-12～A-15 |
| 07 小面板 RAM 增加前三名 | `feature/panel-ram-growth` | 沿用 3.13 的背景紀錄與增減排序，僅在小面板顯示增加最多的三組，驗證畫面與常駐成本 | F-11、F-13～F-15、F-22、F-25～F-28、A-03、A-16～A-19 |

Phase 01 完成後，Claude 就能先用 `memsweep-cli check` 檢查剩餘 commit，不必等常駐程式完成。

四個 Phase 完成並合併後，2026-10-27 定為 1.0.0（3.12）。之後的修正與新功能依 3.12 的版本號規則發佈。Phase 05 會改 SPEC，屬於新功能，合併後以 `release/v1.1.0` 發佈 1.1.0；尖峰紀錄的 CSV、`settings.json` 與命令列輸出都不變，不需要升主版本。

## 6. 風險與驗證

1. **公司名稱判斷不如預期**：Claude 桌面版與工作階段的執行檔公司名稱如果不同或缺漏，A-09 第三個範例會失敗。Phase 01 用實機快照驗證；不符時改用其他判斷方式（例如安裝根目錄），並先回報再修改本文件。2026-10-26 已驗證：兩者是 `Anthropic` 與 `Anthropic PBC`，已改為比對第一個單字（3.3）。
2. **行程 commit 的口徑**：`PagefileUsage` 若與工作管理員「認可大小」不一致，A-02 會失敗。Phase 01 驗證。2026-10-26 已驗證：546 個行程的 `PagefileUsage` 與私有 commit 完全一致。
3. **介面記憶體超標**：1.1 的 77 MB 是空白清單的量測值。Phase 02、03 結束時都量 A-03；超過 100 MB 時先回報，再討論對策（例如完整視窗關閉時真正釋放，或改用 WinForms）。Phase 02 原型實測：開過小面板後約 80 MB，餘裕約 20 MB。Phase 03 原型實測：完整視窗開著時約 95～105 MB，隱藏後仍約 109 MB；使用者選擇關閉時真正釋放（3.6），關閉後約 86 MB。另試過的 GC 設定：`System.GC.ConserveMemory` 與 `System.GC.RegionSize` 效果不明顯；`System.GC.Gen0MaxBudget` 設為 4 MB 時開著視窗約省 10 MB，但官方文件沒有列出這個設定，沒有採用，留作之後的備案。Phase 03 結束時 A-03 為 98.7 MB（最高 99.7 MB）。Phase 04 結束時以發佈版量測（開過小面板、完整視窗與設定視窗後全部關閉，常駐 60 分鐘）：73.3 MB，期間最高 91.1 MB。
4. **清單不完整**：殼層、系統與輔助行程清單漏列時，歸組會出錯。依實測調整（R-7），調整時同步更新 3.3。
5. **RAM 的口徑**：工作管理員「處理程序」頁「記憶體」欄標題的百分比如果不是（總量 − 可用量）÷ 總量，或「詳細資料」頁的「記憶體」欄不是 `WorkingSetPrivateSize`（例如暫停中的市集應用程式只算作用中的部分），A-10、A-11 會失敗。Phase 05 開工時先以實機快照對照工作管理員；不符時先回報，再修改本文件。

## 7. 對 SPEC 的解讀與補充

- F-31：尖峰發生在 MemSweep 未執行期間時，不只前五名，發生時間也無從得知。SPEC F-31 隨本文件一併修訂，補上「發生時間」。
- F-31：MemSweep 執行期間偵測到的開機尖峰，前五名取自偵測到尖峰上升的那次取樣，與實際尖峰最多相差 2 秒（3.10）。
- F-41：JSON 只含前五名，與文字摘要相同。
- F-07、F-12：「完整清單…」「設定…」在對應功能完成的 Phase 才出現（第 5 章）。
- 全工具的 1 GB = 1024³ bytes。

## 8. 核准後的規則檔更新

- 本文件核准後，`AGENTS.md` 的「專案規則」一節補上技術選型與目錄版面。
- 建置、測試、發佈指令在 Phase 01 實際確認後再寫入。
