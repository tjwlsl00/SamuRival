using UnityEngine;
using Unity.Cinemachine;

public class Archering_CameraManager : MonoBehaviour
{
    // 싱글톤
    public static Archering_CameraManager Instance;

    [SerializeField] CinemachineCamera freeLockCam;
    [SerializeField] CinemachineCamera redFollowCam;
    [SerializeField] CinemachineCamera blueFollowCam;
    [SerializeField] CinemachineCamera upCam;
    [SerializeField] CinemachineCamera finalCam;

    // bool
    public bool isUpCam = false;

    [Header("컨트롤러 설정 (RT = 위 카메라 전환)")]
    [SerializeField, Range(0.2f, 0.9f)] float triggerPressThreshold = 0.5f;
    [SerializeField, Range(0.05f, 0.8f)] float triggerReleaseThreshold = 0.3f;
    // RT를 눌렀을 때 값이 +면 1, -면 -1, 모르면 0(양방향 반응)
    [SerializeField] int triggerSign = 0;

    // Input Manager 축 이름 (0 = Red, 1 = Blue)
    private readonly string[] rtAxis = { "RT_Red_Pad", "RT_Blue_Pad" };
    private readonly float[] triggerRest = new float[2];
    private readonly bool[] rtHeld = new bool[2];
    private readonly bool[] rtDown = new bool[2];
    private readonly bool[] rtUp = new bool[2];

    // 스크립트 참조
    private Archering_TurnManager archering_TurnManager;
    private Archering_GameManager archering_GameManager;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }

        // 스크립트 참조 
        archering_TurnManager = GetComponent<Archering_TurnManager>();
        archering_GameManager = GetComponent<Archering_GameManager>();
    }

    void Start()
    {
        ResetCam();

        // 혼자 하기: 사람이 Red이면 1번 패드(Blue 축)를 쓰고, AI(Blue)에는 Red 축을 줘서 겹치지 않게 함
        Global_DirectionManager padDm = Global_DirectionManager.Instance;
        if (padDm != null && padDm.isSinglePlay && padDm.humanSide == MenuSide.Red)
        {
            rtAxis[0] = "RT_Blue_Pad";
            rtAxis[1] = "RT_Red_Pad";
        }

        // RT 휴식 값 기록 (시작 시 트리거를 누르지 않은 상태 기준)
        triggerRest[0] = Input.GetAxisRaw(rtAxis[0]);
        triggerRest[1] = Input.GetAxisRaw(rtAxis[1]);
    }

    // 매 프레임 RT 눌림/뗌 상태 갱신 (Playing이 아닐 때도 갱신해서 오판 방지)
    private void PollTrigger()
    {
        for (int t = 0; t < 2; t++)
        {
            float delta = Input.GetAxisRaw(rtAxis[t]) - triggerRest[t];
            float value = triggerSign == 0 ? Mathf.Abs(delta) : delta * triggerSign;

            rtDown[t] = false;
            rtUp[t] = false;

            // 누름/뗌 기준을 다르게 둬서 경계에서 떨리는 것 방지
            if (!rtHeld[t] && value >= triggerPressThreshold)
            {
                rtHeld[t] = true;
                rtDown[t] = true;
            }
            else if (rtHeld[t] && value <= triggerReleaseThreshold)
            {
                rtHeld[t] = false;
                rtUp[t] = true;
            }
        }
    }

    void Update()
    {
        PollTrigger();

        if (archering_GameManager.gameDirection == Archering_GameManager.GameDirection.Playing)
        {
            bool isRedTurn = archering_TurnManager.gameTurn == Archering_TurnManager.GameTurn.RedTurn;
            KeyCode targetKey = isRedTurn ? KeyCode.RightControl : KeyCode.LeftControl;
            int team = isRedTurn ? 0 : 1;

            if (redFollowCam.Priority == 10 || blueFollowCam.Priority == 10)
            {
                return;
            }
            else
            {
                // 혼자 하기: AI 차례에는 사람이 위 카메라 키를 눌러도 반응하지 않음
                bool humanControl = true;
                Global_DirectionManager dm = Global_DirectionManager.Instance;
                if (dm != null && dm.isSinglePlay)
                    humanControl = !dm.IsAI(isRedTurn ? MenuSide.Red : MenuSide.Blue);

                // 키 누르는 동안 위 카메라 전환
                if (humanControl && (Input.GetKeyDown(targetKey) || rtDown[team]) && !isUpCam)
                {
                    isUpCam = true;
                    HoldUpCamere();
                }
                // 키를 떼는 순간 원래 카메라로 복귀 (기존 그대로)
                else if ((Input.GetKeyUp(targetKey) || rtUp[team]) && isUpCam)
                {
                    isUpCam = false;
                    ResetCam();
                }
            }
        }
    }

    #region 카메라 초기 세팅
    public void ResetCam()
    {
        freeLockCam.Priority = 1;
        redFollowCam.Priority = 0;
        blueFollowCam.Priority = 0;
        upCam.Priority = 0;
        finalCam.Priority = 0;
    }
    #endregion

    #region 위 카메라
    private void HoldUpCamere()
    {
        freeLockCam.Priority = 0;
        redFollowCam.Priority = 0;
        blueFollowCam.Priority = 0;
        upCam.Priority = 1;
        finalCam.Priority = 0;
    }
    #endregion

    #region 추적 카메라 / 점수 카메라
    public void SetFollowTarget(Transform targetObj)
    {
        Debug.Log("추적 카메라로 변경");

        isUpCam = false;

        if (archering_TurnManager.gameTurn == Archering_TurnManager.GameTurn.RedTurn)
        {
            // 우선 순위 변경
            redFollowCam.Priority = 10;
            blueFollowCam.Priority = 0;

            if (targetObj != null)
            {
                // 타겟 설정
                redFollowCam.Follow = targetObj;
                redFollowCam.LookAt = targetObj;
            }
        }
        else
        {
            redFollowCam.Priority = 0;
            blueFollowCam.Priority = 10;

            if (targetObj != null)
            {
                // 타겟 설정
                blueFollowCam.Follow = targetObj;
                blueFollowCam.LookAt = targetObj;
            }
        }
    }

    public void SwitchScoreCam()
    {
        Debug.Log("점수 카메라로 변경");

        if (finalCam != null)
        {
            freeLockCam.Priority = 0;
            redFollowCam.Priority = 0;
            blueFollowCam.Priority = 0;
            finalCam.Priority = 20;
        }
    }
    #endregion
}