using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// IDs are persisted in the journal. Append new products instead of reordering.
public enum Supply { Antidote, Oxygen, Charge, Scanner, Return, Insurance }

public partial class GameManager
{
    public readonly struct Product
    {
        public readonly string name, description;
        public readonly int price;
        public Product(string name, int price, string description)
        {
            this.name = name;
            this.price = price;
            this.description = description;
        }
    }

    public static readonly Product[] Products =
    {
        new("解毒劑", 2000, "立即降低 50 個百分點的毒氣累積量"),
        new("氧氣瓶", 5000, "20 秒內不再吸入毒氣，安全區仍可恢復"),
        new("炸藥", 12000, "炸開 4 公尺內最多 3 處礦脈的表層覆岩，保留礦石"),
        new("礦物探測器", 25000, "30 秒內追蹤最近的金礦、綠寶石或鑽石"),
        new("緊急傳送器", 30000, "立即返回交易大廳，照常繳交任務金礦"),
        new("背包保險", 40000, "中毒時保留單價最高的一半礦物，無條件進位。自動理賠一次")
    };
    public float OxygenSeconds => journal.oxygen;
    public float ScannerSeconds => journal.scanner;
    public int InsuredLastTime { get; private set; }
    public int Stock(Supply item) => journal.stock[(int)item];
    public static int Capacity(Supply item) => item == Supply.Insurance ? 1 : 5;

    public bool BuySupply(Supply item, out string message)
    {
        message = "請到賣礦機或升級機購買補給";
        if ((uint)item >= Products.Length || !ShopUI.OffersSupplies || State != GameState.Paused ||
            SceneManager.GetActiveScene().name != "Lobby") return false;
        var product = Products[(int)item];
        if (Stock(item) >= Capacity(item))
        {
            message = item == Supply.Insurance ? "已有有效保單" : "此道具已達攜帶上限";
            return false;
        }
        if (!TrySpend(product.price))
        {
            message = $"還差 ${product.price - Money:N0}";
            return false;
        }
        journal.stock[(int)item]++;
        journal.spent = (int)System.Math.Min(int.MaxValue, (long)journal.spent + product.price);
        message = $"已購買{product.name}　－${product.price:N0}";
        PlayFeedback(tradeSound);
        RaiseStatsChanged();
        if (!SaveRun()) message += "　尚未存檔，請暫停重試";
        return true;
    }

    public bool UseSupply(Supply item, out string message)
    {
        message = "只能在正式礦坑使用";
        if ((uint)item >= Products.Length || State != GameState.Playing || !InWorkingMine) return false;
        if (Stock(item) == 0) { message = "未持有此道具"; return false; }
        message = "效果仍在持續";
        var gas = CurrentLevel.Gas;
        switch (item)
        {
            case Supply.Antidote:
                if (gas == null || gas.Normalized <= 0) { message = "目前無需解毒"; return false; }
                gas.AddGas(-.5f);
                break;
            case Supply.Oxygen:
                if (OxygenSeconds > 0) return false;
                journal.oxygen = 20;
                break;
            case Supply.Charge:
                if (!Minable.Blast(PlayerUtil.GetPlayer().position))
                {
                    message = "附近沒有可炸開的覆岩";
                    return false;
                }
                break;
            case Supply.Scanner:
                if (ScannerSeconds > 0) return false;
                journal.scanner = 30;
                break;
            case Supply.Return:
                if (!Application.CanStreamedLevelBeLoaded("Lobby")) { message = "大廳無法載入"; return false; }
                break;
            default:
                message = "保險會在中毒遺失礦物時自動生效";
                return false;
        }
        journal.stock[(int)item]--;
        message = "已使用" + Products[(int)item].name;
        if (item == Supply.Return)
        {
            CurrentLevel.DepositDeliveryOre(this);
            SceneManager.LoadScene("Lobby");
        }
        else SaveRun();
        return true;
    }

    private void ResolveLoss()
    {
        InsuredLastTime = 0;
        OreLostOnDeath = 0;
        if (!loseOreOnDeath || Inventory.TotalCount == 0) return;
        int total = Inventory.TotalCount;
        if (Stock(Supply.Insurance) > 0)
        {
            journal.stock[(int)Supply.Insurance]--;
            InsuredLastTime = total / 2 + total % 2;
            journal.protectedOre += InsuredLastTime;
        }
        OreLostOnDeath = total - InsuredLastTime;
        if (InsuredLastTime == 0) { Inventory.Clear(); return; }
        var stacks = new List<KeyValuePair<OreData,int>>(Inventory.Items);
        stacks.Sort((a,b) => a.Key.SellPrice.CompareTo(b.Key.SellPrice));
        int remaining = OreLostOnDeath;
        foreach (var stack in stacks)
        {
            if (remaining == 0) break;
            int lost = Mathf.Min(stack.Value, remaining);
            Inventory.TryRemove(stack.Key, lost);
            remaining -= lost;
        }
    }
}
