using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class TonTon_CommandManager : MonoBehaviour
{
    // 커맨드 종류
    public enum CommandType { Up, Down, Left, Right }

    // 화면에 뜰 커맨드 
    public List<CommandType> redLine = new List<CommandType>();
    public List<CommandType> blueLine = new List<CommandType>();

    // UI
    [SerializeField] GameObject[] Red_commandVisuals;
    [SerializeField] GameObject[] Blue_commandVisuals;
    [SerializeField] Sprite[] Red_commandIcons;
    [SerializeField] Sprite[] Blue_commandIcons;

    // 한줄에 표시 될 개수
    private int commandsPerLine = 5;
    private int redIndex = 0;
    private int blueIndex = 0;

    // 콤보 수치
    public int BlueCurrentCombo = 0;
    public int RedCurrentCombo = 0;
    public int maxCombo = 5;

    // 혼자 하기(AI 대전): 해당 진영을 AI가 조작하는지
    private bool isRedAI = false;
    private bool isBlueAI = false;

    // AI가 얼음 아이템 보유 한도를 알 수 있게 공개
    public int MaxFreezeItems => maxFreezeItems;

    [Header("얼음 아이템 (5콤보마다 1개 획득, 원하는 때 사용)")]
    // 한 번에 가지고 있을 수 있는 최대 개수
    [SerializeField] int maxFreezeItems = 3;
    public int RedFreezeItems = 0;
    public int BlueFreezeItems = 0;

    [Header("얼음 아이템 사용 - 컨트롤러 RT 설정")]
    [SerializeField, Range(0.2f, 0.9f)] float triggerPressThreshold = 0.5f;
    [SerializeField, Range(0.05f, 0.8f)] float triggerReleaseThreshold = 0.3f;
    // RT를 눌렀을 때 값이 +면 1, -면 -1, 모르면 0(양방향 반응)
    [SerializeField] int triggerSign = 0;
    private readonly string[] padTriggerAxis = { "RT_Red_Pad", "RT_Blue_Pad" };   // 0 = Red, 1 = Blue
    private readonly float[] triggerRest = new float[2];
    private readonly bool[] rtHeld = new bool[2];
    private readonly bool[] rtDown = new bool[2];

    // 집 오브젝트 
    [SerializeField] GameObject[] playerBuilding;
    private BuildObj redBuildObj;
    private BuildObj blueBuildObj;

    // 플레이어 
    public GameObject[] TonTon_Players;
    private TonTon_Player tonton_Red;
    private TonTon_Player tonton_Blue;

    // 컨트롤러(스틱) 설정
    [Header("컨트롤러 설정 (스틱 민감도)")]
    // 이 값 이상 기울여야 입력으로 인정 (높을수록 덜 예민)
    [SerializeField, Range(0.3f, 0.95f)] float pressThreshold = 0.7f;
    // 이 값 아래로 돌아와야 "뗀 것"으로 인정 (연타 속도에 영향, 낮을수록 중립 복귀를 더 요구)
    [SerializeField, Range(0.05f, 0.6f)] float releaseThreshold = 0.35f;
    // 대각선 방지: 주 방향 축이 다른 축보다 이 배수 이상 커야 인정
    [SerializeField, Range(1f, 2f)] float dominanceRatio = 1.3f;
    // 스틱을 놓을 때 반대편으로 튕기는 현상 무시 시간(초)
    [SerializeField] float oppositeLockout = 0.1f;

    // Input Manager 축 이름 (0 = Red, 1 = Blue)
    private readonly string[] padHAxis = { "Horizontal_Red_Pad", "Horizontal_Blue_Pad" };
    private readonly string[] padVAxis = { "Vertical_Red_Pad", "Vertical_Blue_Pad" };
    // 현재 눌려 있는 방향(-1 = 중립), 이번 프레임에 새로 눌린 방향(-1 = 없음)
    private readonly int[] padHeld = { -1, -1 };
    private readonly int[] padDown = { -1, -1 };
    private readonly int[] lastDir = { -1, -1 };
    private readonly float[] lastDirTime = { -10f, -10f };
    private readonly bool[] returnedToNeutral = { true, true };
    private int lastPadFrame = -1;

    // 외부 
    private TonTon_UIManager tonTon_UIManager;
    private TonTon_SoundManger tonTon_SoundManger;

    void Awake()
    {
        tonton_Red = TonTon_Players[0].GetComponent<TonTon_Player>();
        tonton_Blue = TonTon_Players[1].GetComponent<TonTon_Player>();

        // 외부 
        tonTon_UIManager = GetComponent<TonTon_UIManager>();
        tonTon_SoundManger = GetComponent<TonTon_SoundManger>();
        redBuildObj = playerBuilding[0].GetComponent<BuildObj>();
        blueBuildObj = playerBuilding[1].GetComponent<BuildObj>();
    }

    void Start()
    {
        GenerateInitialCommands(TonTon_TeamSide.Red);
        GenerateInitialCommands(TonTon_TeamSide.Blue);

        // 혼자 하기: AI 진영 설정
        Global_DirectionManager dm = Global_DirectionManager.Instance;
        if (dm != null && dm.isSinglePlay)
        {
            isRedAI = dm.IsAI(MenuSide.Red);
            isBlueAI = dm.IsAI(MenuSide.Blue);

            tonton_Red.isAI = isRedAI;
            tonton_Blue.isAI = isBlueAI;

            if (isRedAI) gameObject.AddComponent<TonTon_AI>().Init(0);
            else if (isBlueAI) gameObject.AddComponent<TonTon_AI>().Init(1);
        }

        // 혼자 하기: 사람은 항상 1번 패드(Blue 축) 사용, AI 진영에는 Red 축을 줘서 겹치지 않게 함
        if (dm != null && dm.isSinglePlay)
        {
            int humanIdx = (dm.humanSide == MenuSide.Red) ? 0 : 1;   // 0 = Red, 1 = Blue
            int aiIdx = 1 - humanIdx;

            padTriggerAxis[humanIdx] = "RT_Blue_Pad";
            padHAxis[humanIdx] = "Horizontal_Blue_Pad";
            padVAxis[humanIdx] = "Vertical_Blue_Pad";

            padTriggerAxis[aiIdx] = "RT_Red_Pad";
            padHAxis[aiIdx] = "Horizontal_Red_Pad";
            padVAxis[aiIdx] = "Vertical_Red_Pad";
        }

        // RT 휴식 값 기록 (시작 시 트리거를 누르지 않은 상태 기준)
        triggerRest[0] = Input.GetAxisRaw(padTriggerAxis[0]);
        triggerRest[1] = Input.GetAxisRaw(padTriggerAxis[1]);
    }

    void Update()
    {
        // 컨트롤러 상태는 항상 갱신 (일시정지/종료 중에도 -> 복귀 시 오판 방지)
        RefreshPad();

        // 게임 일시정지
        if (TonTon_GameManager.Instance.isPaused) return;

        // 게임 끝나면 키 입력 무시 
        if (TonTon_GameManager.Instance.tonton_GameDirection == TonTon_GameManager.TonTon_GameDirection.End) return;

        // 커맨드 키 입력
        HandleInput();

        // 얼음 아이템 사용 입력
        HandleItemInput();
    }

    #region 컨트롤러 입력 (스틱 -> 눌린 순간)
    // 프레임당 한 번만 갱신 (UIManager가 먼저 불러도 결과 동일)
    private void RefreshPad()
    {
        if (lastPadFrame == Time.frameCount) return;
        lastPadFrame = Time.frameCount;

        RefreshTrigger();

        for (int t = 0; t < 2; t++)
        {
            padDown[t] = -1;

            float h = Input.GetAxisRaw(padHAxis[t]);
            float v = Input.GetAxisRaw(padVAxis[t]);
            float ah = Mathf.Abs(h);
            float av = Mathf.Abs(v);
            float magnitude = Mathf.Max(ah, av);

            // 1. 중립 복귀 체크 (스틱을 손에서 떼어 중앙으로 돌아왔을 때)
            if (magnitude < releaseThreshold)
            {
                padHeld[t] = -1;
                returnedToNeutral[t] = true; // 중앙을 거쳤음을 기록
                continue;
            }

            // 2. 방향 판정 (쓸어넘길 때 끊김이 없도록 각도 비율 완화)
            int candidate = -1;
            if (magnitude >= pressThreshold)
            {
                if (ah >= av * dominanceRatio)
                    candidate = h < 0 ? (int)CommandType.Left : (int)CommandType.Right;
                else if (av >= ah * dominanceRatio)
                    candidate = v > 0 ? (int)CommandType.Up : (int)CommandType.Down;
            }

            // 판정 불가(정확히 45도 대각선)거나 직전과 같은 방향을 계속 유지 중이면 패스
            if (candidate == -1 || candidate == padHeld[t]) continue;

            // 3. 오입력 보완: 중립을 거쳐서 반대 방향으로 튕긴 경우(기계적 스냅백)만 잠깐 차단
            // 중립을 거치지 않고 직접 반대편으로 강하게 꺾은 경우(슬라이드)는 즉시 허용!
            if (returnedToNeutral[t] && lastDir[t] != -1 && candidate == Opposite(lastDir[t])
                && Time.unscaledTime - lastDirTime[t] < oppositeLockout)
            {
                continue;
            }

            // 4. 입력 확정
            padHeld[t] = candidate;
            padDown[t] = candidate;
            lastDir[t] = candidate;
            lastDirTime[t] = Time.unscaledTime;
            returnedToNeutral[t] = false;
        }
    }

    // RT 눌림 상태 (프레임당 한 번 RefreshPad에서 갱신)
    private void RefreshTrigger()
    {
        for (int t = 0; t < 2; t++)
        {
            float delta = Input.GetAxisRaw(padTriggerAxis[t]) - triggerRest[t];
            float value = triggerSign == 0 ? Mathf.Abs(delta) : delta * triggerSign;

            rtDown[t] = false;

            if (!rtHeld[t] && value >= triggerPressThreshold)
            {
                rtHeld[t] = true;
                rtDown[t] = true;
            }
            else if (rtHeld[t] && value <= triggerReleaseThreshold)
            {
                rtHeld[t] = false;
            }
        }
    }

    private bool RtDown(int team)
    {
        RefreshPad();
        return rtDown[team];
    }

    private int Opposite(int dir)
    {
        switch ((CommandType)dir)
        {
            case CommandType.Up: return (int)CommandType.Down;
            case CommandType.Down: return (int)CommandType.Up;
            case CommandType.Left: return (int)CommandType.Right;
            default: return (int)CommandType.Left;
        }
    }

    // 해당 방향으로 스틱을 새로 민 순간
    private bool PadDown(int team, CommandType type)
    {
        RefreshPad();
        return padDown[team] == (int)type;
    }

    // 어떤 방향이든 새로 민 순간 (UIManager 얼음 상태 흔들림용)
    public bool PadAnyDown(int team)
    {
        RefreshPad();
        return padDown[team] != -1;
    }
    #endregion

    void HandleInput()
    {
        // 같은 프레임에 두 플레이어가 동시에 입력해도 한쪽이 항상 먼저 처리되지 않도록 순서를 무작위로 함
        if (Random.value < 0.5f)
        {
            HandleRedInput();
            HandleBlueInput();
        }
        else
        {
            HandleBlueInput();
            HandleRedInput();
        }
    }

    // 레드(언 상태가 아닐때만)
    void HandleRedInput()
    {
        if (tonTon_UIManager.isRedFrost || isRedAI) return;

        if (Input.GetKeyDown(KeyCode.UpArrow) || PadDown(0, CommandType.Up))
        {
            CheckCommand(tonton_Red, CommandType.Up);
        }
        else if (Input.GetKeyDown(KeyCode.DownArrow) || PadDown(0, CommandType.Down))
        {
            CheckCommand(tonton_Red, CommandType.Down);
        }
        else if (Input.GetKeyDown(KeyCode.LeftArrow) || PadDown(0, CommandType.Left))
        {
            CheckCommand(tonton_Red, CommandType.Left);
        }
        else if (Input.GetKeyDown(KeyCode.RightArrow) || PadDown(0, CommandType.Right))
        {
            CheckCommand(tonton_Red, CommandType.Right);
        }
    }

    // 블루
    void HandleBlueInput()
    {
        if (tonTon_UIManager.isBlueFrost || isBlueAI) return;

        if (Input.GetKeyDown(KeyCode.W) || PadDown(1, CommandType.Up))
        {
            CheckCommand(tonton_Blue, CommandType.Up);
        }
        else if (Input.GetKeyDown(KeyCode.S) || PadDown(1, CommandType.Down))
        {
            CheckCommand(tonton_Blue, CommandType.Down);
        }
        else if (Input.GetKeyDown(KeyCode.A) || PadDown(1, CommandType.Left))
        {
            CheckCommand(tonton_Blue, CommandType.Left);
        }
        else if (Input.GetKeyDown(KeyCode.D) || PadDown(1, CommandType.Right))
        {
            CheckCommand(tonton_Blue, CommandType.Right);
        }
    }

    #region 얼음 아이템 (획득 / 사용)
    // 키보드: 레드 RCtrl / 블루 LCtrl, 컨트롤러: 각자 RT
    void HandleItemInput()
    {
        bool redUse = !isRedAI && (Input.GetKeyDown(KeyCode.RightControl) || RtDown(0));
        bool blueUse = !isBlueAI && (Input.GetKeyDown(KeyCode.LeftControl) || RtDown(1));

        // 같은 프레임에 둘이 동시에 눌러도 한쪽이 항상 먼저 처리되지 않도록 순서를 무작위로 함
        if (Random.value < 0.5f)
        {
            if (redUse) TryUseFreezeItem(0);
            if (blueUse) TryUseFreezeItem(1);
        }
        else
        {
            if (blueUse) TryUseFreezeItem(1);
            if (redUse) TryUseFreezeItem(0);
        }
    }

    // 5콤보 달성 시 호출 (UIManager): 얼음 아이템 1개 획득
    public void AddFreezeItem(int team)
    {
        if (team == 0) RedFreezeItems = Mathf.Min(RedFreezeItems + 1, maxFreezeItems);
        else BlueFreezeItems = Mathf.Min(BlueFreezeItems + 1, maxFreezeItems);

        tonTon_UIManager.UpdateFreezeItemUI(team, true);
    }

    // 얼음 아이템 사용: 상대를 얼림 (얼어 있는 중이거나 상대가 이미 얼어 있으면 사용할 수 없음)
    public bool TryUseFreezeItem(int team)
    {
        int stock = (team == 0) ? RedFreezeItems : BlueFreezeItems;
        bool selfFrozen = (team == 0) ? tonTon_UIManager.isRedFrost : tonTon_UIManager.isBlueFrost;
        bool enemyFrozen = (team == 0) ? tonTon_UIManager.isBlueFrost : tonTon_UIManager.isRedFrost;

        if (stock <= 0 || selfFrozen || enemyFrozen)
        {
            // 사용할 수 없음: 아이템 아이콘이 살짝 흔들림
            tonTon_UIManager.ShakeFreezeItem(team);
            return false;
        }

        // 소모
        if (team == 0) RedFreezeItems--;
        else BlueFreezeItems--;

        tonTon_UIManager.UpdateFreezeItemUI(team, false);

        // 사운드 + 상대 얼림 (PlayerCompleteCombo(team)는 team의 상대를 얼림)
        tonTon_SoundManger.PlayStopClip();
        tonTon_UIManager.PlayerCompleteCombo(team);

        return true;
    }
    #endregion

    #region 커맨드 초기화, 랜덤 생성
    void GenerateInitialCommands(TonTon_TeamSide side)
    {
        if (side == TonTon_TeamSide.Red)
        {
            redLine.Clear();
            redIndex = 0;

            for (int i = 0; i < commandsPerLine; i++)
            {
                CommandType randomCmd = (CommandType)Random.Range(0, 4);
                redLine.Add(randomCmd);
            }
        }
        else
        {
            blueLine.Clear();
            blueIndex = 0;

            for (int i = 0; i < commandsPerLine; i++)
            {
                CommandType randomCmd = (CommandType)Random.Range(0, 4);
                blueLine.Add(randomCmd);
            }
        }

        UpdateCommandUI(side);
    }
    #endregion

    #region 혼자 하기(AI)용
    // 해당 팀이 지금 눌러야 할 커맨드
    public CommandType GetNextCommand(int team)
    {
        return team == 0 ? redLine[redIndex] : blueLine[blueIndex];
    }

    // 해당 팀의 현재 커맨드 위치 (한 줄 완성/틀림 직후에는 0)
    public int GetCommandIndex(int team)
    {
        return team == 0 ? redIndex : blueIndex;
    }

    // 키 입력 없이 커맨드 입력 (사람 입력과 같은 CheckCommand 경로를 탐)
    public void AIInput(int team, CommandType input)
    {
        if (TonTon_GameManager.Instance.isPaused) return;
        if (TonTon_GameManager.Instance.tonton_GameDirection == TonTon_GameManager.TonTon_GameDirection.End) return;

        if (team == 0)
        {
            if (tonTon_UIManager.isRedFrost) return;
            CheckCommand(tonton_Red, input);
        }
        else
        {
            if (tonTon_UIManager.isBlueFrost) return;
            CheckCommand(tonton_Blue, input);
        }
    }
    #endregion

    #region 커맨크 체크, 한 줄 성공
    void CheckCommand(TonTon_Player player, CommandType input)
    {
        if (player.tonton_TeamSide == TonTon_TeamSide.Red)
        {
            if (redLine[redIndex] == input)
            {
                int hitIdx = redIndex;
                redIndex++;

                // 맞춘 아이콘 색상 변경 + 타격 연출
                Red_commandVisuals[hitIdx].GetComponent<Image>().color = Color.gray;
                tonTon_UIManager.AnimateCommandHit(Red_commandVisuals[hitIdx]);

                // 다음 누를 슬롯 강조
                if (redIndex < commandsPerLine)
                {
                    tonTon_UIManager.HighlightCurrentCommand(Red_commandVisuals, redIndex);
                }

                // 오디오
                tonton_Red.PlayCommandClip();

                // 한줄 모두 맞추면
                if (redIndex >= commandsPerLine)
                {
                    OnLineComplete(TonTon_TeamSide.Red);
                }
            }
            else
            {
                int wrongIdx = redIndex;

                // 처음부터 다시 시작
                redIndex = 0;
                UpdateCommandUI(TonTon_TeamSide.Red);

                // 틀린 슬롯 붉은 플래시 + 흔들림
                tonTon_UIManager.AnimateCommandMiss(Red_commandVisuals[wrongIdx]);

                Debug.Log("틀림! 처음부터 다시");

                // 틀림 패널티
                float penalty = 0f;
                float currentGaze = TonTon_GameManager.Instance.CurrentRedGaze;

                if (currentGaze <= 40f)
                {
                    penalty = 6f;
                }
                else if (currentGaze <= 80f)
                {
                    penalty = 4f;
                }
                else
                {
                    penalty = 2f;
                }

                // 게이지 감소 및 최소값(0) 고정
                TonTon_GameManager.Instance.CurrentRedGaze = Mathf.Max(0f, currentGaze - penalty);

                // 콤보값 1 감소 (최소 0 유지)
                RedCurrentCombo = Mathf.Max(0, RedCurrentCombo - 1);
                Debug.Log($"레드 콤보 1 감소 -> 현재 콤보: {RedCurrentCombo}");

                // 줄어든 콤보 UI 갱신 또는 숨김
                if (RedCurrentCombo > 0)
                {
                    tonTon_UIManager.ShowComboPanel(0, false);
                }
                else
                {
                    tonTon_UIManager.HideComboPanel(0);
                }

                // 집 오브젝트 투명도 조절
                redBuildObj.SetGaugeStep(TonTon_GameManager.Instance.CurrentRedGaze);

                // 변경된 수치 UI 업데이트 
                tonTon_UIManager.UpdatePlayerBuildGazeUI(0);

                // 커맨드 패널 흔들기 
                tonTon_UIManager.ShakeCommandPanel(0);

                // 사운드 효과 
                tonTon_SoundManger.PlayWrongClip();

                // 컨트롤러 진동
                tonton_Red.RumbleWrong();
            }
        }
        else
        {
            if (blueLine[blueIndex] == input)
            {
                int hitIdx = blueIndex;
                blueIndex++;

                // 맞춘 아이콘 색상 변경 + 타격 연출
                Blue_commandVisuals[hitIdx].GetComponent<Image>().color = Color.gray;
                tonTon_UIManager.AnimateCommandHit(Blue_commandVisuals[hitIdx]);

                // 다음 누를 슬롯 강조
                if (blueIndex < commandsPerLine)
                {
                    tonTon_UIManager.HighlightCurrentCommand(Blue_commandVisuals, blueIndex);
                }

                // 오디오
                tonton_Blue.PlayCommandClip();

                // 한줄 모두 맞추면
                if (blueIndex >= commandsPerLine)
                {
                    OnLineComplete(TonTon_TeamSide.Blue);
                }
            }
            else
            {
                int wrongIdx = blueIndex;

                // 처음부터 다시 시작
                blueIndex = 0;
                UpdateCommandUI(TonTon_TeamSide.Blue);

                // 틀린 슬롯 붉은 플래시 + 흔들림
                tonTon_UIManager.AnimateCommandMiss(Blue_commandVisuals[wrongIdx]);

                Debug.Log("틀림! 처음부터 다시");

                float penalty = 0f;
                float currentGaze = TonTon_GameManager.Instance.CurrentBlueGaze;

                // 틀림 패널티
                if (currentGaze <= 40f)
                {
                    penalty = 8f;
                }
                else if (currentGaze <= 80f)
                {
                    penalty = 5f;
                }
                else
                {
                    penalty = 2f;
                }

                // 게이지 감소 및 최소값(0) 고정
                TonTon_GameManager.Instance.CurrentBlueGaze = Mathf.Max(0f, currentGaze - penalty);

                // 콤보값 1 감소 (최소 0 유지)
                BlueCurrentCombo = Mathf.Max(0, BlueCurrentCombo - 1);
                Debug.Log($"블루 콤보 1 감소 -> 현재 콤보: {BlueCurrentCombo}");

                // 줄어든 콤보 UI 갱신 또는 숨김
                if (BlueCurrentCombo > 0)
                {
                    tonTon_UIManager.ShowComboPanel(1, false);
                }
                else
                {
                    tonTon_UIManager.HideComboPanel(1);
                }

                // 집 오브젝트 투명도 조절
                blueBuildObj.SetGaugeStep(TonTon_GameManager.Instance.CurrentBlueGaze);

                // 변경된 수치 UI 업데이트 
                tonTon_UIManager.UpdatePlayerBuildGazeUI(1);

                // 커맨드 패널 흔들기 
                tonTon_UIManager.ShakeCommandPanel(1);

                // 사운드 효과 
                tonTon_SoundManger.PlayWrongClip();

                // 컨트롤러 진동
                tonton_Blue.RumbleWrong();
            }
        }
    }

    void OnLineComplete(TonTon_TeamSide side)
    {
        Debug.Log(side + " 한 줄 성공!");

        if (side == TonTon_TeamSide.Red)
        {
            // Invoke("RegenRed", 0.1f); 대신 즉시 호출
            GenerateInitialCommands(TonTon_TeamSide.Red);

            // 게이지 증가 
            float currentGaze = TonTon_GameManager.Instance.CurrentRedGaze;
            float addValue = 0f;

            if (currentGaze <= 40f)
            {
                addValue = 8f;
            }
            else if (currentGaze <= 80f)
            {
                addValue = 5f;
            }
            else
            {
                addValue = 2f;
            }

            currentGaze = Mathf.Clamp(currentGaze + addValue, 0f, 100f);
            TonTon_GameManager.Instance.CurrentRedGaze = currentGaze;

            // 100%에 도달한 순간 기록 (동시 달성 시 먼저 도달한 쪽을 가리기 위함)
            if (currentGaze >= TonTon_GameManager.Instance.MaxGaze) TonTon_GameManager.Instance.MarkReachedMax(true);

            // 콤보 증가 
            IncreaseCombo(0);

            // 플레이어 이동
            tonton_Red.MoveToWayPoint();

            // UI 업데이트 
            tonTon_UIManager.UpdatePlayerBuildGazeUI(0);

            // 커맨드 패널 작아졌다 커짐
            tonTon_UIManager.SucessCommandPanel(0);

            // 해머UI
            tonTon_UIManager.VisibleHammerUI(0);

            // 집 오브젝트 흔드림 효과 
            redBuildObj.ShackBuildObj();

            // 집 오브젝트 투명도 조절
            redBuildObj.SetGaugeStep(TonTon_GameManager.Instance.CurrentRedGaze);

            // 오디오
            tonTon_SoundManger.PlayHammerClip();
        }
        else
        {
            GenerateInitialCommands(TonTon_TeamSide.Blue);

            float currentGaze = TonTon_GameManager.Instance.CurrentBlueGaze;
            float addValue = 0f;

            // 게이지 증가 
            if (currentGaze <= 40f)
            {
                addValue = 8f;
            }
            else if (currentGaze <= 80f)
            {
                addValue = 5f;
            }
            else
            {
                addValue = 2f;
            }

            currentGaze = Mathf.Clamp(currentGaze + addValue, 0f, 100f);
            TonTon_GameManager.Instance.CurrentBlueGaze = currentGaze;

            // 100%에 도달한 순간 기록 (동시 달성 시 먼저 도달한 쪽을 가리기 위함)
            if (currentGaze >= TonTon_GameManager.Instance.MaxGaze) TonTon_GameManager.Instance.MarkReachedMax(false);

            // 콤보 증가 
            IncreaseCombo(1);

            // 플레이어 이동
            tonton_Blue.MoveToWayPoint();

            // UI 업데이트 
            tonTon_UIManager.UpdatePlayerBuildGazeUI(1);

            // 커맨드 패널 작아졌다 커짐
            tonTon_UIManager.SucessCommandPanel(1);

            // 해머UI
            tonTon_UIManager.VisibleHammerUI(1);

            // 집 오브젝트 흔드림 효과 
            blueBuildObj.ShackBuildObj();

            // 집 오브젝트 투명도 조절
            blueBuildObj.SetGaugeStep(TonTon_GameManager.Instance.CurrentBlueGaze);

            // 오디오
            tonTon_SoundManger.PlayHammerClip();
        }
    }

    // 얼었을 때 컨트롤러 진동 (UIManager에서 호출, team 0 = Red, 1 = Blue)
    public void RumbleFrozen(int team, float duration)
    {
        if (team == 0) tonton_Red.RumbleFreeze(duration);
        else tonton_Blue.RumbleFreeze(duration);
    }

    // 딜레이 이후 새로운 줄 생성
    void RegenRed() => GenerateInitialCommands(TonTon_TeamSide.Red);
    void RegenBlue() => GenerateInitialCommands(TonTon_TeamSide.Blue);
    #endregion

    #region 업데이트 커맨드 UI(순번에 맞는거 자동 할당)
    void UpdateCommandUI(TonTon_TeamSide side)
    {
        if (side == TonTon_TeamSide.Red)
        {
            for (int i = 0; i < redLine.Count; i++)
            {
                Image image = Red_commandVisuals[i].GetComponent<Image>();
                int spriteIndex = (int)redLine[i];
                image.sprite = Global_Master.ConvertControlSprite(Red_commandIcons[spriteIndex]);
                image.color = Color.white;
            }
            tonTon_UIManager.HighlightCurrentCommand(Red_commandVisuals, 0);
        }
        else
        {
            for (int i = 0; i < blueLine.Count; i++)
            {
                Image image = Blue_commandVisuals[i].GetComponent<Image>();
                int spriteIndex = (int)blueLine[i];
                image.sprite = Global_Master.ConvertControlSprite(Blue_commandIcons[spriteIndex]);
                image.color = Color.white;
            }
            tonTon_UIManager.HighlightCurrentCommand(Blue_commandVisuals, 0);
        }
    }
    #endregion

    #region 플레이어 콤보
    private void IncreaseCombo(int PlayerNum)
    {
        if (PlayerNum == 0)
        {
            RedCurrentCombo++;
        }
        else
        {
            BlueCurrentCombo++;
        }

        // 콤보 패널 업데이트 
        tonTon_UIManager.ShowComboPanel(PlayerNum);
    }

    public void ResetPlayerCombo(int PlayerNum)
    {
        Debug.Log("맥스이므로 다시 0으로 초기화 합니다.");

        if (PlayerNum == 0)
        {
            RedCurrentCombo = 0;
        }
        else
        {
            BlueCurrentCombo = 0;
        }
    }
    #endregion
}