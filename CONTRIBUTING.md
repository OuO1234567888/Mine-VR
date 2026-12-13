# 協作規範

## 分支流程

1. 開工前先 `git pull`（先關閉 Unity 再 pull 比較安全）
2. 開新分支，不要直接推到 `main`：`git checkout -b feature/功能名稱`
   - 例：`feature/game-manager`、`feature/shop-machine`、`fix/pickaxe-collision`
3. 小步提交，commit 訊息寫清楚做了什麼
4. 推送後在 GitHub 開 Pull Request，至少一位隊友看過再合併
5. 合併後刪掉該分支

## Unity 注意事項

- **場景（.unity）和 Prefab 無法自動合併。** 同一時間只有一個人改同一個場景；要改共用場景前先在群組說一聲
- 盡量把功能做成 Prefab，各自改自己的 Prefab，避免大家擠在 `MainScene`
- 每個關卡各自一個場景，由對應負責人編輯
- Project Settings → Editor：Asset Serialization 設為 **Force Text**，Version Control 設為 **Visible Meta Files**
- 一定要一起提交 `.meta` 檔，不要單獨刪除或改名資源
- 不要上傳 `Library/`、`Temp/`、`Logs/`、`Builds/`（`.gitignore` 已設定）
- 下載來的大型素材包放進 `Assets/Download Assets/`，不要使用的 Demo 場景請不要提交

## 大檔案（Git LFS）

`.gitattributes` 已設定模型、圖片、音效、影片走 LFS。每個人第一次要執行 `git lfs install`。

## 任務分配

用 GitHub Issues 記錄任務，每個 Issue 只指派一位負責人，完成後在 PR 用 `Closes #編號` 自動關閉。
