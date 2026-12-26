using UnityEngine;
using UnityEngine.InputSystem;

public partial class GameHUD
{
    public int ManualPage { get; private set; } = -1;

    private static readonly string[] Chapters = { "基本操作", "礦坑生存", "交易大廳", "通關路線" };
    private static readonly (string key, string hint)[][] Pages =
    {
        new (string, string)[]
        {
            ("移動與視角", "WASD 與滑鼠　／　左右搖桿"),
            ("衝刺與跳躍", "左 Shift、空白鍵　／　按下左搖桿、A"),
            ("持續挖掘", "按住滑鼠左鍵或 X，先敲開覆岩再挖礦物。"),
            ("互動", "E 或 Y 互動。進教學後按 Q 或 RB 借探測器。"),
            ("圖鑑與成就", "Tab 或 Select 查背包，H 或十字鍵上查成就。"),
            ("暫停與存檔", "Esc 或 Start 暫停，再按 F5 或 RB 儲存。")
        },
        new (string, string)[]
        {
            ("探測器", "啟用才顯示礦點。橘色一層、青色兩層。T 或十字鍵右切換。"),
            ("拾取", "敲碎礦物後靠近掉落物，確認背包數量增加。"),
            ("毒霧", "地面綠霧會擴散。回到安全區可降低毒氣值。"),
            ("隨身補給", "Q 或 RB 開啟，方向鍵選擇，Enter 或 A 使用。"),
            ("注意時間", "查圖鑑、成就與補給時毒氣仍會累積。"),
            ("脫困", "暫停後選返回起點或按 X。背包和毒氣值保留。")
        },
        new (string, string)[]
        {
            ("賣礦機", "確認後賣出背包裡所有礦物，保留道具與保單。"),
            ("升級機", "付現金升級。賣礦機、升級機都可按 Q 或 RB 補給。"),
            ("製造機", "可用材料升級。若要製造，先核對配方再賣礦。"),
            ("還款機", "確認前先看付款後現金，記得留意補給費用。"),
            ("背包保險", "中毒時保住較貴的一半礦物，空背包不消耗保單。"),
            ("方向指引", "暫停後進入遊戲設定，可關閉任務與出口指引。")
        },
        new (string, string)[]
        {
            ("教學礦坑", "開手冊、Q／RB 借探測器，採 3 顆後回大廳賣礦。"),
            ("小礦坑", "先進入小礦坑，再用現金或材料把裝備升到 Lv.3。"),
            ("中礦坑", "累計繳交 5 顆金礦。回安全區或大廳會自動繳交。"),
            ("大礦坑", "按 E 或 Y 關兩座閥門並還清債務。第二座須先用氧氣瓶。"),
            ("額外目標", "想關滿 3 個閥門，可先留一筆尾款，最後再結清。"),
            ("繼續遊戲", "主選單選開始遊戲，再選繼續遊戲載入進度。")
        }
    };

    private bool HandleManual(GameManager game)
    {
        if (game.State != GameState.Paused) ManualPage = -1;
        if (settingsOpen || ShopUI.ConsumesInput || SupplyInput ||
            game.State is not (GameState.Playing or GameState.Paused)) return false;
        var keyboard = Keyboard.current;
        var pad = Gamepad.current;
        bool toggle = keyboard?.f1Key.wasPressedThisFrame == true || pad?.leftShoulder.wasPressedThisFrame == true;
        if (ManualPage < 0)
        {
            if (!toggle) return false;
            game.Pause();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            showBackpack = ShowingGoals = false;
            OpenManual(game);
            return true;
        }
        if (toggle || keyboard?.escapeKey.wasPressedThisFrame == true ||
            pad?.buttonEast.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true)
            ManualPage = -1;
        else if (keyboard?.leftArrowKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true)
            TurnPage(-1);
        else if (keyboard?.rightArrowKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true ||
            pad?.buttonSouth.wasPressedThisFrame == true || keyboard?.enterKey.wasPressedThisFrame == true)
            TurnPage(1);
        return true;
    }

    private void OpenManual(GameManager game)
    {
        ManualPage = 0;
        game.MarkTutorialManualOpened();
    }

    private void TurnPage(int delta) => ManualPage = (ManualPage + delta + Pages.Length) % Pages.Length;

    private void DrawManual()
    {
        const float width = 630, height = 494;
        float x = (VW - width) / 2, y = (VH - height) / 2;
        var amber = new Color(1f, .76f, .35f);
        Fill(new Rect(0, 0, VW, VH), new Color(0, 0, 0, .73f));
        Fill(new Rect(x, y, width, height), new Color(.04f, .08f, .12f, .99f));
        Fill(new Rect(x, y, width, 4), amber);
        GUI.Label(new Rect(x, y + 12, width, 42), "礦工手冊　／　" + Chapters[ManualPage], bigStyle);
        for (int i = 0; i < Chapters.Length; i++)
            Fill(new Rect(x + 20 + i * 149, y + 60, 143, 3), i == ManualPage ? amber : new Color(.18f,.30f,.34f));
        var rows = Pages[ManualPage];
        for (int i = 0; i < rows.Length; i++)
        {
            float top = y + 76 + i * 52;
            if (i % 2 == 0) Fill(new Rect(x+16, top, width-32, 50), new Color(.09f,.17f,.22f));
            GUI.Label(new Rect(x+29, top+12, 117, 32), rows[i].key, labelStyle);
            GUI.Label(new Rect(x+155, top+8, width-186, 44), rows[i].hint, labelStyle);
        }
        GUI.Label(new Rect(x, y+395, width, 26), "方向鍵左右翻頁　　閱讀時遊戲暫停", centerStyle);
        if (GUI.Button(new Rect(x+20, y+430, 170, 44), "上一頁", buttonStyle)) TurnPage(-1);
        if (GUI.Button(new Rect(x+200, y+430, 230, 44), "回暫停選單（Esc / B）", buttonStyle)) ManualPage = -1;
        if (GUI.Button(new Rect(x+440, y+430, 170, 44), "下一頁（Enter / A）", buttonStyle)) TurnPage(1);
    }
}