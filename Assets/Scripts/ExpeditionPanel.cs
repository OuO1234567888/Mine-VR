using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public enum MineCue { Strike, Break, Pickup, Sale, Gas, Complete }

public sealed class ExpeditionPanel : MonoBehaviour
{
    public static ExpeditionPanel Current { get; private set; }
    public static bool Blocking => Current != null && Current.window.activeSelf;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Sprite frame;
    [SerializeField] private AudioClip[] cues;
    private AudioSource speaker;
    private GameObject window;
    private TMP_Text title, detail, primaryText, secondaryText;
    private Button primary, secondary;
    private Machine vendor;
    private GameManager manager;
    private bool gasWarned;
    private GameState shown;
    private int openedFrame;

    private void Awake()
    {
        speaker = gameObject.AddComponent<AudioSource>();
        speaker.playOnAwake = false;
        if (!GetComponent<GraphicRaycaster>()) gameObject.AddComponent<GraphicRaycaster>();
        RectTransform shade = Box("Expedition dialog", transform, Vector2.zero, Vector2.zero);
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = Vector2.one;
        window = shade.gameObject;
        Paint(shade, new Color(0.025f, 0.04f, 0.045f, 0.85f));
        RectTransform board = Box("Stone panel", shade, Vector2.zero, new Vector2(660, 590));
        Image stone = Paint(board, Color.white);
        stone.sprite = frame;
        stone.type = Image.Type.Sliced;
        title = Label(board, "Title", 222, 38, new Color32(246, 202, 122, 255));
        detail = Label(board, "Details", 12, 26, Color.white);
        detail.rectTransform.sizeDelta = new Vector2(590, 340);
        primary = ActionButton(board, -146, out primaryText);
        secondary = ActionButton(board, 146, out secondaryText);
        primary.onClick.AddListener(Confirm);
        secondary.onClick.AddListener(Cancel);
        window.SetActive(false);
    }

    private static RectTransform Box(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.gameObject.layer = parent.gameObject.layer;
        rect.anchorMin = rect.anchorMax = Vector2.one * 0.5f;
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        return rect;
    }

    private static Image Paint(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private TMP_Text Label(Transform parent, string name, float y, int size, Color color)
    {
        var rect = Box(name, parent, new Vector2(0, y), new Vector2(590, 62));
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.richText = false;
        return text;
    }

    private Button ActionButton(Transform board, float x, out TMP_Text caption)
    {
        var rect = Box("Action", board, new Vector2(x, -225), new Vector2(264, 62));
        var image = Paint(rect, new Color32(99, 88, 64, 255));
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.selectedColor = colors.highlightedColor = new Color(1.5f, 1.5f, 1.4f);
        colors.colorMultiplier = 1.3f;
        button.colors = colors;
        caption = Label(rect, "Caption", 0, 24, Color.white);
        caption.rectTransform.sizeDelta = rect.sizeDelta;
        return button;
    }

    private void OnEnable()
    {
        Current = this;
        manager = GameManager.Instance;
        manager.StateChanged += StateChanged;
        StateChanged(manager.State);
    }

    private void OnDisable()
    {
        if (manager != null) manager.StateChanged -= StateChanged;
        if (Current == this) Current = null;
        window.SetActive(false);
        vendor = null;
        gasWarned = false;
    }

    public static void Play(MineCue cue)
    {
        if (Current == null) return;
        int index = (int)cue;
        if (index < Current.cues.Length && Current.cues[index] != null)
            Current.speaker.PlayOneShot(Current.cues[index], 0.55f);
    }

    private void Update()
    {
        GasSystem gas = manager.CurrentLevel != null ? manager.CurrentLevel.Gas : null;
        float exposure = gas != null ? gas.Normalized : 0f;
        if (exposure < 0.65f) gasWarned = false;
        if (!gasWarned && exposure >= 0.8f && manager.State == GameState.Playing)
        {
            gasWarned = true;
            Play(MineCue.Gas);
        }
    }

    public void Trade(Machine machine)
    {
        if (manager.State != GameState.Playing || machine != Machine.Nearby) return;
        vendor = machine;
        manager.OpenTrade();
    }

    private void StateChanged(GameState state)
    {
        shown = state;
        string heading, body, action, back = "返回主選單";
        switch (state)
        {
            case GameState.Trading:
                heading = "礦物交易";
                var rows = new StringBuilder();
                foreach (var item in manager.Inventory.Items)
                    rows.AppendLine($"{item.Key.DisplayName}　×{item.Value}　單價 ${item.Key.SellPrice}");
                body = rows.Length == 0 ? "背包裡沒有礦物" : rows + $"\n全部出售可得 ${manager.Inventory.GetTotalValue()}";
                action = "全部出售"; back = "離開交易";
                break;
            case GameState.Dead:
                heading = "毒氣中毒"; body = "吸入的毒氣已達上限。\n重新挑戰會從本關重生點出發。"; action = "重新挑戰"; break;
            case GameState.LevelComplete:
                heading = manager.CurrentLevel != null && manager.CurrentLevel.IsTutorial ? "教學完成" : "關卡完成";
                body = "本關目標已達成。"; action = "繼續"; break;
            case GameState.Victory:
                heading = "債務還清"; body = "欠款已清償，你終於可以離開礦坑了。"; action = "重新開始"; break;
            default:
                if (window.activeSelf)
                {
                    window.SetActive(false);
                    if (state == GameState.Playing)
                    {
                        Cursor.lockState = CursorLockMode.Locked;
                        Cursor.visible = false;
                    }
                }
                return;
        }
        if (state == GameState.Victory || (state == GameState.LevelComplete && !manager.CurrentLevel.IsFinal))
            Play(MineCue.Complete);
        openedFrame = Time.frameCount;
        title.text = heading;
        detail.text = body;
        primaryText.text = action;
        secondaryText.text = back;
        window.SetActive(true);
        primary.interactable = state != GameState.Trading || manager.Inventory.TotalCount > 0;
        if (EventSystem.current == null && !window.GetComponent<EventSystem>())
        {
            window.AddComponent<EventSystem>();
            window.AddComponent<InputSystemUIInputModule>();
        }
        (primary.interactable ? primary : secondary).Select();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Confirm()
    {
        if (Time.frameCount == openedFrame || shown != manager.State) return;
        switch (shown)
        {
            case GameState.Trading:
                if (vendor == null || vendor != Machine.Nearby || manager.Inventory.TotalCount == 0) return;
                int count = manager.Inventory.TotalCount;
                int earned = manager.SellAllOre();
                detail.text = $"已出售 {count} 個礦物\n收入 ${earned}　持有 ${manager.Money}";
                primary.interactable = false;
                secondary.Select();
                break;
            case GameState.Dead: manager.RetryAfterDeath(); break;
            case GameState.LevelComplete: manager.CurrentLevel.ContinueAfterComplete(); break;
            case GameState.Victory:
                manager.ResetRun();
                SceneManager.LoadScene("Tutorial");
                break;
        }
    }

    private void Cancel()
    {
        if (Time.frameCount == openedFrame) return;
        if (shown == GameState.Trading) manager.CloseTrade();
        else
        {
            manager.ResetRun();
            SceneManager.LoadScene("MainMenu");
        }
    }
}
