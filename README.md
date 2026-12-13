# 礦世奇才（Mine-VR）

Unity 3D 虛擬實境應用 課程專題｜第五組

一款 VR 挖礦遊戲：玩家是向「金脈集團」借錢創業失敗的欠債者，被迫進入自動化礦坑，用手把揮動礦鎬挖礦、把礦物換成錢，一步步還清債務。

## 遊戲玩法

- 以 VR 手把操作，長按挖掘礦物方塊，撿拾掉落的礦物與特殊物品
- 到機台把礦物換成錢，購買補給、製造或升級裝備
- 每個礦坑有不同的裝備要求與毒氣威脅，要在毒氣累積到致命量前回到安全區

### 關卡規劃

| 關卡 | 主題 | 通關條件 |
|---|---|---|
| 1 | 教學 | 完成教學 |
| 2 | 小礦坑 | 將裝備升級至指定等級 |
| 3 | 中礦坑 | 取得指定礦物並帶回安全區 |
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

## 專案結構

```
Assets/
  Scenes/      MainMenu、MainScene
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
