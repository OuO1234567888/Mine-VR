using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
public sealed class GameplayHUD : MonoBehaviour
{
    [SerializeField, Min(0f)] private float miningHintSeconds = 3f;
    [SerializeField] private TMP_Text objective;
    [SerializeField] private TMP_Text money;
    [SerializeField] private TMP_Text oreCount;
    [SerializeField] private TMP_Text poisonPercent;
    [SerializeField] private RectTransform poisonFill;
    [SerializeField] private Image poisonColor;
    [SerializeField] private Image crosshair;
    [SerializeField] private GameObject hintPanel;
    [SerializeField] private TMP_Text hint;

    private static readonly Color32 LowExposure = new Color32(130, 206, 160, 255);
    private static readonly Color32 ElevatedExposure = new Color32(245, 190, 98, 255);
    private static readonly Color32 HighExposure = new Color32(245, 116, 94, 255);
    private static readonly Color32 TargetColor = new Color32(255, 213, 127, 255);

    [SerializeField] private PoisonVeil poisonVeil;
    private float blackoutStarted = -1f;
    private float exposureFraction;
    private int displayedPoison = -1;
    private int? displayedMoney;
    private int? displayedOre;
    public bool InBlackout => blackoutStarted >= 0f;
    public bool ReadyForDeathPanel => InBlackout && Time.unscaledTime - blackoutStarted >= 0.65f;

    private PlayerController player;
    private bool miningHintUsed;
    private float miningHintUntil;
    private string initialObjective;
    private Canvas hudCanvas;
    private string interactionHint;
    private RectTransform hintRect;
    private Vector2 defaultHintPosition;

    private void Awake()
    {
        hudCanvas = GetComponent<Canvas>();
        hintRect = (RectTransform)hintPanel.transform;
        defaultHintPosition = hintRect.anchoredPosition;
    }

    public void BeginSession(PlayerController gameplayPlayer)
    {
        blackoutStarted = -1f;
        player = gameplayPlayer;
        miningHintUsed = false;
        miningHintUntil = 0f;
        interactionHint = null;
        initialObjective ??= objective.text;
        SetObjective(initialObjective);
        SetMoney(0);
        SetOreCount(0);
        SetPoisonNormalized(0f);
        hintPanel.SetActive(false);
        gameObject.SetActive(true);
        // Bind on scene entry so the first frame already uses the current task.
        GameManager.Instance.GetComponent<GameHUD>()?.BindHud(this);
    }

    private void LateUpdate()
    {
        Camera view = Camera.main;
        bool stereo = view != null && view.stereoEnabled;
        RenderMode mode = stereo ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
        if (PlayerBuildCheck.IsTest && view != null && view.targetTexture != null)
            mode = RenderMode.ScreenSpaceCamera;
        if (hudCanvas.renderMode != mode)
            hudCanvas.renderMode = mode;
        if (stereo && hudCanvas.worldCamera != view)
            hudCanvas.worldCamera = view;

        bool knockedOut = GameManager.Instance.State == GameState.GasKnockout;
        if (knockedOut && !InBlackout)
            blackoutStarted = Time.unscaledTime;
        else if (!knockedOut)
            blackoutStarted = -1f;
        poisonVeil.SetExposure(knockedOut ? 1f : exposureFraction);

        bool hasPlayer = player != null && player.isActiveAndEnabled;
        bool playing = GameManager.Instance.State == GameState.Playing && !GameHUD.SupplyInput && !ShopUI.ConsumesInput;
        UpdateValveMarker(playing && hasPlayer && PlaySettings.Guide ? view : null);
        bool canAim = playing && (!hasPlayer || stereo || Cursor.lockState == CursorLockMode.Locked);
        bool onOre = hasPlayer && player.IsAimingAtOre;
        crosshair.enabled = canAim;
        float impact = hasPlayer ? player.Impact : 0;
        crosshair.rectTransform.localScale = Vector3.one * (1f + .28f * impact);
        crosshair.color = impact > 0 && player.OreImpact ? new Color(.34f, 1f, .88f) :
            onOre ? (Color)TargetColor : Color.white;

        // End the lesson on the first swing, even if the player already knew the controls.
        if (hasPlayer && player.IsMining)
            miningHintUsed = true;

        bool valveTask = GameManager.Instance.CurrentLevel != null && GameManager.Instance.CurrentLevel.IsFinalDebtLevel &&
            GameManager.Instance.SealedCount < GameManager.RequiredValves;
        bool offerMiningHint = canAim && !valveTask && onOre && !player.IsMining && string.IsNullOrEmpty(interactionHint);
        if (!offerMiningHint)
            miningHintUntil = 0f;
        else if (!miningHintUsed)
        {
            miningHintUsed = true;
            miningHintUntil = Time.unscaledTime + miningHintSeconds;
        }

        string message = hasPlayer ? player.HeldHint ?? interactionHint : interactionHint;
        // Machine input uses E / Y directly, even without cursor capture.
        if (!canAim && Machine.Nearby == null && !GameManager.Instance.LearningToMine)
            message = "按左鍵或手把 X 繼續遊戲";
        else if (offerMiningHint && Time.unscaledTime < miningHintUntil)
            message = "按住左鍵或手把 X 採礦";

        // Keep the bottom of the shaft and the scanner target visible while looking down.
        bool teaching = GameManager.Instance.LearningToMine;
        Vector2 anchor = new Vector2(.5f, teaching ? 1f : 0f);
        bool wide = Screen.width >= Screen.height * 1.65f;
        var position = teaching ? new Vector2(0, wide ? -120 : -230) : defaultHintPosition;
        if (hintRect.anchorMin != anchor || hintRect.anchoredPosition != position)
        {
            hintRect.anchorMin = hintRect.anchorMax = anchor;
            hintRect.anchoredPosition = position;
            hintRect.localScale = teaching ? Vector3.one * .67f : Vector3.one;
        }
        bool showHint = playing && !string.IsNullOrEmpty(message);
        if (hintPanel.activeSelf != showHint)
            hintPanel.SetActive(showHint);
        if (showHint && hint.text != message)
            hint.text = message;
    }

    private RectTransform marker;
    private TMP_Text valveLabel;
    private Image stripe;
    private (GasSource target, int direction, int distance, bool nearby, bool optional, int protection) lastMarker;

    private void UpdateValveMarker(Camera view)
    {
        var target = view != null && GasSource.ActiveCount > 0 ? GasSource.Nearest(player.transform.position) : null;
        if (target == null)
        {
            if (marker != null && marker.gameObject.activeSelf) marker.gameObject.SetActive(false);
            return;
        }
        if (marker == null)
        {
            var panel = new GameObject("閥門定位", typeof(RectTransform), typeof(Image));
            marker = (RectTransform)panel.transform;
            marker.SetParent(hudCanvas.transform, false);
            marker.sizeDelta = new Vector2(274, 74);
            panel.GetComponent<Image>().color = new Color(.035f, .055f, .075f, .94f);
            panel.GetComponent<Image>().raycastTarget = false;
            stripe = new GameObject("狀態", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            stripe.rectTransform.SetParent(marker, false);
            stripe.rectTransform.anchorMin = new Vector2(0, 0);
            stripe.rectTransform.anchorMax = new Vector2(1, 0);
            stripe.rectTransform.anchoredPosition = new Vector2(0, 2);
            stripe.rectTransform.sizeDelta = new Vector2(0, 4);
            stripe.raycastTarget = false;
            valveLabel = Instantiate(objective, marker);
            var rect = valveLabel.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(6, 6);
            rect.offsetMax = new Vector2(-6, -3);
            valveLabel.margin = Vector4.zero;
            valveLabel.alignment = TextAlignmentOptions.Center;
            valveLabel.enableAutoSizing = true;
            valveLabel.fontSizeMin = 17;
            valveLabel.fontSizeMax = 23;
            valveLabel.raycastTarget = false;
        }
        if (!marker.gameObject.activeSelf) marker.gameObject.SetActive(true);

        Vector3 offset = target.transform.position - player.transform.position;
        offset.y = 0;
        var point = view.WorldToViewportPoint(target.transform.position + Vector3.up * 2.65f);
        int side = point.z > 0 && point.x > .10f && point.x < .90f ? 0 :
            (Vector3.Dot(view.transform.right, offset) < 0 ? -1 : 1);
        // Directly behind the player, either turn works.
        if (side != 0 && Vector3.Dot(view.transform.forward, offset.normalized) < -.9f) side = 2;
        bool reachable = target.InReach;
        bool optional = GameManager.Instance.SealedCount >= GameManager.RequiredValves;
        int meters = Mathf.RoundToInt(offset.magnitude);
        Vector2 anchor = reachable || side == 2 ? new Vector2(.5f, .73f) :
            new Vector2(side < 0 ? .14f : side > 0 ? .86f : Mathf.Clamp(point.x, .14f, .86f),
                side != 0 ? .78f : Mathf.Clamp(point.y, .65f, .78f));
        marker.anchorMin = marker.anchorMax = anchor;
        marker.anchoredPosition = Vector2.zero;
        var game = GameManager.Instance;
        int protection = !game.NeedsOxygen ? 0 : game.Stock(Supply.Oxygen) == 0 ? 2 : 1;
        var state = (target, side, meters, reachable, optional, protection);
        if (lastMarker == state) return;
        lastMarker = state;
        if (reachable && protection != 0)
        {
            valveLabel.color = stripe.color = new Color(1f, .62f, .36f);
            valveLabel.text = "高壓閥門 " + target.Number + (protection == 2 ?
                "\n回大廳買氧氣瓶" : "\nQ／RB → Enter／A → 左鍵／X");
            return;
        }
        valveLabel.color = stripe.color = reachable ? new Color(.45f, 1f, .73f) : new Color(1f, .79f, .38f);
        string title = (optional ? "額外閥門 " : "毒氣閥門 ") + target.Number;
        string turn = side == 2 ? "在身後，請轉身" : side < 0 ? "← 向左轉" : side > 0 ? "向右轉 →" : "靠近橘色手輪";
        valveLabel.text = reachable ? $"{title}　可操作\n按一下 E 或手把 Y 關閉" : $"{title}　{meters} m\n{turn}";
    }

    // A normalized exposure value: 0 is clear and 1 is the lethal threshold.
    public void SetPoisonNormalized(float exposure)
    {
        float fraction = Mathf.Clamp01(exposure);
        if (displayedPoison >= 0 && fraction == exposureFraction) return;
        exposureFraction = fraction;
        poisonFill.anchorMax = new Vector2(fraction, 1f);
        int percent = Mathf.RoundToInt(fraction * 100f);
        if (percent != displayedPoison)
        {
            displayedPoison = percent;
            poisonPercent.text = percent + "%";
        }
        poisonColor.color = fraction >= 0.8f ? HighExposure :
            fraction >= 0.5f ? ElevatedExposure : LowExposure;
    }

    public void SetObjective(string description)
    {
        if (objective.text != description) objective.text = description;
    }
    public void SetMoney(int balance)
    {
        if (displayedMoney == balance) return;
        displayedMoney = balance;
        money.text = balance.ToString("N0");
    }

    public void SetOreCount(int carried)
    {
        if (displayedOre == carried) return;
        displayedOre = carried;
        oreCount.text = carried.ToString("N0");
    }

    // Pass an empty string when leaving an interactable to clear its prompt.
    public void SetInteractionHint(string message) => interactionHint = message;
}
