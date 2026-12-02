using UnityEngine;
using System.Collections;
using UnityEngine.SceneManagement;

public class TonTon_GameManager : MonoBehaviour
{

    // 싱글톤
    public static TonTon_GameManager Instance;

    public enum TonTon_GameDirection { Start, End }
    public TonTon_GameDirection tonton_GameDirection { get; set; }

    // bool 
    public bool isPaused = false;
    private bool isRedWin = false;
    private bool isBlueWin = false;
    private bool isGameOver = false;

    // 게이지 수치 
    private float InitialGaze = 0f;
    public float MaxGaze = 100f;
    public float CurrentRedGaze;
    public float CurrentBlueGaze;

    // 게이지가 100%에 처음 도달한 시각 (둘이 동시에 100%가 되었을 때 먼저 도달한 쪽을 가리기 위함)
    private double redReachedTime = -1d;
    private double blueReachedTime = -1d;

    // 외부 
    private TonTon_UIManager tonTon_UIManager;
    private TonTon_SceneManger tonTon_SceneManger;
    private TonTon_CameraManager tonTon_CameraManager;
    private TonTon_SoundManger tonTon_SoundManger;

    // 플레이어
    [SerializeField] GameObject[] Players;
    private TonTon_Player red;
    private TonTon_Player blue;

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

        tonTon_UIManager = GetComponent<TonTon_UIManager>();
        tonTon_CameraManager =
        GetComponent<TonTon_CameraManager>();
        tonTon_SceneManger = GetComponent<TonTon_SceneManger>();
        tonTon_SoundManger = GetComponent<TonTon_SoundManger>();
        red = Players[0].GetComponent<TonTon_Player>();
        blue = Players[1].GetComponent<TonTon_Player>();
    }

    void Start()
    {
        // 게임 상태 초기화
        tonton_GameDirection = TonTon_GameDirection.Start;

        CurrentRedGaze = InitialGaze;
        CurrentBlueGaze = InitialGaze;

        // 오디오 
        tonTon_SoundManger.PlayGameStartClip();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Debug.Log($"현재 상태: {isPaused}");
            isPaused = !isPaused;
        }

        if (isPaused)
        {
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }
        else
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        if (tonton_GameDirection == TonTon_GameDirection.End) return;
        if (CurrentRedGaze >= MaxGaze)
        {
            CurrentRedGaze = MaxGaze;
            CheckWinner();
        }
        else if (CurrentBlueGaze >= MaxGaze)
        {
            CurrentBlueGaze = MaxGaze;
            CheckWinner();
        }
    }

    #region 승자 체크/게임 종료
    // 한 줄을 완성해서 게이지가 최대가 된 순간 CommandManager가 호출 (처음 한 번만 기록)
    public void MarkReachedMax(bool isRed)
    {
        double now = Time.realtimeSinceStartupAsDouble;

        if (isRed)
        {
            if (redReachedTime < 0d) redReachedTime = now;
        }
        else
        {
            if (blueReachedTime < 0d) blueReachedTime = now;
        }
    }

    public void CheckWinner()
    {
        if (isGameOver) return;
        isGameOver = true;

        if (CurrentRedGaze > CurrentBlueGaze)
        {
            isRedWin = true;
        }
        else if (CurrentRedGaze < CurrentBlueGaze)
        {
            isBlueWin = true;
        }
        else
        {
            // 게이지가 같다 = 둘 다 100%를 거의 동시에 달성한 경우
            // 먼저 달성한 쪽이 승리. 기록된 시각이 같거나 없으면 무작위로 결정 (무승부 없음)
            bool redFirst;

            if (redReachedTime >= 0d && blueReachedTime >= 0d && redReachedTime != blueReachedTime)
            {
                redFirst = redReachedTime < blueReachedTime;
            }
            else
            {
                redFirst = Random.value < 0.5f;
            }

            if (redFirst) isRedWin = true;
            else isBlueWin = true;

            Debug.Log($"동시 달성 - 먼저 달성: {(redFirst ? "레드" : "블루")} (레드 {redReachedTime:F4}, 블루 {blueReachedTime:F4})");
        }

        GameOver();
    }

    void GameOver()
    {
        tonton_GameDirection = TonTon_GameDirection.End;
        Debug.Log("톤톤 게임 종료");

        // 1. TonTon_SceneManger 연결 확인 및 씬 이동 최우선 예약
        if (tonTon_SceneManger == null)
        {
            tonTon_SceneManger = FindFirstObjectByType<TonTon_SceneManger>();
        }

        if (tonTon_SceneManger != null)
        {
            tonTon_SceneManger.StartMoveToScene();
        }
        else
        {
            Debug.LogError("씬에 TonTon_SceneManger가 없습니다!");
        }

        // 2. 점수 처리
        if (isRedWin)
        {
            red.PlayVictroyAnim();
            blue.PlayDefeatAnim();
            StartCoroutine(red.PlayWinnerClip());

            if (Global_DirectionManager.Instance != null && !Global_DirectionManager.Instance.isIndivisual && Global_ScoreManger.Instance != null)
            {
                Debug.Log("레드 승리, 점수 추가");
                Global_ScoreManger.Instance.redGetScore++;
            }
        }
        else if (isBlueWin)
        {
            blue.PlayVictroyAnim();
            red.PlayDefeatAnim();
            StartCoroutine(blue.PlayWinnerClip());

            if (Global_DirectionManager.Instance != null && !Global_DirectionManager.Instance.isIndivisual && Global_ScoreManger.Instance != null)
            {
                Debug.Log("블루 승리, 점수 추가");
                Global_ScoreManger.Instance.blueGetScore++;
            }
        }

        // 3. 종료 패널, 위치, 카메라, 오디오 처리
        if (tonTon_UIManager != null) tonTon_UIManager.EndGameUISetting();

        red.MoveToWayPoint();
        blue.MoveToWayPoint();

        if (tonTon_CameraManager != null) tonTon_CameraManager.EndGameCamera();
        if (tonTon_SoundManger != null) tonTon_SoundManger.PlayGameEndClip();
    }
    #endregion
}