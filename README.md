# 礦世奇才（Mine-VR）

Unity 3D 虛擬實境應用 課程專題｜第五組

一款支援鍵鼠和一般手把的第一人稱挖礦遊戲：玩家是向「金脈集團」借錢創業失敗的欠債者，被迫進入自動化礦坑，挖掘礦石、把礦物換成錢，一步步還清債務。

## 第八批｜採礦效能、回歸測試與 Windows 打包

- 完整石塊共用預設耐久，受損才建立個別紀錄，擊破就移除。同一區塊重複採掘會沿用執行期網格並重新指定碰撞體。探礦時每個區塊只讀一次座標轉換矩陣。
- 金錢、背包數量與毒氣百分比只在顯示值改變時產生新字串。毒氣條仍按實際比例更新。
- 玩家請完整解壓縮 ZIP，保留所有檔案及資料夾，開啟 `Mine-VR.exe`。使用鍵鼠或一般手把。

### 重新驗證與打包

關閉同一專案的 Unity 編輯器，在專案根目錄使用 Windows PowerShell 或 PowerShell 7。每個步驟失敗時先查看對應紀錄。建置和解壓縮測試放在 Git 忽略的 Builds 目錄。

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe'
$out = "$PWD\Builds\Win64-$(Get-Date -Format yyyyMMdd-HHmmss)"
New-Item -ItemType Directory -Path $out | Out-Null
$argsBase = "-batchmode -nographics -projectPath `"$PWD`""
$test = Start-Process $unity -ArgumentList "$argsBase -executeMethod ProgressionCheck.Run -logFile `"$PWD\Builds\play.log`"" -Wait -PassThru
if ($test.ExitCode -ne 0 -or !(Select-String Builds/play.log -SimpleMatch '[Progression] PASS' -Quiet)) { throw 'Play Mode failed' }
$build = Start-Process $unity -ArgumentList "$argsBase -quit -buildTarget Win64 -buildWindows64Player `"$out\Mine-VR.exe`" -logFile `"$PWD\Builds\build.log`"" -Wait -PassThru
if ($build.ExitCode -ne 0) { throw 'Build failed' }
.\Tools\CheckPackage.ps1 -BuildDirectory $out
```

編輯器測試涵蓋六場景流程、虛擬按鍵與手把、採掘、交易、毒氣、存讀檔、成就、事件與結算。打包工具排除 Unity 除錯備份，從 ZIP 解壓後以 `-batchmode -mineCheck` 啟動，從主選單進入教學，再直接載入大廳和三座礦坑，檢查四個採礦場景的覆岩破壞。測試使用獨立存檔。交付前仍建議用實體手把與鍵鼠確認操作、畫面和音效。

## 第七批｜尋礦、成就與結算

- 每次進入礦坑，原有礦種與數量保持不變，位置會重新抽選。依右側探礦提示走近，瞄準黃點挖開表面石塊，再挖露出的礦石。Level2 在繳交量加背包金礦未達 5 顆前，探礦器會優先找金礦。
- 按 H 或手把十字鍵上查看 8 項成就，再按一次關閉。查看時遊戲仍會進行。成就保留在同一台電腦的玩家偏好中，重新開始只清除本輪紀錄。
- Level1 至 Level3 每累計撿起 4 至 7 顆礦，隨機得到 $80、採礦提速 50% 或毒氣累積減半。後兩者持續 20 秒，相同效果延長時間。暫停或回到大廳時效果倒數停止。
- 還清債務通關後，使用「下一頁」查看收支、探險紀錄與本輪成就。遊玩時間不含暫停與商店時間。讀取第七批前的存檔時，舊版沒記錄的營收、耗時與中毒次數從更新後開始計算。

### 收支與升級

起始債務 $4,500。舊版存檔按已償還金額折抵，例如原本還剩 $8,500，更新後剩 $3,000。升級至 Lv.2、3、4、5 分別需 $180、$420、$800、$1,400，亦可使用合成機。

| 礦種 | 煤 | 銅 | 鐵 | 青金石 | 紅石 | 金 | 綠寶石 | 鑽石 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 單價 | $30 | $45 | $65 | $85 | $95 | $140 | $200 | $260 |

## 遊戲玩法

- 不需要頭盔。長按滑鼠左鍵或手把 X 挖礦，撿拾掉落的礦物與特殊物品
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
3. 用 Unity Hub 安裝 **6000.4.2f1**（Windows Build Support）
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
| 核心機制與操作 | 手把與鍵鼠按鍵對應、碰撞互動、第一人稱控制器 |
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

## 設定和礦坑指引

按 Esc 或手把 Start 暫停，再按 S 或手把 Y 開啟「遊戲設定」。可以點選加減按鈕，或用鍵盤方向鍵、手把方向鍵上下選項、左右調整。音量範圍 0–100%，滑鼠與右搖桿靈敏度各為 25–250%。R 或手把 X 恢復預設，Esc 或手把 B 儲存並回到暫停選單。偏好獨立保存在本機，重新開始遊戲也會保留。

- 準星下的短條顯示目前正在採掘的方塊進度。
- 右側顯示回大廳傳送點的水平轉向與直線距離。指引可在設定中關閉，遇到牆壁仍需自行找路。
- 毒氣倒數依照目前裝備與未關閉的閥門估算，剩餘 15 秒內會顯示紅色警示。進入安全區後改為消退提示。
