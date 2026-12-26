# 關卡邏輯與系統機制：設定說明

所有腳本在 `Assets/Scripts/Systems/`。

## 最快的設定方式：一鍵設定

專案是「一個關卡一個場景」：`Tutorial`（第 1 關）、`Level1`、`Level2`、`Level3`。

1. 先 Pull 最新的 main（Unity 不會自動同步 GitHub）。
2. 用 Unity 開啟專案，上方選單 **MineVR → 一鍵設定全部關卡場景**，按「開始」。
3. 它會依序打開四個場景、設定好、自動存檔，最後把四個場景加進 Build Settings。
4. 測試時**從 `MainMenu` 場景按 Play**，再點「開始遊戲」（直接在 Tutorial 按 Play 會被主選單程式導回 MainMenu）。

每個場景會多一個「**MineVR 系統**」物件，裡面有：1 個回交易大廳的傳送點（賣礦、升級、合成、還債的 4 台機台只放在大廳 Lobby）、安全區、這一關的 `LevelController`（含毒氣系統與入口重生點）；第 4 關（Level3）另外有 3 個毒氣閥門。石塊會依該關的礦石表自動指定掉落物（越深越值錢），已經指定過的石塊不會被改。

傳送點、安全區的位置只是預設值（排在玩家出生點前方），請開各場景把它們拖到適合的地方並存檔。已經有「MineVR 系統」的場景會被跳過；想重做就開那個場景，選單 **MineVR → 設定目前開啟的場景**，它會問你要不要刪掉重做。

其他選單項目：把關卡場景加入 Build Settings、只建立礦石資料與掉落物、只指定掉落物。

## 遊戲流程（一個關卡一個場景）

| 關卡 | 場景 | 目標 | 過關後 |
|---|---|---|---|
| 1 教學 | Tutorial | 收集 3 個礦物並賣出一次（有教學提示） | 封閉教學入口，在大廳解鎖 Level1 |
| 2 小礦坑 | Level1 | 裝備升到 Lv.3 | 解鎖 Level2 |
| 3 中礦坑 | Level2 | 安全區或返程時繳交共 5 個金礦 | 解鎖 Level3 |
| 4 大礦坑 | Level3 | 還清全部債務並關閉至少 2 個毒氣閥門 | 通關畫面 |

在 Level1、Level2 礦坑內達標會自動載入下一關。在大廳完成升級或返程繳滿金礦時，玩家留在大廳，可直接走下一關的傳送點。金錢、背包、裝備等級、債務由 `GameManager`（DontDestroyOnLoad）保留，不會因為換場景而重置。通關後「重新開始」會重置進度並回到 Tutorial。

介面：隊友做的 `GameplayHUD` 啟用時，金錢、礦物數、目標、毒氣條、互動提示都推送給它顯示；沒有它時（例如單獨測試某個場景）才用我們自己的簡易畫面。訊息、暫停與通關畫面仍由 `GameHUD` 負責。

舊的「單一場景四個區域」做法仍可用：把 `Transition` 改成 `TeleportToNext` 並指定 `Next Level`。`LevelController` 的 `Objects To Open` 可以放「擋路的牆」，過關瞬間會被關掉。

## 傳送點與交易大廳（先做好指向）

- `Machine` 多了 `Teleport` 類型：設定 `Target Scene`（場景名稱）、`Target Label`（提示用名稱）、`Required Level`（要先玩到第幾關才解鎖，1 = 不限制）。按 E／手把 Y 傳送，場景要先加進 Build Settings。
- 每個礦洞場景（Tutorial、Level1～3）一鍵設定後會有一個「傳送點（回交易大廳）」，隨時可以傳回名為 `Lobby` 的場景。
- 大廳要去三個礦坑（不含教學）：Level1 需要玩到第 2 關、Level2 第 3 關、Level3 第 4 關。
- 大廳版面還沒決定時，可以先用選單 **MineVR → 建立暫用交易大廳場景（Lobby）**：它會建立 `Lobby.unity`，裡面有 4 台機台和 3 個礦坑傳送點，只是佔位用。已經有 Lobby 場景就不會覆蓋。
- 遊戲一開始（主選單按開始）進的是 Tutorial，也就是礦洞。

## 腳本一覽

| 腳本 | 作用 |
|---|---|
| GameManager | 金錢、債務、裝備等級、遊戲狀態。第一次使用時自動建立 |
| PlayerInventory | 身上的礦物（GameManager 自動建立） |
| GameHUD | 測試用畫面（OnGUI）：數值、目標、教學提示、暫停與通關畫面。自動建立 |
| OreData | 礦物資料（名稱、售價） |
| OrePickup | 掉落礦物，靠近自動撿起（掛在 Minable 的 Drop Prefab 上） |
| Machine | 販賣機／升級機／裝備製造機／還款機／毒氣閥門，需要 Trigger Collider |
| SafeZone | 安全區（毒氣消退），需要 Trigger Collider |
| GasSystem | 毒氣累積與毒暈 |
| GasSource | 毒氣擴散源頭（第 4 關），用閥門 Machine 關閉 |
| LevelController | 過關判斷、傳送到下一關、死亡重生 |
| TutorialGuide | 第 1 關的教學提示（移動 → 挖礦 → 賣礦 → 升級） |
| SystemsDebug | 測試快捷鍵（F1~F4） |

編輯器工具在 `Assets/Scripts/Editor/MineVRSetupTool.cs`。

## 操作方式（不需要 VR）

| 動作 | 鍵盤滑鼠 | 手把 |
|---|---|---|
| 移動／視角 | WASD／滑鼠 | 左搖桿／右搖桿 |
| 挖礦 | 滑鼠左鍵 | West（X） |
| 跳躍 | 空白鍵 | South（A） |
| 使用機台、閥門 | E | North（Y） |
| 暫停／繼續 | Esc | Start |
| 成就清單 | H | 十字鍵上 |
| 通關畫面 | 滑鼠點按鈕 | 方向鍵選擇、A 確認 |

## 裝備製造機的配方

在 `Machine`（Type = CraftEquipment）的 `Recipes` 欄位設定，每個配方是「升到哪個等級、要哪些礦、要多少錢」。一鍵設定預設是：

| 升到 | 材料 |
|---|---|
| Lv.2 | 煤 3、銅 1 |
| Lv.3 | 銅 4、鐵 3 |
| Lv.4 | 鐵 5、青金石 2、紅石 2 |
| Lv.5 | 金 4、綠寶石 2、鑽石 1 |

升級機（UpgradeEquipment）則是直接花錢，價格在 `GameManager` 的 `Upgrade Costs`。兩種方式都可以，看你們想怎麼平衡。

## 測試用快捷鍵

場景加 `SystemsDebug`：F1 +$500、F2 給礦物、F3 毒氣 +30%、F4 直接過關。

## 給其他組員的接口

- **UI**：訂閱 `GameManager.StatsChanged / MessageRaised / StateChanged`，毒氣條用 `GasSystem.GasChanged`，教學提示讀 `TutorialGuide.CurrentHint`。`GameHUD` 負責成就、探礦提示、事件倒數和暫停操作。
- **場景**：每個區域的「入口」是 `LevelController` 的 `Entry Point`（也是死亡重生位置），請隨場景調整。
- **重新開始**：重新開始遊戲請呼叫 `GameManager.Instance.ResetRun()`，再重新載入場景。

## 自動通關測試（Windows PowerShell）

關閉此專案的 Unity 編輯器，在專案根目錄執行。請勿加 `-quit`，測試會自行結束。

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe'
$process = Start-Process -FilePath $unity -ArgumentList "-batchmode -nographics -projectPath `"$PWD`" -executeMethod ProgressionCheck.Run -logFile `"$PWD\Logs\progression.log`"" -WindowStyle Hidden -Wait -PassThru
$process.ExitCode
Select-String -Path Logs/progression.log -SimpleMatch '[Progression]'
```

結束碼 0 且記錄出現 `[Progression] PASS` 表示通過。測試會載入六個場景，呼叫遊戲內的傳送點、教學及結算按鈕，並透過程式給礦、加錢、觸發中毒。挖礦操作、碰撞、商店操作和中文字形仍需手動驗收。

測試也會驗證裝備倍率、圖鑑價格、採礦進度、四個礦坑出口和毒氣倒數，並用 Unity 虛擬手把操作暫停、設定和返回遊戲。批次模式不讀寫玩家的設定。實機驗收時請另外確認重開後偏好仍保留、各解析度的文字可讀，以及手把按鍵與方向提示符合預期。

## 第七批驗收

- 執行時由 `Minable.BuryMinerals` 依場景內現有礦石物件重新分配位置。隧道生成器每區塊為 8×8，普通石塊要有至少兩層。編輯器中原始礦石的位置不代表進入 Play 後的位置。
- 四關依序有 8、138、237、500 顆礦石，其中金礦 1、13、15、40 顆。測試會檢查各關起始沒有裸露礦石，破壞一格覆岩能露出下方金礦。若重建場景改了數量，應同步調整測試基準。
- 手動檢查探礦點、實際挖掘和拾取、H 和手把十字鍵上、結算三頁文字。暫停與商店不計入遊玩時間。成就存在本機偏好 `MineVR.Achievements.v1`，批次驗收不寫入玩家偏好。
- 存檔第 2 版新增本輪統計、事件進度與剩餘效果。讀取舊版時先以原始債務 $10,000 減去剩餘債務，再把已還金額從 $4,500 中扣除，最低為零。

### 第九批存檔與測試

第 3 版記錄本輪本金（當時新遊戲為 $6,000），以及本趟礦坑種子、異動格、掉落和角色狀態。礦石以隧道下物件順序識別，覆岩按格座標排序。調整場景的礦物順序、格子或生成器時，需同步檢查舊檔相容性。回大廳後再進礦坑會開新一趟。

驗收時分別測試提前還款再關閥門、關閥門後再付款。若要驗證三閥門成就，請先保留部分債務。讀檔測試應在破壞覆岩、敲碎礦物且尚未拾取的狀態下存檔，確認續玩沒有補回已挖掉的方塊或重複掉落。

### 第十批礦脈生成與相容性

- 第 3 版存檔的 visit.layout 為 0 或缺少這個欄位時保留第九批隨機順序。新的一趟使用 layout 1。教學關仍採用單層隨機配置。
- Minable.PlanVeins 依礦物資產名稱排序並保留場景內原始索引。沿前後左右相鄰、高低差最多一格的石柱延伸，跨區塊也能延續。每柱最多一顆，深層須有三格連續岩石。空間不足先放寬外圍限制，再退回淺層。若日後更改演算法或資產名，要為舊存檔保留原本生成方式。
- 手動驗收可用 Level2 測試金礦優先、Level3 測試青色轉橘色與洞口吸取。挖開第一層後存讀檔，應保留第二層與下方礦物。短暫追蹤訊號不寫入存檔。

### 第十一批補給驗收

商品索引依照 Supply 宣告順序寫入第 3 版存檔中的 journal.stock，新增商品時請接在末端。舊資料缺少此欄位時初始化為空背包。商店與補給共用暫停狀態，從補給返回時仍停在商店。隨身補給不暫停遊戲。

驗收時確認餘額不足、持有上限、重複投保、無毒氣使用解毒劑等情況不扣費或道具。在正式礦坑檢查深脈炸開第一層後可續挖，緊急傳送保留背包，並在中礦坑依任務需求繳金。保險依礦物單價保留最高價的半數，空背包不理賠，第二次中毒無保單時照常失去所有礦物。

第 4 版新局本金為 $1,000,000。讀取第 1 至 3 版時會以 500/3 換算現金、本金、剩餘債務與歷史收支，下一次存檔寫成第 4 版。
