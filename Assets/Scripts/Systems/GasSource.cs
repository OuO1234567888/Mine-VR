using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 毒氣擴散源頭（第 4 關）。存在時毒氣累積更快，呼叫 Seal() 封住後恢復正常。
/// 可以用 UnityEvent 把 Seal() 接到按鈕、閥門或某個可挖的方塊被破壞時。
/// </summary>
public class GasSource : MonoBehaviour
{
    private static readonly List<GasSource> active = new List<GasSource>();

    [SerializeField] private float extraRate = 0.5f;
    [SerializeField] private GameObject sealedEffect;

    /// <summary>所有仍在擴散的源頭，加總後的額外倍率。</summary>
    public static float TotalExtraRate
    {
        get
        {
            float total = 0f;
            for (int i = 0; i < active.Count; i++)
                total += active[i].extraRate;

            return total;
        }
    }

    private string number;
    public string Number => number ??= name.Substring(name.LastIndexOf(' ') + 1);
    public bool InReach => Machine.Nearby != null && Machine.Nearby.gameObject == gameObject;

    private void Start()
    {
        var post = GetComponentInChildren<MeshFilter>();
        if (post != null && post.sharedMesh != null && post.name == "外觀（可替換）")
            ValveWheel.Attach(post, transform);
    }

    public static GasSource Nearest(Vector3 position)
    {
        GasSource nearest = null;
        float best = float.PositiveInfinity;
        foreach (var source in active)
        {
            if (source == null || !source.isActiveAndEnabled) continue;
            if (source.InReach) return source;
            float distance = (source.transform.position - position).sqrMagnitude;
            if (distance >= best) continue;
            nearest = source;
            best = distance;
        }
        return nearest;
    }

    public static int ActiveCount
    {
        get { return active.Count; }
    }

    // 現有場景的三個閥門各有唯一名稱，重新載入時沿用同一識別碼。
    private string ValveId => gameObject.scene.name + "/" + gameObject.name;

    private void OnEnable()
    {
        if (GameManager.Instance.IsValveSealed(ValveId))
        {
            gameObject.SetActive(false);
            return;
        }
        active.Add(this);
    }

    private void OnDisable()
    {
        active.Remove(this);
    }

    public void Seal()
    {
        if (!active.Contains(this))
            return;

        if (!GameManager.Instance.TrySealValve(ValveId)) return;
        active.Remove(this);
        if (sealedEffect != null)
            Instantiate(sealedEffect, transform.position, Quaternion.identity);

        if (GameManager.Instance != null)
        {
            var game = GameManager.Instance;
            int count = game.SealedCount;
            string next = count < GameManager.RequiredValves ?
                (game.NeedsOxygen ? "第二座有高壓毒氣，先使用氧氣瓶" : "趁氧氣防護有效，關閉第二座閥門") :
                game.Debt > 0 ? "閥門任務完成，回大廳還清欠款" : "閥門任務完成";
            game.ShowMessage($"閥門 {Number} 已關閉（{count}/3）　{next}");
        }

        gameObject.SetActive(false);
        GameManager.Instance.SaveRun();
    }
}
