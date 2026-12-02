using UnityEngine;
using UnityEngine.SceneManagement;

public class Menu_SceneManager : MonoBehaviour
{
    // bool 
    public bool isRedReady = false;
    public bool isBlueReady = false;
    private bool isSceneLoading = false;

    // 스크립트 참조
    [SerializeField] GameObject[] MenuPlayers;
    private Menu_UIManager menu_UIManager;
    private Menu_AnimationManager menu_AnimationManager;

    private bool isLTTriggered = false; // LT 트리거 중복 입력 방지

    void Awake()
    {
        // 타임 스케일, 오디오 버그 방지 
        if (Time.timeScale == 0f)
        {
            Time.timeScale = 1f;
        }

        if (AudioListener.pause)
        {
            AudioListener.pause = false;
        }

        // 스크립트 참조 
        menu_UIManager = GetComponent<Menu_UIManager>();
        menu_AnimationManager = GetComponent<Menu_AnimationManager>();
    }

    void Update()
    {
        // 질문 패널 활성화 시 모든 입력 방지 
        if (menu_UIManager.isQuestionPanelOpened)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                menu_UIManager.ToggleQuestionPanel();
            }
            return;
        }

        // 1단계: 플레이어 둘 중 하나라도 레디가 안 되었을 때
        if (!isRedReady || !isBlueReady)
        {
            PlayerReadyInput();
        }
        // 2단계: 둘 다 레디 완료했고, 아직 모드 선택 전일 때 (isMod == true)
        else if (!menu_UIManager.isModSelected)
        {
            menu_UIManager.InputToSelectMod(true);
        }
        // 3단계: 모드 선택은 완료되었고, 게임(맵) 선택 중일 때 (isMod == false)
        else if (menu_UIManager.isModSelected && !menu_UIManager.isGameSelected)
        {
            menu_UIManager.InputToSelectMod(false);

            bool isConsoleMode = (Global_Master.Instance != null && Global_Master.Instance.currentControlMode == ControlMode.Console);
            bool backInput = false;

            if (isConsoleMode)
            {
                float blueLT = Input.GetAxisRaw("LT_Blue_Pad");
                float redLT = Input.GetAxisRaw("LT_Red_Pad");

                // LT 트리거를 깊게 당겼을 때 (한 번만 인식)
                if ((blueLT > 0.5f || redLT > 0.5f) && !isLTTriggered)
                {
                    isLTTriggered = true;
                    backInput = true;
                }
                // 두 패드 모두 LT에서 손을 떼면 다시 입력 가능하도록 초기화
                else if (blueLT <= 0.1f && redLT <= 0.1f)
                {
                    isLTTriggered = false;
                }
            }
            else
            {
                backInput = Input.GetKeyDown(KeyCode.Escape);
            }

            if (backInput)
            {
                menu_UIManager.BackToModSelect();
            }
        }
    }

    #region 플레이어 레디 키 입력 / 레디 체크 
    void PlayerReadyInput()
    {
        bool isConsoleMode = (Global_Master.Instance != null && Global_Master.Instance.currentControlMode == ControlMode.Console);

        // -----
        // 레드 (2P - 빨강)
        // -----
        if (!isRedReady)
        {
            bool redReadyInput = false;

            if (isConsoleMode)
            {
                // 두 번째로 연결된 컨트롤러(index 1)의 X버튼 클릭 확인
                if (Global_Master.Instance != null)
                {
                    redReadyInput = Global_Master.Instance.GetPadXButtonDown(1);
                }
            }
            else
            {
                redReadyInput = Input.GetKeyDown(KeyCode.UpArrow);
            }

            if (redReadyInput)
            {
                isRedReady = true;
                Debug.Log("레드 레디 완");
                menu_AnimationManager.PlayStretchAnim(0);
                CheckPlayerReadyStatus();
            }
        }

        // -----
        // 블루 (1P - 파랑)
        // -----
        if (!isBlueReady)
        {
            bool blueReadyInput = false;

            if (isConsoleMode)
            {
                // 첫 번째로 연결된 컨트롤러(index 0)의 X버튼 클릭 확인
                if (Global_Master.Instance != null)
                {
                    blueReadyInput = Global_Master.Instance.GetPadXButtonDown(0);
                }
            }
            else
            {
                blueReadyInput = Input.GetKeyDown(KeyCode.W);
            }

            if (blueReadyInput)
            {
                isBlueReady = true;
                Debug.Log("블루 레디 완");
                menu_AnimationManager.PlayStretchAnim(1);
                CheckPlayerReadyStatus();
            }
        }
    }

    void CheckPlayerReadyStatus()
    {
        if (isRedReady && isBlueReady)
        {
            // 모드 선택 패널 등장
            menu_UIManager.VisibleModSelectPanel();
        }
    }
    #endregion

    #region 게임 시작 / 종료
    public void StartGame(bool isMod, int index)
    {
        Debug.Log("게임으로 이동합니다.");

        if (isMod)
        {
            if (index == 0)
            {
                Debug.Log("개별 모드 선택함");

                Global_DirectionManager.Instance.isIndivisual = true;
            }
            else if (index == 1)
            {
                Debug.Log("랜덤 모드 선택함");

                Global_DirectionManager.Instance.isIndivisual = false;

                if (isSceneLoading) return;
                isSceneLoading = true;

                // 맵 이동 
                if (ASyncLoader.Instance != null)
                    ASyncLoader.Instance.StartAsyncLoading("Map");
                else
                    SceneManager.LoadScene("Map");
            }
            else
            {
                Debug.Log("협동 모드 선택함");

                if (isSceneLoading) return;
                isSceneLoading = true;

                // 맵 인덱스 설정 
                Global_DirectionManager.Instance.SelectedMapIndex = 5;

                // 맵 이동 
                if (ASyncLoader.Instance != null)
                    ASyncLoader.Instance.StartAsyncLoading("Loading");
                else
                    SceneManager.LoadScene("Loading");
            }
        }
        else
        {
            if (isSceneLoading) return;
            isSceneLoading = true;

            // 맵 인덱스 설정 
            Global_DirectionManager.Instance.SelectedMapIndex = index;

            // 맵 이동 
            if (ASyncLoader.Instance != null)
                ASyncLoader.Instance.StartAsyncLoading("Loading");
            else
                SceneManager.LoadScene("Loading");
        }
    }

    public void GameEnd()
    {
        Debug.Log("게임 종료 되었습니다");

        Application.Quit();
    }
    #endregion
}