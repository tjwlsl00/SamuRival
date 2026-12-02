using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

public class Loading_SceneManager : MonoBehaviour
{
    // 오디오 
    private AudioSource audioSource;

    // 백그라운드 준비(렉 방지)
    private AsyncOperation nextSceneProcess;

    // 맵 인덱스 저장 전역 변수
    private int currentTargetIndex = -1;

    // 맵 이동 코루틴
    private Coroutine moveCoroutine;

    // bool
    public bool isSkip = false;

    // 스크립트 참조 
    private Loading_UIManager loading_UIManager;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        loading_UIManager = GetComponent<Loading_UIManager>();
    }

    void Start()
    {
        isSkip = false;
    }

    void Update()
    {
        bool isConsoleMode = (Global_Master.Instance != null && Global_Master.Instance.currentControlMode == ControlMode.Console);

        bool skipInput = isConsoleMode
            ? (Input.GetKeyDown(KeyCode.Joystick1Button1) || Input.GetKeyDown(KeyCode.Joystick2Button1))
            : Input.GetKeyDown(KeyCode.Space);

        if (skipInput && !isSkip)
        {
            isSkip = true;
            Debug.Log("룰 건너뛰기");

            if (moveCoroutine != null)
            {
                StopCoroutine(moveCoroutine);
                moveCoroutine = null;
            }

            // 로딩 연출
            if (loading_UIManager != null)
            {
                loading_UIManager.VisibleLoadingScreen();
            }
        }
    }

    #region 씬 로드 준비
    public void PreloadMap(int targetIndex)
    {
        // 전역변수에 저장 
        currentTargetIndex = targetIndex;
        Debug.Log(currentTargetIndex);

        string sceneName = GetSceneName(targetIndex);
        nextSceneProcess = SceneManager.LoadSceneAsync(sceneName);
        nextSceneProcess.allowSceneActivation = false;
    }

    private string GetSceneName(int index)
    {
        return index switch
        {
            0 => "YukiHoi",
            1 => "TonTon",
            2 => "Archering",
            3 => "IceSumo",
            4 => "SnowEscape",
            5 => "SyncIce",
            _ => "DefaultScene"
        };
    }

    public void StartMoveToMap()
    {
        if (moveCoroutine != null) return;
        moveCoroutine = StartCoroutine(MoveToMap());
    }

    public IEnumerator MoveToMap()
    {
        float timer = 0f;
        const float waitTime = 3f;

        while (timer < waitTime && !isSkip)
        {
            timer += Time.deltaTime;
            yield return null;
        }

        ExecuteMapChange();
    }

    // 설명 후 맵 이동 
    public void ExecuteMapChange()
    {
        if (currentTargetIndex < 0)
        {
            return;
        }

        if (nextSceneProcess != null)
        {
            nextSceneProcess.allowSceneActivation = true;
            nextSceneProcess = null;
        }
        else
        {
            SceneManager.LoadScene(GetSceneName(currentTargetIndex));
        }
        moveCoroutine = null;
    }
    #endregion
}