# 關卡邏輯與系統機制：設定說明

所有腳本在 `Assets/Scripts/Systems/`。第一次放進專案後，請**只讓一個人**開 Unity 讓它產生 `.meta` 檔，並把 `.meta` 一起 commit，避免每個人產生不同的 GUID。

## 腳本一覽

| 腳本 | 作用 | 放在哪裡 |
|---|---|---|
| GameManager | 金錢、債務、裝備等級、遊戲狀態 | 不用放，第一次使用時自動建立（可選：放一個空物件調整數值） |
| PlayerInventory | 身上的礦物 | 不用放，GameManager 自動建立 |
| GameHUD | 測試用簡易畫面（OnGUI） | 不用放，自動建立 |
| OreData | 礦物資料（名稱、售價） | Project 視窗：Create → MineVR → Ore Data |
| OrePickup | 掉落礦物，靠近自動撿起 | Minable 的 Drop Prefab |
| Machine | 販賣機 / 裝備製造機 / 還款機 | 機台物件 + Trigger Collider |
| SafeZone | 安全區（毒氣消退） | 礦坑入口、機台區 + Trigger Collider |
| GasSystem | 毒氣累積與毒暈 | 每個有毒氣的關卡場景放一個 |
| GasSource | 毒氣擴散源頭（第 4 關） | 源頭物件，呼叫 `Seal()` 封住 |
| LevelController | 過關判斷、切換場景、重生 | 每個關卡場景放一個 |
| SystemsDebug | 測試快捷鍵 F1~F4 | 測試時放進場景 |

## 場景設定步驟（以教學關為例）

1. 建立礦物：Create → MineVR → Ore Data，例如「煤礦」售價 10、「鐵礦」售價 30。
2. 把 `OrePickup` 加到 Minable 的 Drop Prefab 上，Ore 指定剛才建的礦物。
3. 場景放一個空物件加 `LevelController`：Level Index=1、Objective=Tutorial、Next Scene Name 填第 2 關場景名稱。
4. 機台：做一個方塊當機台，加 Box Collider（勾 Is Trigger，範圍放大到機台前方）→ 加 `Machine`，Type 選 SellOre。
5. 入口區域：空物件 + Box Collider（Is Trigger）+ `SafeZone`，範圍涵蓋玩家出生點與機台。
6. 有毒氣的關卡：空物件加 `GasSystem`，再把它拖到 `LevelController` 的 Gas 欄位。
7. 玩家需要是 `PlayerController` 或 Tag 設為 `Player`（之後換成 XR Rig 時請把 Rig 根物件的 Tag 設為 Player）。
8. 所有關卡場景都要加到 File → Build Profiles → Scene List。

## 各關建議設定

| 關卡 | Objective | 重點參數 |
|---|---|---|
| 1 教學 | Tutorial | Tutorial Ore Required=3，不放 GasSystem |
| 2 小礦坑 | UpgradeEquipment | Target Equipment Level=3；GasSystem 的 Required Equipment Level=1 |
| 3 中礦坑 | DeliverOre | 指定 Deliver Ore 與 Deliver Amount；GasSystem Required=3 |
| 4 大礦坑 | PayOffDebt | Is Final Level 打勾；場景放 GasSource；放還款機 |

## 測試方式（不需要 VR）

- 走進機台範圍按 **E**（或手把北側按鈕）使用。
- 場景加 `SystemsDebug`：F1 +$500、F2 給礦物、F3 毒氣 +30%、F4 直接過關。

## 給其他組員的接口

- **VR 互動（黃彥臻）**：VR 按鈕直接呼叫 `Machine.Interact()`；撿礦可改成手碰到 `OrePickup`，呼叫 `GameManager.Instance.CollectOre(ore, amount)`。想讓裝備等級影響挖礦力：`PickaxeHead` 的 damage 可改成 `GameManager.Instance.EquipmentLevel`。
- **UI（UI 負責的組員）**：訂閱 `GameManager.StatsChanged / MessageRaised / StateChanged`，毒氣條用 `GasSystem.GasChanged`；`GameHUD` 只是測試用，可以拿掉。
- **主選單**：`MainMenuUI.StartGame()` 目前載入名為 `Tutorial` 的場景，但專案裡還沒有這個場景，Build Settings 也只有 MainMenu 與 MainScene，需要建立或改名。重新開始遊戲時請呼叫 `GameManager.Instance.ResetRun()`。
