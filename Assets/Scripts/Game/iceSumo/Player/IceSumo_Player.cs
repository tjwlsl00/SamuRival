using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class IceSumo_Player : MonoBehaviour
{
    public enum TeamSide { Red, Blue };
    public TeamSide currentTeamSide = TeamSide.Red;

    private Rigidbody rigidbody;
    private Vector3 moveInput;
    private Vector3 moveVelocity;

    [Header("입력 관련")]
    private string horizontalAxisName;
    private string verticalAxisName;
    private KeyCode chargeKey;

    [Header("컨트롤러 설정")]
    // 스틱 데드존 (이 값 미만은 무시, 이후 구간은 0~1로 부드럽게 보정)
    [SerializeField, Range(0f, 0.5f)] float stickDeadZone = 0.2f;
    // RT 누름/뗌 기준 (뗌 기준을 낮게 둬서 경계 떨림 방지)
    [SerializeField, Range(0.2f, 0.9f)] float triggerPressThreshold = 0.5f;
    [SerializeField, Range(0.05f, 0.8f)] float triggerReleaseThreshold = 0.3f;
    // RT를 눌렀을 때 값이 +면 1, -면 -1, 모르면 0(양방향 반응)
    [SerializeField] int triggerSign = 0;

    [Header("컨트롤러 진동")]
    // -1이면 자동: Red = Gamepad.all[1], Blue = Gamepad.all[0] (Joystick 번호 - 1)
    [SerializeField] int gamepadIndex = -1;
    // 게이지 모을 때: 작게 (차징 비율에 따라 min -> max로 서서히 강해짐)
    [SerializeField, Range(0f, 1f)] float chargeRumbleMin = 0.04f;
    [SerializeField, Range(0f, 1f)] float chargeRumbleMax = 0.2f;
    // 충돌 시: 크게 (차징 비율이 낮으면 최대값의 절반까지 약해짐)
    [SerializeField, Range(0f, 1f)] float crashRumbleLow = 0.9f;
    [SerializeField, Range(0f, 1f)] float crashRumbleHigh = 0.7f;
    [SerializeField] float crashRumbleDuration = 0.35f;
    [SerializeField, Range(0f, 1f)] float attackerRumbleScale = 0.8f; // 때린 쪽은 맞은 쪽보다 살짝 약하게
    private bool chargeRumbling = false;
    private float crashRumbleUntil = 0f;
    private Coroutine crashRumbleRoutine;

    // 컨트롤러 축 이름 (Input Manager 등록 이름)
    private string padHorizontalAxis;
    private string padVerticalAxis;
    private string padTriggerAxis;
    private float triggerRest;
    private bool rtHeld = false;
    private bool rtDown = false;
    private bool rtUp = false;

    [Header("움직임 관련")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float acceleration = 10f;
    [SerializeField] private float turnSpeed = 720f;

    [Header("돌진 관련")]
    public float maxChargeTime = 1.2f;
    public float currentChargeTime = 0f;
    [SerializeField] private float dashSpeed = 25f;
    [SerializeField] private float dashDuration = 0.3f;

    [Header("추락 관련")]
    [SerializeField] float fallThreshold = -8f;

    [Header("상태 관련")]
    private bool wasMoving = false;
    public bool isCharging = false;
    private bool wasCharging = false;
    public bool isDashing = false;
    public bool isFalling = false;
    private float finalChargeRatio = 0f;

    // 혼자 하기(AI 대전)
    [HideInInspector] public bool isAI = false;
    [HideInInspector] public Vector3 aiMoveInput = Vector3.zero; // AI가 넣는 이동 입력

    [Header("넉백 관련")]
    [SerializeField] private AnimationCurve knockBackCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    // 스크립트 참조
    private IceSumo_PenguinAnimation iceSumo_PenguinAnimation;
    private IceSumo_PlayerSoundManager iceSumo_PlayerSoundManager;

    void Awake()
    {
        rigidbody = GetComponent<Rigidbody>();
        rigidbody.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

        // 팀에 따른 입력 키 매핑
        MappingInputKey();

        iceSumo_PenguinAnimation = GetComponent<IceSumo_PenguinAnimation>();
        iceSumo_PlayerSoundManager = GetComponent<IceSumo_PlayerSoundManager>();
    }

    #region 플레이어 키 매핑
    void MappingInputKey()
    {
        horizontalAxisName = (currentTeamSide == TeamSide.Red) ? "Horizontal_Red" : "Horizontal_Blue";
        verticalAxisName = (currentTeamSide == TeamSide.Red) ? "Vertical_Red" : "Vertical_Blue";
        chargeKey = (currentTeamSide == TeamSide.Red) ? KeyCode.RightControl : KeyCode.LeftControl;

        // 혼자 하기에서는 사람이 항상 1번 패드(Blue 축)를 사용
        bool redPad = UsesRedPad();
        padHorizontalAxis = redPad ? "Horizontal_Red_Pad" : "Horizontal_Blue_Pad";
        padVerticalAxis = redPad ? "Vertical_Red_Pad" : "Vertical_Blue_Pad";
        padTriggerAxis = redPad ? "RT_Red_Pad" : "RT_Blue_Pad";
    }

    // 이 진영이 Red 패드(2번)를 쓰는지 (혼자 하기에서는 false -> 1번 패드)
    private bool UsesRedPad()
    {
        if (currentTeamSide != TeamSide.Red) return false;
        Global_DirectionManager dm = Global_DirectionManager.Instance;
        return dm == null || dm.UsesRedPad(MenuSide.Red);
    }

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
                gameObject.AddComponent<IceSumo_AI>().Init(this);
            }
        }
    }

    // RT 눌림/뗌 상태 갱신 (대쉬 중, 일시정지 중에도 계속 갱신해서 상태가 어긋나지 않게 함)
    private void PollTrigger()
    {
        float delta = Input.GetAxisRaw(padTriggerAxis) - triggerRest;
        float value = triggerSign == 0 ? Mathf.Abs(delta) : delta * triggerSign;

        rtDown = false;
        rtUp = false;

        if (!rtHeld && value >= triggerPressThreshold)
        {
            rtHeld = true;
            rtDown = true;
        }
        else if (rtHeld && value <= triggerReleaseThreshold)
        {
            rtHeld = false;
            rtUp = true;
        }
    }
    #endregion

    void Update()
    {
        // RT 상태는 항상 갱신
        PollTrigger();

        // 일시정지 / 종료 / 추락 / 대쉬 중에는 차징 진동이 남지 않게 정리
        if (chargeRumbling && (IceSumo_GameManager.Instance.isPaused
            || IceSumo_GameManager.Instance.gameDirection == IceSumo_GameManager.GameDirection.End
            || isFalling || isDashing))
        {
            StopChargeRumble();
        }

        // 게임 일시정지
        if (IceSumo_GameManager.Instance.isPaused) return;

        // 게임 종료 시 키 입력 무시 
        if (IceSumo_GameManager.Instance.gameDirection == IceSumo_GameManager.GameDirection.Ready || IceSumo_GameManager.Instance.gameDirection == IceSumo_GameManager.GameDirection.End)
        {
            return;
        }
        else
        {
            // 대쉬 중 입력 무시 
            if (isFalling || isDashing) return;

            // 키 입력
            InputMove();
            InputDashKey();

            // 체크 플레이어 상태 
            CheckPlayerMove();
            CheckPlayerCharging();
            UpdateChargeRumble();
            CheckPlayerFalling();
        }
    }

    // 물리 업데이트 
    void FixedUpdate()
    {
        if (IceSumo_GameManager.Instance.gameDirection == IceSumo_GameManager.GameDirection.End)
        {
            // 제자리 멈추기
            rigidbody.linearVelocity = Vector3.zero;
            rigidbody.angularVelocity = Vector3.zero;

            // 걷는 상태면 멈추기 
            iceSumo_PenguinAnimation.PlayWalkAnim(0);
        }
        else
        {
            // 대쉬 중 조작불가
            if (isDashing) return;

            // 차징 속도: 기본 속도/2, 기본 속도: 5f
            float currentMaxSpeed = isCharging ? moveSpeed / 2 : moveSpeed;

            Vector3 targetVelocity = moveInput * currentMaxSpeed;
            moveVelocity = Vector3.Lerp(moveVelocity, targetVelocity, acceleration * Time.fixedDeltaTime);

            rigidbody.linearVelocity = new Vector3(moveVelocity.x, rigidbody.linearVelocity.y, moveVelocity.z);

            // 회전 처리 
            if (moveInput != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(moveInput);
                rigidbody.rotation = Quaternion.RotateTowards(rigidbody.rotation, targetRotation, turnSpeed * Time.fixedDeltaTime);
            }
        }
    }

    #region 상태 체크 (떨어짐 / 움직임 / 차징)
    private void CheckPlayerMove()
    {
        float speed = moveInput.magnitude;
        bool isMoving = moveInput.magnitude > 0;

        // -----------
        // 애니메이션
        // -----------
        if (wasMoving && !isMoving)
        {
            // 걷다가 멈추면 Idle 애니메이션 처음부터 
            iceSumo_PenguinAnimation.animator.Play("Move", 0, 0f);
        }

        wasMoving = isMoving;
        iceSumo_PenguinAnimation.PlayWalkAnim(speed);

        // -----------
        // 사운드
        // -----------
        if (isMoving && !isDashing)
        {
            iceSumo_PlayerSoundManager.PlayWalkClip(true);
        }
        else
        {
            iceSumo_PlayerSoundManager.PlayWalkClip(false);
        }
    }

    private void CheckPlayerCharging()
    {
        if (isCharging)
        {
            currentChargeTime += Time.deltaTime;
            currentChargeTime = Mathf.Min(currentChargeTime, maxChargeTime);
        }

        int targetIndex = (currentTeamSide == TeamSide.Red) ? 0 : 1;

        // -----------
        // UI
        // -----------
        // 차징을 시작한 최초의 순간
        if (isCharging && !wasCharging)
        {
            IceSumo_UIManager.Instance.ShackChargePanel(targetIndex);
        }
        // 차징을 멈춘(손을 뗀) 최초의 순간
        else if (!isCharging && wasCharging)
        {
            IceSumo_UIManager.Instance.StopShackChargePanel(targetIndex);
        }

        // 현재 상태를 기록하여 다음 프레임 비교용으로 저장
        wasCharging = isCharging;
    }

    private void CheckPlayerFalling()
    {
        // ----------
        // 사운드 
        // ----------
        if (this.transform.position.y < fallThreshold)
        {
            isFalling = true;
            iceSumo_PlayerSoundManager.PlayFallingClip();
        }
        else
        {
            isFalling = false;
        }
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

    // 게이지 모으는 동안: 작은 진동, 오래 모을수록 조금씩 강해짐
    private void UpdateChargeRumble()
    {
        // 충돌 진동이 재생 중이면 방해하지 않음
        if (Time.unscaledTime < crashRumbleUntil) return;

        if (isCharging)
        {
            Gamepad pad = GetGamepad();
            if (pad == null) return;

            float ratio = maxChargeTime > 0f ? currentChargeTime / maxChargeTime : 0f;
            float strength = Mathf.Lerp(chargeRumbleMin, chargeRumbleMax, ratio);

            pad.SetMotorSpeeds(strength, 0f);
            chargeRumbling = true;
        }
        else if (chargeRumbling)
        {
            StopChargeRumble();
        }
    }

    private void StopChargeRumble()
    {
        chargeRumbling = false;

        // 충돌 진동 재생 중이면 그대로 둠
        if (Time.unscaledTime < crashRumbleUntil) return;

        Gamepad pad = GetGamepad();
        if (pad != null) pad.SetMotorSpeeds(0f, 0f);
    }

    // 충돌했을 때: 크게 (scale: 차징 비율 반영 + 때린/맞은 쪽 보정)
    public void RumbleCrash(float chargeRatio, float scale)
    {
        Gamepad pad = GetGamepad();
        if (pad == null) return;

        float strength = Mathf.Lerp(0.5f, 1f, chargeRatio) * scale;

        if (crashRumbleRoutine != null) StopCoroutine(crashRumbleRoutine);
        crashRumbleRoutine = StartCoroutine(CrashRumbleRoutine(pad, crashRumbleLow * strength, crashRumbleHigh * strength));
    }

    IEnumerator CrashRumbleRoutine(Gamepad pad, float low, float high)
    {
        crashRumbleUntil = Time.unscaledTime + crashRumbleDuration;
        pad.SetMotorSpeeds(low, high);

        yield return new WaitForSecondsRealtime(crashRumbleDuration);

        pad.SetMotorSpeeds(0f, 0f);
        crashRumbleRoutine = null;
    }

    // 씬 이동 / 비활성화 시 진동이 남지 않게 정리
    void OnDisable()
    {
        Gamepad pad = GetGamepad();
        if (pad != null) pad.ResetHaptics();
        chargeRumbling = false;
    }
    #endregion

    #region 이동
    private void InputMove()
    {
        if (isAI)
        {
            moveInput = aiMoveInput;
            return;
        }

        // 움직임
        float h = Input.GetAxisRaw(horizontalAxisName);
        float v = Input.GetAxisRaw(verticalAxisName);
        Vector3 keyInput = new Vector3(h, 0f, v).normalized;

        // 스틱이 움직이면 스틱 우선, 아니면 키보드
        Vector3 padInput = ReadPadStick();
        moveInput = padInput.sqrMagnitude > 0f ? padInput : keyInput;
    }

    // 아날로그 스틱 -> 전방향 이동 (8방향 고정이 아니라 기울인 방향 그대로, 기울기만큼 속도)
    private Vector3 ReadPadStick()
    {
        Vector2 stick = new Vector2(Input.GetAxisRaw(padHorizontalAxis), Input.GetAxisRaw(padVerticalAxis));
        float magnitude = stick.magnitude;

        // 원형 데드존
        if (magnitude < stickDeadZone) return Vector3.zero;

        // 데드존 이후 구간을 0~1로 펴서 부드럽게 가속, 최대 1로 제한
        float scaled = Mathf.Clamp01((magnitude - stickDeadZone) / (1f - stickDeadZone));
        Vector2 dir = stick / magnitude;

        return new Vector3(dir.x * scaled, 0f, dir.y * scaled);
    }
    #endregion

    #region 대쉬 
    // 키 입력 
    private void InputDashKey()
    {
        if (isAI) return; // AI는 아래 AI 전용 함수로 조작

        if (Input.GetKeyDown(chargeKey) || rtDown)
        {
            isCharging = true;
            currentChargeTime = 0f;
        }

        if ((Input.GetKeyUp(chargeKey) || rtUp) && isCharging)
        {
            ReleaseCharge();
        }
    }

    // 차징을 놓고 돌진 시작 (사람/AI 공용)
    private void ReleaseCharge()
    {
        // 최종 차지 비율 계산
        finalChargeRatio = Mathf.Max(currentChargeTime / maxChargeTime, 0.1f);

        isCharging = false;
        currentChargeTime = 0f;

        StartCoroutine(DashRoutine());

        // 사운드 효과
        iceSumo_PlayerSoundManager.PlayDashClip();
    }

    IEnumerator DashRoutine()
    {
        isDashing = true;

        // 속도 초기화
        rigidbody.linearVelocity = Vector3.zero;

        // 물리(방향 / 대쉬 힘) 
        Vector3 dashDirection = transform.forward;
        rigidbody.AddForce(dashDirection * dashSpeed * finalChargeRatio, ForceMode.Impulse);

        // 대쉬 유지 시간
        yield return new WaitForSeconds(dashDuration);

        Vector3 startDecelVelocity = rigidbody.linearVelocity;
        float elapsed = 0f;
        float decelTime = 0.2f;

        // 관성
        while (elapsed < decelTime)
        {
            elapsed += Time.fixedDeltaTime;
            rigidbody.linearVelocity = Vector3.Lerp(startDecelVelocity, startDecelVelocity * 0.1f, elapsed / decelTime);
            yield return new WaitForFixedUpdate(); // 물리 프레임 대기
        }

        isDashing = false;
    }
    #endregion

    #region 혼자 하기(AI)용
    public void AIStartCharge()
    {
        if (!isAI || isCharging || isDashing || isFalling) return;
        isCharging = true;
        currentChargeTime = 0f;
    }

    public void AIReleaseCharge()
    {
        if (!isAI || !isCharging) return;
        ReleaseCharge();
    }

    public void AICancelCharge()
    {
        if (!isAI) return;
        isCharging = false;
        currentChargeTime = 0f;
    }
    #endregion

    #region 충돌 처리 지면 / 플레이어 밀기
    private void OnCollisionEnter(Collision collision)
    {
        // 플레이어
        if (isDashing)
        {
            string targetTag = (currentTeamSide == TeamSide.Red) ? "Blue" : "Red";

            // 타겟 태그 오브젝트가 아니면 return
            if (!collision.gameObject.CompareTag(targetTag)) return;

            // 물리
            Rigidbody enemyRigidbody = collision.gameObject.GetComponent<Rigidbody>();

            if (enemyRigidbody != null)
            {
                // 밀어낼 방향 계산
                Vector3 pushDirection = (collision.transform.position - transform.position);
                pushDirection.y = 0f;

                if (pushDirection == Vector3.zero)
                {
                    // 플레이어가 바라보는 방향
                    pushDirection = transform.forward;
                }
                else
                {
                    pushDirection.Normalize();
                }

                // 밀려나갈 총 거리 
                float knockBackDistance = dashSpeed / 2 * finalChargeRatio * 1.5f * 0.5f;

                StartCoroutine(KnockBackRoutine(enemyRigidbody, pushDirection, knockBackDistance, 0.25f));

                // 컨트롤러 진동 (맞은 쪽은 크게, 때린 쪽은 살짝 약하게)
                RumbleCrash(finalChargeRatio, attackerRumbleScale);
                IceSumo_Player enemyPlayer = collision.gameObject.GetComponent<IceSumo_Player>();
                if (enemyPlayer != null) enemyPlayer.RumbleCrash(finalChargeRatio, 1f);

                // 사운드
                iceSumo_PlayerSoundManager.PlayCrashClip();
            }
        }
    }

    IEnumerator KnockBackRoutine(Rigidbody targetRb, Vector3 direction, float distance, float duration)
    {
        if (targetRb != null)
        {
            targetRb.linearVelocity = Vector3.zero;
            targetRb.angularVelocity = Vector3.zero;

            targetRb.isKinematic = true;

            Vector3 startPosition = targetRb.position;
            Vector3 endPosition = startPosition + (direction * distance);

            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (targetRb == null) yield break;

                elapsed += Time.deltaTime;
                float t = elapsed / duration;

                // 애니메이션 커브
                float curveT = knockBackCurve.Evaluate(t);

                // 부드럽게 위치 이동 
                targetRb.MovePosition(Vector3.Lerp(startPosition, endPosition, curveT));

                yield return null;
            }

            if (targetRb != null)
            {
                targetRb.isKinematic = false;
            }
        }
    }

    // 데드존
    private void OnTriggerEnter(Collider collider)
    {
        if (collider.CompareTag("DeadZone"))
        {
            DeadZone deadZone = collider.GetComponent<DeadZone>();

            // 태그 값 전달
            deadZone.PlayerFallen(gameObject.tag);
        }
    }
    #endregion
}