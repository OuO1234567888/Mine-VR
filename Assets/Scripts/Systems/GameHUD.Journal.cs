using UnityEngine;

public partial class GameHUD
{
    public bool ShowingGoals { get; private set; }
    private Minable[] deposits;
    private float nextScan;
    private bool hasCover;
    private Vector3 cover;
    private int coverLayers;
    private bool scanningRare;
    private OreData wanted;

    private void DrawJournal(GameManager game)
    {
        float center = VW / 2;
        var navy = new Color(.04f, .08f, .13f, .97f);
        var gold = new Color(1f, .75f, .3f);
        if (!ShowingGoals)
        {
            if (game.CurrentNotice != null)
            {
                float width = Mathf.Min(430, VW - 20);
                Fill(new Rect(center - width / 2, VH * .22f, width, 38), navy);
                Fill(new Rect(center - width / 2, VH * .22f, 4, 38), gold);
                GUI.Label(new Rect(center - width / 2, VH * .22f + 7, width, 27), game.CurrentNotice, centerStyle);
            }
            return;
        }

        float w = Mathf.Min(578f, VW - 24f);
        float row = Mathf.Min(44f, (VH - 150f) / game.GoalCount);
        float h = 126 + row * game.GoalCount;
        float x = center - w / 2, y = (VH - h) / 2;
        Fill(new Rect(x, y, w, h), navy);
        Fill(new Rect(x, y, w, 4), gold);
        GUI.Label(new Rect(x, y + 10, w, 36), $"礦工成就　{game.UnlockedCount} / {game.GoalCount}", bigStyle);
        y += 52;
        for (int i = 0; i < game.GoalCount; i++)
        {
            var track = new Rect(x + 22, y + row - 7, w - 44, 3);
            string line = game.GoalLine(i);
            if (i % 2 == 0) Fill(new Rect(x + 12, y, w - 24, row), new Color(.12f,.23f,.31f,.7f));
            GUI.Label(new Rect(x + 22, y + 3, w - 44, row), line, labelStyle);
            Fill(track, new Color(.19f,.26f,.31f));
            float progress = game.GoalProgress(i);
            track.width *= progress;
            Fill(track, progress >= 1 ? gold : new Color(.34f,.83f,.76f));
            y += row;
        }
        GUI.Label(new Rect(x, y + 8, w, 26), $"本輪 {game.RunGoalCount} 項　事件 {game.EventCount} 次　營收 ${game.SalesRevenue:N0}", centerStyle);
        GUI.Label(new Rect(x, y + 36, w, 26), "H / 十字鍵上 關閉　遊戲仍在進行", centerStyle);
    }

    private string Prospect(LevelController level)
    {
        if (deposits == null) return null;
        var pos = explorer.transform.position;
        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + .25f;
            wanted = level.ProspectTarget;
            scanningRare = GameManager.Instance.ScannerSeconds > 0;
            bool Scan(Vector3 origin, OreData ore, float best)
            {
                bool found = false;
                foreach (var chunk in deposits)
                    if (chunk != null && chunk.ClosestCover(origin, ore, ref best, ref cover, ref coverLayers, scanningRare)) found = true;
                return found;
            }
            OreData mineral = null;
            hasCover = !scanningRare && level.LevelIndex > 1 && level.Visit != null &&
                level.Visit.Follow(pos, wanted, out var signal, out mineral) && Scan(signal, mineral, 12f);
            if (hasCover) wanted = mineral;
            else hasCover = Scan(pos, wanted, float.PositiveInfinity);
        }
        if (!hasCover) return scanningRare ? "沒有符合的埋藏礦物" : null;
        Vector3 offset = cover - pos;
        offset.y = 0;
        float angle = Vector3.SignedAngle(explorer.transform.forward, offset, Vector3.up);
        string label = wanted != null ? wanted.DisplayName : scanningRare ? "稀有礦" : "礦脈";
        if (offset.magnitude < 5 && Camera.main != null)
        {
            var p = Camera.main.WorldToScreenPoint(cover + Vector3.up * .51f);
            if (p.z > 0 && p.x > 0 && p.x < Screen.width && p.y > 0 && p.y < Screen.height)
            {
                float x = p.x / uiScale, y = VH - p.y / uiScale;
                Fill(new Rect(x - 6, y - 6, 12, 12), Color.black);
                Fill(new Rect(x - 4, y - 4, 8, 8), coverLayers == 2 ? Color.cyan : new Color(1f, .75f, .22f));
            }
        }
        string direction = offset.magnitude < 1 ? $"向下挖 {coverLayers} 層" : Bearing(angle);
        return $"{label}　{direction}　{offset.magnitude:0.0} m";
    }
}
