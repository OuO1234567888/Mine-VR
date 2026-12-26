using UnityEngine;
using UnityEngine.InputSystem;

public partial class GameHUD
{
    public static bool SuppliesOpen { get; private set; }
    private static int supplyClosedFrame = -1;
    public static bool SupplyInput => SuppliesOpen || supplyClosedFrame == Time.frameCount;
    private int selectedSupply;
    private string supplyNote;

    public void OpenCounter()
    {
        if (ShopUI.OffersSupplies && !SuppliesOpen) ToggleSupplies();
    }

    public void CloseCounter()
    {
        if (ShopUI.IsOpen && SuppliesOpen) ToggleSupplies();
    }

    private void ToggleSupplies()
    {
        SuppliesOpen = !SuppliesOpen;
        if (!SuppliesOpen) supplyClosedFrame = Time.frameCount;
        var game = GameManager.Instance;
        bool oxygen = (game.CurrentLevel != null && game.CurrentLevel.IsFinalDebtLevel && game.NeedsOxygen) ||
            (ShopUI.IsOpen && game.HasCompletedLevel(3) && game.MissingBottle);
        selectedSupply = (int)(game.TrainingMine ? Supply.Scanner : oxygen ? Supply.Oxygen : Supply.Antidote);
        supplyNote = "";
        showBackpack = ShowingGoals = false;
        if (ShopUI.IsOpen) ShopUI.Instance.ShowSupplies(SuppliesOpen);
        else
        {
            Cursor.lockState = SuppliesOpen ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = SuppliesOpen;
        }
    }

    private void ChooseSupply(GameManager game)
    {
        var item = (Supply)selectedSupply;
        if (ShopUI.IsOpen) game.BuySupply(item, out supplyNote);
        else if (game.UseSupply(item, out supplyNote))
        {
            string result = supplyNote;
            ToggleSupplies();
            game.ShowMessage(result);
            if (item == Supply.Scanner) nearbyMode = false;
            nextScan = 0;
        }
    }

    private bool SupplyControls(GameManager game)
    {
        if (ShopUI.IsOpen && !ShopUI.OffersSupplies) return false;
        var kb = Keyboard.current;
        var pad = Gamepad.current;
        if (game.State != GameState.Playing && !ShopUI.IsOpen)
        {
            SuppliesOpen = false;
            return false;
        }
        if (kb?.qKey.wasPressedThisFrame == true || pad?.rightShoulder.wasPressedThisFrame == true)
        {
            ToggleSupplies();
            return true;
        }
        if (!SuppliesOpen) return false;
        if (kb?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true ||
            kb?.tabKey.wasPressedThisFrame == true || pad?.selectButton.wasPressedThisFrame == true)
        {
            ToggleSupplies();
            return true;
        }
        int delta = 0;
        if (kb?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true) delta--;
        if (kb?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true) delta++;
        int count = GameManager.Products.Length;
        selectedSupply = (selectedSupply + delta + count) % count;
        if (delta != 0) supplyNote = "";
        if (kb?.enterKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)
            ChooseSupply(game);
        return true;
    }

    private void DrawSupplies(GameManager game)
    {
        bool shop = ShopUI.IsOpen;
        float w = Mathf.Min(520, VW - 24), x = (VW - w) / 2, y = (VH - 440) / 2;
        var amber = new Color(1f,.76f,.36f);
        Fill(new Rect(x,y,w,440), new Color(.035f,.07f,.12f,.98f));
        Fill(new Rect(x,y,w,4), amber);
        GUI.Label(new Rect(x,y+9,w,36), shop ? $"礦坊補給　${game.Money:N0}" : "隨身補給", bigStyle);
        string status = game.TrainingMine ? "教學限定　可重複借用探測器，離開後歸還" : shop ? "選取商品後確認購買，每次購買一件" :
            game.CurrentLevel != null && game.CurrentLevel.Gas != null ?
            $"毒氣 {game.CurrentLevel.Gas.Normalized:0%}　使用道具時遊戲仍在進行" : "進入正式礦坑後可使用";
        GUI.Label(new Rect(x,y+48,w,25), status, centerStyle);
        for (int i = 0; i < GameManager.Products.Length; i++)
        {
            var item = (Supply)i;
            var product = GameManager.Products[i];
            float top = y + 78 + i * 36;
            var rect = new Rect(x+14,top,w-28,34);
            Fill(rect, selectedSupply == i ? new Color(.13f,.37f,.4f) : new Color(.08f,.13f,.19f));
            if (selectedSupply == i) Fill(new Rect(x+14,top,4,34),amber);
            GUI.Label(new Rect(x+26,top+5,w*.42f,26), product.name, labelStyle);
            GUI.Label(new Rect(x+w*.44f,top+5,w*.25f,26),
                game.TrainingMine && item == Supply.Scanner ? "教學借用" : $"持有 {game.Stock(item)}/{GameManager.Capacity(item)}", centerStyle);
            GUI.Label(new Rect(x+w*.69f,top+5,w*.25f,26),
                shop ? $"＄{game.SupplyPrice(item):N0}" : game.TrainingMine ? (item == Supply.Scanner ? "免費" : "未開放") : item == Supply.Insurance ? "自動" : "消耗品", rightStyle);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) { selectedSupply = i; supplyNote = ""; }
        }
        GUI.Label(new Rect(x+14,y+300,w-28,46), game.TrainingMine && selectedSupply == (int)Supply.Scanner ?
            "使用後顯示附近礦物方向及挖掘點，持續 30 秒" : GameManager.Products[selectedSupply].description, centerStyle);
        GUI.Label(new Rect(x+8,y+347,w-16,26), string.IsNullOrEmpty(supplyNote) ?
            "方向鍵選擇　Enter / A 確認　Esc / B 返回" : supplyNote, centerStyle);
        if (GUI.Button(new Rect(x+14,y+382,w/2-20,42), shop ? "購買一件" : "使用道具", buttonStyle))
            ChooseSupply(game);
        if (GUI.Button(new Rect(x+w/2+6,y+382,w/2-20,42), "返回", buttonStyle)) ToggleSupplies();
    }
}
