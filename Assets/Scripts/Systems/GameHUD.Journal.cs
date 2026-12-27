using UnityEngine;

public partial class GameHUD
{
    public bool ShowingGoals { get; private set; }
    private Minable[] deposits;
    private float nextScan;
    private bool hasCover;
    private Vector3 cover;
    private int coverLayers;
    private bool nearbyMode;
    private bool scanUnderPanel;
    private int surfaceFrame = -1;
    private Vector3 oreSurface;
    private bool surfaceVisible;
    private LevelController scanLevel;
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

    // Both the direction readout and the ground dot require a live scanner.
    public bool TryScan(LevelController level, Vector3 pos, out Vector3 point, out int layers, out string label)
    {
        point = default;
        layers = 0;
        label = null;
        var game = GameManager.Instance;
        if (level == null || level != game.CurrentLevel || game.ScannerSeconds <= 0)
        {
            hasCover = false;
            nextScan = 0;
            deposits = null;
            return false;
        }
        if (game.LearningToMine && level.Visit?.trainingDrop != null)
        {
            point = cover = level.Visit.trainingDrop.transform.position;
            coverLayers = 0;
            label = "掉落物";
            nextScan = 0;
            return true;
        }
        // Keep the visible ore selected until it breaks. Do not reveal another buried
        // mineral while the player is still aiming at this one.
        var sample = level.Visit?.exposedSample;
        if (TutorialGuide.SampleInReach(level, pos) &&
            (game.TrainingMine || nearbyMode || (level.ProspectTarget != null
                ? sample.Mineral == level.ProspectTarget : sample.Mineral.ScannerTarget)))
        {
            point = cover = level.Visit.exposedSample.transform.position;
            coverLayers = 0;
            label = game.TrainingMine ? "礦石" : sample.Mineral.DisplayName;
            nextScan = 0;
            return true;
        }
        if (scanLevel != level || deposits == null)
        {
            scanLevel = level;
            deposits = System.Array.FindAll(Object.FindObjectsByType<Minable>(), part =>
                part.gameObject.scene == level.gameObject.scene && part.BuriedCount > 0);
            nextScan = 0;
        }
        bool scanningRare = !game.TrainingMine && !nearbyMode;
        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + .25f;
            wanted = scanningRare ? level.ProspectTarget : null;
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
        if (!hasCover) return false;
        point = cover;
        layers = coverLayers;
        label = wanted != null ? wanted.DisplayName : scanningRare ? "稀有礦" : "礦脈";
        return true;
    }

    // Leave the tutorial banner readable without moving the mineral's projected point.
    public static bool BehindTutorialBanner(float y, float aspect) =>
        y < (aspect >= 1.65f ? 112f : 190f);

    public static string ScanEdge(Vector3 viewport, float angle)
    {
        if (viewport.z <= 0) return angle < 0 ? "往左轉身" : "往右轉身";
        if (viewport.x < 0) return "往左瞄";
        if (viewport.x > 1) return "往右瞄";
        if (viewport.y < 0) return "往下瞄";
        if (viewport.y > 1) return "往上瞄";
        return null;
    }

    private string Prospect(LevelController level)
    {
        var pos = explorer.transform.position;
        if (!TryScan(level, pos, out var target, out _, out string label)) return null;
        Vector3 offset = target - pos;
        offset.y = 0;
        float angle = Vector3.SignedAngle(explorer.transform.forward, offset, Vector3.up);

        string aiming = null;
        bool collecting = level.LevelIndex == 1 && level.Visit?.trainingDrop != null;
        if (offset.magnitude < 5 && Camera.main != null)
        {
            bool aligned = !collecting && explorer.AimsAtScan(target);
            var marker = collecting ? target : target + Vector3.up * .5f;
            bool obstructed = false;
            if (!collecting && coverLayers == 0 && level.Visit?.exposedSample != null)
            {
                // OnGUI can run several times per frame. Probe the exposed faces only once.
                if (surfaceFrame != Time.frameCount)
                {
                    surfaceFrame = Time.frameCount;
                    surfaceVisible = explorer.TryVisibleOreSurface(level.Visit.exposedSample, out oreSurface);
                }
                marker = oreSurface;
                obstructed = !surfaceVisible;
            }
            var p = Camera.main.WorldToScreenPoint(marker);
            string edge = ScanEdge(new Vector3(p.x / Screen.width, p.y / Screen.height, p.z), angle);
            if (edge != null)
            {
                aiming = edge;
                float ex = p.z <= 0 ? (angle < 0 ? 70 : VW - 70) : Mathf.Clamp(p.x / uiScale, 70, VW - 70);
                float ey = p.z <= 0 ? VH * .5f : Mathf.Clamp(VH - p.y / uiScale, 150, VH - 155);
                if (ey >= VH * .30f - 20) ex = Mathf.Min(ex, VW - 320);
                Fill(new Rect(ex - 56, ey - 16, 112, 32), new Color(.02f,.05f,.07f,.94f));
                Fill(new Rect(ex - 56, ey + 16, 112, 3), collecting ? Color.green : coverLayers == 2 ? Color.cyan : new Color(1f,.75f,.22f));
                GUI.Label(new Rect(ex - 56, ey - 12, 112, 26), edge, centerStyle);
            }
            else if (p.z > 0)
            {
                float dx = p.x - Screen.width * .5f, dy = p.y - Screen.height * .5f;
                if (collecting)
                {
                    var drop = level.Visit.trainingDrop;
                    aiming = drop.Blocked ? "繞到開口" : drop.Pulling ? "吸取中" : "走近撿取";
                }
                else if (explorer.WaitingForRelease) aiming = "先放開 X／左鍵";
                else if (aligned) aiming = explorer.IsMining
                    ? $"挖掘中 {explorer.AimedPercent}%" : "按住 X／左鍵";
                else if (!explorer.InMiningRange(marker)) aiming = "走近礦點";
                else if (obstructed) aiming = "靠近坑口或側移";
                else if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) < Screen.height * .038f)
                    aiming = "換個角度往下瞄";
                else if (Mathf.Abs(dy) > Mathf.Abs(dx))
                    aiming = dy < 0 ? "往下瞄" : "往上瞄";
                else
                    aiming = dx < 0 ? "往左瞄" : "往右瞄";
            }
            if (p.z > 0 && p.x > 0 && p.x < Screen.width && p.y > 0 && p.y < Screen.height)
            {
                float x = p.x / uiScale, y = VH - p.y / uiScale;
                if (x > VW - 258 && y > VH * .30f - 12)
                {
                    // Keep the point at its actual projection and clear the side panel around it.
                    scanUnderPanel = true;
                }
                Color tint = collecting ? Color.green : coverLayers == 2 ? Color.cyan : new Color(1f, .75f, .22f);
                bool underBanner = level.LevelIndex == 1 && BehindTutorialBanner(y, VW / VH);
                if (!underBanner && !(aligned && Mathf.Abs(x - VW / 2) < 12 && Mathf.Abs(y - VH / 2) < 12))
                {
                    Fill(new Rect(x - 6, y - 6, 12, 12), Color.black);
                    Fill(new Rect(x - 4, y - 4, 8, 8), tint);
                }
                if (level.LevelIndex == 1 || aligned)
                {
                    float left = Mathf.Clamp(x - 84, 0, VW - 428);
                    float safeTop = VW / VH >= 1.65f ? 116 : 194;
                    float top = underBanner ? safeTop : y < safeTop + 50 ? y + 19 : y - 50;
                    // Keep the prompt and its underline clear of the reticle and progress bar.
                    if (Mathf.Abs(x - VW / 2) < 110 && Mathf.Abs(y - VH / 2) < 100)
                        top = Mathf.Min(top, VH / 2 - 68);
                    Fill(new Rect(left, top, 168, 31), new Color(.02f,.05f,.07f,.94f));
                    GUI.Label(new Rect(left, top + 4, 168, 26), aiming, centerStyle);
                    Fill(new Rect(left + 64, top + 31, 40, 3), tint);
                }
            }
        }
        string direction = aiming ?? Bearing(angle);
        return $"{label}　{direction}　{offset.magnitude:0.0} m";
    }
}
