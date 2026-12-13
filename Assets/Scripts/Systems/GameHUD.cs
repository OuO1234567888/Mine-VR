using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 測試用的簡易 HUD（用 OnGUI 畫，會自動由 GameManager 加上）。
/// 注意：OnGUI 在 VR 頭盔裡看不到，只能在電腦視窗測試用。
/// 正式的 VR UI 請由 UI 負責的組員做 World Space Canvas，
/// 並訂閱 GameManager 的 StatsChanged / MessageRaised 等事件即可。
/// </summary>
public class GameHUD : MonoBehaviour
{
    private const float MinMessageDuration = 3f;
    private const string MainMenuSceneName = "MainMenu";

    private string message = "";
    private float messageTime = -999f;
    private float messageDuration = MinMessageDuration;
    private GameState lastState = GameState.Playing;
    private GUIStyle labelStyle;
    private GUIStyle bigStyle;
    private GUIStyle rightStyle;
    private GUIStyle centerStyle;

    private void OnEnable()
    {
        GameManager.Instance.MessageRaised += OnMessage;
    }

    private void OnDisable()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.MessageRaised -= OnMessage;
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
        GameManager manager = GameManager.Instance;

        // 暫停：Esc 或手把 Start（PlayerController 也用這兩個鍵解鎖滑鼠，剛好一起生效）
        bool pausePressed =
            (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);

        if (pausePressed)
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

            // 通關後把時間停住，避免玩家還在背景亂跑；離開通關畫面時 GameManager 會把時間恢復
            if (state == GameState.Victory)
                Time.timeScale = 0f;

            lastState = state;
        }

        // 手把操作：A 繼續／重新開始，B 回主選單
        if (state == GameState.Paused || state == GameState.Victory)
        {
            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                if (pad.buttonSouth.wasPressedThisFrame)
                    PrimaryAction(manager);
                else if (pad.buttonEast.wasPressedThisFrame)
                    BackToMenu(manager);
            }
        }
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
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void BackToMenu(GameManager manager)
    {
        Time.timeScale = 1f;
        manager.ResetRun();
        SceneManager.LoadScene(MainMenuSceneName);
    }

    private void EnsureStyles()
    {
        if (labelStyle != null)
            return;

        labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 16 };
        rightStyle = new GUIStyle(labelStyle) { alignment = TextAnchor.UpperRight };
        centerStyle = new GUIStyle(labelStyle) { alignment = TextAnchor.UpperCenter };
        bigStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 28,
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold
        };
    }

    private void OnGUI()
    {
        if (!Application.isPlaying)
            return;

        EnsureStyles();
        GameManager manager = GameManager.Instance;

        DrawStats(manager);
        DrawObjective(manager);
        DrawGas(manager);

        if (Machine.Nearby != null)
        {
            GUI.Label(new Rect(Screen.width * 0.5f - 250f, Screen.height - 110f, 500f, 30f),
                Machine.Nearby.Prompt, bigStyle);
        }

        if (!string.IsNullOrEmpty(TutorialGuide.CurrentHint) && manager.State == GameState.Playing)
        {
            GUI.Label(new Rect(Screen.width * 0.5f - 450f, Screen.height - 150f, 900f, 30f),
                TutorialGuide.CurrentHint, centerStyle);
        }

        if (Time.unscaledTime - messageTime < messageDuration)
        {
            GUI.Label(new Rect(Screen.width * 0.5f - 300f, Screen.height * 0.62f, 600f, 40f),
                message, bigStyle);
        }

        if (manager.State == GameState.LevelComplete)
            GUI.Label(new Rect(0f, Screen.height * 0.3f, Screen.width, 60f), "關卡完成！", bigStyle);
        else if (manager.State == GameState.Victory)
            DrawEndScreen(manager, "恭喜通關！", "你還清了金脈集團的債務，終於可以離開礦坑了", "重新開始");
        else if (manager.State == GameState.Paused)
            DrawEndScreen(manager, "暫停", null, "繼續遊戲");
    }

    /// <summary>暫停與通關共用的全螢幕畫面：標題、統計，以及兩個按鈕。</summary>
    private void DrawEndScreen(GameManager manager, string title, string subtitle, string primaryText)
    {
        Color previous = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.75f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = previous;

        float centerX = Screen.width * 0.5f;
        float y = Screen.height * 0.2f;
        GUI.Label(new Rect(centerX - 300f, y, 600f, 50f), title, bigStyle);
        y += 50f;

        if (!string.IsNullOrEmpty(subtitle))
        {
            GUI.Label(new Rect(centerX - 350f, y, 700f, 30f), subtitle, centerStyle);
            y += 40f;
        }

        GUI.Label(new Rect(centerX - 300f, y, 600f, 24f),
            "金錢 $" + manager.Money + "　債務 $" + manager.Debt + "　裝備 Lv." + manager.EquipmentLevel,
            centerStyle);
        GUI.Label(new Rect(centerX - 300f, y + 26f, 600f, 24f),
            "挖到礦物 " + manager.TotalOreCollected + " 個　賣出 " + manager.SellCount + " 次",
            centerStyle);
        y += 80f;

        if (GUI.Button(new Rect(centerX - 120f, y, 240f, 44f), primaryText + "（手把 A）"))
            PrimaryAction(manager);

        if (GUI.Button(new Rect(centerX - 120f, y + 56f, 240f, 44f), "回主選單（手把 B）"))
            BackToMenu(manager);
    }

    private void DrawStats(GameManager manager)
    {
        float x = Screen.width - 272f;
        float y = 12f;
        GUI.Label(new Rect(x, y, 260f, 24f), "金錢 $" + manager.Money, rightStyle);
        GUI.Label(new Rect(x, y + 24f, 260f, 24f), "債務 $" + manager.Debt, rightStyle);
        GUI.Label(new Rect(x, y + 48f, 260f, 24f),
            "裝備 Lv." + manager.EquipmentLevel + "/" + manager.MaxEquipmentLevel, rightStyle);

        y += 76f;
        List<string> lines = new List<string>();
        foreach (KeyValuePair<OreData, int> pair in manager.Inventory.Items)
            lines.Add(pair.Key.DisplayName + " x" + pair.Value);

        GUI.Label(new Rect(x, y, 260f, 24f),
            lines.Count == 0 ? "背包：空" : "背包：" + string.Join("、", lines), rightStyle);
    }

    private void DrawObjective(GameManager manager)
    {
        LevelController level = manager.CurrentLevel;
        if (level == null)
            return;

        GUI.Label(new Rect(Screen.width * 0.5f - 300f, 8f, 600f, 28f),
            "第 " + level.LevelIndex + " 關　" + level.LevelTitle, bigStyle);
        GUI.Label(new Rect(Screen.width * 0.5f - 300f, 40f, 600f, 24f),
            "目標：" + level.GetObjectiveText(),
            centerStyle);
    }

    private void DrawGas(GameManager manager)
    {
        LevelController level = manager.CurrentLevel;
        if (level == null || level.Gas == null)
            return;

        float width = 300f;
        Rect bar = new Rect(Screen.width * 0.5f - width * 0.5f, Screen.height - 60f, width, 18f);
        float fill = level.Gas.Normalized;

        Color previous = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(bar, Texture2D.whiteTexture);
        GUI.color = Color.Lerp(new Color(0.5f, 0.9f, 0.3f), new Color(0.9f, 0.2f, 0.2f), fill);
        GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * fill, bar.height), Texture2D.whiteTexture);
        GUI.color = previous;

        string status = SafeZone.PlayerInside ? "（安全區：恢復中）" : "";
        GUI.Label(new Rect(bar.x, bar.y - 24f, width + 100f, 24f), "毒氣 " + Mathf.RoundToInt(fill * 100f) + "%" + status, labelStyle);
    }
}
