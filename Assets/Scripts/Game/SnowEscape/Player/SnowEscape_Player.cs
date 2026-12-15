using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class SnowEscape_Player : MonoBehaviour
{
    public enum TeamSide { Red, Blue };
    public TeamSide currentTeamSide = TeamSide.Red;

    private Rigidbody rb;
    private Vector3 moveInput;

    [Header("적 플레이어 참조/오브젝트 게이지")]
    [SerializeField] GameObject enemyPlayer;

    [Header("입력 관련")]
    private string horizontalAxisName;
    private KeyCode dashKey;

    [Header("컨트롤러 설정")]
    // 스틱을 좌/우로 이 값 이상 기울이면 방향 전환 (북서/북동 등 대각선 포함)
    [SerializeField, Range(0.1f, 0.9f)] float stickSteerThreshold = 0.4f;
    // RT 누름/뗌 기준 (뗌 기준을 낮게 둬서 경계 떨림 방지)
    [SerializeField, Range(0.2f, 0.9f)] float triggerPressThreshold = 0.5f;
    [SerializeField, Range(0.05f, 0.8f)] float triggerReleaseThreshold = 0.3f;
    // RT를 눌렀을 때 값이 +면 1, -면 -1, 모르면 0(양방향 반응)
    [SerializeField] int triggerSign = 0;

    [Header("컨트롤러 진동")]
    // -1이면 자동: Red = Gamepad.all[1], Blue = Gamepad.all[0] (Joystick 번호 - 1)
    [SerializeField] int gamepadIndex = -1;
    // 나무 충돌: 크게
    [SerializeField, Range(0f, 1f)] float crashRumbleLow = 0.9f;
    [SerializeField, Range(0f, 1f)] float crashRumbleHigh = 0.7f;
    [SerializeField] float crashRumbleDuration = 0.4f;
    // 궁극기: 작게 (궁극기가 지속되는 동안)
    [SerializeField, Range(0f, 1f)] float ultRumbleLow = 0.12f;
    [SerializeField, Range(0f, 1f)] float ultRumbleHigh = 0.04f;
    private bool ultRumbling = false;
    private float crashRumbleUntil = 0f;
    private Coroutine crashRumbleRoutine;

    // 컨트롤러 축 이름 (Input Manager 등록 이름)
    private string padHorizontalAxis;
    private string padTriggerAxis;
    private float triggerRest;
    private bool rtHeld = false;
    private int lastTriggerFrame = -1;

    // 외부(애니메이션, UI)에서 읽는 입력 상태
    public bool IsDashInputHeld
    {
        get
        {
            if (isAI) return aiDash;
            PollTrigger();
            return Input.GetKey(dashKey) || rtHeld;
        }
    }
    public float SteerInput => moveInput.x; // -1 왼쪽, 0 직진, 1 오른쪽

    [Header("지면 / 경사")]
    [SerializeField] LayerMask groundLayer;
    [SerializeField] float groundCheckDistance = 1.2f;
    [SerializeField] float groundStickSpeed = 2f;
    private bool isGrounded;
    private Vector3 groundNormal = Vector3.up;

    [Header("움직임 변수")]
    [SerializeField] float moveSpeed;
    [SerializeField] float stunSpeed;
    [SerializeField] float dashSpeed;
    [SerializeField] float ultSpeed;
    public float velocitySpeed = 0f;
    [SerializeField] private float acceleration = 10f;
    [SerializeField] private float turnSpeed = 360f;
    // 궁극기
    public float maxGauge = 30f;
    private float initialGauge = 0f;
    public float currentGauge;
    [SerializeField] float ultTime = 5f;

    [Header("상태 관련")]
    public bool isMoving = false;
    public bool isDashing = false;
    public bool isStun = false;
    public bool isUlting = false;

    [Header("효과 관련")]
    public SkinnedMeshRenderer characterRenderer;
    [SerializeField] ParticleSystem stunStar;

    // 혼자 하기(AI 대전)
    [HideInInspector] public bool isAI = false;
    [HideInInspector] public float aiSteer = 0f;   // AI의 조향 입력 (-1, 0, 1)
    [HideInInspector] public bool aiDash = false;  // AI의 대쉬 키 입력

    // 스크립트 참조 
    private SnowEscape_PlayerUI snowEscape_PlayerUI;
    private SnowEscape_PlayerSoundManager snowEscape_PlayerSoundManager;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        characterRenderer = GetComponentInChildren<SkinnedMeshRenderer>();

        // 스크립트 참조 
        snowEscape_PlayerUI = GetComponent<SnowEscape_PlayerUI>();
        snowEscape_PlayerSoundManager = GetComponent<SnowEscape_PlayerSoundManager>();

        // 팀에 따른 입력 키 매핑
        MappingInputKey();

        // 게이지 초기화
        currentGauge = initialGauge;
    }

    #region 플레이어 키 매핑
    private void MappingInputKey()
    {
        // 이동 방향키 
        horizontalAxisName = (currentTeamSide == TeamSide.Red) ? "Horizontal_Red" : "Horizontal_Blue";

        // 대쉬 키 
        dashKey = (currentTeamSide == TeamSide.Red) ? KeyCode.DownArrow : KeyCode.S;

        // 컨트롤러 (Red = Joystick 2, Blue = Joystick 1: Input Manager 설정)
        // 혼자 하기에서는 사람이 항상 1번 패드(Blue 축)를 사용
        bool redPad = UsesRedPad();
        padHorizontalAxis = redPad ? "Horizontal_Red_Pad" : "Horizontal_Blue_Pad";
        padTriggerAxis = redPad ? "RT_Red_Pad" : "RT_Blue_Pad";
    }

    // 이 진영이 Red 패드(2번)를 쓰는지 (혼자 하기에서는 false -> 1번 패드)
    private bool UsesRedPad()
    {
        if (currentTeamSide != TeamSide.Red) return false;
        Global_DirectionManager dm = Global_DirectionManager.Instance;
        return dm == null || dm.UsesRedPad(MenuSide.Red);
    }
    #endregion

    void Start()
    {
        // RT 휴식 값 기록 (시작 시 트리거를 누르지 않은 상태 기준)
        triggerRest = Input.GetAxisRaw(padTriggerAxis);

        // 혼자 하기: 내 진영이 AI인지 확인
        Global_DirectionManager dm = Global_DirectionManager.Instance;
        if (dm != null && dm.isSinglePlay)
        {
            MenuSide side = (currentTeamSide == TeamSide.Red) ? MenuSide.Red : MenuSide.Blue;
            if (dm.IsAI(side))
            {
                isAI = true;
                gameObject.AddComponent<SnowEscape_AI>().Init(this);
            }
        }
    }

    // RT 눌림 상태 갱신 (프레임당 한 번, 어느 스크립트가 먼저 불러도 결과 동일)
    private void PollTrigger()
    {
        if (lastTriggerFrame == Time.frameCount) return;
        lastTriggerFrame = Time.frameCount;

        float delta = Input.GetAxisRaw(padTriggerAxis) - triggerRest;
        float value = triggerSign == 0 ? Mathf.Abs(delta) : delta * triggerSign;

        if (!rtHeld && value >= triggerPressThreshold) rtHeld = true;
        else if (rtHeld && value <= triggerReleaseThreshold) rtHeld = false;
    }

    void Update()
    {
        var dir = SnowEscape_GameManager.Instance.gameDirection;
        bool needKinematic = dir == SnowEscape_GameManager.GameDirection.Ready
                          || dir == SnowEscape_GameManager.GameDirection.End;

        if (needKinematic)
        {
            if (!rb.isKinematic) rb.isKinematic = true;
            isMoving = false;

            StopUltRumble();
        }
        else
        {
            // kinematic -> dynamic 전환 순간: 남은 속도 초기화
            if (rb.isKinematic)
            {
                rb.isKinematic = false;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                velocitySpeed = 0f;
            }
            isMoving = true;

            InputMove();
            Ult();
            UpdateUltRumble();

            if (!isUlting && !isStun)
            {
                isDashing = IsDashInputHeld;
            }
        }
    }

    // 물리 처리 
    void FixedUpdate()
    {
        // Ready / End 상태(kinematic)에서는 물리 처리를 하지 않음
        if (rb.isKinematic) return;

        if (!isMoving)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            return;
        }

        CheckGround();
        RotationProcessing();
        MotionProcessing();
    }

    private void CheckGround()
    {
        Vector3 origin = rb.position + Vector3.up * 0.5f;

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit,
            groundCheckDistance, groundLayer, QueryTriggerInteraction.Ignore))
        {
            isGrounded = true;
            groundNormal = hit.normal;
        }
        else
        {
            isGrounded = false;
            groundNormal = Vector3.up;
        }
    }

    #region 키 입력 / 움직임 처리 / 회전 처리 
    // ---------
    // 방향키 입력 
    // ---------
    private void InputMove()
    {
        if (isAI)
        {
            moveInput = new Vector3(aiSteer, 0f, 0f);
            return;
        }
        float h = Input.GetAxisRaw(horizontalAxisName);
        Vector3 keyInput = new Vector3(h, 0f, 0f).normalized;

        // 스틱: 좌/우 성분만 사용 -> 북서/서/남서는 왼쪽, 북동/동/남동은 오른쪽, 북/남은 직진
        float padH = Input.GetAxisRaw(padHorizontalAxis);
        float padSteer = 0f;
        if (padH <= -stickSteerThreshold) padSteer = -1f;
        else if (padH >= stickSteerThreshold) padSteer = 1f;

        // 스틱이 기울어져 있으면 스틱 우선, 아니면 키보드
        moveInput = padSteer != 0f ? new Vector3(padSteer, 0f, 0f) : keyInput;
    }
    // ---------
    // 움직임 처리  
    // ---------
    private void MotionProcessing()
    {
        float currentSpeed = moveSpeed;

        // -------------
        // 상태별 목표 속도 
        // -------------
        if (isUlting)
        {
            currentSpeed = ultSpeed;
        }
        else
        {
            if (isStun)
            {
                currentSpeed = stunSpeed;
            }
            else if (isDashing)
            {
                currentSpeed = dashSpeed;
            }
        }

        // -----------------------
        // 상태별 속도 순간이동  연산 
        // -----------------------
        if (isStun && velocitySpeed > stunSpeed)
        {
            velocitySpeed = stunSpeed;
        }
        else if (isUlting && velocitySpeed < ultSpeed)
        {
            velocitySpeed = ultSpeed;
        }
        else
        {
            velocitySpeed = Mathf.Lerp(velocitySpeed, currentSpeed, acceleration * Time.deltaTime);
        }

        // 지면 위에서는 이동 방향을 경사면에 투영
        Vector3 moveDirection = isGrounded
            ? Vector3.ProjectOnPlane(transform.forward, groundNormal).normalized
            : transform.forward;

        Vector3 targetVelocity = moveDirection * velocitySpeed;

        float currentAcc = acceleration;
        if (isStun || isUlting) currentAcc = acceleration * 2f;

        Vector3 v = rb.linearVelocity;

        if (isGrounded)
        {
            // 경사면과 평행한 성분만 가속/관성 처리
            Vector3 along = Vector3.ProjectOnPlane(v, groundNormal);
            along = Vector3.MoveTowards(along, targetVelocity, currentAcc * Time.fixedDeltaTime);

            // 지면으로 살짝 눌러서 접지 유지 (튕김/이탈 방지)
            rb.linearVelocity = along - groundNormal * groundStickSpeed;
        }
        else
        {
            // 공중(접지 끊김): 기존 방식 유지, y는 중력에 맡김
            float smoothX = Mathf.MoveTowards(v.x, targetVelocity.x, currentAcc * Time.fixedDeltaTime);
            float smoothZ = Mathf.MoveTowards(v.z, targetVelocity.z, currentAcc * Time.fixedDeltaTime);
            rb.linearVelocity = new Vector3(smoothX, v.y, smoothZ);
        }
    }
    // ---------
    // 회전 처리  
    // ---------
    private void RotationProcessing()
    {
        // 회전값 변수 
        float targetY = 0f;

        if (moveInput.x > 0f)
        {
            targetY = 25f;
        }
        else if (moveInput.x < 0f)
        {
            targetY = -25f;
        }
        else
        {
            targetY = 0f;
        }

        // 최종 회전 목표 값 설정 
        Quaternion targetRotation = Quaternion.Euler(0f, targetY, 0f);

        // 현재 회전 -> 목표 회전 계산 
        Quaternion nextRotation = Quaternion.RotateTowards(rb.rotation, targetRotation, turnSpeed * Time.fixedDeltaTime);

        // 리지드 바디 회전 적용
        rb.MoveRotation(nextRotation);

        // 물리 충돌로 인한 회전 속도 0으로 초기화 
        rb.angularVelocity = Vector3.zero;
    }
    #endregion

    #region 컨트롤러 진동
    private Gamepad GetGamepad()    
    {
        if (isAI) return null;
        int playerIndex = UsesRedPad() ? 1 : 0;
        PadHelper.UpdateActivePad(playerIndex);
        return PadHelper.GetGamepad(playerIndex);
    }

    // 나무에 부딪혔을 때: 크게
    public void RumbleCrash()
    {
        Gamepad pad = GetGamepad();
        if (pad == null) return;

        if (crashRumbleRoutine != null) StopCoroutine(crashRumbleRoutine);
        crashRumbleRoutine = StartCoroutine(CrashRumbleRoutine(pad));
    }

    IEnumerator CrashRumbleRoutine(Gamepad pad)
    {
        crashRumbleUntil = Time.unscaledTime + crashRumbleDuration;
        pad.SetMotorSpeeds(crashRumbleLow, crashRumbleHigh);

        yield return new WaitForSecondsRealtime(crashRumbleDuration);

        pad.SetMotorSpeeds(0f, 0f);
        crashRumbleRoutine = null;
    }

    // 궁극기 지속 중: 작게
    private void UpdateUltRumble()
    {
        // 일시정지(timeScale 0) 중이거나 충돌 진동 재생 중이면 방해하지 않음
        if (Time.timeScale == 0f)
        {
            StopUltRumble();
            return;
        }
        if (Time.unscaledTime < crashRumbleUntil) return;

        if (isUlting)
        {
            Gamepad pad = GetGamepad();
            if (pad == null) return;

            pad.SetMotorSpeeds(ultRumbleLow, ultRumbleHigh);
            ultRumbling = true;
        }
        else if (ultRumbling)
        {
            StopUltRumble();
        }
    }

    private void StopUltRumble()
    {
        if (!ultRumbling) return;
        ultRumbling = false;

        // 충돌 진동 재생 중이면 그대로 둠
        if (Time.unscaledTime < crashRumbleUntil) return;

        Gamepad pad = GetGamepad();
        if (pad != null) pad.SetMotorSpeeds(0f, 0f);
    }

    // 씬 이동 / 비활성화 시 진동이 남지 않게 정리
    void OnDisable()
    {
        Gamepad pad = GetGamepad();
        if (pad != null) pad.ResetHaptics();
        ultRumbling = false;
    }
    #endregion

    #region 궁극기
    void Ult()
    {
        float autoChargeCauge = 0f;

        if (this.transform.position.z > enemyPlayer.transform.position.z)
        {
            autoChargeCauge = 0.5f;
        }
        else
        {
            autoChargeCauge = 1f;
        }

        currentGauge += autoChargeCauge * Time.deltaTime;

        // -------
        // Max 게이지 달성 
        // -------
        if (!isUlting && currentGauge >= maxGauge)
        {
            currentGauge = initialGauge;
            isUlting = true;

            StartCoroutine(UltRoutine());
        }
    }

    IEnumerator UltRoutine()
    {
        Debug.Log("3초간 속도 80");

        // 궁극기 발동 효과

        // -----------
        // UI
        // -----------
        if (snowEscape_PlayerUI != null)
        {
            StartCoroutine(snowEscape_PlayerUI.UltEffectRoutine(snowEscape_PlayerUI.ultEffectPanel));
        }

        // -----------
        // 사운드
        // -----------
        if (snowEscape_PlayerSoundManager != null)
        {
            snowEscape_PlayerSoundManager.PlayUltClip();
        }

        yield return new WaitForSeconds(ultTime);

        isUlting = false;
    }
    #endregion

    #region 장애물 충돌 처리 
    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("tree"))
        {
            if (!isUlting)
            {
                // 스턴 중복 실행 방지 
                if (!isStun)
                {
                    Debug.Log("장애물에 부딫힘");

                    // 깜빡임
                    StartCoroutine(BlinkRoutine());

                    // 사운드 
                    snowEscape_PlayerSoundManager.PlayStunClip();

                    // 컨트롤러 진동 (크게)
                    RumbleCrash();
                }
            }

            // 충돌 장애물 삭제 
            Destroy(other.gameObject);
        }
        else if (other.CompareTag("GoalLine"))
        {
            if (currentTeamSide == TeamSide.Red)
            {
                SnowEscape_GameManager.Instance.isRedWin = true;
            }
            else
            {
                SnowEscape_GameManager.Instance.isBlueWin = true;
            }

            SnowEscape_GameManager.Instance.gameDirection = SnowEscape_GameManager.GameDirection.End;
        }
    }

    IEnumerator BlinkRoutine()
    {
        Debug.Log("스턴 시작");

        isStun = true;

        // ---------
        // 게이지 추가 
        // ---------
        if (enemyPlayer != null)
        {
            float objGauge = 0f;

            // Z축 기준 
            if (this.transform.position.z > enemyPlayer.transform.position.z)
            {
                objGauge = 1.5f;
            }
            else
            {
                objGauge = 3f;
            }

            // 게이지 증가 
            currentGauge += objGauge;

            if (currentGauge > maxGauge) currentGauge = maxGauge;
        }

        // ---------
        // 파티클 재생
        // ---------
        if (stunStar != null)
        {
            stunStar.gameObject.SetActive(true);
            stunStar.Play();
        }

        // 깜빡임 횟수와 간격 
        int blinkCount = 4;
        float blinkInterval = 0.25f;

        for (int i = 0; i < blinkCount; i++)
        {
            // 투명
            characterRenderer.enabled = false;
            yield return new WaitForSeconds(blinkInterval);

            // 불투명
            characterRenderer.enabled = true;
            yield return new WaitForSeconds(blinkInterval);
        }

        Debug.Log("스턴 종료");

        isStun = false;

        // ---------
        // 파티클 멈추기
        // ---------
        if (stunStar != null)
        {
            stunStar.Stop();
            stunStar.gameObject.SetActive(false);
        }
    }
    #endregion
}