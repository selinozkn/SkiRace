using UnityEngine;

// AudioManager objesine atanır (kökte olmalı). Sahneler arası kalır.
// Çocuk objeler: BGMSource ve SFXSource (AudioSource).
public class AudioController : MonoBehaviour
{
    public static AudioController Instance { get; private set; }

    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip bgmClip;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject); // menüye dönünce oluşan kopyayı sil
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        if (Instance != this) return;

        ApplyVolumes();

        if (bgmSource != null && bgmClip != null && !bgmSource.isPlaying)
        {
            bgmSource.clip = bgmClip;
            bgmSource.loop = true;
            bgmSource.Play();
        }
    }

    private void ApplyVolumes()
    {
        if (bgmSource != null) bgmSource.volume = GameSaveSystem.BgmVolume;
        if (sfxSource != null) sfxSource.volume = GameSaveSystem.SfxVolume;
    }

    public void SetBgmVolume(float v)
    {
        GameSaveSystem.BgmVolume = v;
        if (bgmSource != null) bgmSource.volume = v;
    }

    public void SetSfxVolume(float v)
    {
        GameSaveSystem.SfxVolume = v;
        if (sfxSource != null) sfxSource.volume = v;
    }

    public void PlaySfx(AudioClip clip, float volumeScale = 1f)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.PlayOneShot(clip, volumeScale);
    }
}