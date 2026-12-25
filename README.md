# 礦世奇才（Mine-VR）

Unity 3D 虛擬實境應用 課程專題｜第五組

一款以 VR 為開發目標的第一人稱挖礦遊戲：玩家是向「金脈集團」借錢創業失敗的欠債者，被迫進入自動化礦坑，挖掘礦石、把礦物換成錢，一步步還清債務。

## 遊戲玩法

- 目前支援鍵盤、滑鼠及一般手把，尚未接入 XR 頭盔與動作追蹤。長按滑鼠左鍵挖礦，撿拾掉落的礦物與特殊物品
- 到機台把礦物換成錢，購買補給、製造或升級裝備
- 每個礦坑有不同的裝備要求與毒氣威脅，要在毒氣累積到致命量前回到安全區

### 關卡規劃

| 關卡 | 主題 | 通關條件 |
|---|---|---|
| 1 | 教學 | 收集至少 3 顆礦並賣礦至少一次 |
| 2 | 小礦坑 | 進入 Level1 後，裝備達到 Lv.3 |
| 3 | 中礦坑 | 在 Level2 累計繳交 5 顆金礦 |
| 4 | 大礦坑 | 清償全部剩餘債務 |

## 開發環境

| 項目 | 版本 |
|---|---|
| Unity | **6000.4.2f1**（所有人必須使用同一版本） |
| Render Pipeline | Universal Render Pipeline (URP) 17.4.0 |
| 輸入 | Input System 1.19.0 |
| 版本控制 | Git + Git LFS |

## 第一次開啟專案

1. 安裝 [Git](https://git-scm.com/) 與 [Git LFS](https://git-lfs.com/)，並執行一次 `git lfs install`
2. 下載專案：`git clone https://github.com/OuO1234567888/Mine-VR.git`
3. 用 Unity Hub 安裝 **6000.4.2f1**（需要 Windows Build Support；如要打包到 Quest 再加 Android Build Support）
4. Unity Hub → Add → Add project from disk，選擇下載好的資料夾
5. 第一次開啟會建立 `Library/`，需要一些時間，這個資料夾不會被上傳

## 開始遊戲

開啟 `Assets/Scenes/MainMenu.unity`，按 Play 並選「開始遊戲」。空白鍵跳躍，E 或手把 Y 互動，Tab 或 Select 開背包，Esc 或 Start 暫停。

走紫色傳送點回大廳賣礦、升級或還款。教學完成後先走 Level1 入口，青色傳送點會在進入一般礦坑後恢復使用。Level2 可在安全區或回大廳時繳交金礦，多出的金礦會留在背包。詳見[關卡設定](Assets/Scripts/Systems/SETUP.md)。

## 專案結構

```
Assets/
  Scenes/      MainMenu、Tutorial、Level1、Level2、Level3、Lobby
  Scripts/     C# 腳本
  Prefab/      Character、Cube、Tools
  3D Models/   模型素材
  2D Sprites/  圖片素材
  Materials/ Particles/ Fonts/ Settings/
```

## 分工

| 負責項目 | 內容 |
|---|---|
| 核心機制與 VR 互動 | 手把按鍵對應、抓取與碰撞互動腳本、玩家控制器（XR Rig） |
| 關卡邏輯與系統機制 | 關卡觸發器、過關邏輯、Game Manager |
| 場景搭建與視覺氛圍 | 場景素材組合、關卡動線、光影烘焙、後處理 |
| 資材整合與 UI 系統 | 素材匯入、Animator、UI 介面、音效、專案打包 |

協作規範請看 [CONTRIBUTING.md](CONTRIBUTING.md)。

## 脫困與閥門

按 Esc 或 Start 暫停，選「返回起點」或按手把 X。玩家返回目前區域出生點，背包及毒氣累積值保留。連續下墜超過 30 個 Unity 單位時自動救援。Level3 的三個閥門在同一輪遊戲中保持關閉，重新開始才會重設。

## 自動存檔與繼續遊戲

遊戲使用一個本機存檔。遊玩中每 10 秒檢查進度，切出遊戲、回主選單及正常退出時也會嘗試儲存。有存檔時，按「開始遊戲」可選「繼續遊戲」或「重新開始」。選擇重新開始後，按「取消」保留進度，按「確認覆蓋存檔」從教學重新出發。Esc 或手把 B 可退回上一層。

續玩會回到上次所在區域的起點，保留金錢、債務、裝備、背包、教學與關卡進度、已繳金礦和已關閉的閥門。位置、毒氣累積值和挖掉的方塊會隨場景重載而重設。通關後不再顯示該輪的繼續選項。

存檔位於 Unity 的 `Application.persistentDataPath` 內，檔名為 `mine-run.json`。寫入時保留前一版 `.bak`，主檔損壞時會嘗試讀取備份。新增礦物時，請同步更新 `Assets/Resources/OreCatalog.asset`，並維持既有礦物資產名稱不變。

## 採礦與礦物圖鑑

按 Tab 或手把 Select 開關背包。圖鑑列出八種礦物的當前單價、持有量、小計及出售總額，底色標出已持有的礦物。查閱時毒氣仍會累積。

| 裝備等級 | 每擊傷害 | 採礦速度 | 擊破耐久 5 的礦石 |
|---|---:|---:|---:|
| Lv.1 | 1 | 100% | 5 下 |
| Lv.2 | 1 | 120% | 5 下 |
| Lv.3 | 2 | 130% | 3 下 |
| Lv.4 | 2 | 150% | 3 下 |
| Lv.5 | 3 | 160% | 2 下 |

表中傷害以基礎傷害 1 計算。採礦間隔為基礎間隔除以速度倍率。裝備仍會降低毒氣累積速度。
