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

        selectedSupply = 0;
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
                supplyNote = "請在 HandAnchor 指定稿子 Prefab";
                return;
            }

            ToggleSupplies();
            game.ShowMessage("已裝備稿子");
            return;
        }

        Supply supply = (Supply)(selectedSupply - 1);

        if (supply == Supply.Insurance)
        {
            supplyNote = "背包保險會自動生效，不需裝備";
            return;
        }

        if (game.Stock(supply) <= 0)
        {
            supplyNote = "沒有這個道具";
            return;
        }

        if (!TryGetHeldItem(supply, out var heldItem) || !held.Equip(heldItem))
        {
            supplyNote = "請在 HandAnchor 指定這個道具的 Prefab";
            return;
        }

        ToggleSupplies();
        game.ShowMessage("已裝備" + GameManager.Products[(int)supply].name);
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
        float y = (VH - 500) / 2;
        var amber = new Color(1f, .76f, .36f);

        Fill(new Rect(x, y, w, 500), new Color(.035f, .07f, .12f, .98f));
        Fill(new Rect(x, y, w, 4), amber);

        GUI.Label(new Rect(x, y + 9, w, 36),
            shop ? $"礦坊補給　${game.Money:N0}" : "手持道具／隨身補給",
            bigStyle);

        string status = shop
            ? "選取商品後確認購買，每次購買一件"
            : "稿子與炸藥會裝備；其他補給選取後立即使用";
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
                name = "稿子";
                amount = "可裝備";
                right = "工具";
            }
            else
            {
                int supplyIndex = shop ? i : i - 1;
                Supply item = (Supply)supplyIndex;
                var product = GameManager.Products[supplyIndex];

                name = product.name;
                amount = $"持有 {game.Stock(item)}/{GameManager.Capacity(item)}";
                right = shop
                    ? $"＄{product.price:N0}"
                    : item == Supply.Insurance ? "自動" : "補給";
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
            description = "裝備稿子後，按住挖掘鍵採礦。";
        }
        else
        {
            int supplyIndex = shop ? selectedSupply : selectedSupply - 1;
            description = GameManager.Products[supplyIndex].description;
        }

        GUI.Label(new Rect(x + 14, y + 334, w - 28, 44), description, centerStyle);
        GUI.Label(new Rect(x + 8, y + 380, w - 16, 26),
            string.IsNullOrEmpty(supplyNote)
                ? "方向鍵選擇　Enter / A 確認　Esc / B 返回"
                : supplyNote,
            centerStyle);

        if (GUI.Button(new Rect(x + 14, y + 416, w / 2 - 20, 42),
            shop ? "購買一件" : "確認選擇", buttonStyle))
            ChooseSupply(game);

        if (GUI.Button(new Rect(x + w / 2 + 6, y + 416, w / 2 - 20, 42),
            "返回", buttonStyle))
            ToggleSupplies();
    }
}