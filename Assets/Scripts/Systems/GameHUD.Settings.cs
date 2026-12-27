using UnityEngine;
using UnityEngine.InputSystem;

public partial class GameHUD
{
    private bool settingsOpen;
    private int selection;
    private static readonly string[] OptionNames = { "遊戲音量", "滑鼠靈敏度", "手把靈敏度", "任務與出口指引", "手把震動" };
    private PlayerController explorer;
    private Machine exitPortal;
    private LevelController trackedLevel;

    private void OpenSettings()
    {
        selection = 0;
        settingsOpen = true;
    }

    private void CloseSettings()
    {
        PlaySettings.Save();
        settingsOpen = false;
    }

    private void Adjust(int direction)
    {
        if (selection == 4) { PlaySettings.Vibration = direction > 0; return; }
        PlaySettings.Apply(PlaySettings.Volume + (selection == 0 ? direction * 5 : 0),
            PlaySettings.Mouse + (selection == 1 ? direction * 5 : 0),
            PlaySettings.Stick + (selection == 2 ? direction * 5 : 0),
            selection == 3 ? direction > 0 : PlaySettings.Guide);
    }

    private void SettingsInput(bool pausePressed)
    {
        var kb = Keyboard.current;
        var pad = Gamepad.current;
        if (pausePressed || kb?.enterKey.wasPressedThisFrame == true ||
            pad?.buttonEast.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)
        {
            CloseSettings();
            return;
        }
        if (kb?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true)
            selection = (selection + OptionNames.Length - 1) % OptionNames.Length;
        if (kb?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true)
            selection = (selection + 1) % OptionNames.Length;
        if (kb?.leftArrowKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true)
            Adjust(-1);
        if (kb?.rightArrowKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true)
            Adjust(1);
        if (kb?.rKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true)
            PlaySettings.Defaults();
    }

    private void DrawSettings()
    {
        Fill(new Rect(0, 0, VW, VH), new Color(0, 0, 0, .72f));
        float width = Mathf.Min(460, VW - 20);
        float x = (VW - width) / 2, y = VH / 2 - 198;
        Fill(new Rect(x, y, width, 396), new Color(.045f,.085f,.13f,.98f));
        Fill(new Rect(x, y, width, 4), new Color(1f,.76f,.36f));
        GUI.Label(new Rect(x, y + 10, width, 38), "遊戲設定", bigStyle);
        for (int i = 0; i < OptionNames.Length; i++)
        {
            float top = y + 56 + i * 48;
            if (selection == i)
                Fill(new Rect(x + 8, top, width - 16, 42), new Color(.14f,.32f,.36f));
            GUI.Label(new Rect(x + 20, top + 8, width - 209, 28), OptionNames[i], labelStyle);
            string value = i switch
            {
                0 => PlaySettings.Volume + "%",
                1 => PlaySettings.Mouse + "%",
                2 => PlaySettings.Stick + "%",
                4 => PlaySettings.Vibration ? "開啟" : "關閉",
                _ => PlaySettings.Guide ? "開啟" : "關閉"
            };
            GUI.Label(new Rect(x + width - 151, top + 8, 88, 28), value, centerStyle);
            if (GUI.Button(new Rect(x + width - 197, top + 4, 44, 34), "-", buttonStyle))
            {
                selection = i;
                Adjust(-1);
            }
            if (GUI.Button(new Rect(x + width - 61, top + 4, 44, 34), "+", buttonStyle))
            {
                selection = i;
                Adjust(1);
            }
        }
        GUI.Label(new Rect(x, y + 300, width, 26), "方向鍵上下選擇，左右調整", centerStyle);
        if (GUI.Button(new Rect(x + 14, y + 336, width / 2 - 20, 42), "恢復預設（R / X）", buttonStyle))
            PlaySettings.Defaults();
        if (GUI.Button(new Rect(x + width / 2 + 6, y + 336, width / 2 - 20, 42), "儲存返回（Esc / B）", buttonStyle))
            CloseSettings();
    }

    public static string Bearing(float angle)
    {
        if (Mathf.Abs(angle) <= 15) return "正前方";
        if (Mathf.Abs(angle) >= 165) return "正後方";
        return (angle < 0 ? "左轉 " : "右轉 ") + Mathf.RoundToInt(Mathf.Abs(angle)) + "°";
    }

    private void DrawMineInfo(LevelController level)
    {
        if (level == null) return;
        if (trackedLevel != level)
        {
            trackedLevel = level;
            nextScan = 0;
            deposits = null;
            explorer = Object.FindAnyObjectByType<PlayerController>();
            exitPortal = null;
            foreach (var machine in Object.FindObjectsByType<Machine>())
                if (machine.IsLobbyExit) { exitPortal = machine; break; }
        }
        if (explorer == null) return;
        float center = VW / 2;
        if (explorer.IsMining)
        {
            Fill(new Rect(center - 72, VH / 2 + 30, 144, 8), Color.black);
            Fill(new Rect(center - 71, VH / 2 + 31, 142 * explorer.MiningProgress, 6), new Color(1,.76f,.36f));
        }
        bool finishedTraining = level.LevelIndex == 1 && !GameManager.Instance.LearningToMine;
        scanUnderPanel = false;
        string prospect = finishedTraining ? null : Prospect(level);
        float panelX = scanUnderPanel ? 17 : VW - 249;
        float y = VH * .30f;
        void Line(string text, Color accent)
        {
            Fill(new Rect(panelX, y, 232, 32), new Color(.03f,.06f,.1f,.88f));
            Fill(new Rect(panelX, y, 4, 32), accent);
            GUI.Label(new Rect(panelX + 5, y + 4, 223, 26), text, centerStyle);
            y += 35;
        }
        if (PlaySettings.Guide && exitPortal != null && !GameManager.Instance.LearningToMine)
        {
            Vector3 offset = exitPortal.transform.position - explorer.transform.position;
            float distance = offset.magnitude;
            offset.y = 0;
            float angle = Vector3.SignedAngle(explorer.transform.forward, offset, Vector3.up);
            string heading = distance < 2 ? "附近" : Bearing(angle);
            Line($"大廳入口　{heading}　{distance:0} m", new Color(.78f,.56f,1f));
        }
        if (PlaySettings.Guide && level.IsFinalDebtLevel)
        {
            var valve = GasSource.Nearest(explorer.transform.position);
            if (valve != null)
            {
                bool optional = GameManager.Instance.SealedCount >= GameManager.RequiredValves;
                var accent = optional ? new Color(.45f,.87f,.72f) : new Color(1f,.72f,.31f);
                string label = (optional ? "額外閥門 " : "毒氣閥門 ") + valve.Number;
                var manager = GameManager.Instance;
                if (manager.NeedsOxygen)
                    Line(manager.Stock(Supply.Oxygen) == 0 ? "回大廳購買氧氣瓶" : "氧氣瓶　Q／RB 開補給", accent);
                if (!valve.InReach) Line(RouteLine(explorer.transform, valve.transform, label), accent);
                else if (!manager.NeedsOxygen) Line("按 E 或手把 Y 關閉閥門", accent);
            }
        }
        if (prospect != null)
        {
            Color signal = coverLayers == 2 ? Color.cyan : new Color(1f, .75f, .22f);
            Line(prospect, signal);
            if (level.LevelIndex > 1)
            {
                string zone = level.LevelIndex == 2 ? "淺層短脈" : level.LevelIndex == 3 ? "金礦帶" : "外圍深脈";
                Line(coverLayers == 0 ? "礦石已露出，對準後挖掘" : $"{zone}　覆岩 {coverLayers} 層", signal);
            }
        }
        var game = GameManager.Instance;
        if (!finishedTraining && prospect == null && game.ScannerSeconds > 0)
            Line("目前模式無可定位礦物", Color.yellow);
        if (level.LevelIndex > 1)
            Line(game.Stock(Supply.Insurance) > 0 ? "補給 Q / RB　已投保" : "隨身補給　Q / RB", new Color(.54f,.83f,.88f));
        if (!finishedTraining && game.ScannerSeconds > 0)
        {
            string mode = game.TrainingMine ? "教學探測" : nearbyMode ? "附近探測" : "稀有探測";
            Line($"{mode}　{Mathf.CeilToInt(game.ScannerSeconds)} 秒", Color.yellow);
            if (!game.TrainingMine) Line("切換模式　T / 十字鍵右", Color.yellow);
        }
        if (game.RushSeconds > 0) Line($"採礦加速  {Mathf.CeilToInt(game.RushSeconds)} 秒", Color.yellow);
        if (game.BreezeSeconds > 0) Line($"通風減毒  {Mathf.CeilToInt(game.BreezeSeconds)} 秒", Color.cyan);
        if (level.Gas != null && level.Gas.isActiveAndEnabled)
        {
            float seconds = level.Gas.SecondsRemaining;
            bool safe = SafeZone.PlayerInside;
            Line(game.OxygenSeconds > 0 ? $"氧氣防護  {Mathf.CeilToInt(game.OxygenSeconds)} 秒" :
                safe ? "安全區　毒氣消退中" : !level.Gas.InMist ? "霧外　留意綠霧邊界" :
                $"霧中　距中毒約 {Mathf.CeilToInt(seconds)} 秒",
                game.OxygenSeconds <= 0 && level.Gas.InMist && seconds <= 15 ? new Color(1f,.36f,.22f) : new Color(.35f,.84f,.67f));
        }
    }
}
