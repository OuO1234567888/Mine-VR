using UnityEngine;

// Percentages let keyboard, gamepad and mouse controls share the same steps.
public static class PlaySettings
{
    private const string Prefix = "MineVR.Settings.";
    public static int Volume { get; private set; } = 100;
    public static int Mouse { get; private set; } = 100;
    public static int Stick { get; private set; } = 100;
    public static bool Vibration { get; set; } = true;
    public static bool Guide { get; private set; } = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Load()
    {
        if (PlayerBuildCheck.IsTest) { Defaults(); return; }
        Vibration = PlayerPrefs.GetInt(Prefix + "Vibration", 1) != 0;
        Apply(PlayerPrefs.GetInt(Prefix + "Volume", 100),
              PlayerPrefs.GetInt(Prefix + "Mouse", 100),
              PlayerPrefs.GetInt(Prefix + "Stick", 100),
              PlayerPrefs.GetInt(Prefix + "Guide", 1) != 0);
    }

    public static void Apply(int volume, int mouse, int stick, bool guide)
    {
        Volume = Mathf.Clamp(volume, 0, 100);
        Mouse = Mathf.Clamp(mouse, 25, 250);
        Stick = Mathf.Clamp(stick, 25, 250);
        Guide = guide;
        AudioListener.volume = Volume / 100f;
    }

    public static void Defaults()
    {
        Vibration = true;
        Apply(100, 100, 100, true);
    }

    public static void Save()
    {
        if (PlayerBuildCheck.IsTest) return;
        PlayerPrefs.SetInt(Prefix + "Vibration", Vibration ? 1 : 0);
        PlayerPrefs.SetInt(Prefix + "Volume", Volume);
        PlayerPrefs.SetInt(Prefix + "Mouse", Mouse);
        PlayerPrefs.SetInt(Prefix + "Stick", Stick);
        PlayerPrefs.SetInt(Prefix + "Guide", Guide ? 1 : 0);
        PlayerPrefs.Save();
    }
}
