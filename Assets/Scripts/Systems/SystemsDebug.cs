using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 測試用快捷鍵（只在 Editor 與 Development Build 有效）。放在場景任一物件上即可。
///   F1：+$500    F2：給測試礦物 x3（要先指定 Test Ore）
///   F3：毒氣 +30%    F4：直接過關（測試切換場景）
/// </summary>
public class SystemsDebug : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [SerializeField] private OreData testOre;

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        GameManager manager = GameManager.Instance;
        LevelController level = manager.CurrentLevel;

        if (keyboard.f1Key.wasPressedThisFrame)
        {
            manager.AddMoney(500);
            manager.ShowMessage("[Debug] +$500");
        }

        if (keyboard.f2Key.wasPressedThisFrame && testOre != null)
            manager.CollectOre(testOre, 3);

        if (keyboard.f3Key.wasPressedThisFrame && level != null && level.Gas != null)
            level.Gas.AddGas(0.3f);

        if (keyboard.f4Key.wasPressedThisFrame && level != null)
            level.ForceComplete();
    }
#endif
}
