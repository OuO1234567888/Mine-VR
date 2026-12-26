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

    private void Awake()
    {
        hudCanvas = GetComponent<Canvas>();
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
    }

    private void LateUpdate()
    {
        Camera view = Camera.main;
        bool stereo = view != null && view.stereoEnabled;
        RenderMode mode = stereo ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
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

        bool offerMiningHint = canAim && onOre && !player.IsMining && string.IsNullOrEmpty(interactionHint);
        if (!offerMiningHint)
            miningHintUntil = 0f;
        else if (!miningHintUsed)
        {
            miningHintUsed = true;
            miningHintUntil = Time.unscaledTime + miningHintSeconds;
        }

        string message = interactionHint;
        if (!canAim)
            message = "按挖掘鍵繼續遊戲";
        else if (offerMiningHint && Time.unscaledTime < miningHintUntil)
            message = "按住挖掘鍵採礦";

        bool showHint = playing && !string.IsNullOrEmpty(message);
        if (hintPanel.activeSelf != showHint)
            hintPanel.SetActive(showHint);
        if (showHint && hint.text != message)
            hint.text = message;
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
