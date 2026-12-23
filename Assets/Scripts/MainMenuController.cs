using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// MenuManager objesine atanır.
// Paneller arası geçişi, Continue durumunu ve ses sliderlarını yönetir.
public class MainMenuController : MonoBehaviour
{
    [Header("Paneller")]
    [SerializeField] private GameObject menuPanel;
    [SerializeField] private GameObject skierSelectPanel;
    [SerializeField] private GameObject settingsPanel;

    [Header("Ana Menü Butonları")]
    [SerializeField] private Button newGameButton;
    [SerializeField] private Button continueButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button quitButton;

    [Header("Geri Butonları")]
    [SerializeField] private Button skierBackButton;
    [SerializeField] private Button settingsBackButton;

    [Header("Ayarlar")]
    [SerializeField] private Slider sfxSlider;
    [SerializeField] private Slider bgmSlider;

    [Header("Diğer")]
    [SerializeField] private SkierSelectionController skierSelection;
    [SerializeField] private string gameSceneName = "GameScene";

    private void Awake()
    {
        if (newGameButton != null) newGameButton.onClick.AddListener(OnNewGame);
        if (continueButton != null) continueButton.onClick.AddListener(OnContinue);
        if (settingsButton != null) settingsButton.onClick.AddListener(OnSettings);
        if (quitButton != null) quitButton.onClick.AddListener(OnQuit);
        if (skierBackButton != null) skierBackButton.onClick.AddListener(ShowMenu);
        if (settingsBackButton != null) settingsBackButton.onClick.AddListener(ShowMenu);

        if (sfxSlider != null)
        {
            sfxSlider.SetValueWithoutNotify(GameSaveSystem.SfxVolume);
            sfxSlider.onValueChanged.AddListener(OnSfxChanged);
        }
        if (bgmSlider != null)
        {
            bgmSlider.SetValueWithoutNotify(GameSaveSystem.BgmVolume);
            bgmSlider.onValueChanged.AddListener(OnBgmChanged);
        }
    }

    private void Start()
    {
        Time.timeScale = 1f;
        ShowMenu();
    }

    private void ShowPanel(GameObject target)
    {
        if (menuPanel != null) menuPanel.SetActive(target == menuPanel);
        if (skierSelectPanel != null) skierSelectPanel.SetActive(target == skierSelectPanel);
        if (settingsPanel != null) settingsPanel.SetActive(target == settingsPanel);
    }

    private void ShowMenu()
    {
        if (skierSelection != null) skierSelection.Close();
        ShowPanel(menuPanel);

        // Daha önce oynanmadıysa Continue kapalı
        if (continueButton != null)
            continueButton.interactable = GameSaveSystem.HasPlayed;
    }

    private void OnNewGame()
    {
        ShowPanel(skierSelectPanel);
        if (skierSelection != null) skierSelection.Open(0); // varsayılan: skier_1
    }

    private void OnContinue()
    {
        if (!GameSaveSystem.HasPlayed) return;

        SkiRaceData.SelectedSkierIndex = GameSaveSystem.LastSkierIndex;
        SceneManager.LoadScene(gameSceneName);
    }

    private void OnSettings()
    {
        ShowPanel(settingsPanel);
    }

    private void OnQuit()
    {
        // Şimdilik bilerek çalışmıyor. İleride şunu aç:
        // Application.Quit();
        Debug.Log("Quit butonu şimdilik devre dışı.");
    }

    private void OnSfxChanged(float v)
    {
        if (AudioController.Instance != null) AudioController.Instance.SetSfxVolume(v);
        else GameSaveSystem.SfxVolume = v;
    }

    private void OnBgmChanged(float v)
    {
        if (AudioController.Instance != null) AudioController.Instance.SetBgmVolume(v);
        else GameSaveSystem.BgmVolume = v;
    }
}