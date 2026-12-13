using UnityEngine;

/// <summary>
/// 找玩家、判斷碰撞到的是不是玩家。
/// 目前的 PlayerController 與之後的 XR Rig 都支援：
/// 只要物件掛有 PlayerController，或 Tag 設為 Player 即可。
/// </summary>
public static class PlayerUtil
{
    private static Transform cachedPlayer;

    public static bool IsPlayer(Collider other)
    {
        if (other == null)
            return false;

        if (other.CompareTag("Player"))
            return true;

        return other.GetComponentInParent<PlayerController>() != null;
    }

    public static Transform GetPlayer()
    {
        if (cachedPlayer != null)
            return cachedPlayer;

        GameObject tagged = GameObject.FindGameObjectWithTag("Player");
        if (tagged != null)
        {
            cachedPlayer = tagged.transform;
            return cachedPlayer;
        }

        PlayerController controller = Object.FindFirstObjectByType<PlayerController>();
        if (controller != null)
            cachedPlayer = controller.transform;

        return cachedPlayer;
    }

    public static void Teleport(Transform player, Vector3 position)
    {
        if (player == null)
            return;

        // CharacterController 會蓋掉直接設定的位置，要先關掉再設定
        CharacterController controller = player.GetComponent<CharacterController>();
        if (controller != null)
            controller.enabled = false;

        player.position = position;

        if (controller != null)
            controller.enabled = true;
    }
}
