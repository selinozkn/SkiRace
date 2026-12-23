using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Player prefab'ında: Rigidbody (Is Kinematic) + Capsule Collider (Is Trigger = TRUE)
[RequireComponent(typeof(Rigidbody))]
public class PlayerSkiController : MonoBehaviour
{
    [Header("Input System")]
    [SerializeField] private InputActionAsset inputActions;

    [Header("Hareket & Şeritler")]
    [SerializeField] private float forwardSpeed = 11f;
    [SerializeField] private float laneSwitchSpeed = 9f;
    [SerializeField] private float[] laneXPositions = { -6.4f, -3.2f, 0f, 3.2f, 6.4f };
    [SerializeField] private int currentLane = 2;

    [Header("Zıplama & Yer Çekimi")]
    [SerializeField] private float jumpVelocity = 7.5f;
    [SerializeField] private float gravity = -30f;
    [SerializeField] private float springboardBoost = 1.25f;
    [SerializeField] private float stepUpHeight = 0.6f;
    [SerializeField] private float snapDownDistance = 0.6f;
    [SerializeField] private LayerMask groundMask;

    [Header("Düşme (Elenince)")]
    [SerializeField] private float fallSideSpeed = 4f;
    [SerializeField] private float fallForwardSpeed = 7f;
    [SerializeField] private float fallForwardDecel = 6f;

    private InputAction moveAction;
    private InputAction jumpAction;

    private Rigidbody rb;
    private Animator anim;
    private SkiFollowCamera followCam;

    private bool isGrounded = true;
    private bool jumpQueued;
    private bool onSpringboard;
    private bool laneInputLatched;
    private bool raceStartSent;
    private bool finished;
    private bool isEliminated;
    private float verticalVelocity;
    private float smoothMoveX;
    private int barrierLayer;

    private float fallDirX = 1f;
    private float fallForward;
    private float fallVertical;
    private int fallGroundMask;

    public void ApplyStats(float speed, float switchSpeed, float jumpVel)
    {
        forwardSpeed = speed;
        laneSwitchSpeed = switchSpeed;
        jumpVelocity = jumpVel;
    }

    public void ConfigureLanes(float[] lanes, LayerMask ground)
    {
        if (lanes != null && lanes.Length > 0) laneXPositions = lanes;
        groundMask = ground;
        currentLane = Mathf.Clamp(currentLane, 0, laneXPositions.Length - 1);
    }

    public void SetStartLane(int lane)
    {
        currentLane = Mathf.Clamp(lane, 0, laneXPositions.Length - 1);
    }

    public void SetCamera(SkiFollowCamera cam) { followCam = cam; }

    public void OnFinished() { finished = true; }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        barrierLayer = LayerMask.NameToLayer("Barrier");
        fallGroundMask = LayerMask.GetMask("Way", "Springboard", "Snow");

        currentLane = Mathf.Clamp(currentLane, 0, laneXPositions.Length - 1);

        if (inputActions != null)
        {
            var map = inputActions.FindActionMap("Player", false);
            if (map != null)
            {
                moveAction = map.FindAction("Move", false);
                jumpAction = map.FindAction("Jump", false);
            }
        }
        else Debug.LogWarning("PlayerSkiController: Input Actions atanmamış!");
    }

    private void OnEnable() { moveAction?.Enable(); jumpAction?.Enable(); }
    private void OnDisable() { moveAction?.Disable(); jumpAction?.Disable(); }

    private void Start()
    {
        anim = GetComponentInChildren<Animator>();
    }

    private void Update()
    {
        if (isEliminated) return;

        if (finished || SkiRaceData.RaceFinished || !SkiRaceData.RaceStarted)
        {
            UpdateAnimator();
            return;
        }

        if (!raceStartSent)
        {
            raceStartSent = true;
            if (anim != null) anim.SetTrigger("StartRace");
        }

        HandleLaneInput();

        if (jumpAction != null && jumpAction.WasPressedThisFrame() && isGrounded)
            jumpQueued = true;

        UpdateAnimator();
    }

    private void HandleLaneInput()
    {
        float mx = moveAction != null ? moveAction.ReadValue<Vector2>().x : 0f;

        if (Mathf.Abs(mx) < 0.3f)
        {
            laneInputLatched = false;
            return;
        }
        if (laneInputLatched) return; // tuşu bırakmadan tekrar şerit değişmez

        laneInputLatched = true;
        if (mx < 0f) currentLane = Mathf.Max(0, currentLane - 1);
        else currentLane = Mathf.Min(laneXPositions.Length - 1, currentLane + 1);
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        if (isEliminated)
        {
            StepFall(dt);
            return;
        }

        if (finished || SkiRaceData.RaceFinished) return;

        if (!SkiRaceData.RaceStarted)
        {
            SnapToGround();
            return;
        }

        Vector3 pos = rb.position;
        float newX = Mathf.MoveTowards(pos.x, laneXPositions[currentLane], laneSwitchSpeed * dt);
        float newZ = pos.z + forwardSpeed * dt;
        float newY = pos.y;

        if (jumpQueued && isGrounded)
        {
            verticalVelocity = jumpVelocity;
            isGrounded = false;
            if (anim != null) anim.SetTrigger("Jump");
        }
        jumpQueued = false;

        if (isGrounded)
        {
            Vector3 origin = new Vector3(newX, pos.y + stepUpHeight, newZ);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, stepUpHeight + snapDownDistance, groundMask, QueryTriggerInteraction.Ignore))
            {
                newY = hit.point.y;
                verticalVelocity = 0f;

                bool sb = hit.collider.CompareTag("Springboard");
                if (sb && !onSpringboard)
                {
                    verticalVelocity = jumpVelocity * springboardBoost;
                    isGrounded = false;
                    if (anim != null) anim.SetTrigger("Jump");
                }
                onSpringboard = sb;
            }
            else
            {
                isGrounded = false;
                verticalVelocity = 0f;
            }
        }

        if (!isGrounded)
        {
            verticalVelocity += gravity * dt;
            newY = pos.y + verticalVelocity * dt;

            if (verticalVelocity <= 0f)
            {
                float startY = pos.y + 0.3f;
                float dist = Mathf.Max(0.05f, startY - newY);
                if (Physics.Raycast(new Vector3(newX, startY, newZ), Vector3.down, out RaycastHit land, dist, groundMask, QueryTriggerInteraction.Ignore))
                {
                    newY = land.point.y;
                    verticalVelocity = 0f;
                    isGrounded = true;
                    onSpringboard = land.collider.CompareTag("Springboard");
                }
            }
        }

        rb.MovePosition(new Vector3(newX, newY, newZ));
    }

    private void SnapToGround()
    {
        if (Physics.Raycast(rb.position + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 5f, groundMask, QueryTriggerInteraction.Ignore))
            rb.MovePosition(new Vector3(rb.position.x, hit.point.y, rb.position.z));
    }

    private void UpdateAnimator()
    {
        if (anim == null) return;

        float targetX = laneXPositions[currentLane];
        float diff = targetX - transform.position.x;
        float targetMoveX = (!finished && Mathf.Abs(diff) > 0.2f) ? Mathf.Clamp(diff, -1f, 1f) : 0f;

        smoothMoveX = Mathf.Lerp(smoothMoveX, targetMoveX, Time.deltaTime * 10f);
        anim.SetFloat("MoveX", smoothMoveX);
        anim.SetBool("IsGrounded", isGrounded);
    }

    // ------------------------------------------------------------- ELENME

    private void OnTriggerEnter(Collider other)
    {
        if (isEliminated || finished || !SkiRaceData.RaceStarted || SkiRaceData.RaceFinished) return;

        if (other.gameObject.layer == barrierLayer || other.CompareTag("Barrier"))
            Eliminate(other);
    }

    private void Eliminate(Collider barrier)
    {
        isEliminated = true;

        float side = transform.position.x - barrier.bounds.center.x;
        fallDirX = side >= 0f ? 1f : -1f;
        if (currentLane == 0) fallDirX = -1f;
        if (currentLane == laneXPositions.Length - 1) fallDirX = 1f;

        fallForward = fallForwardSpeed;
        fallVertical = 0f;

        if (anim != null) anim.SetTrigger("Dead");
        if (followCam != null) followCam.NotifyTargetEliminated();
        if (RaceManager.Instance != null) RaceManager.Instance.RacerEliminated(gameObject);

        StartCoroutine(DeadThenGameOver());
    }

    private void StepFall(float dt)
    {
        fallForward = Mathf.MoveTowards(fallForward, 0f, fallForwardDecel * dt);

        Vector3 p = rb.position;
        float nx = p.x + fallDirX * fallSideSpeed * dt;
        float nz = p.z + fallForward * dt;

        fallVertical += gravity * dt;
        float ny = p.y + fallVertical * dt;

        float startY = p.y + 0.3f;
        float dist = Mathf.Max(0.05f, startY - ny);
        if (fallVertical <= 0f &&
            Physics.Raycast(new Vector3(nx, startY, nz), Vector3.down, out RaycastHit hit, dist, fallGroundMask, QueryTriggerInteraction.Ignore))
        {
            ny = hit.point.y;
            fallVertical = 0f;
        }

        rb.MovePosition(new Vector3(nx, ny, nz));
    }

    private IEnumerator DeadThenGameOver()
    {
        if (anim != null)
        {
            // Dead state'ine geçmesini bekle
            float t = 0f;
            while (t < 1.5f && !anim.GetCurrentAnimatorStateInfo(0).IsName("Dead"))
            {
                t += Time.deltaTime;
                yield return null;
            }

            // Animasyon bitene kadar bekle (en fazla 4 sn)
            t = 0f;
            while (t < 4f)
            {
                AnimatorStateInfo s = anim.GetCurrentAnimatorStateInfo(0);
                if (s.IsName("Dead") && !anim.IsInTransition(0) && s.normalizedTime >= 0.98f) break;
                t += Time.deltaTime;
                yield return null;
            }
        }

        yield return new WaitForSeconds(0.4f);

        if (RaceManager.Instance != null)
            RaceManager.Instance.ShowGameOver();
    }
}