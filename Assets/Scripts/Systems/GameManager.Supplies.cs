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
        new("氧氣瓶", 5000, "防毒 20 秒。關閉大礦坑第二座閥門前必須啟用"),
        new("炸藥", 12000, "以瞄準點為中心，炸開半徑 3 公尺內的岩石並炸出礦物"),
        new("礦物探測器", 25000, "定位 30 秒。T／十字鍵右切換稀有與附近礦脈。每輪首台 $6,000"),
        new("緊急傳送器", 30000, "立即返回交易大廳，照常繳交任務金礦"),
        new("背包保險", 40000, "中毒時保留單價最高的一半礦物，無條件進位。自動理賠一次")
    };
    public float OxygenSeconds => journal.oxygen;
    public const float ScanDuration = 30f;
    public bool TrainingMine => CurrentLevel != null && CurrentLevel.LevelIndex == 1;
    public float ScannerSeconds => TrainingMine ? CurrentLevel.TrainingScanSeconds : journal.scanner;
    public bool NeedsOxygen => SealedCount == RequiredValves - 1 && OxygenSeconds <= 0;
    public bool MissingBottle => SealedCount < RequiredValves && OxygenSeconds <= 0 && Stock(Supply.Oxygen) == 0;
    public int SupplyPrice(Supply item) => item == Supply.Scanner && !journal.boughtScanner
        ? 6000 : Products[(int)item].price;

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
        int price = SupplyPrice(item);
        if (!TrySpend(price))
        {
            message = $"還差 ${price - Money:N0}";
            return false;
        }
        journal.stock[(int)item]++;
        if (item == Supply.Scanner) journal.boughtScanner = true;
        journal.spent = (int)System.Math.Min(int.MaxValue, (long)journal.spent + price);
        message = $"已購買{product.name}　－${price:N0}";
        PlayFeedback(tradeSound);
        RaiseStatsChanged();
        if (!SaveRun()) message += "　尚未存檔，請暫停重試";
        return true;
    }

    public bool UseSupply(Supply item, out string message)
    {
        if (TrainingMine && State == GameState.Playing && item == Supply.Scanner)
        {
            bool started = CurrentLevel.StartTrainingScan();
            message = started ? "已借用教學探測器，離開教學後歸還" : "探測器仍在運作";
            return started;
        }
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
                {
                    Transform player = PlayerUtil.GetPlayer();
                    Camera view = player != null ? player.GetComponentInChildren<Camera>() : null;
                    if (view == null)
                    {
                        message = "找不到玩家視角";
                        return false;
                    }

                    const float aimDistance = 10f;
                    Ray ray = new Ray(view.transform.position, view.transform.forward);
                    Vector3 blastPoint = ray.GetPoint(aimDistance);

                    // Looking straight down can intersect the player's own controller.
                    float closest = aimDistance;
                    foreach (var hit in Physics.RaycastAll(ray, aimDistance, Physics.DefaultRaycastLayers,
                                 QueryTriggerInteraction.Ignore))
                    {
                        if (hit.transform.IsChildOf(player) || hit.distance >= closest) continue;
                        closest = hit.distance;
                        blastPoint = hit.point;
                    }
                    if (Application.isBatchMode) Debug.Log($"[Charge] aim={blastPoint} distance={closest}");

                    if (!Minable.Blast(blastPoint))
                    {
                        message = "瞄準附近沒有可炸的岩石";
                        return false;
                    }

                    break;
                }
            case Supply.Scanner:
                if (ScannerSeconds > 0) return false;
                journal.scanner = ScanDuration;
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
