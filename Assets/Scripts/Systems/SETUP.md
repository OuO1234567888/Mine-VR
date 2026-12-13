# 關卡邏輯與系統機制：設定說明

所有腳本在 `Assets/Scripts/Systems/`。

## 最快的設定方式：一鍵設定

1. 用 Unity 開啟 `Assets/Scenes/MainScene.unity`。
2. 上方選單 **MineVR → 一鍵全部設定**。
3. 設定完成後按 **Ctrl+S** 存檔。

它會幫你做這些事：

- 建立 8 種礦石資料（`Assets/Data/Ores`）與對應的掉落物 Prefab（`Assets/Prefabs/Drops`）。
- 在場景裡建立一個「**MineVR 系統**」物件，裡面有：4 台機台（販賣機、升級機、裝備製造機、還款機）、安全區、4 個關卡（含毒氣系統與入口重生點）、第 4 關的 3 個毒氣閥門。
- 依石塊位置離哪一區最近，替每個 `Minable` 指定掉落的礦石（越深的區域越值錢）。已經指定過掉落物的石塊不會被改。

位置只是預設值（機台排在玩家出生點前方、各關入口放在 `RoadToLevelX` 道路中央），請在場景裡把它們拖到適合的地方。想重做就把「MineVR 系統」刪掉再執行一次。

選單另外還有 1／2／3 三個分開的項目，可以只做其中一部分。

## 遊戲流程（單一場景、四個區域）

| 關卡 | 場景物件 | 目標 | 過關後 |
|---|---|---|---|
| 1 教學 | LevelTutorial | 收集 3 個礦物並賣出一次（有教學提示） | 傳送到第 2 關入口 |
| 2 小礦坑 | Level1 | 裝備升到 Lv.3 | 傳送到第 3 關入口 |
| 3 中礦坑 | Level2 | 取得 5 個金礦並帶回安全區 | 傳送到第 4 關入口 |
| 4 大礦坑 | Level3 | 還清全部債務（先關閉毒氣閥門比較安全） | 通關畫面 |

四個 `LevelController` 都在同一個場景，只有勾選 `Is Start Level` 的那一關會一開始就啟動，其他關卡待命（毒氣也先關閉），等上一關過關才啟動。過關後會先停幾秒顯示訊息，再傳送玩家。

`LevelController` 的 `Objects To Open` 可以放「擋路的牆」，過關瞬間會被關掉。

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
| 通關畫面：重新開始／回主選單 | 滑鼠點按鈕 | A／B |

## 裝備製造機的配方

在 `Machine`（Type = CraftEquipment）的 `Recipes` 欄位設定，每個配方是「升到哪個等級、要哪些礦、要多少錢」。一鍵設定預設是：

| 升到 | 材料 |
|---|---|
| Lv.2 | 煤 5、銅 3 |
| Lv.3 | 銅 5、鐵 4 |
| Lv.4 | 鐵 6、青金石 3、紅石 3 |
| Lv.5 | 金 5、綠寶石 3、鑽石 2 |

升級機（UpgradeEquipment）則是直接花錢，價格在 `GameManager` 的 `Upgrade Costs`。兩種方式都可以，看你們想怎麼平衡。

## 測試用快捷鍵

場景加 `SystemsDebug`：F1 +$500、F2 給礦物、F3 毒氣 +30%、F4 直接過關。

## 給其他組員的接口

- **VR 互動（黃彥臻）**：VR 按鈕直接呼叫 `Machine.Interact()`；撿礦可改成手碰到 `OrePickup`，呼叫 `GameManager.Instance.CollectOre(ore, amount)`。想讓裝備等級影響挖礦力：`PickaxeHead` 的 damage 可改成 `GameManager.Instance.EquipmentLevel`。
- **UI**：訂閱 `GameManager.StatsChanged / MessageRaised / StateChanged`，毒氣條用 `GasSystem.GasChanged`，教學提示讀 `TutorialGuide.CurrentHint`；`GameHUD` 只是測試用，正式 UI 做好後可以拿掉。
- **場景**：每個區域的「入口」是 `LevelController` 的 `Entry Point`（也是死亡重生位置），請隨場景調整。
- **重新開始**：重新開始遊戲請呼叫 `GameManager.Instance.ResetRun()`，再重新載入場景。
