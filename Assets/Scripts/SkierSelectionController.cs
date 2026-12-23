using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// SelectionManager objesine atanır.
// Skier seçim ekranını yönetir: Render Texture ile 3D önizleme, ok butonları, Play.
public class SkierSelectionController : MonoBehaviour
{
    [Header("Skier'lar (PlayerData_1, PlayerData_2)")]
    [SerializeField] private SkierData[] skiers;

    [Header("Butonlar")]
    [SerializeField] private Button prevButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private Button playButton;

    [Header("Önizleme (Render Texture)")]
    [Tooltip("Modelin doğacağı nokta (PreviewSpawnPoint)")]
    [SerializeField] private Transform previewSpawnPoint;
    [Tooltip("Sadece SkierPreview layer'ını gören kamera (PreviewCamera)")]
    [SerializeField] private Camera previewCamera;
    [Tooltip("Önizlemenin gösterileceği RawImage (SkierPreviewSlot üstünde)")]
    [SerializeField] private RawImage previewImage;
    [Tooltip("Boş bırakırsan kod çalışma anında kendi Render Texture'ını oluşturur")]
    [SerializeField] private RenderTexture previewTexture;
    [SerializeField] private int textureWidth = 512;
    [SerializeField] private int textureHeight = 768;
    [SerializeField] private string previewLayerName = "SkierPreview";
    [SerializeField] private float previewScale = 1f;
    [SerializeField] private float rotationSpeed = 30f;

    [Header("Opsiyonel UI")]
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private Image iconImage;

    [Header("Sahne")]
    [SerializeField] private string gameSceneName = "GameScene";

    private int currentIndex;
    private GameObject currentPreview;
    private int previewLayer = -1;
    private bool createdTexture;

    private void Awake()
    {
        if (prevButton != null) prevButton.onClick.AddListener(PreviousSkier);
        if (nextButton != null) nextButton.onClick.AddListener(NextSkier);
        if (playButton != null) playButton.onClick.AddListener(StartRace);

        previewLayer = LayerMask.NameToLayer(previewLayerName);
        if (previewLayer < 0)
            Debug.LogError("'" + previewLayerName + "' layer'ı yok! Edit > Project Settings > Tags and Layers'tan ekle.");

        SetupRenderTexture();

        if (previewCamera != null) previewCamera.enabled = false;
    }

    private void SetupRenderTexture()
    {
        if (previewTexture == null)
        {
            previewTexture = new RenderTexture(textureWidth, textureHeight, 24, RenderTextureFormat.ARGB32);
            previewTexture.antiAliasing = 4;
            previewTexture.name = "SkierPreviewRT (runtime)";
            createdTexture = true;
        }

        if (previewCamera != null)
        {
            previewCamera.targetTexture = previewTexture;
            if (previewLayer >= 0) previewCamera.cullingMask = 1 << previewLayer;
        }

        if (previewImage != null)
        {
            previewImage.texture = previewTexture;
            previewImage.raycastTarget = false;
        }
    }

    private void OnDestroy()
    {
        if (createdTexture && previewTexture != null)
        {
            if (previewCamera != null) previewCamera.targetTexture = null;
            previewTexture.Release();
            Destroy(previewTexture);
        }
    }

    // Skier Select paneli açılırken çağrılır. Yeni oyunda varsayılan skier_1 (index 0).
    public void Open(int startIndex = 0)
    {
        currentIndex = Mathf.Clamp(startIndex, 0, Mathf.Max(0, skiers.Length - 1));
        if (previewCamera != null) previewCamera.enabled = true;
        Refresh();
    }

    // Panel kapanırken çağrılır.
    public void Close()
    {
        ClearPreview();
        if (previewCamera != null) previewCamera.enabled = false;
    }

    public void NextSkier()
    {
        if (skiers == null || skiers.Length == 0) return;
        currentIndex = (currentIndex + 1) % skiers.Length;
        Refresh();
    }

    public void PreviousSkier()
    {
        if (skiers == null || skiers.Length == 0) return;
        currentIndex = (currentIndex - 1 + skiers.Length) % skiers.Length;
        Refresh();
    }

    public void StartRace()
    {
        SkiRaceData.SelectedSkierIndex = currentIndex;
        GameSaveSystem.SaveSelection(currentIndex);
        SceneManager.LoadScene(gameSceneName);
    }

    private void Update()
    {
        if (currentPreview != null)
            currentPreview.transform.Rotate(0f, rotationSpeed * Time.unscaledDeltaTime, 0f, Space.World);
    }

    private void Refresh()
    {
        if (skiers == null || skiers.Length == 0) return;

        SkierData data = skiers[currentIndex];
        if (nameText != null) nameText.text = data.skierName;
        if (iconImage != null && data.icon != null) iconImage.sprite = data.icon;

        ShowPreview(data);
    }

    private void ShowPreview(SkierData data)
    {
        ClearPreview();
        if (data == null || data.prefab == null) return;

        Vector3 pos = previewSpawnPoint != null ? previewSpawnPoint.position : Vector3.zero;

        // Kamera +Z'ye bakar, model kameraya dönük başlasın diye 180°
        currentPreview = Instantiate(data.prefab, pos, Quaternion.Euler(0f, 180f, 0f));
        currentPreview.transform.localScale = Vector3.one * previewScale;

        // Oyun scriptlerini önizlemede kapat
        foreach (var c in currentPreview.GetComponentsInChildren<PlayerSkiController>(true)) c.enabled = false;
        foreach (var c in currentPreview.GetComponentsInChildren<OpponentSkiAI>(true)) c.enabled = false;

        // Sadece PreviewCamera görsün diye tüm alt objeleri preview layer'ına al
        if (previewLayer >= 0) SetLayerRecursive(currentPreview, previewLayer);
    }

    private void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform child in go.transform)
            SetLayerRecursive(child.gameObject, layer);
    }

    private void ClearPreview()
    {
        if (currentPreview != null)
        {
            Destroy(currentPreview);
            currentPreview = null;
        }
    }
}