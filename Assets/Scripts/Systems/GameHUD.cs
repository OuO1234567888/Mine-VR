using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 測試用的簡易 HUD（用 OnGUI 畫，會自動由 GameManager 加上）。
/// 注意：OnGUI 在 VR 頭盔裡看不到，只能在電腦視窗測試用。
/// 正式的 VR UI 請由 UI 負責的組員做 World Space Canvas，
/// 並訂閱 GameManager 的 StatsChanged / MessageRaised 等事件即可。
/// </summary>
public class GameHUD : MonoBehaviour
{
    private const float MessageDuration = 3f;

    private string message = "";
    private float messageTime = -999f;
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

        if (Time.unscaledTime - messageTime < MessageDuration)
        {
            GUI.Label(new Rect(Screen.width * 0.5f - 300f, Screen.height * 0.62f, 600f, 40f),
                message, bigStyle);
        }

        if (manager.State == GameState.LevelComplete)
            GUI.Label(new Rect(0f, Screen.height * 0.3f, Screen.width, 60f), "關卡完成！", bigStyle);
        else if (manager.State == GameState.Victory)
            GUI.Label(new Rect(0f, Screen.height * 0.3f, Screen.width, 60f), "恭喜通關！", bigStyle);
        else if (manager.State == GameState.Paused)
            GUI.Label(new Rect(0f, Screen.height * 0.3f, Screen.width, 60f), "暫停", bigStyle);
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
