using System;
using UnityEngine;

/// <summary>
/// 毒氣系統。每個有毒氣的關卡場景放一個（第 1 關教學可以不放）。
/// 玩家進入貼地毒霧後毒氣會累積，滿了就會被毒暈；回到安全區會慢慢消退。
/// 裝備等級低於礦坑需求時，累積速度會變快。
/// </summary>
public partial class GasSystem : MonoBehaviour
{
    [SerializeField] private float maxGas = 100f;
    [Tooltip("裝備剛好達標時，每秒累積的毒氣量（100 / 90 ≈ 90 秒毒暈）")]
    [SerializeField] private float baseRate = 1.1f;
    [Tooltip("在安全區時每秒消退的毒氣量")]
    [SerializeField] private float recoverRate = 25f;
    [Tooltip("這座礦坑建議的裝備等級")]
    [SerializeField] private int requiredEquipmentLevel = 1;
    [Tooltip("裝備每差 1 級，累積速度變為幾倍（低於需求會變快、高於需求會變慢）")]
    [SerializeField] private float rateFactorPerLevel = 1.5f;

    private float gas;
    private bool dead;
    private static readonly float[] WarningLevels = { 0.70f, 0.80f, 0.90f };
    private int nextWarning;
    private float nextWarningTime;

    public event Action<float> GasChanged;     // 參數：0~1

    public float Normalized
    {
        get { return maxGas <= 0f ? 0f : gas / maxGas; }
    }

    public float SecondsRemaining
    {
        get
        {
            float seconds = Mathf.Max(0f, maxGas - gas) / Mathf.Max(.001f, CurrentRate);
            float breeze = GameManager.Instance.BreezeSeconds;
            // After ventilation ends, exposure resumes at twice the reduced rate.
            return breeze > 0 && seconds > breeze ? breeze + (seconds - breeze) * .5f : seconds;
        }
    }

    public int RequiredEquipmentLevel
    {
        get { return requiredEquipmentLevel; }
    }

    /// <summary>大礦坑的三座毒氣閥門是否已全數關閉。</summary>
    private bool AllValvesSealed => GameManager.Instance != null &&
        GameManager.Instance.CurrentLevel != null &&
        GameManager.Instance.CurrentLevel.IsFinalDebtLevel &&
        GameManager.Instance.SealedCount >= 3;

    /// <summary>目前每秒累積的毒氣量（含裝備與毒氣源頭的影響）。</summary>
    public float CurrentRate
    {
        get
        {
            int equipment = GameManager.Instance.EquipmentLevel;
            int diff = Mathf.Clamp(requiredEquipmentLevel - equipment, -3, 3);
            float rate = baseRate * Mathf.Pow(rateFactorPerLevel, diff);
            return rate * (1f + GasSource.TotalExtraRate) * (GameManager.Instance.BreezeSeconds > 0 ? .5f : 1f);
        }
    }

    private void Update()
    {
        GameManager manager = GameManager.Instance;
        if (manager.State != GameState.Playing || dead)
            return;

        if (AllValvesSealed)
        {
            InMist = false;
            RefreshFront();
            float prevGas = gas;
            if (gas > 0f)
            {
                gas = Mathf.Max(0f, gas - recoverRate * Time.deltaTime);
                if (!Mathf.Approximately(prevGas, gas) && GasChanged != null)
                    GasChanged(Normalized);
            }
            if (Normalized < 0.60f)
                nextWarning = 0;
            return;
        }

        SpreadSeconds += Time.deltaTime;
        RefreshFront();
        var player = PlayerUtil.GetPlayer();
        InMist = player != null && !SafeZone.PlayerInside && ContainsMist(player.position);
        float previous = gas;
        if (SafeZone.PlayerInside)
            gas -= recoverRate * Time.deltaTime;
        else if (InMist && manager.OxygenSeconds <= 0)
            gas += CurrentRate * Time.deltaTime;

        gas = Mathf.Clamp(gas, 0f, maxGas);
        if (!Mathf.Approximately(previous, gas) && GasChanged != null)
            GasChanged(Normalized);

        if (Normalized < 0.60f)
            nextWarning = 0;

        if (nextWarning < WarningLevels.Length && Normalized >= WarningLevels[nextWarning] &&
            gas < maxGas && Time.time >= nextWarningTime)
        {
            nextWarning++;
            manager.PlayGasWarning();
            nextWarningTime = Time.time + 0.4f;
        }

        if (gas >= maxGas)
        {
            dead = true;
            manager.ReportPlayerDeath();
        }
    }

    /// <summary>直接增加毒氣（0~1 的比例），測試或特殊事件用。</summary>
    public void AddGas(float normalizedAmount)
    {
        gas = Mathf.Clamp(gas + normalizedAmount * maxGas, 0f, maxGas);
        if (GasChanged != null)
            GasChanged(Normalized);
    }

    public void ResetGas()
    {
        gas = 0f;
        dead = false;
        nextWarning = 0;
        nextWarningTime = 0f;
        if (GasChanged != null)
            GasChanged(0f);
    }
}
