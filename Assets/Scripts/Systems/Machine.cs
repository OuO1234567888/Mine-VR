using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 機台：販賣機（賣礦物）、裝備製造機（升級裝備）、還款機（還債）。
/// 在機台物件上加 Collider（勾選 Is Trigger，範圍包住機台前方）再掛上此腳本。
///
/// 測試（鍵盤 / 手把）：走進範圍後按 E 或手把北側按鈕。
/// VR：把手把「按下按鈕」的事件接到 Interact()，或用 XR 的 UnityEvent 呼叫即可。
/// </summary>
[RequireComponent(typeof(Collider))]
public class Machine : MonoBehaviour
{
    public enum MachineType
    {
        SellOre,
        UpgradeEquipment,
        RepayDebt
    }

    [SerializeField] private MachineType type = MachineType.SellOre;
    [Tooltip("還款機專用：每次還多少，0 代表把身上的錢盡量全還")]
    [SerializeField] private int repayAmount = 0;
    [SerializeField] private float cooldown = 0.4f;

    private bool playerInside;
    private float nextUseTime;

    /// <summary>玩家目前所在範圍的機台（給 HUD 顯示提示用）。</summary>
    public static Machine Nearby { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Nearby = null;
    }

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    public string Prompt
    {
        get
        {
            GameManager manager = GameManager.Instance;
            switch (type)
            {
                case MachineType.SellOre:
                    return "按 E 賣出礦物（約 $" + manager.Inventory.GetTotalValue() + "）";

                case MachineType.UpgradeEquipment:
                    int cost = manager.NextUpgradeCost;
                    return cost < 0
                        ? "裝備已是最高等級"
                        : "按 E 升級裝備 Lv." + (manager.EquipmentLevel + 1) + "（$" + cost + "）";

                case MachineType.RepayDebt:
                    return manager.Debt <= 0 ? "債務已還清" : "按 E 還債（剩餘 $" + manager.Debt + "）";
            }

            return "";
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!PlayerUtil.IsPlayer(other))
            return;

        playerInside = true;
        Nearby = this;
    }

    private void OnTriggerExit(Collider other)
    {
        if (!PlayerUtil.IsPlayer(other))
            return;

        playerInside = false;
        if (Nearby == this)
            Nearby = null;
    }

    private void OnDisable()
    {
        playerInside = false;
        if (Nearby == this)
            Nearby = null;
    }

    private void Update()
    {
        if (!playerInside || Nearby != this)
            return;

        bool keyboardPressed = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
        bool gamepadPressed = Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame;
        if (keyboardPressed || gamepadPressed)
            Interact();
    }

    /// <summary>使用機台。VR 的按鈕、UI Button 的 OnClick 都可以直接呼叫這個。</summary>
    public void Interact()
    {
        if (Time.time < nextUseTime)
            return;

        GameManager manager = GameManager.Instance;
        if (manager.State != GameState.Playing)
            return;

        nextUseTime = Time.time + cooldown;
        switch (type)
        {
            case MachineType.SellOre:
                manager.SellAllOre();
                break;

            case MachineType.UpgradeEquipment:
                manager.TryUpgradeEquipment();
                break;

            case MachineType.RepayDebt:
                manager.RepayDebt(repayAmount);
                break;
        }
    }
}
