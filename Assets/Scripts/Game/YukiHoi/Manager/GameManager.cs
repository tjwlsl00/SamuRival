using UnityEngine;

public class GameManager : MonoBehaviour
{
    // 싱글톤 
    public static GameManager Instance;

    // 게임 상태 참조 
    public enum GameDirection
    {
        Coin,
        Ready,
        Play,
        GameEnd
    }
    private GameDirection _currentDirection;
    public GameDirection currentDirection
    {
        get => _currentDirection;
        set
        {
            _currentDirection = value;
            OnStageChanged(_currentDirection);
        }
    }

    // bool 
    private bool isEnd = false;
    public bool isPaused = false;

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
    }

    void Start()
    {
        currentDirection = GameDirection.Coin;
    }

    void Update()
    {
        // 게임 일시정지 (UIManager의 메뉴 패널과 같은 조건: 게임 종료 후에는 ESC 무시)
        if (currentDirection != GameDirection.GameEnd && Input.GetKeyDown(KeyCode.Escape))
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
    }

    void OnStageChanged(GameDirection newState)
    {
        if (newState == GameDirection.Ready)
        {
            UIManager.Instance.HideReadyUI();
        }
        else if (newState == GameDirection.GameEnd)
        {
            UIManager.Instance.HideReadyUI();

            // 사용 중이던 아이템 효과(시각 효과)를 모두 제거
            ItemManager.Instance.ClearItemEffectsOnGameEnd();

            WhoIsWinner();
        }
    }

    void WhoIsWinner()
    {
        if (isEnd) return;

        isEnd = true;

        TurnManager.Instance.CheckFinalWinner();
    }
}