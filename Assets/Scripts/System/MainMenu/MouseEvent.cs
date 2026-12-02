using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class MouseEvent : MonoBehaviour
{
    public static MouseEvent Instance;

    [Header("커서 설정")]
    [SerializeField] private Texture2D cursorTexture; // 인스펙터에서 커서 이미지 연결
    [SerializeField] private Vector2 hotSpot = Vector2.zero; // 클릭 지점 (왼쪽 위 끝이 기준이면 0, 0)

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    void Start()
    {
        // 게임 시작 시 ForceSoftware 모드로 커서를 설정해 OS의 강제 축소 방지
        if (cursorTexture != null)
        {
            Cursor.SetCursor(cursorTexture, hotSpot, CursorMode.ForceSoftware);
        }
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        string currentSceneName = scene.name;

        if (currentSceneName == "MainMenuScene" || currentSceneName == "SelectMod")
        {
            ShowCursor();
        }
        else
        {
            HideCursor();
        }
    }

    public void ShowCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (EventSystem.current != null)
        {
            // 기존 선택 초기화
            EventSystem.current.SetSelectedGameObject(null);

            // 마우스 재인식
            var inputModule = EventSystem.current.GetComponent<BaseInputModule>();
            if (inputModule != null)
            {
                inputModule.enabled = false;
                inputModule.enabled = true;
            }
        }

        Debug.Log("커서 보임 + Lock 해제");
    }

    public void HideCursor()
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        // 화면 밖으로 탈출하지 않게 하려면 Locked만 써도 충분합니다.
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
        Debug.Log("커서 안보임 + Lock 설정");
    }
}