using UnityEngine;

// Statik yardımcı sınıf: PlayerPrefs üzerinden kayıt okur/yazar.
// Sahnede bir objeye atanmaz.
public static class GameSaveSystem
{
    private const string KeyHasPlayed = "ski_has_played";
    private const string KeySkier = "ski_last_skier";
    private const string KeySfx = "ski_sfx_volume";
    private const string KeyBgm = "ski_bgm_volume";

    public static bool HasPlayed => PlayerPrefs.GetInt(KeyHasPlayed, 0) == 1;
    public static int LastSkierIndex => PlayerPrefs.GetInt(KeySkier, 0);

    public static float SfxVolume
    {
        get => PlayerPrefs.GetFloat(KeySfx, 0.8f);
        set { PlayerPrefs.SetFloat(KeySfx, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
    }

    public static float BgmVolume
    {
        get => PlayerPrefs.GetFloat(KeyBgm, 0.6f);
        set { PlayerPrefs.SetFloat(KeyBgm, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
    }

    // Oyuna başlarken çağrılır: "oynandı" işaretlenir ve seçilen skier saklanır.
    public static void SaveSelection(int skierIndex)
    {
        PlayerPrefs.SetInt(KeySkier, skierIndex);
        PlayerPrefs.SetInt(KeyHasPlayed, 1);
        PlayerPrefs.Save();
    }

    // Sadece oyun kaydını siler, ses ayarlarına dokunmaz.
    public static void DeleteProgress()
    {
        PlayerPrefs.DeleteKey(KeyHasPlayed);
        PlayerPrefs.DeleteKey(KeySkier);
        PlayerPrefs.Save();
    }
}