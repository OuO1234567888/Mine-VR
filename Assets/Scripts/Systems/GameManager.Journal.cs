using System;
using System.Collections.Generic;
using UnityEngine;

public partial class GameManager
{
    // Append new goals at the end. Existing bit positions are part of the save format.
    private static readonly string[] Goals =
    {
        "第一桶金", "整裝出發", "黃金快遞", "礦坑奇遇",
        "資深礦工", "全線封閉", "頂級裝備", "重獲自由"
    };
    private static readonly string[] Requirements =
    {
        "首次賣出礦物", "裝備達到 Lv.3", "繳交 5 顆金礦", "遇到一次隨機事件",
        "單輪採集 50 顆礦", "關閉 3 個毒氣閥門", "裝備達到 Lv.5", "清償債務並通關"
    };
    private const string ProfileKey = "MineVR.Achievements.v1";

    [Serializable]
    private sealed class Journal
    {
        public int goals, revenue, knockouts, lost, bonuses, rushes, breezes;
        public int untilEvent, nextEvent, caches;
        public bool recorded, boughtScanner;
        public float seconds, rush, breeze;
        public int[] stock = new int[Products.Length];
        public int spent, protectedOre, bonusPaid;
        public float oxygen, scanner;
        public bool partialHistory;
    }

    private Journal journal = new Journal();
    private readonly Queue<string> announcements = new Queue<string>();
    private int profile;
    private float noticeTime;
    public int SalesRevenue => journal.revenue;
    public int Knockouts => journal.knockouts;
    public int OreLost => journal.lost;
    private const int BonusPayout = 2_000;
    public int BonusMoney => journal.bonusPaid;
    public int EventCount => journal.bonuses + journal.rushes + journal.breezes + journal.caches;
    public int OreUntilEvent => journal.untilEvent;
    public float ActiveSeconds => journal.seconds;
    public float RushSeconds => journal.rush;
    public float BreezeSeconds => journal.breeze;
    public int GoalCount => Goals.Length;
    public int UnlockedCount => CountBits(profile);
    public int RunGoalCount => CountBits(journal.goals);
    public string CurrentNotice { get; private set; }

    private static int CountBits(int bits)
    {
        int n = 0;
        for (int i = 0; i < Goals.Length; i++) n += (bits >> i) & 1;
        return n;
    }

    private void ResetJournal()
    {
        if (!PlayerBuildCheck.IsTest) profile = PlayerPrefs.GetInt(ProfileKey, 0);
        if (records == null && !PlayerBuildCheck.IsTest)
        {
            try { records = JsonUtility.FromJson<Records>(PlayerPrefs.GetString(RecordsKey, "{}")); }
            catch (ArgumentException) { Debug.LogWarning("無法讀取歷史紀錄"); }
        }
        records ??= new Records();
        if (!records.millionEconomy)
        {
            records.revenue = ConvertLegacyMoney(records.revenue);
            records.millionEconomy = true;
        }
        journal = new Journal();
        InsuredLastTime = 0;
        announcements.Clear();
        CurrentNotice = null;
        noticeTime = 0;
        RollEvent();
    }

    private void RollEvent()
    {
        journal.untilEvent = UnityEngine.Random.Range(4, 8);
        journal.nextEvent = UnityEngine.Random.Range(0, 4);
    }

    private void RestoreJournal(Journal saved)
    {
        if (saved != null)
        {
            journal = saved;
            if (journal.stock == null || journal.stock.Length != Products.Length)
                Array.Resize(ref journal.stock, Products.Length);
            for (int i = 0; i < journal.stock.Length; i++)
                journal.stock[i] = Mathf.Clamp(journal.stock[i], 0, Capacity((Supply)i));
            if (Stock(Supply.Scanner) > 0 || journal.scanner > 0) journal.boughtScanner = true;
            if (journal.untilEvent < 1 || journal.untilEvent > 7 || journal.nextEvent < 0 || journal.nextEvent > 3)
                RollEvent();
        }
        else journal.partialHistory = true;
        CheckGoals(false);
    }

    private void CheckGoals(bool notify = true)
    {
        int bits = journal.goals;
        if (SellCount > 0) bits |= 1;
        if (EquipmentLevel >= 3) bits |= 2;
        if (DeliveredCount(3) >= 5) bits |= 4;
        if (EventCount > 0) bits |= 8;
        if (TotalOreCollected >= 50) bits |= 16;
        if (sealedValves.Count >= 3) bits |= 32;
        if (EquipmentLevel >= 5) bits |= 64;
        if (Debt == 0 && State == GameState.Victory) bits |= 128;
        journal.goals = bits;
        int added = bits & ~profile;
        if (added == 0) return;
        profile |= added;
        if (!PlayerBuildCheck.IsTest)
        {
            PlayerPrefs.SetInt(ProfileKey, profile);
            PlayerPrefs.Save();
        }
        if (notify)
            for (int i = 0; i < Goals.Length; i++)
                if ((added & (1 << i)) != 0) announcements.Enqueue("解鎖成就　" + Goals[i]);
    }

    public float GoalProgress(int i)
    {
        if ((journal.goals & (1 << i)) != 0) return 1;
        return Mathf.Clamp01(i switch
        {
            0 => SellCount, 1 => (EquipmentLevel - 1) / 2f, 2 => DeliveredCount(3) / 5f,
            3 => EventCount, 4 => TotalOreCollected / 50f, 5 => SealedCount / 3f,
            6 => (EquipmentLevel - 1) / 4f, _ => 1f - (float)Debt / Mathf.Max(1, originalDebt)
        });
    }

    public string GoalLine(int i)
    {
        int bit = 1 << i;
        string mark = (journal.goals & bit) != 0 ? "本輪達成" : (profile & bit) != 0 ? "已解鎖" : "未解鎖";
        return $"{mark}　{Goals[i]}　{Requirements[i]}";
    }

    internal bool InWorkingMine => CurrentLevel != null && CurrentLevel.LevelIndex >= 2 && CurrentLevel.LevelIndex <= 4;

    private void RecordPickup(int amount)
    {
        if (!InWorkingMine || State != GameState.Playing) return;
        while (amount >= journal.untilEvent)
        {
            amount -= journal.untilEvent;
            int kind = journal.nextEvent;
            RollEvent();
            switch (kind)
            {
                case 0:
                    journal.bonuses++;
                    journal.bonusPaid = (int)Math.Min(int.MaxValue, (long)journal.bonusPaid + BonusPayout);
                    AddMoney(BonusPayout);
                    announcements.Enqueue($"意外之財　拾獲 ${BonusPayout:N0}");
                    break;
                case 1:
                    journal.rushes++;
                    journal.rush += 20;
                    announcements.Enqueue("順手好鎬　採礦速度提高 50%，持續 20 秒");
                    break;
                case 3:
                    journal.caches++;
                    if (Stock(Supply.Antidote) < Capacity(Supply.Antidote))
                    {
                        journal.stock[(int)Supply.Antidote]++;
                        announcements.Enqueue("礦道補給箱　獲得解毒劑 ×1");
                    }
                    else
                    {
                        journal.breeze += 20;
                        announcements.Enqueue("補給已滿　改為通風減毒 20 秒");
                    }
                    break;
                default:
                    journal.breezes++;
                    journal.breeze += 20;
                    announcements.Enqueue("通風井　毒氣累積減半，持續 20 秒");
                    break;
            }
        }
        journal.untilEvent -= amount;
    }

    private void TickJournal()
    {
        if (!runActive || State != GameState.Playing) return;
        float dt = Time.deltaTime;
        journal.seconds += dt;
        if (InWorkingMine)
        {
            journal.oxygen = Mathf.Max(0, journal.oxygen - dt);
            if (journal.scanner > 0 && journal.scanner <= dt)
                announcements.Enqueue("探測器已到期");
            journal.scanner = Mathf.Max(0, journal.scanner - dt);
            journal.rush = Mathf.Max(0, journal.rush - dt);
            journal.breeze = Mathf.Max(0, journal.breeze - dt);
        }
        noticeTime -= dt;
        if (noticeTime > 0) return;
        CurrentNotice = announcements.Count > 0 ? announcements.Dequeue() : null;
        if (CurrentNotice != null) noticeTime = 2.8f;
    }

    private const string RecordsKey = "MineVR.Records.1";
    [Serializable]
    private class Records
    {
        public int wins, fastest, revenue, bestScore;
        public bool millionEconomy;
    }
    private Records records;
    public int Wins => records?.wins ?? 0;
    public int Score => Mathf.Clamp(70 + 3 * RunGoalCount + (SealedCount == 3 ? 6 : 0)
        - Mathf.Min(45, Knockouts * 5), 0, 100);
    public string Rank => Score >= 94 ? "S" : Score >= 85 ? "A" : Score >= 70 ? "B" : "C";
    public string BestRun => Wins == 0 ? "" :
        $"通關 {Wins} 次　最快 {records.fastest / 60:00}:{records.fastest % 60:00}　最高營收 ${records.revenue:N0}　最佳 {records.bestScore} 分";

    private void RecordVictory()
    {
        if (journal.recorded) return;
        journal.recorded = true;
        int seconds = Mathf.Max(1, Mathf.CeilToInt(ActiveSeconds));
        records.wins++;
        records.fastest = records.fastest == 0 ? seconds : Mathf.Min(seconds, records.fastest);
        records.revenue = Mathf.Max(records.revenue, SalesRevenue);
        records.bestScore = Mathf.Max(records.bestScore, Score);
        if (PlayerBuildCheck.IsTest) return;
        PlayerPrefs.SetString(RecordsKey, JsonUtility.ToJson(records));
        PlayerPrefs.Save();
    }

    public string ResultsPage(int page)
    {
        int elapsed = Mathf.Max(1, Mathf.CeilToInt(journal.seconds));
        string note = journal.partialHistory ? "（部分統計自更新起）" : "";
        if (page == 0)
            return $"還款 ${originalDebt - Debt:N0}　餘額 ${Money:N0}　裝備 Lv.{EquipmentLevel}\n" +
                $"遊玩 {elapsed / 60:00}:{elapsed % 60:00}　採集 {TotalOreCollected} 顆　繳金 {DeliveredCount(3)} 顆\n" +
                $"營收 ${SalesRevenue:N0}　獎金 ${BonusMoney:N0}　補給 ${journal.spent:N0}{note}";
        if (page == 1)
            return $"關閉閥門 {sealedValves.Count}/3　中毒 {Knockouts} 次　遺失 {OreLost}　理賠 {journal.protectedOre}\n" +
                $"事件 {EventCount}　獎金 {journal.bonuses}　加速 {journal.rushes}　通風 {journal.breezes}　補給 {journal.caches}\n" +
                $"本輪成就 {RunGoalCount}/{GoalCount}　累計解鎖 {UnlockedCount}/{GoalCount}{note}";
        var earned = new List<string>();
        for (int i = 0; i < Goals.Length; i++)
            if ((journal.goals & (1 << i)) != 0) earned.Add(Goals[i]);
        return (earned.Count == 0 ? "本輪尚未獲得成就" : string.Join("　", earned)) + "\n" + BestRun;
    }
}
