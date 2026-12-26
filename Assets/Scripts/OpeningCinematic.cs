using System;
using System.Collections;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

public sealed class OpeningCinematic : MonoBehaviour
{
    private const string SeenKey = "MineVR.FirstShift.Seen";
    public static bool ShouldPlay(bool replay) => !PlayerBuildCheck.IsTest && (replay || PlayerPrefs.GetInt(SeenKey) == 0);

    public static void PlayBeforeLoading(string scene, TMP_FontAsset font)
    {
        var root = new GameObject("首次入坑", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        DontDestroyOnLoad(root);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;
        var backdrop = new GameObject("黑幕", typeof(RectTransform), typeof(Image));
        backdrop.transform.SetParent(root.transform, false);
        var black = backdrop.GetComponent<Image>();
        black.color = Color.black;
        black.rectTransform.anchorMin = Vector2.zero;
        black.rectTransform.anchorMax = Vector2.one;
        black.rectTransform.offsetMin = black.rectTransform.offsetMax = Vector2.zero;

        var opening = root.AddComponent<OpeningCinematic>();
        opening.StartCoroutine(opening.PlayAndEnter(scene, font));
    }

    private IEnumerator PlayAndEnter(string scene, TMP_FontAsset font)
    {
        var screen = new GameObject("開場影片", typeof(RectTransform), typeof(RawImage),
            typeof(AspectRatioFitter));
        screen.transform.SetParent(transform, false);
        var fitter = screen.GetComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = 16f / 9f;
        var picture = screen.GetComponent<RawImage>();
        picture.enabled = false;

        var caption = new GameObject("略過提示", typeof(RectTransform), typeof(TextMeshProUGUI));
        caption.transform.SetParent(transform, false);
        var hint = caption.GetComponent<TextMeshProUGUI>();
        if (font != null) hint.font = font;
        hint.text = "空白鍵 / 手把 B　略過";
        hint.fontSize = 21;
        hint.alignment = TextAlignmentOptions.TopRight;
        hint.raycastTarget = false;
        hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = hint.rectTransform.pivot = Vector2.one;
        hint.rectTransform.sizeDelta = new Vector2(300, 44);
        hint.rectTransform.anchoredPosition = new Vector2(-24, -18);
        hint.outlineWidth = 0.18f;

        var audio = gameObject.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        var player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.source = VideoSource.Url;
        player.url = new Uri(Path.Combine(Application.streamingAssetsPath, "FirstShift.mp4")).AbsoluteUri;
        player.renderMode = VideoRenderMode.APIOnly;
        player.audioOutputMode = VideoAudioOutputMode.AudioSource;
        player.controlledAudioTrackCount = 1;
        player.EnableAudioTrack(0, true);
        player.SetTargetAudioSource(0, audio);

        bool finished = false;
        bool failed = false;
        bool skipped = false;
        player.loopPointReached += _ => finished = true;
        player.errorReceived += (_, error) =>
        {
            failed = true;
            Debug.LogWarning("開場影片播放失敗，將直接進入教學關。" + error);
        };

        player.Prepare();
        bool started = false;
        float wait = 0f;
        long lastFrame = -1;
        while (!finished && !failed)
        {
            yield return null;
            if (SkipPressed())
            {
                skipped = true;
                break;
            }
            if (!started && player.isPrepared)
            {
                started = true;
                player.Play();
                wait = 0f;
            }
            if (started && player.texture != null)
            {
                picture.texture = player.texture;
                picture.enabled = true;
            }
            if (player.frame != lastFrame)
            {
                lastFrame = player.frame;
                wait = 0f;
            }
            // A missing decoder or stalled stream must never block a new game.
            if (Application.isFocused) wait += Mathf.Min(Time.unscaledDeltaTime, 0.25f);
            if (wait >= 5f)
            {
                Debug.LogWarning("開場影片逾時，將直接進入教學關。");
                break;
            }
        }

        if (finished || skipped)
        {
            PlayerPrefs.SetInt(SeenKey, 1);
            PlayerPrefs.Save();
        }
        picture.enabled = false;
        caption.SetActive(false);
        player.Stop();
        yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);

        var curtain = GetComponent<CanvasGroup>();
        for (float elapsed = 0f; elapsed < 0.35f; elapsed += Time.unscaledDeltaTime)
        {
            curtain.alpha = 1f - elapsed / 0.35f;
            yield return null;
        }
        Destroy(gameObject);
    }

    private static bool SkipPressed()
    {
        var keyboard = Keyboard.current;
        return (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame))
            || (Gamepad.current?.buttonEast.wasPressedThisFrame ?? false);
    }
}
