using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;

public class Stone : MonoBehaviour
{
    [Header("스톤 종류")]
    public Category category;
    public enum Category { DecideStone, Stone, LastSpurtStone }

    [Header("팀 설정")]
    public Team myTeam;
    private KeyCode keyCode;
    private KeyCode padKeyCode; // 컨트롤러 X 버튼
    public enum Team { RedStone, BlueStone };

    [Header("컨트롤러 설정")]
    // 선택(결정) 버튼 번호: Xbox 계열 Windows 기준 X = 2 (기종/OS가 다르면 프리팹에서 변경)
    [SerializeField] int padSelectButton = 2;

    [Header("조작 상태")]
    [SerializeField] private StoneState currentState = StoneState.Ready;
    enum StoneState { Ready, Charging, Launched }

    [Header("UI 연결")]
    [SerializeField] RectTransform arrowTransform;
    [SerializeField] Slider forceSlider;

    [Header("방향 설정")]
    [SerializeField] float maxAngle = 45f;
    [SerializeField] float aimRotateSpeed = 35f; // 누르고 있을 때 초당 회전 각도 (세밀한 조절용)
    [SerializeField] float currentAngle = 0f;

    [Header("조준선 (흰색 선) 설정")]
    [SerializeField] float aimLineWidth = 0.08f; // 선 두께
    [SerializeField, Range(0.1f, 1f)] float aimLineAlpha = 0.7f; // 흰색 선 투명도
    private LineRenderer aimLineRenderer;
    private readonly List<Vector3> linePoints = new List<Vector3>(8); // 매 프레임 new List 방지

    [Header("게이지 설정")]
    [SerializeField] float maxForce = 20f;
    [SerializeField] float gaugeSpeed = 1.5f;
    [SerializeField] float currentForceRatio;
    private bool gaugeUp = false;

    [Header("스톤 발사")]
    private Rigidbody stoneRigidbody;
    private float stopTimer = 0f;
    private const float stopDuration = 0.5f;

    // 현재 턴에서 충돌 효과음이 재생된 횟수 (모든 스톤 공유)
    private static int turnCrashSoundCount = 0;
    private static float lastCrashSoundTime = -1f; // 마지막 충돌음 재생 시각
    private const int maxCrashSoundsPerTurn = 2;   // 턴당 최대 2번 허용
    private const float crashSoundCooldown = 0.06f; // 동시 충돌 겹침 방지 간격

    [Header("고스트 스톤 (충돌 위치 미리보기) 설정")]
    [SerializeField] float aimCastRadius = 0.45f;       // 스톤 반지름 크기에 맞춰 조절
    [SerializeField] float maxAimDistance = 30f;        // 레이캐스트 최대 거리
    [SerializeField] int maxWallBounces = 2;            // 벽 반사 최대 계산 횟수
    [SerializeField, Range(0.1f, 0.9f)] float ghostAlpha = 0.4f; // 고스트 스톤 투명도
    private GameObject ghostStoneObj;
    [SerializeField, Range(0.1f, 1f)] float wallBounciness = 0.5f; // 벽 Physics Material의 Bounciness와 동일하게 맞춤


    [Header("컨트롤러 진동 설정")] // 추가
    [SerializeField, Range(0f, 1f)] float impactRumbleLow = 0.9f;
    [SerializeField, Range(0f, 1f)] float impactRumbleHigh = 0.75f;
    [SerializeField] float impactRumbleDuration = 0.25f;

    private bool isImpactRumbling = false; // 추가


    // bool 
    private bool isFired = false;

    // 혼자 하기(AI 대전)
    [HideInInspector] public bool isAI = false;
    [HideInInspector] public float aiAimInput = 0f;       // AI가 넣는 조준 입력 (-1 ~ 1)
    [HideInInspector] public bool aiPressRequest = false; // AI의 확정/발사 키 입력

    // 던진 거리 학습 (모든 스톤 공유): 힘 100%일 때 이동 거리 추정값
    public static readonly List<Vector2> throwSamples = new List<Vector2>();
    private const int maxThrowSamples = 8;
    private Vector3 fireStartPos;
    private float firedRatio;
    private bool hitOtherStone;

    void Awake()
    {
        stoneRigidbody = GetComponent<Rigidbody>();
    }

    void Start()
    {
        SetUpKey();

        // 혼자 하기: 내 진영이 AI인지 확인
        Global_DirectionManager dm = Global_DirectionManager.Instance;
        if (dm != null && dm.isSinglePlay)
        {
            MenuSide side = (myTeam == Team.RedStone) ? MenuSide.Red : MenuSide.Blue;
            if (dm.IsAI(side))
            {
                isAI = true;
                gameObject.AddComponent<Archering_AI>().Init(this);
            }
        }
    }

    void Update()
    {
        // 게임 일시정지
        if (Archering_GameManager.Instance.isPaused)
        {
            StopMyPadRumble(); // 추가
            return;
        }

        if (currentState == StoneState.Launched && isFired)
        {
            CheckStoneStop();
            return;
        }

        // 조작 중 
        bool isMyTurn = (myTeam == Team.RedStone && Archering_TurnManager.Instance.gameTurn == Archering_TurnManager.GameTurn.RedTurn ||
                        myTeam == Team.BlueStone && Archering_TurnManager.Instance.gameTurn == Archering_TurnManager.GameTurn.BlueTurn);

        if (isMyTurn)
        {
            if (!Archering_CameraManager.Instance.isUpCam)
            {
                SwitchStoneState();
            }
        }
        else
        {
            return;
        }
    }

    public void InitUI(RectTransform arrow, Slider slider)
    {
        arrowTransform = arrow;
        forceSlider = slider;

        if (arrowTransform != null)
        {
            currentAngle = 0f;
            arrowTransform.gameObject.SetActive(true);
            arrowTransform.localRotation = Quaternion.Euler(90f, 0f, currentAngle);
        }

        if (forceSlider != null)
        {
            forceSlider.value = 0f;
            forceSlider.gameObject.SetActive(false);
        }

        // 상태 초기화
        currentState = StoneState.Ready;
        isFired = false;
    }

    // 이 돌이 Red 패드(2번)를 쓰는지 (혼자 하기에서는 사람이 항상 1번 패드)
    private bool UsesRedPad
    {
        get
        {
            if (myTeam != Team.RedStone) return false;
            Global_DirectionManager dm = Global_DirectionManager.Instance;
            return dm == null || dm.UsesRedPad(MenuSide.Red);
        }
    }

    private int PadIndex { get { return UsesRedPad ? 1 : 0; } }

    #region 입력 키 세팅 
    private void SetUpKey()
    {
        int playerIndex = PadIndex;
        int joyNum = playerIndex + 1;

        if (Global_Master.Instance != null)
        {
            int realJoy = Global_Master.Instance.GetRealJoystickNumber(playerIndex);
            if (realJoy != -1) joyNum = realJoy;
        }

        keyCode = (myTeam == Team.RedStone) ? KeyCode.UpArrow : KeyCode.W;
        padKeyCode = PadKey(joyNum, padSelectButton);
    }
    #endregion

    // JoystickNButton0 ~ 19가 N번 조이스틱마다 연속
    private KeyCode PadKey(int joyNum, int button)
    {
        return (KeyCode)((int)KeyCode.Joystick1Button0 + 20 * (joyNum - 1) + button);
    }

    #region 화살표 / 게이지 / 발사
    private void UpdateDirection()
    {
        if (arrowTransform == null) return;

        float inputDir = 0f;

        if (isAI)
        {
            inputDir = aiAimInput;
        }
        else if (myTeam == Team.BlueStone)
        {
            // 1P (Blue): 키보드 A / D 또는 블루 패드 좌우 스틱
            float keyDir = (Input.GetKey(KeyCode.A) ? -1f : 0f) + (Input.GetKey(KeyCode.D) ? 1f : 0f);
            float padDir = Input.GetAxisRaw("Horizontal_Blue_Pad");
            if (Mathf.Abs(padDir) < 0.15f) padDir = 0f; // 스틱 미세 떨림(데드존) 무시

            inputDir = (keyDir != 0f) ? keyDir : padDir;
        }
        else
        {
            // 2P (Red): 키보드 좌 / 우 방향키 또는 레드 패드 좌우 스틱
            float keyDir = (Input.GetKey(KeyCode.LeftArrow) ? -1f : 0f) + (Input.GetKey(KeyCode.RightArrow) ? 1f : 0f);
            float padDir = Input.GetAxisRaw(UsesRedPad ? "Horizontal_Red_Pad" : "Horizontal_Blue_Pad");
            if (Mathf.Abs(padDir) < 0.15f) padDir = 0f;

            inputDir = (keyDir != 0f) ? keyDir : padDir;
        }

        // 누르고 있는 만큼 부드럽게 각도 조절 (아날로그 스틱은 살짝 기울이면 더 천천히 세밀 조절 가능)
        currentAngle -= inputDir * aimRotateSpeed * Time.deltaTime;
        currentAngle = Mathf.Clamp(currentAngle, -maxAngle, maxAngle);

        arrowTransform.localRotation = Quaternion.Euler(90f, 0f, currentAngle);

        // 캐릭터도 스톤 조준 방향을 따라 함께 회전/이동
        int teamIndex = (myTeam == Team.RedStone) ? 0 : 1;
        if (Archering_TurnManager.Instance != null)
        {
            Archering_TurnManager.Instance.OnStoneAiming(teamIndex, this.transform, currentAngle);
        }

        // 조준 방향에 있는 스톤 반투명 처리
        UpdateGhostPreview();
    }

    private void UpdateForceGauge()
    {
        if (gaugeUp)
        {
            currentForceRatio += Time.deltaTime * gaugeSpeed;
            if (currentForceRatio >= 1f)
            {
                gaugeUp = false;
            }
        }
        else
        {
            currentForceRatio -= Time.deltaTime * gaugeSpeed;
            if (currentForceRatio <= 0.1f)
            {
                gaugeUp = true;
            }
        }
        forceSlider.value = currentForceRatio;
    }

    private void FireStone()
    {
        fireStartPos = transform.position;
        firedRatio = currentForceRatio;
        hitOtherStone = false;

        turnCrashSoundCount = 0;
        lastCrashSoundTime = -1f;
        HideGhostStone();
        if (aimLineRenderer != null) aimLineRenderer.enabled = false;
        if (forceSlider != null) forceSlider.gameObject.SetActive(false);
        if (arrowTransform != null) arrowTransform.gameObject.SetActive(false);

        Vector3 fireDirection = arrowTransform.TransformDirection(Vector3.up);
        fireDirection.y = 0f;
        fireDirection.Normalize();

        float finalForce = currentForceRatio * maxForce;

        if (stoneRigidbody != null)
        {
            stoneRigidbody.AddForce(fireDirection * finalForce, ForceMode.Impulse);
        }
    }
    #endregion

    #region 조작 상태 / 정지 체크
    private void SwitchStoneState()
    {
        bool isKeyPressed = isAI ? ConsumeAIPress() : (Input.GetKeyDown(keyCode) || Input.GetKeyDown(padKeyCode));
        int teamIndex = (myTeam == Team.RedStone) ? 0 : 1;

        switch (currentState)
        {
            case StoneState.Ready:
                UpdateDirection();
                if (isKeyPressed)
                {
                    // 각도 확정 후 힘 충전 시작 시 조준선과 고스트 스톤 숨김
                    HideGhostStone();

                    // 왼쪽, 오른쪽 키 안내 UI 숨김
                    if (Archering_UIManager.Instance != null)
                    {
                        Archering_UIManager.Instance.HideMoveKeyGuide(teamIndex);
                    }

                    if (forceSlider != null) forceSlider.gameObject.SetActive(true);
                    currentState = StoneState.Charging;

                    // 사운드 효과
                    Archering_SoundManager.Instance.PlayButtnClip();
                }
                break;

            case StoneState.Charging:
                UpdateForceGauge();
                if (isKeyPressed)
                {
                    FireStone();

                    // 발사 됨 
                    isFired = true;
                    currentState = StoneState.Launched;

                    // [수정] 발사 즉시 캐릭터 숨김 (스톤 따라가기 제거)
                    if (Archering_TurnManager.Instance != null)
                    {
                        Archering_TurnManager.Instance.HideAllCharacters();
                    }

                    // Select(0), Camera(1) 키 안내 및 RedCCTV, BlueCCTV 숨김
                    if (Archering_UIManager.Instance != null)
                    {
                        Archering_UIManager.Instance.HideAllOnLaunch(teamIndex);
                    }

                    // 카메라 세팅 
                    Archering_CameraManager.Instance.SetFollowTarget(this.transform);

                    // 사운드 효과
                    Archering_SoundManager.Instance.PlayFireStone();
                }
                break;
        }
    }

    // 스톤이 멈췄을때 턴 종료 함수 호출 
    private void CheckStoneStop()
    {
        if (!isFired) return;

        if (stoneRigidbody != null)
        {
            if (stoneRigidbody.linearVelocity.magnitude < 0.1f)
            {
                stopTimer += Time.deltaTime;

                if (stopTimer >= stopDuration)
                {
                    isFired = false;
                    LearnThrowDistance();
                    StopMyPadRumble();

                    // 물리 정지 
                    stoneRigidbody.linearVelocity = Vector3.zero;
                    stoneRigidbody.angularVelocity = Vector3.zero;

                    // 순서 결정전 
                    if (category == Category.DecideStone)
                    {
                        // 던진 상태 업데이트
                        if (myTeam == Team.RedStone)
                        {
                            // --------
                            // 거리 저장 
                            // --------
                            Vector2 center2D = new Vector2(Archering_GameManager.Instance.centerPoint.position.x, Archering_GameManager.Instance.centerPoint.position.z);

                            Vector2 stone2D = new Vector2(gameObject.transform.position.x, gameObject.transform.position.z);

                            float distance = Vector2.Distance(center2D, stone2D);

                            Archering_GameManager.Instance.redDecideDist = distance;

                            // 던짐 확인
                            Archering_GameManager.Instance.isD_RThrowed = true;

                            // 거리 기록
                            Archering_UIManager.Instance.UpdateDistUI(0, 0);

                            // 디사이드 블루 스톤 스폰 
                            SpawnManager.Instance.SetUpDecideStone(1);

                            // 턴 초기화 
                            Archering_TurnManager.Instance.OnTurnEnd();

                            // 오브젝트 삭제 
                            Destroy(gameObject);
                        }
                        else
                        {
                            // --------
                            // 거리 저장 
                            // --------
                            Vector2 center2D = new Vector2(Archering_GameManager.Instance.centerPoint.position.x, Archering_GameManager.Instance.centerPoint.position.z);

                            Vector2 stone2D = new Vector2(gameObject.transform.position.x, gameObject.transform.position.z);

                            float distance = Vector2.Distance(center2D, stone2D);

                            Archering_GameManager.Instance.blueDecideDist = distance;

                            // 던짐 확인 
                            Archering_GameManager.Instance.isD_BThrowed = true;

                            // 거리 기록
                            Archering_UIManager.Instance.UpdateDistUI(0, 1);

                            // 오브젝트 삭제 
                            Destroy(gameObject);
                        }
                    }
                    // 라스트 스퍼트
                    else if (category == Category.LastSpurtStone)
                    {
                        // 던진 상태 업데이트
                        if (myTeam == Team.RedStone)
                        {
                            // --------
                            // 거리 저장 
                            // --------
                            Vector2 center2D = new Vector2(Archering_GameManager.Instance.centerPoint.position.x, Archering_GameManager.Instance.centerPoint.position.z);

                            Vector2 stone2D = new Vector2(gameObject.transform.position.x, gameObject.transform.position.z);

                            float distance = Vector2.Distance(center2D, stone2D);

                            Archering_GameManager.Instance.redLastSpurtDist = distance;

                            // 던짐 확인
                            Archering_GameManager.Instance.isL_RThrowed = true;

                            // 거리 기록
                            Archering_UIManager.Instance.UpdateDistUI(1, 0);

                            // 디사이드 블루 스톤 스폰 
                            SpawnManager.Instance.SetUpLastSpurtStone(1);

                            // 턴 초기화 
                            Archering_TurnManager.Instance.OnTurnEnd();

                            // 오브젝트 삭제 
                            Destroy(gameObject);
                        }
                        else
                        {
                            // 거리 저장 
                            // --------
                            Vector2 center2D = new Vector2(Archering_GameManager.Instance.centerPoint.position.x, Archering_GameManager.Instance.centerPoint.position.z);

                            Vector2 stone2D = new Vector2(gameObject.transform.position.x, gameObject.transform.position.z);

                            float distance = Vector2.Distance(center2D, stone2D);

                            Archering_GameManager.Instance.blueLastSpurtDist = distance;

                            // 던짐 확인
                            Archering_GameManager.Instance.isL_BThrowed = true;

                            // 거리 기록
                            Archering_UIManager.Instance.UpdateDistUI(1, 1);

                            // 오브젝트 삭제 
                            Destroy(gameObject);
                        }
                    }
                    // 턴 종료 
                    else
                    {
                        if (Archering_TurnManager.Instance != null)
                        {
                            // 턴 전환, 카메라 초기화 
                            Archering_TurnManager.Instance.OnTurnEnd();
                        }
                    }
                }
            }
            else // 스톤 감속 구간 끊기 방지 
            {
                stopTimer = 0f;
            }

            arrowTransform = null;
            forceSlider = null;
        }
    }
    #endregion

    #region 충돌 이벤트(다른 말이랑 충돌시)
    private void OnCollisionEnter(Collision collision)
    {
        if (isFired) hitOtherStone = true;

        if (collision.gameObject.CompareTag("redStone") || collision.gameObject.CompareTag("blueStone") || collision.gameObject.CompareTag("decideStone"))
        {
            float impactSpeed = collision.relativeVelocity.magnitude;

            if (isFired)
            {
                // 풀게이지(1.0)면 무조건 100% 풀파워 진동 보장 (최소 0.35 ~ 최대 1.0)
                float speedRatio = Mathf.Clamp01(impactSpeed / (maxForce * 0.6f));
                float powerRatio = Mathf.Clamp(Mathf.Max(currentForceRatio, speedRatio), 0.35f, 1f);
                TriggerImpactRumble(powerRatio);
            }

            Rigidbody targetStone = collision.gameObject.GetComponent<Rigidbody>();

            // 밀어내기 
            if (targetStone != null)
            {
                Vector3 forceDirection = -collision.contacts[0].normal;

                float bonusForce = impactSpeed * 0.5f;

                targetStone.AddForce(forceDirection * bonusForce, ForceMode.Impulse);
            }

            // 충돌 효과음: 턴당 최대 2회 + 0.06초 이내 중복 재생 방지
            if (impactSpeed > 0.3f &&
                turnCrashSoundCount < maxCrashSoundsPerTurn &&
                Time.time - lastCrashSoundTime >= crashSoundCooldown)
            {
                turnCrashSoundCount++;
                lastCrashSoundTime = Time.time;
                Archering_SoundManager.Instance.PlayStoneCrash();
            }

        }
    }
    #endregion

    #region 컨트롤러 진동 제어
    private Gamepad GetMyGamepad()
    {
        if (isAI) return null;

        int playerIndex = PadIndex;
        PadHelper.UpdateActivePad(playerIndex);
        return PadHelper.GetGamepad(playerIndex);
    }

    private void TriggerImpactRumble(float powerRatio)
    {
        Gamepad pad = GetMyGamepad();
        if (pad == null) return;

        StopCoroutine(nameof(ImpactRumbleRoutine));
        StartCoroutine(ImpactRumbleRoutine(pad, powerRatio));
    }

    private IEnumerator ImpactRumbleRoutine(Gamepad pad, float powerRatio)
    {
        isImpactRumbling = true;

        float low = impactRumbleLow * powerRatio;
        float high = impactRumbleHigh * powerRatio;

        float totalDuration = impactRumbleDuration * Mathf.Lerp(0.65f, 1.15f, powerRatio);
        float peakDuration = 0.16f * Mathf.Lerp(0.7f, 1.1f, powerRatio);
        float fadeTime = Mathf.Max(0.06f, totalDuration - peakDuration);

        // 1단계: 충돌 순간 최대 출력으로 1회 호출 ("쾅!")
        pad.SetMotorSpeeds(low, high);
        yield return new WaitForSecondsRealtime(peakDuration);

        // 2단계: 여운 구간에서 절반 세기로 1회만 감쇠 호출 (매 프레임 호출 방지 -> 끊김 제거)
        pad.SetMotorSpeeds(low * 0.4f, high * 0.4f);
        yield return new WaitForSecondsRealtime(fadeTime);

        // 3단계: 진동 완전 정지 1회 호출
        pad.SetMotorSpeeds(0f, 0f);
        isImpactRumbling = false;
    }

    private void StopMyPadRumble()
    {
        GetMyGamepad()?.SetMotorSpeeds(0f, 0f);
        isImpactRumbling = false;
    }

    void OnDisable()
    {
        if (ghostStoneObj != null) Destroy(ghostStoneObj);
        GetMyGamepad()?.ResetHaptics();
        isImpactRumbling = false;
    }
    #endregion

    private void UpdateGhostPreview()
    {
        if (arrowTransform == null) return;

        if (aimLineRenderer == null)
        {
            CreateAimLine();
        }

        Vector3 dir = arrowTransform.TransformDirection(Vector3.up);
        dir.y = 0f;
        dir.Normalize();

        // 화살표와 겹치지 않도록 스톤 중심에서 1.2m 앞부터 조준선 시작
        float arrowOffset = 1.2f;
        Vector3 origin = transform.position + dir * arrowOffset;
        float remainingDist = Mathf.Max(0.1f, maxAimDistance - arrowOffset);

        linePoints.Clear();
        float lineY = transform.position.y + 0.03f;
        linePoints.Add(new Vector3(origin.x, lineY, origin.z));

        bool foundTargetStone = false;

        for (int bounce = 0; bounce <= maxWallBounces; bounce++)
        {
            RaycastHit[] hits = Physics.SphereCastAll(origin, aimCastRadius, dir, remainingDist);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            bool hitSomething = false;

            foreach (var hit in hits)
            {
                if (hit.collider.gameObject == gameObject || hit.collider.isTrigger)
                    continue;

                hitSomething = true;

                Vector3 sphereCenter = origin + dir * hit.distance;
                Vector3 hitCenter = new Vector3(sphereCenter.x, lineY, sphereCenter.z);
                linePoints.Add(hitCenter);

                // 1) 목표 스톤에 닿은 경우
                if (hit.collider.CompareTag("redStone") ||
                    hit.collider.CompareTag("blueStone") ||
                    hit.collider.CompareTag("decideStone"))
                {
                    Vector3 impactPos = new Vector3(sphereCenter.x, transform.position.y, sphereCenter.z);
                    ShowGhostStone(impactPos);
                    foundTargetStone = true;
                    break;
                }

                // 2) 벽에 닿은 경우
                Vector3 wallNormal = hit.normal;
                wallNormal.y = 0f;
                if (wallNormal.sqrMagnitude < 0.001f) break;
                wallNormal.Normalize();

                Vector3 normalPart = Vector3.Dot(dir, wallNormal) * wallNormal;
                Vector3 tangentPart = dir - normalPart;
                Vector3 bouncedVec = tangentPart - (normalPart * wallBounciness);

                remainingDist = (remainingDist - hit.distance) * bouncedVec.magnitude;
                dir = bouncedVec.normalized;
                origin = sphereCenter + dir * 0.05f;
                break;
            }

            if (foundTargetStone || !hitSomething || remainingDist <= 0.1f)
            {
                if (!hitSomething && remainingDist > 0.1f)
                {
                    Vector3 endPos = origin + dir * remainingDist;
                    linePoints.Add(new Vector3(endPos.x, lineY, endPos.z));
                }
                break;
            }
        }

        if (!foundTargetStone)
        {
            HideGhostStone();
        }

        aimLineRenderer.enabled = true;
        aimLineRenderer.positionCount = linePoints.Count;
        aimLineRenderer.SetPositions(linePoints.ToArray());
    }

    private void ShowGhostStone(Vector3 position)
    {
        if (ghostStoneObj == null)
        {
            CreateGhostStone();
        }

        ghostStoneObj.transform.position = position;
        ghostStoneObj.transform.rotation = transform.rotation;
        if (!ghostStoneObj.activeSelf)
        {
            ghostStoneObj.SetActive(true);
        }
    }

    private void CreateGhostStone()
    {
        ghostStoneObj = new GameObject($"{gameObject.name}_Ghost");
        ghostStoneObj.transform.localScale = transform.lossyScale;

        MeshFilter[] meshFilters = GetComponentsInChildren<MeshFilter>();
        foreach (var mf in meshFilters)
        {
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null) continue;

            GameObject part = new GameObject(mf.gameObject.name);
            part.transform.SetParent(ghostStoneObj.transform, false);
            part.transform.localPosition = transform.InverseTransformPoint(mf.transform.position);
            part.transform.localRotation = Quaternion.Inverse(transform.rotation) * mf.transform.rotation;
            part.transform.localScale = mf.transform.localScale;

            part.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            MeshRenderer ghostMr = part.AddComponent<MeshRenderer>();

            Material mat = new Material(mr.sharedMaterial);
            SetMaterialTransparent(mat, ghostAlpha);
            ghostMr.material = mat;
            ghostMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    private void SetMaterialTransparent(Material mat, float alpha)
    {
        if (mat.HasProperty("_BaseColor"))
        {
            Color c = mat.GetColor("_BaseColor");
            c.a = alpha;
            mat.SetColor("_BaseColor", c);
        }
        else if (mat.HasProperty("_Color"))
        {
            Color c = mat.color;
            c.a = alpha;
            mat.color = c;
        }

        if (mat.HasProperty("_Surface"))
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
        }
        else
        {
            mat.SetFloat("_Mode", 3f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;
        }
    }

    private void CreateAimLine()
    {
        GameObject lineObj = new GameObject($"{gameObject.name}_AimLine");

        aimLineRenderer = lineObj.AddComponent<LineRenderer>();
        aimLineRenderer.useWorldSpace = true;

        // 두께를 슬림하게 조정
        aimLineRenderer.startWidth = 0.045f;
        aimLineRenderer.endWidth = 0.045f;
        aimLineRenderer.numCornerVertices = 4;
        aimLineRenderer.numCapVertices = 4;
        aimLineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        aimLineRenderer.receiveShadows = false;

        // 점선 효과를 위한 1D 텍스처 생성
        Texture2D dashTex = new Texture2D(16, 1, TextureFormat.RGBA32, false);
        dashTex.wrapMode = TextureWrapMode.Repeat;
        for (int x = 0; x < 16; x++)
        {
            dashTex.SetPixel(x, 0, x < 10 ? Color.white : new Color(1f, 1f, 1f, 0f));
        }
        dashTex.Apply();

        Shader lineShader = Shader.Find("Sprites/Default");
        if (lineShader == null) lineShader = Shader.Find("Universal Render Pipeline/Unlit");

        Material lineMat = new Material(lineShader);
        lineMat.mainTexture = dashTex;
        aimLineRenderer.material = lineMat;
        aimLineRenderer.textureMode = LineTextureMode.Tile;
        aimLineRenderer.textureScale = new Vector2(2.5f, 1f); // 점선 간격

        // 흐려짐 없이 시작부터 끝까지 일정한 색상과 투명도 유지
        Color lineCol = (myTeam == Team.RedStone)
            ? new Color(1f, 0.25f, 0.25f, aimLineAlpha)
            : new Color(0.15f, 0.6f, 1f, aimLineAlpha);

        aimLineRenderer.startColor = lineCol;
        aimLineRenderer.endColor = lineCol;
    }

    private void HideGhostStone()
    {
        if (ghostStoneObj != null && ghostStoneObj.activeSelf)
        {
            ghostStoneObj.SetActive(false);
        }
        if (aimLineRenderer != null && aimLineRenderer.enabled)
        {
            aimLineRenderer.enabled = false;
        }
    }

    #region 혼자 하기(AI)용
    public bool IsReadyState => currentState == StoneState.Ready;
    public bool IsChargingState => currentState == StoneState.Charging;
    public bool HasArrow => arrowTransform != null;
    public float CurrentAngle => currentAngle;
    public float MaxAngle => maxAngle;
    public float CurrentForceRatio => currentForceRatio;

    public bool IsMyTurnNow()
    {
        if (Archering_TurnManager.Instance == null) return false;
        return myTeam == Team.RedStone
            ? Archering_TurnManager.Instance.gameTurn == Archering_TurnManager.GameTurn.RedTurn
            : Archering_TurnManager.Instance.gameTurn == Archering_TurnManager.GameTurn.BlueTurn;
    }

    // 화살표 각도 angle일 때 실제로 향하게 될 월드 방향 (좌우 부호를 몰라도 계산 가능)
    public Vector3 AngleToDirection(float angle)
    {
        Quaternion parentRot = (arrowTransform != null && arrowTransform.parent != null)
            ? arrowTransform.parent.rotation : Quaternion.identity;
        Vector3 d = parentRot * Quaternion.Euler(90f, 0f, angle) * Vector3.up;
        d.y = 0f;
        return d.normalized;
    }

    private bool ConsumeAIPress()
    {
        if (!aiPressRequest) return false;
        aiPressRequest = false;
        return true;
    }

    // 멈춘 거리를 기록 (최근 8개만 유지)
    private void LearnThrowDistance()
    {
        if (hitOtherStone || firedRatio < 0.15f) return;

        Vector3 d = transform.position - fireStartPos;
        d.y = 0f;
        float dist = d.magnitude;
        if (dist < 0.5f) return;

        throwSamples.Add(new Vector2(firedRatio, dist));
        if (throwSamples.Count > maxThrowSamples) throwSamples.RemoveAt(0);

        Debug.Log($"[Archering] 던진 기록: 힘 {firedRatio:F2} -> 거리 {dist:F1} (기록 {throwSamples.Count}개)");
    }
    #endregion
}