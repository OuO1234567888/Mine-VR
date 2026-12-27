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
        if (ShopUI.OffersSupplies && !SuppliesOpen)
            ToggleSupplies();
    }

    public void CloseCounter()
    {
        if (ShopUI.IsOpen && SuppliesOpen)
            ToggleSupplies();
    }

    private void ToggleSupplies()
    {
        SuppliesOpen = !SuppliesOpen;

        if (!SuppliesOpen)
            supplyClosedFrame = Time.frameCount;

        var game = GameManager.Instance;
        bool oxygen =
            (game.CurrentLevel != null && game.CurrentLevel.IsFinalDebtLevel && game.NeedsOxygen) ||
            (ShopUI.IsOpen && game.HasCompletedLevel(3) && game.MissingBottle);

        int preferredSupply = (int)(
            game.TrainingMine ? Supply.Scanner :
            oxygen ? Supply.Oxygen :
            Supply.Antidote);

        selectedSupply = preferredSupply + (ShopUI.IsOpen ? 0 : 1);
        if (SuppliesOpen && !ShopUI.IsOpen)
        {
            var hand = Object.FindAnyObjectByType<HeldItemController>();
            if (hand != null && hand.CurrentItem != HeldItemController.Item.Pickaxe)
                selectedSupply = 0; // Reopen to switch straight back to mining.
        }
        supplyNote = "";
        showBackpack = ShowingGoals = false;

        if (ShopUI.IsOpen)
        {
            ShopUI.Instance.ShowSupplies(SuppliesOpen);
        }
        else
        {
            Cursor.lockState = SuppliesOpen ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = SuppliesOpen;
        }
    }

    private static bool TryGetHeldItem(Supply supply, out HeldItemController.Item item)
    {
        switch (supply)
        {
            case Supply.Antidote:
                item = HeldItemController.Item.Antidote;
                return true;
            case Supply.Oxygen:
                item = HeldItemController.Item.Oxygen;
                return true;
            case Supply.Charge:
                item = HeldItemController.Item.Dynamite;
                return true;
            case Supply.Scanner:
                item = HeldItemController.Item.Scanner;
                return true;
            case Supply.Return:
                item = HeldItemController.Item.EmergencyReturn;
                return true;
            default:
                item = HeldItemController.Item.Pickaxe;
                return false;
        }
    }

    public static string SupplyStatus(GameManager game, Supply item)
    {
        if ((item == Supply.Scanner && game.ScannerSeconds > 0) ||
            (item == Supply.Oxygen && game.OxygenSeconds > 0)) return "生效中";
        if (game.Stock(item) == 0) return "未持有";
        return item == Supply.Insurance ? "已投保" : "可裝備";
    }

    private void ChooseSupply(GameManager game)
    {
        if (ShopUI.IsOpen)
        {
            game.BuySupply((Supply)selectedSupply, out supplyNote);
            return;
        }

        var held = Object.FindAnyObjectByType<HeldItemController>();
        if (held == null)
        {
            supplyNote = "找不到手持道具控制器";
            return;
        }

        if (selectedSupply == 0)
        {
            if (!held.Equip(HeldItemController.Item.Pickaxe))
            {
                supplyNote = "請在 HandAnchor 指定礦鎬 Prefab";
                return;
            }

            ToggleSupplies();
            game.ShowMessage("已裝備礦鎬");
            return;
        }

        int supplyIndex = selectedSupply - 1;
        if (supplyIndex < 0 || supplyIndex >= GameManager.Products.Length)
        {
            supplyNote = "無效的道具選擇";
            return;
        }

        Supply supply = (Supply)supplyIndex;

        if (supply == Supply.Insurance)
        {
            supplyNote = game.Stock(supply) == 0 ? "尚未投保，請到大廳購買" : "背包保險會自動生效，不需裝備";
            return;
        }

        bool trainingScanner = game.TrainingMine && supply == Supply.Scanner;
        if (!trainingScanner && (game.TrainingMine || !game.InWorkingMine))
        {
            supplyNote = "此道具限正式礦坑使用";
            return;
        }
        if (supply == Supply.Scanner && game.ScannerSeconds > 0 ||
            supply == Supply.Oxygen && game.OxygenSeconds > 0)
        {
            supplyNote = "效果仍在持續，無需再次裝備";
            return;
        }
        if (!trainingScanner && game.Stock(supply) <= 0)
        {
            supplyNote = "未持有，請到賣礦機或升級機按 Q／RB 購買";
            return;
        }

        if (!TryGetHeldItem(supply, out var heldItem) || !held.Equip(heldItem))
        {
            supplyNote = "請在 HandAnchor 指定這個道具的 Prefab";
            return;
        }

        ToggleSupplies();
        if (supply == Supply.Scanner)
        {
            nearbyMode = false;
            nextScan = 0;
        }
        game.ShowMessage("按左鍵／X 使用，Q／RB 可換回礦鎬");
    }

    private bool SupplyControls(GameManager game)
    {
        if (ShopUI.IsOpen && !ShopUI.OffersSupplies)
            return false;

        var kb = Keyboard.current;
        var pad = Gamepad.current;

        if (game.State != GameState.Playing && !ShopUI.IsOpen)
        {
            SuppliesOpen = false;
            return false;
        }

        if (kb?.qKey.wasPressedThisFrame == true ||
            pad?.rightShoulder.wasPressedThisFrame == true)
        {
            ToggleSupplies();
            return true;
        }

        if (!SuppliesOpen)
            return false;

        if (kb?.escapeKey.wasPressedThisFrame == true ||
            pad?.buttonEast.wasPressedThisFrame == true ||
            kb?.tabKey.wasPressedThisFrame == true ||
            pad?.selectButton.wasPressedThisFrame == true)
        {
            ToggleSupplies();
            return true;
        }

        int delta = 0;

        if (kb?.upArrowKey.wasPressedThisFrame == true ||
            pad?.dpad.up.wasPressedThisFrame == true)
            delta--;

        if (kb?.downArrowKey.wasPressedThisFrame == true ||
            pad?.dpad.down.wasPressedThisFrame == true)
            delta++;

        int count = GameManager.Products.Length + (ShopUI.IsOpen ? 0 : 1);
        selectedSupply = (selectedSupply + delta + count) % count;

        if (delta != 0)
            supplyNote = "";

        if (kb?.enterKey.wasPressedThisFrame == true ||
            pad?.buttonSouth.wasPressedThisFrame == true)
            ChooseSupply(game);

        return true;
    }

    private void DrawSupplies(GameManager game)
    {
        bool shop = ShopUI.IsOpen;
        int count = GameManager.Products.Length + (shop ? 0 : 1);

        float w = Mathf.Min(520, VW - 24);
        float x = (VW - w) / 2;
        float height = 480;
        float y = (VH - height) / 2;
        var amber = new Color(1f, .76f, .36f);

        Fill(new Rect(x, y, w, height), new Color(.035f, .07f, .12f, .98f));
        Fill(new Rect(x, y, w, 4), amber);

        GUI.Label(new Rect(x, y + 9, w, 36),
            shop ? $"礦坊補給　${game.Money:N0}" : "手持道具／隨身補給",
            bigStyle);

        string status = game.TrainingMine
            ? "教學限定　可重複借用探測器，離開後歸還"
            : shop
                ? "選取商品後確認購買，每次購買一件"
                : game.CurrentLevel != null && game.CurrentLevel.Gas != null
                    ? $"毒氣 {game.CurrentLevel.Gas.Normalized:0%}　裝備後按左鍵／X 使用"
                    : "礦鎬與補給可裝備；保險會自動生效";

        GUI.Label(new Rect(x, y + 48, w, 25), status, centerStyle);

        for (int i = 0; i < count; i++)
        {
            float top = y + 78 + i * 36;
            var rect = new Rect(x + 14, top, w - 28, 34);
            bool selected = selectedSupply == i;

            Fill(rect, selected
                ? new Color(.13f, .37f, .4f)
                : new Color(.08f, .13f, .19f));

            if (selected)
                Fill(new Rect(x + 14, top, 4, 34), amber);

            string name;
            string amount;
            string right;

            if (!shop && i == 0)
            {
                name = "礦鎬";
                amount = "可裝備";
                right = "工具";
            }
            else
            {
                int supplyIndex = shop ? i : i - 1;
                Supply item = (Supply)supplyIndex;
                var product = GameManager.Products[supplyIndex];

                name = product.name;
                amount = game.TrainingMine && item == Supply.Scanner
                    ? "教學借用"
                    : $"持有 {game.Stock(item)}/{GameManager.Capacity(item)}";

                right = shop
                    ? $"＄{game.SupplyPrice(item):N0}"
                    : game.TrainingMine
                        ? item == Supply.Scanner ? "免費" : "未開放"
                        : SupplyStatus(game, item);
            }

            GUI.Label(new Rect(x + 26, top + 5, w * .42f, 26), name, labelStyle);
            GUI.Label(new Rect(x + w * .44f, top + 5, w * .25f, 26), amount, centerStyle);
            GUI.Label(new Rect(x + w * .69f, top + 5, w * .25f, 26), right, rightStyle);

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                selectedSupply = i;
                supplyNote = "";
            }
        }

        string description;

        if (!shop && selectedSupply == 0)
        {
            description = "裝備礦鎬後，按住左鍵或手把 X 採礦。";
        }
        else
        {
            int supplyIndex = shop ? selectedSupply : selectedSupply - 1;
            Supply item = (Supply)supplyIndex;

            description = game.TrainingMine && item == Supply.Scanner
                ? "裝備後按左鍵／X 定位 60 秒，自動換回礦鎬"
                : GameManager.Products[supplyIndex].description;
        }

        GUI.Label(new Rect(x + 14, y + 338, w - 28, 40), description, centerStyle);
        GUI.Label(new Rect(x + 8, y + 382, w - 16, 26),
            string.IsNullOrEmpty(supplyNote)
                ? "方向鍵選擇　Enter / A 確認　Esc / B 返回"
                : supplyNote,
            centerStyle);

        if (GUI.Button(new Rect(x + 14, y + 416, w / 2 - 20, 42),
            shop ? "購買一件" : "裝備道具", buttonStyle))
            ChooseSupply(game);

        if (GUI.Button(new Rect(x + w / 2 + 6, y + 416, w / 2 - 20, 42),
            "返回", buttonStyle))
            ToggleSupplies();
    }
}