using UnityEngine;
using UnityEngine.AI;

// Opponent prefab'ında: NavMeshAgent + Rigidbody (Is Kinematic) + Capsule Collider (Is Trigger = TRUE)
[RequireComponent(typeof(NavMeshAgent))]
public class OpponentSkiAI : MonoBehaviour
{
    [Header("Şerit & Hız")]
    [SerializeField] private float[] laneXPositions = { -6.4f, -3.2f, 0f, 3.2f, 6.4f };
    [SerializeField] private float forwardSpeed = 18f;
    [SerializeField] private float laneSwitchSpeed = 12f;

    [Header("Engel Algılama")]
    [SerializeField] private LayerMask barrierLayer;
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private float minLookAhead = 12f;
    [SerializeField] private float decisionCooldown = 0.5f;
    [Tooltip("Üstünden zıplanabilen engellerin isminde geçen kelimeler")]
    [SerializeField] private string[] jumpableKeywords = { "barrier_1", "barrier_2" };
    [Tooltip("0 = hiç hata yapmaz, 0.15 = engellerin %15'ini görmezden gelip çarpar")]
    [Range(0f, 1f)][SerializeField] private float mistakeChance = 0.03f;
    [Tooltip("Engel algılama yarıçapı. Skier'ın Capsule Collider yarıçapından biraz büyük olmalı")]
    [SerializeField] private float detectionRadius = 0.6f;
    [Tooltip("Açıksa opponent düşünce Console'a hangi engele neden çarptığını yazar")]
    [SerializeField] private bool debugLogs = true;

    [Header("Zıplama")]
    [SerializeField] private float jumpHeight = 1.6f;
    [SerializeField] private float jumpDuration = 0.7f;

    [Header("Düşme (Elenince)")]
    [SerializeField] private float fallSideSpeed = 4f;
    [SerializeField] private float fallForwardSpeed = 7f;
    [SerializeField] private float fallForwardDecel = 6f;
    [SerializeField] private float fallGravity = 24f;

    private NavMeshAgent agent;
    private Animator anim;

    private int currentLane;
    private bool isJumping;
    private float jumpTimer;
    private float lastDecisionTime = -999f;
    private Collider ignoredBarrier;
    private bool onSpringboard;
    private bool raceStartSent;
    private bool finished;
    private bool isEliminated;
    private bool haltedAnim;
    private float smoothMoveX;
    private int barrierLayerIndex;

    private float fallDirX = 1f;
    private float fallForward;
    private float fallVertical;
    private int fallGroundMask;

    public void ConfigureAI(float[] lanes, LayerMask barriers, LayerMask ground, float speed, float switchSpeed)
    {
        if (lanes != null && lanes.Length > 0) laneXPositions = lanes;
        barrierLayer = barriers;
        groundMask = ground;
        forwardSpeed = speed;
        laneSwitchSpeed = switchSpeed;
        currentLane = FindClosestLane(transform.position.x);
    }

    public void OnFinished() { finished = true; }

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.updateRotation = false;
        agent.autoBraking = false;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;

        barrierLayerIndex = LayerMask.NameToLayer("Barrier");
        fallGroundMask = LayerMask.GetMask("Way", "Springboard", "Snow");
        currentLane = FindClosestLane(transform.position.x);
    }

    private void Start()
    {
        anim = GetComponentInChildren<Animator>();
        if (!agent.isOnNavMesh)
            Debug.LogError(name + ": NavMesh üzerinde değil! NavMesh Surface'i Bake et.");
    }

    private void Update()
    {
        if (isEliminated)
        {
            StepFall(Time.deltaTime);
            return;
        }

        if (finished || SkiRaceData.RaceFinished)
        {
            HaltAnimator();
            return;
        }

        if (!SkiRaceData.RaceStarted)
        {
            UpdateAnimator();
            return;
        }

        if (!raceStartSent)
        {
            raceStartSent = true;
            if (anim != null) anim.SetTrigger("StartRace");
        }

        if (!agent.isOnNavMesh) return;

        EvaluateObstacles();
        UpdateJump();

        float targetX = laneXPositions[currentLane];
        float dx = Mathf.MoveTowards(transform.position.x, targetX, laneSwitchSpeed * Time.deltaTime) - transform.position.x;
        float dz = forwardSpeed * Time.deltaTime;

        // Yüksekliği ve pist sınırlarını NavMesh belirler
        agent.Move(new Vector3(dx, 0f, dz));

        float yOffset = 0f;
        if (isJumping)
        {
            float t = Mathf.Clamp01(jumpTimer / jumpDuration);
            yOffset = 4f * jumpHeight * t * (1f - t);
        }
        agent.baseOffset = yOffset;

        CheckSpringboard();
        UpdateAnimator();
    }

    // ------------------------------------------------------------- ENGELLER

    private bool IsJumpable(Collider c)
    {
        string n = c.name.ToLower();
        if (c.transform.parent != null) n += " " + c.transform.parent.name.ToLower();
        foreach (string k in jumpableKeywords)
            if (!string.IsNullOrEmpty(k) && n.Contains(k.ToLower())) return true;
        return false;
    }

    private void EvaluateObstacles()
    {
        if (isJumping) return;

        float look = Mathf.Max(minLookAhead, forwardSpeed * 1.2f);
        Vector3 origin = transform.position + Vector3.up * 0.8f;

        if (!Physics.SphereCast(origin, detectionRadius, Vector3.forward, out RaycastHit hit, look, barrierLayer, QueryTriggerInteraction.Ignore))
            return;

        if (hit.collider == ignoredBarrier) return; // bu engelde "hata yapmaya" karar verdi

        // Her yeni engelde bir kere hata zarı at
        if (hit.collider != lastSeenBarrier)
        {
            lastSeenBarrier = hit.collider;
            if (Random.value < mistakeChance)
            {
                ignoredBarrier = hit.collider;
                return;
            }
        }

        if (IsJumpable(hit.collider))
        {
            float jumpLength = forwardSpeed * jumpDuration;

            // Zıplayınca inişte başka bir engel var mı? Varsa önce yan şeride kaçmayı dene
            Vector3 landingOrigin = origin + Vector3.forward * (hit.distance + 0.8f);
            bool landingBlocked = Physics.SphereCast(landingOrigin, detectionRadius, Vector3.forward, out _, jumpLength, barrierLayer, QueryTriggerInteraction.Ignore);

            if (landingBlocked)
            {
                int side = PickBestSideLane(look, true);
                if (side != currentLane)
                {
                    if (Time.time - lastDecisionTime >= decisionCooldown)
                    {
                        lastDecisionTime = Time.time;
                        currentLane = side;
                    }
                    return;
                }
                // Yan şerit de yoksa zıplamaktan başka çare yok
            }

            // Zıplamanın tepe noktası engelin üstüne gelsin
            if (hit.distance <= jumpLength * 0.5f) StartJump();
            return;
        }

        if (Time.time - lastDecisionTime < decisionCooldown) return;
        lastDecisionTime = Time.time;
        currentLane = PickBestSideLane(look, false);
    }

    private Collider lastSeenBarrier;

    private bool LaneBlocked(int lane, float look)
    {
        Vector3 o = new Vector3(laneXPositions[lane], transform.position.y + 0.8f, transform.position.z - 1f);
        return Physics.SphereCast(o, detectionRadius, Vector3.forward, out _, look * 1.1f, barrierLayer, QueryTriggerInteraction.Ignore);
    }

    private int PickBestSideLane(float look, bool allowOnlyAdjacent)
    {
        // Önce komşu şeritler, sonra 2 şerit uzaktakiler (arasındaki şerit de boş olmalı)
        int[] order = { -1, 1, -2, 2 };
        foreach (int off in order)
        {
            if (allowOnlyAdjacent && Mathf.Abs(off) > 1) continue;

            int lane = currentLane + off;
            if (lane < 0 || lane >= laneXPositions.Length) continue;

            if (Mathf.Abs(off) == 2)
            {
                int mid = currentLane + off / 2;
                if (LaneBlocked(mid, look)) continue;
            }

            if (!LaneBlocked(lane, look)) return lane;
        }
        return currentLane;
    }

    // ------------------------------------------------------------- ZIPLAMA

    private void StartJump()
    {
        if (isJumping) return;
        isJumping = true;
        jumpTimer = 0f;
        if (anim != null) anim.SetTrigger("Jump");
    }

    private void UpdateJump()
    {
        if (!isJumping) return;
        jumpTimer += Time.deltaTime;
        if (jumpTimer >= jumpDuration)
        {
            isJumping = false;
            jumpTimer = 0f;
        }
    }

    private void CheckSpringboard()
    {
        // Yere bakıp Springboard üstüne yeni girdi mi kontrol et
        bool sb = false;
        Vector3 o = transform.position - Vector3.up * agent.baseOffset + Vector3.up * 0.6f;
        if (Physics.Raycast(o, Vector3.down, out RaycastHit hit, 2f, groundMask, QueryTriggerInteraction.Ignore))
            sb = hit.collider.CompareTag("Springboard");

        if (sb && !onSpringboard) StartJump();
        onSpringboard = sb;
    }

    // ------------------------------------------------------------ ANIMATOR

    private void UpdateAnimator()
    {
        if (anim == null) return;

        float diff = laneXPositions[currentLane] - transform.position.x;
        float targetMoveX = Mathf.Abs(diff) > 0.2f ? Mathf.Clamp(diff, -1f, 1f) : 0f;

        smoothMoveX = Mathf.Lerp(smoothMoveX, targetMoveX, Time.deltaTime * 10f);
        anim.SetFloat("MoveX", smoothMoveX);
        anim.SetBool("IsGrounded", !isJumping);
    }

    private void HaltAnimator()
    {
        if (anim == null || haltedAnim) return;
        haltedAnim = true;
        anim.SetFloat("MoveX", 0f);
        anim.SetBool("IsGrounded", true);
    }

    // ------------------------------------------------------------- ELENME

    private void OnTriggerEnter(Collider other)
    {
        if (isEliminated || finished || !SkiRaceData.RaceStarted || SkiRaceData.RaceFinished) return;

        if (other.gameObject.layer == barrierLayerIndex || other.CompareTag("Barrier"))
            Eliminate(other);
    }

    private void Eliminate(Collider barrier)
    {
        isEliminated = true;

        if (debugLogs)
            Debug.Log(name + " DÜŞTÜ -> engel: " + barrier.name + " | şerit: " + currentLane +
                      " | zıplıyor mu: " + isJumping + " | zıplanabilir mi: " + IsJumpable(barrier) +
                      " | hız: " + forwardSpeed.ToString("0.0"));

        float side = transform.position.x - barrier.bounds.center.x;
        fallDirX = side >= 0f ? 1f : -1f;
        if (currentLane == 0) fallDirX = -1f;
        if (currentLane == laneXPositions.Length - 1) fallDirX = 1f;

        fallForward = fallForwardSpeed;
        fallVertical = 0f;

        agent.enabled = false;
        if (anim != null) anim.SetTrigger("Dead");
        if (RaceManager.Instance != null) RaceManager.Instance.RacerEliminated(gameObject);

        Invoke(nameof(HideSelf), 4f);
    }

    private void HideSelf() { gameObject.SetActive(false); }

    private void StepFall(float dt)
    {
        fallForward = Mathf.MoveTowards(fallForward, 0f, fallForwardDecel * dt);

        Vector3 p = transform.position;
        float nx = p.x + fallDirX * fallSideSpeed * dt;
        float nz = p.z + fallForward * dt;

        fallVertical -= fallGravity * dt;
        float ny = p.y + fallVertical * dt;

        float startY = p.y + 0.3f;
        float dist = Mathf.Max(0.05f, startY - ny);
        if (fallVertical <= 0f &&
            Physics.Raycast(new Vector3(nx, startY, nz), Vector3.down, out RaycastHit hit, dist, fallGroundMask, QueryTriggerInteraction.Ignore))
        {
            ny = hit.point.y;
            fallVertical = 0f;
        }

        transform.position = new Vector3(nx, ny, nz);
    }

    private int FindClosestLane(float x)
    {
        int best = 0;
        float bestDist = Mathf.Abs(x - laneXPositions[0]);
        for (int i = 1; i < laneXPositions.Length; i++)
        {
            float d = Mathf.Abs(x - laneXPositions[i]);
            if (d < bestDist) { bestDist = d; best = i; }
        }
        return best;
    }
}