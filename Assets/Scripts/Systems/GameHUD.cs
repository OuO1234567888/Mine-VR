using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 簡易 HUD（會自動由 GameManager 加上）。
/// 場景裡有隊友做的 GameplayHUD（Canvas）時，金錢、礦物數、毒氣條、目標、互動提示都改由它顯示，
/// 這裡只負責中間的訊息、暫停與通關畫面；沒有的話才用 OnGUI 畫完整的測試畫面。
/// 桌面版成就、探礦及設定面板支援鍵鼠和一般手把。
/// </summary>
public partial class GameHUD : MonoBehaviour
{
    private const float MinMessageDuration = 3f;
    private const string MainMenuSceneName = "MainMenu";
    private const string FirstLevelSceneName = "Tutorial";

    private string message = "";
    private float messageTime = -999f;
    private float messageDuration = MinMessageDuration;
    private GameState lastState = GameState.Playing;
    private GameplayHUD teamHud;
    private bool showBackpack;
    private bool goalsHeld;
    private readonly List<OreData> guide = new List<OreData>();
    private float nextHudSearch;
    private GUIStyle labelStyle;
    private GUIStyle bigStyle;
    private GUIStyle rightStyle;
    private GUIStyle centerStyle;

    private void OnEnable()
    {
        GameManager.Instance.MessageRaised += OnMessage;
        InputSystem.onDeviceChange += OnDeviceChange;
    }

    private void OnDisable()
    {
        InputSystem.onDeviceChange -= OnDeviceChange;
        SuppliesOpen = false;
        if (GameManager.Instance != null)
            GameManager.Instance.MessageRaised -= OnMessage;
    }

    private Gamepad activePad;

    private void OnDeviceChange(InputDevice device, InputDeviceChange change)
    {
        if (device != activePad || change is not (InputDeviceChange.Disconnected or InputDeviceChange.Removed)) return;
        activePad = null;
        GameManager.Instance?.PauseForInterruption();
    }

    private void TrackControls()
    {
        var pad = Gamepad.current;
        if (pad != null && pad.wasUpdatedThisFrame &&
            (pad.leftStick.ReadValue().sqrMagnitude > .04f || pad.rightStick.ReadValue().sqrMagnitude > .04f ||
             pad.dpad.ReadValue().sqrMagnitude > 0 || pad.buttonSouth.isPressed || pad.buttonNorth.isPressed ||
             pad.buttonWest.isPressed || pad.buttonEast.isPressed || pad.startButton.isPressed ||
             pad.selectButton.isPressed || pad.leftShoulder.isPressed || pad.rightShoulder.isPressed))
            activePad = pad;
        var mouse = Mouse.current;
        if (Keyboard.current?.anyKey.wasPressedThisFrame == true || mouse?.leftButton.wasPressedThisFrame == true ||
            (mouse != null && mouse.delta.ReadValue().sqrMagnitude > 4f)) activePad = null;
    }

    private void OnMessage(string text)
    {
        message = text;
        messageTime = Time.unscaledTime;
        // 長一點的廣播／劇情文字多停留一下，每個字約 0.12 秒
        messageDuration = Mathf.Max(MinMessageDuration, text.Length * 0.12f);
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name == MainMenuSceneName || TutorialCompleteUI.ConsumesInput)
        {
            SuppliesOpen = false;
            ManualPage = -1;
            return;
        }
        GameManager manager = GameManager.Instance;
        TrackControls();
        if (settingsOpen && manager.State != GameState.Paused) CloseSettings();

        GameplayHUD hud = FindTeamHud();
        if (hud != null)
            PushToTeamHud(manager, hud);

        if (HandleManual(manager) || SupplyControls(manager)) return;

        if (manager.State == GameState.Playing && manager.ScannerSeconds > 0 &&
            manager.CurrentLevel != null && !manager.TrainingMine &&
            (Keyboard.current?.tKey.wasPressedThisFrame == true || Gamepad.current?.dpad.right.wasPressedThisFrame == true))
        {
            nearbyMode = !nearbyMode;
            nextScan = 0;
        }

        // 背包：Tab 或手把 Select 開關，列出身上每種礦物與總價值
        bool backpackPressed =
            (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame);
        bool goalsDown = Keyboard.current?.hKey.isPressed == true || Gamepad.current?.dpad.up.isPressed == true;
        bool toggleGoals = goalsDown && !goalsHeld;
        goalsHeld = goalsDown;
        if (manager.State == GameState.Playing && toggleGoals)
        {
            ShowingGoals = !ShowingGoals;
            showBackpack = false;
        }
        if (manager.State != GameState.Playing) ShowingGoals = false;
        if (backpackPressed && manager.State == GameState.Playing)
        {
            ShowingGoals = false;
            showBackpack = !showBackpack;
            if (showBackpack)
            {
                guide.Clear();
                var catalog = Resources.Load<OreCatalog>("OreCatalog");
                if (catalog != null)
                    foreach (var ore in catalog.ores)
                        if (ore != null && !guide.Contains(ore)) guide.Add(ore);
                foreach (var pair in manager.Inventory.Items)
                    if (!guide.Contains(pair.Key)) guide.Add(pair.Key);
                guide.Sort((a, b) => a.SellPrice.CompareTo(b.SellPrice));
            }
        }
        if (manager.State != GameState.Playing) showBackpack = false;

        // 暫停：Esc 或手把 Start
        bool pausePressed =
            (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);

        if (settingsOpen)
        {
            SettingsInput(pausePressed);
            return;
        }
        if (manager.State == GameState.Paused && !ShopUI.ConsumesInput &&
            (Keyboard.current?.sKey.wasPressedThisFrame == true || Gamepad.current?.buttonNorth.wasPressedThisFrame == true))
        {
            OpenSettings();
            return;
        }

        if (manager.State == GameState.Paused && !ShopUI.ConsumesInput &&
            (Keyboard.current?.f5Key.wasPressedThisFrame == true || Gamepad.current?.rightShoulder.wasPressedThisFrame == true))
        {
            manager.SaveRun();
            return;
        }

        // 商店面板開著時，Esc 是用來關商店的（商店是靠暫停實作的，但不該跳出暫停選單）
        if (pausePressed && !ShopUI.ConsumesInput)
        {
            if (manager.State == GameState.Playing)
                manager.Pause();
            else if (manager.State == GameState.Paused)
                manager.Resume();
        }

        // 進入暫停／通關畫面時，把滑鼠放出來才按得到按鈕
        GameState state = manager.State;
        if (state != lastState)
        {
            if (state == GameState.Paused || state == GameState.Victory)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }


            lastState = state;
        }

        // 手把操作：暫停時 A／B 繼續，Select 回主選單（商店開著時 A 是商店的按鈕，不處理）
        if ((state == GameState.Paused && !ShopUI.ConsumesInput && !pausePressed) || state == GameState.Victory)
        {
            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                if (state == GameState.Paused && pad.buttonWest.wasPressedThisFrame)
                    Rescue(manager);
                else if (pad.buttonSouth.wasPressedThisFrame || (state == GameState.Paused && pad.buttonEast.wasPressedThisFrame))
                    PrimaryAction(manager);
                else if (state == GameState.Paused ? pad.selectButton.wasPressedThisFrame : pad.buttonEast.wasPressedThisFrame)
                    BackToMenu(manager);
            }
        }
    }

    public void BindHud(GameplayHUD hud) => teamHud = hud;

    /// <summary>目前啟用中的 GameplayHUD（隊友做的 Canvas），沒有就回傳 null。</summary>
    private GameplayHUD FindTeamHud()
    {
        if (teamHud != null && teamHud.isActiveAndEnabled)
            return teamHud;

        teamHud = null;
        if (Time.unscaledTime < nextHudSearch)
            return null;

        // 不要每個畫格都找，每 0.5 秒找一次就夠了
        nextHudSearch = Time.unscaledTime + 0.5f;
        GameplayHUD found = FindFirstObjectByType<GameplayHUD>();
        if (found != null && found.isActiveAndEnabled)
            teamHud = found;

        return teamHud;
    }

    private static void PushToTeamHud(GameManager manager, GameplayHUD hud)
    {
        hud.SetMoney(manager.Money);
        hud.SetOreCount(manager.Inventory.TotalCount);

        LevelController level = manager.CurrentLevel;
        if (level != null)
        {
            hud.SetObjective(level.GetObjectiveText());
            hud.SetPoisonNormalized(level.Gas != null ? level.Gas.Normalized : 0f);
        }
        else
        {
            // 不在關卡裡（例如交易大廳）
            hud.SetObjective(manager.LobbyGoal());
            hud.SetPoisonNormalized(0f);
        }

        // The locked return portal overlaps the first digging area.
        string hint = manager.LearningToMine || Machine.Nearby == null ?
            TutorialGuide.CurrentHint : Machine.Nearby.Prompt;
        hud.SetInteractionHint(hint ?? "");
    }

    private static void Rescue(GameManager manager)
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        if (player == null) return;
        player.ReturnToSpawn();
        manager.Resume();
    }

    private void PrimaryAction(GameManager manager)
    {
        if (manager.State == GameState.Paused)
            manager.Resume();
        else if (manager.State == GameState.Victory)
            RestartRun(manager);
    }

    private void RestartRun(GameManager manager)
    {
        Time.timeScale = 1f;
        manager.ResetRun();

        // 進度已經重置，所以要回到第 1 關；沒有 Tutorial 場景的舊版單一場景專案才重新載入目前場景
        string target = Application.CanStreamedLevelBeLoaded(FirstLevelSceneName)
            ? FirstLevelSceneName
            : SceneManager.GetActiveScene().name;
        SceneManager.LoadScene(target);
    }

    private void BackToMenu(GameManager manager)
    {
        if (!manager.SaveRun())
        {
            manager.Pause();
            return;
        }
        manager.ResetRun();
        SceneManager.LoadScene(MainMenuSceneName);
    }

    // Dynamic atlas data can be regenerated by another editor before a merge.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AllowAdditionalFontAtlases()
    {
        var font = TMPro.TMP_Settings.defaultFontAsset;
        if (font != null)
            font.isMultiAtlasTexturesEnabled = true;
    }

    private GUIStyle buttonStyle;

    private void EnsureStyles()
    {
        if (labelStyle != null)
            return;

        Font source = TMPro.TMP_Settings.defaultFontAsset?.sourceFontFile;
        buttonStyle = new GUIStyle(GUI.skin.button) { font = source, fontSize = 16 };
        labelStyle = new GUIStyle(GUI.skin.label) { font = source, fontSize = 16, wordWrap = true };
        rightStyle = new GUIStyle(labelStyle) { alignment = TextAnchor.UpperRight };
        centerStyle = new GUIStyle(labelStyle) { alignment = TextAnchor.UpperCenter };
        bigStyle = new GUIStyle(labelStyle)
        {
            fontSize = 22,
            wordWrap = true,
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold
        };
    }

    // 版面用「虛擬解析度」排：以 720 高為基準依螢幕縮放，字和框一起放大縮小，文字才不會被框切掉
    private float uiScale = 1f;
    private float VW { get { return Screen.width / uiScale; } }
    private float VH { get { return Screen.height / uiScale; } }

    /// <summary>會自動換行的文字：框寬固定，高度依字數撐開，不會被切掉。</summary>
    private void WrapLabel(float centerX, float y, float maxWidth, string text, GUIStyle style)
    {
        float width = Mathf.Min(maxWidth, VW - 32f);
        float height = Mathf.Max(24f, style.CalcHeight(new GUIContent(text), width));
        GUI.Label(new Rect(centerX - width * 0.5f, y, width, height), text, style);
    }

    private void OnGUI()
    {
        if (SceneManager.GetActiveScene().name == MainMenuSceneName || TutorialCompleteUI.ConsumesInput) return;
        if (!Application.isPlaying)
            return;

        uiScale = Mathf.Clamp(Mathf.Min(Screen.height / 720f, Screen.width / 800f), .35f, 4f);
        Matrix4x4 oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
        try { DrawAll(); }
        finally { GUI.matrix = oldMatrix; }
    }

    private void DrawAll()
    {
        EnsureStyles();
        GameManager manager = GameManager.Instance;

        if (SuppliesOpen)
        {
            DrawSupplies(manager);
            if (SuppliesOpen && ShopUI.OffersSupplies) DrawPurchaseHint(manager);
            return;
        }
        if (ShopUI.IsOpen) return;

        // 有隊友的 GameplayHUD 就交給它顯示，不要畫兩份
        if (teamHud == null)
        {
            DrawStats(manager);
            DrawObjective(manager);
            DrawGas(manager);

            if (Machine.Nearby != null)
            {
                WrapLabel(VW * 0.5f, VH - 130f, 800f, Machine.Nearby.Prompt, bigStyle);
            }

            if (!string.IsNullOrEmpty(TutorialGuide.CurrentHint) && manager.State == GameState.Playing)
            {
                WrapLabel(VW * 0.5f, VH - 175f, 900f, TutorialGuide.CurrentHint, centerStyle);
            }
        }

        if (ManualPage >= 0) { DrawManual(); return; }
        if (settingsOpen) { DrawSettings(); return; }
        if (!showBackpack && manager.State == GameState.Playing)
        {
            if (!ShowingGoals)
            {
                if (manager.CurrentLevel != null) DrawMineInfo(manager.CurrentLevel);
                else DrawLobbyRoute();
            }
            DrawJournal(manager);
            if (ShowingGoals) return;
        }
        if (showBackpack && manager.State == GameState.Playing)
            DrawBackpack(manager);

        if (Time.unscaledTime - messageTime < messageDuration)
        {
            WrapLabel(VW * 0.5f, VH * 0.62f, 900f, message, bigStyle);
        }

        if (manager.State == GameState.LevelComplete)
            GUI.Label(new Rect(0f, VH * 0.3f, VW, 60f), "關卡完成！", bigStyle);
        else if (manager.State == GameState.Victory)
            DrawEndScreen(manager, "恭喜通關！", "你還清了金脈集團的債務，終於可以離開礦坑了", "重新開始");
        else if (manager.State == GameState.Paused && !ShopUI.IsOpen)
            DrawEndScreen(manager, "暫停", null, "繼續遊戲");
    }

    /// <summary>暫停與通關共用的全螢幕畫面：標題、統計，以及兩個按鈕。</summary>
    private void DrawEndScreen(GameManager manager, string title, string subtitle, string primaryText)
    {
        Color previous = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.75f);
        GUI.DrawTexture(new Rect(0f, 0f, VW, VH), Texture2D.whiteTexture);
        GUI.color = previous;

        float centerX = VW * 0.5f;
        float y = VH * 0.2f;
        Fill(new Rect(centerX - 250, y - 16, 500, 452), new Color(.035f,.07f,.11f,.98f));
        Fill(new Rect(centerX - 250, y - 16, 500, 4), new Color(.98f,.71f,.33f));
        GUI.Label(new Rect(centerX - 400f, y, 800f, 50f), title, bigStyle);
        y += 50f;

        if (!string.IsNullOrEmpty(subtitle))
        {
            WrapLabel(centerX, y, 800f, subtitle, centerStyle);
            y += 50f;
        }

        GUI.Label(new Rect(centerX - 400f, y, 800f, 26f),
            $"金錢 ${manager.Money:N0}　債務 ${manager.Debt:N0}　裝備 Lv.{manager.EquipmentLevel}",
            centerStyle);
        GUI.Label(new Rect(centerX - 400f, y + 28f, 800f, 26f),
            "挖到礦物 " + manager.TotalOreCollected + " 個　賣出 " + manager.SellCount + " 次",
            centerStyle);
        y += 90f;

        if (GUI.Button(new Rect(centerX - 120f, y, 240f, 44f), primaryText + (manager.State == GameState.Paused ? "（手把 A / B）" : "（手把 A）"), buttonStyle))
            PrimaryAction(manager);

        if (GUI.Button(new Rect(centerX - 120f, y + 56f, 240f, 44f), manager.State == GameState.Paused ? "回主選單（Select）" : "回主選單（手把 B）", buttonStyle))
            BackToMenu(manager);

        if (manager.State == GameState.Paused &&
            GUI.Button(new Rect(centerX - 120f, y + 112f, 240f, 44f), "返回起點（手把 X）", buttonStyle))
            Rescue(manager);
        if (manager.State == GameState.Paused &&
            GUI.Button(new Rect(centerX - 120f, y + 168f, 240f, 44f), "遊戲設定（S / 手把 Y）", buttonStyle))
            OpenSettings();
        if (manager.State == GameState.Paused)
        {
            if (GUI.Button(new Rect(centerX - 212, y + 224, 207, 40), "礦工手冊（F1 / LB）", buttonStyle))
                OpenManual(manager);
            if (GUI.Button(new Rect(centerX + 5, y + 224, 207, 40), "立即儲存（F5 / RB）", buttonStyle))
                manager.SaveRun();
            GUI.Label(new Rect(centerX - 245, y + 271, 490, 25), manager.SaveStatus, centerStyle);
        }
    }

    private void DrawStats(GameManager manager)
    {
        float x = VW - 332f;
        float y = 12f;
        GUI.Label(new Rect(x, y, 320f, 24f), "金錢 $" + manager.Money, rightStyle);
        GUI.Label(new Rect(x, y + 24f, 320f, 24f), "債務 $" + manager.Debt, rightStyle);
        GUI.Label(new Rect(x, y + 48f, 320f, 24f),
            "裝備 Lv." + manager.EquipmentLevel + "/" + manager.MaxEquipmentLevel, rightStyle);

        y += 76f;
        List<string> lines = new List<string>();
        foreach (KeyValuePair<OreData, int> pair in manager.Inventory.Items)
            lines.Add(pair.Key.DisplayName + " x" + pair.Value);

        string packText = lines.Count == 0 ? "背包：空" : "背包：" + string.Join("、", lines);
        GUI.Label(new Rect(x, y, 320f, Mathf.Max(24f, rightStyle.CalcHeight(new GUIContent(packText), 320f))), packText, rightStyle);
    }

    private static void Fill(Rect rect, Color tint)
    {
        Color old = GUI.color;
        GUI.color = tint;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }

    private void DrawBackpack(GameManager manager)
    {
        float width = Mathf.Min(408f, VW - 32f);
        float row = Mathf.Min(30f, (VH - 166f) / Mathf.Max(1, guide.Count));
        float height = 150f + row * guide.Count;
        float x = 24f, y = Mathf.Max(12f, (VH - height) / 2f);
        Fill(new Rect(x - 10, y - 8, width + 12, height), new Color(.04f,.08f,.12f,.96f));
        Fill(new Rect(x - 10, y - 8, width + 12, 3), new Color(1f,.76f,.36f));
        GUI.Label(new Rect(x, y, width, 26), $"礦物圖鑑　背包共 {manager.Inventory.TotalCount} 個", labelStyle);
        y += 28;
        GUI.Label(new Rect(x, y, width, 26),
            $"裝備 Lv.{manager.EquipmentLevel}　每擊 {manager.MiningDamage} 點　速度 {manager.MiningSpeed:0%}", labelStyle);
        y += 32;
        void DrawRow(string name, string price, string count, string sum)
        {
            GUI.Label(new Rect(x, y, width * .31f, row), name, labelStyle);
            GUI.Label(new Rect(x + width * .31f, y, width * .19f, row), price, rightStyle);
            GUI.Label(new Rect(x + width * .51f, y, width * .16f, row), count, rightStyle);
            GUI.Label(new Rect(x + width * .68f, y, width * .29f, row), sum, rightStyle);
            y += row;
        }
        DrawRow("礦物", "單價", "持有", "小計");
        foreach (var ore in guide)
        {
            int count = manager.Inventory.Count(ore);
            if (count > 0) Fill(new Rect(x, y, width - 8, row), new Color(.12f,.43f,.4f,.42f));
            DrawRow(ore.DisplayName, $"${ore.SellPrice:N0}", count.ToString(), $"${(long)ore.SellPrice * count:N0}");
        }
        y += 6;
        GUI.Label(new Rect(x, y, width, 26), $"出售總額　${manager.Inventory.GetTotalValue():N0}", labelStyle);
        GUI.Label(new Rect(x, y + 24, width, 24), "Tab / Select 關閉　Q / RB 隨身補給", labelStyle);
    }

    private void DrawObjective(GameManager manager)
    {
        LevelController level = manager.CurrentLevel;
        if (level == null)
            return;

        GUI.Label(new Rect(VW * 0.5f - 400f, 8f, 800f, 34f),
            "第 " + level.LevelIndex + " 關　" + level.LevelTitle, bigStyle);
        WrapLabel(VW * 0.5f, 40f, 900f, "目標：" + level.GetObjectiveText(), centerStyle);
    }

    private void DrawGas(GameManager manager)
    {
        LevelController level = manager.CurrentLevel;
        if (level == null || level.Gas == null)
            return;

        float width = 300f;
        Rect bar = new Rect(VW * 0.5f - width * 0.5f, VH - 60f, width, 18f);
        float fill = level.Gas.Normalized;

        Color previous = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(bar, Texture2D.whiteTexture);
        GUI.color = Color.Lerp(new Color(0.5f, 0.9f, 0.3f), new Color(0.9f, 0.2f, 0.2f), fill);
        GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * fill, bar.height), Texture2D.whiteTexture);
        GUI.color = previous;

        string status = SafeZone.PlayerInside ? "（安全區：恢復中）" : "";
        GUI.Label(new Rect(bar.x, bar.y - 26f, width + 100f, 26f), "毒氣 " + Mathf.RoundToInt(fill * 100f) + "%" + status, labelStyle);
    }
}
