using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class RaceManager : MonoBehaviour
{
    public static RaceManager Instance { get; private set; }

    private class Racer
    {
        public string name;
        public GameObject go;
        public bool isPlayer;
        public bool finished;
        public bool eliminated;
        public int finishOrder;
        public int eliminationOrder;
        public PlayerSkiController player;
        public OpponentSkiAI opponent;
    }

    [Header("SkierData Asset'leri")]
    [SerializeField] private SkierData[] playerSkiers;
    [SerializeField] private SkierData[] opponentSkiers;

    [Header("Spawn Noktaları")]
    [SerializeField] private Transform playerSpawn;
    [SerializeField] private Transform[] opponentSpawns;
    [Tooltip("Oyuncunun başlayacağı şerit (0-4). 2 = orta")]
    [SerializeField] private int playerStartLane = 2;
    [Tooltip("Opponent'ların başlayacağı şeritler")]
    [SerializeField] private int[] opponentStartLanes = { 1, 3 };

    [Header("Pist & Layer Ayarları")]
    [SerializeField] private float leftmostLaneX = -6.4f;
    [SerializeField] private float rightmostLaneX = 6.4f;
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private LayerMask barrierLayer;

    [Header("Zamanlama")]
    [SerializeField] private float preCountdownDelay = 2f;
    [SerializeField] private float countdownStepDuration = 1f;
    [Tooltip("Horn klibi atanmamışsa START yazısından kaç saniye sonra yarış başlasın")]
    [SerializeField] private float afterStartDelay = 2f;
    [SerializeField] private float startTextVisibleTime = 1f;
    [Tooltip("Oyuncu bitirdikten sonra opponent'ları en fazla ne kadar bekleyelim")]
    [SerializeField] private float resultsTimeout = 6f;

    [Header("Kamera & UI")]
    [SerializeField] private SkiFollowCamera followCamera;
    [Tooltip("CountdownCanvas altındaki CountdownPanel")]
    [SerializeField] private GameObject countdownPanel;
    [SerializeField] private TMP_Text countdownText;

    [Header("Geri Sayım Sesleri")]
    [Tooltip("5-4-3-2-1 sırasında her sayıda 1 kere çalan bip")]
    [SerializeField] private AudioClip beepClip;
    [Tooltip("START yazınca çalan korna. Ses bitince yarış başlar")]
    [SerializeField] private AudioClip hornClip;

    [Header("Win Panel (yarışı bitirince)")]
    [SerializeField] private GameObject winPanel;
    [SerializeField] private TMP_Text winTitleText;
    [SerializeField] private TMP_Text resultsText;
    [SerializeField] private Button winReturnButton;

    [Header("Fail Panel (barriere çarpınca)")]
    [SerializeField] private GameObject failPanel;
    [SerializeField] private TMP_Text gameOverText;
    [SerializeField] private Button failReturnButton;

    [Header("Sahne")]
    [SerializeField] private string menuSceneName = "MainMenuScene";

    private float[] laneXPositions;
    private readonly List<Racer> racers = new List<Racer>();
    private int finishCounter;
    private int eliminationCounter;
    private bool resultsStarted;

    private void Awake()
    {
        Instance = this;
        ComputeLanes();

        if (winReturnButton != null) winReturnButton.onClick.AddListener(BackToMenu);
        if (failReturnButton != null) failReturnButton.onClick.AddListener(BackToMenu);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnValidate()
    {
        ComputeLanes();
    }

    private void ComputeLanes()
    {
        laneXPositions = new float[5];
        for (int i = 0; i < 5; i++)
            laneXPositions[i] = Mathf.Lerp(leftmostLaneX, rightmostLaneX, i / 4f);
    }

    private void Start()
    {
        SkiRaceData.ResetRace();

        if (winPanel != null) winPanel.SetActive(false);
        if (failPanel != null) failPanel.SetActive(false);
        SetCountdownVisible(false);

        if (followCamera == null && Camera.main != null)
            followCamera = Camera.main.GetComponent<SkiFollowCamera>();

        SpawnRacers();
        StartCoroutine(IntroRoutine());
    }

    // ---------------------------------------------------------------- SPAWN

    private Vector3 GetSpawnPosition(Transform spawn, int lane, bool snapToNavMesh)
    {
        lane = Mathf.Clamp(lane, 0, laneXPositions.Length - 1);
        Vector3 p = new Vector3(laneXPositions[lane], spawn.position.y, spawn.position.z);

        if (Physics.Raycast(p + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 200f, groundMask, QueryTriggerInteraction.Ignore))
            p.y = hit.point.y;

        if (snapToNavMesh)
        {
            if (NavMesh.SamplePosition(p, out NavMeshHit nh, 3f, NavMesh.AllAreas))
                p = nh.position;
            else
                Debug.LogError("Opponent spawn noktası NavMesh üzerinde değil! NavMesh Surface'i Bake ettin mi? Spawn: " + p);
        }
        return p;
    }

    private void SpawnRacers()
    {
        if (playerSkiers != null && playerSkiers.Length > 0 && playerSpawn != null)
        {
            int selected = Mathf.Clamp(SkiRaceData.SelectedSkierIndex, 0, playerSkiers.Length - 1);
            SkierData data = playerSkiers[selected];

            if (data != null && data.prefab != null)
            {
                Vector3 pos = GetSpawnPosition(playerSpawn, playerStartLane, false);
                GameObject player = Instantiate(data.prefab, pos, Quaternion.identity);
                player.tag = "Player";

                PlayerSkiController ctrl = player.GetComponent<PlayerSkiController>();
                if (ctrl != null)
                {
                    ctrl.ConfigureLanes(laneXPositions, groundMask);
                    ctrl.ApplyStats(data.forwardSpeed, data.laneSwitchSpeed, data.jumpVelocity);
                    ctrl.SetCamera(followCamera);
                    ctrl.SetStartLane(playerStartLane);
                }
                else Debug.LogError("Player prefab'ında PlayerSkiController yok!");

                if (followCamera != null) followCamera.SetTarget(player.transform);

                racers.Add(new Racer { name = data.skierName, go = player, isPlayer = true, player = ctrl });
            }
        }

        if (opponentSkiers == null || opponentSpawns == null) return;

        int count = Mathf.Min(opponentSkiers.Length, opponentSpawns.Length);
        for (int i = 0; i < count; i++)
        {
            SkierData data = opponentSkiers[i];
            Transform spawn = opponentSpawns[i];
            if (data == null || data.prefab == null || spawn == null) continue;

            int lane = (opponentStartLanes != null && i < opponentStartLanes.Length) ? opponentStartLanes[i] : 1;
            Vector3 pos = GetSpawnPosition(spawn, lane, true);

            GameObject opp = Instantiate(data.prefab, pos, Quaternion.identity);
            opp.tag = "Opponent";

            OpponentSkiAI ai = opp.GetComponent<OpponentSkiAI>();
            if (ai != null)
                ai.ConfigureAI(laneXPositions, barrierLayer, groundMask, data.forwardSpeed, data.laneSwitchSpeed);
            else Debug.LogError("Opponent prefab'ında OpponentSkiAI yok!");

            racers.Add(new Racer { name = data.skierName, go = opp, isPlayer = false, opponent = ai });
        }
    }

    // ------------------------------------------------------------ GERİ SAYIM

    private AudioSource fallbackSfx;

    private void SetCountdownVisible(bool visible)
    {
        if (countdownPanel != null) countdownPanel.SetActive(visible);
        if (countdownText != null) countdownText.gameObject.SetActive(visible);
    }

    private void PlaySfx(AudioClip clip)
    {
        if (clip == null) return;

        // Menüden geldiysek kalıcı AudioController var; doğrudan GameScene'i açtıysak yedek kaynak kullan
        if (AudioController.Instance != null)
        {
            AudioController.Instance.PlaySfx(clip);
            return;
        }

        if (fallbackSfx == null)
        {
            fallbackSfx = gameObject.AddComponent<AudioSource>();
            fallbackSfx.playOnAwake = false;
        }
        fallbackSfx.volume = GameSaveSystem.SfxVolume;
        fallbackSfx.PlayOneShot(clip);
    }

    private IEnumerator IntroRoutine()
    {
        yield return new WaitForSeconds(preCountdownDelay);

        SetCountdownVisible(true);

        for (int n = 5; n >= 1; n--)
        {
            if (countdownText != null) countdownText.text = n.ToString();
            PlaySfx(beepClip);
            yield return new WaitForSeconds(countdownStepDuration);
        }

        if (countdownText != null) countdownText.text = "START";
        PlaySfx(hornClip);

        // Korna bitince yarış başlar (klip yoksa afterStartDelay kadar bekler)
        float wait = hornClip != null ? hornClip.length : afterStartDelay;
        float visible = Mathf.Min(startTextVisibleTime, wait);

        yield return new WaitForSeconds(visible);
        SetCountdownVisible(false);

        yield return new WaitForSeconds(Mathf.Max(0f, wait - visible));

        SkiRaceData.RaceStarted = true;
    }

    // --------------------------------------------------------- BİTİŞ / ELENME

    private Racer Find(GameObject go)
    {
        for (int i = 0; i < racers.Count; i++)
            if (racers[i].go == go) return racers[i];
        return null;
    }

    public void RacerFinished(GameObject go)
    {
        if (SkiRaceData.RaceFinished) return;

        Racer r = Find(go);
        if (r == null || r.finished || r.eliminated) return;

        r.finished = true;
        r.finishOrder = ++finishCounter;

        if (r.isPlayer)
        {
            if (r.player != null) r.player.OnFinished();
            if (!resultsStarted)
            {
                resultsStarted = true;
                StartCoroutine(ResultsRoutine());
            }
        }
        else if (r.opponent != null)
        {
            r.opponent.OnFinished();
        }
    }

    public void RacerEliminated(GameObject go)
    {
        Racer r = Find(go);
        if (r == null || r.eliminated) return;
        r.eliminated = true;
        r.eliminationOrder = ++eliminationCounter;
    }

    private bool AnyOpponentStillRacing()
    {
        for (int i = 0; i < racers.Count; i++)
        {
            Racer r = racers[i];
            if (!r.isPlayer && !r.finished && !r.eliminated) return true;
        }
        return false;
    }

    private IEnumerator ResultsRoutine()
    {
        float t = 0f;
        while (t < resultsTimeout && AnyOpponentStillRacing())
        {
            t += Time.deltaTime;
            yield return null;
        }
        ShowResults();
    }

    private void ShowResults()
    {
        if (SkiRaceData.RaceFinished) return;
        SkiRaceData.RaceFinished = true;

        // Yarış bitti: kayıt silinir, ana menüde Continue kapalı olur
        // (ileride bölüm sistemi eklenirse burası değişecek)
        GameSaveSystem.DeleteProgress();

        var list = new List<Racer>(racers);
        list.Sort((a, b) => Rank(a).CompareTo(Rank(b)));

        var sb = new System.Text.StringBuilder();
        bool playerFirst = false;
        for (int i = 0; i < list.Count; i++)
        {
            Racer r = list[i];
            string line = (i + 1) + " : " + r.name;
            if (i == 0) line += " (winner)";
            if (r.isPlayer)
            {
                line = "<color=#FFD54A>" + line + "</color>";
                if (i == 0) playerFirst = true;
            }
            sb.AppendLine(line);
        }

        if (winTitleText != null) winTitleText.text = playerFirst ? "KAZANDIN!" : "YARIŞ BİTTİ";
        if (resultsText != null) resultsText.text = sb.ToString();
        if (winPanel != null) winPanel.SetActive(true);
    }

    // Küçük değer = daha iyi sıra
    // 1) Bitirenler bitirme sırasına göre
    // 2) Hâlâ yarışta olanlar (zaman aşımı) ilerlemeye göre
    // 3) Düşenler en sonda; ilk düşen en sonuncu
    private float Rank(Racer r)
    {
        if (r.finished) return r.finishOrder;
        if (!r.eliminated) return 1000f - r.go.transform.position.z * 0.001f;
        return 100000f - r.eliminationOrder;
    }

    // Oyuncu öldü ve dead animasyonu bitti -> PlayerSkiController çağırır
    public void ShowGameOver()
    {
        if (SkiRaceData.RaceFinished) return;
        SkiRaceData.RaceFinished = true;

        // Oyun kaybedildi: kayıt silinir, ana menüde Continue kapalı olur
        GameSaveSystem.DeleteProgress();

        if (gameOverText != null) gameOverText.text = "GAME OVER";
        if (failPanel != null) failPanel.SetActive(true);
    }

    // Return butonları koddan bağlanır
    public void BackToMenu()
    {
        SceneManager.LoadScene(menuSceneName);
    }

    // ----------------------------------------------------------------- GIZMO

    private void OnDrawGizmosSelected()
    {
        if (laneXPositions == null || laneXPositions.Length == 0) ComputeLanes();

        Gizmos.color = Color.yellow;
        float zStart = playerSpawn != null ? playerSpawn.position.z : 0f;
        float yPos = playerSpawn != null ? playerSpawn.position.y + 0.5f : 1f;

        foreach (float x in laneXPositions)
        {
            Gizmos.DrawLine(new Vector3(x, yPos, zStart), new Vector3(x, yPos, zStart + 80f));
            Gizmos.DrawSphere(new Vector3(x, yPos, zStart), 0.35f);
        }
    }
}