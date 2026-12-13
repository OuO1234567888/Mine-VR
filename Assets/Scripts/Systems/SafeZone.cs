using UnityEngine;

/// <summary>
/// 安全區（礦坑入口、機台區）。玩家在裡面時毒氣會消退。
/// 在空物件上加一個 Collider（勾選 Is Trigger）再掛上此腳本即可。
/// </summary>
[RequireComponent(typeof(Collider))]
public class SafeZone : MonoBehaviour
{
    private static int playersInside;

    private bool inside;

    public static bool PlayerInside
    {
        get { return playersInside > 0; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        playersInside = 0;
    }

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (inside || !PlayerUtil.IsPlayer(other))
            return;

        inside = true;
        playersInside++;
    }

    private void OnTriggerExit(Collider other)
    {
        if (!inside || !PlayerUtil.IsPlayer(other))
            return;

        inside = false;
        playersInside = Mathf.Max(0, playersInside - 1);
    }

    private void OnDisable()
    {
        if (!inside)
            return;

        inside = false;
        playersInside = Mathf.Max(0, playersInside - 1);
    }
}
