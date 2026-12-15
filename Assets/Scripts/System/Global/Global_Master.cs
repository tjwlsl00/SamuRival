using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using DG.Tweening;
using System;
using System.Collections;
using System.Collections.Generic;

public enum ControlMode
{
    Keyboard = 0,
    Console = 1
}

[Serializable]
public struct ControlSpriteMapping
{
    public string label;          // 구분용 메모 (비워둬도 무방)
    public Sprite keyboardSprite; // 기존 키보드 이미지
    public Sprite consoleSprite;  // 바뀔 컨트롤러 이미지
}

// 특정 씬에서만 다른 이미지로 바꾸고 싶을 때 사용 (전역 매핑보다 우선)
[Serializable]
public struct SceneSpriteOverride
{
    public string sceneName;                       // 씬 이름 (예: Archering) - Build Settings의 이름과 동일하게
    public List<ControlSpriteMapping> mappings;    // 이 씬에서만 적용할 매핑
}

// 특정 이름의 오브젝트 아래에 있는 이미지에만 적용되는 매핑 (같은 키 이미지를 위치에 따라 다른 이미지로 바꿀 때)
// 예: ItemPanel 아래의 ← 키 이미지는 X 버튼으로, 방향 선택의 ← 키 이미지는 스틱 왼쪽으로
[Serializable]
public struct ParentSpriteOverride
{
    public string rootName;                        // Hierarchy의 오브젝트 이름 (예: ItemPanel)
    public List<ControlSpriteMapping> mappings;    // 이 오브젝트 아래에서만 적용할 매핑 (가장 우선)
}

public class Global_Master : MonoBehaviour
{
    public static Global_Master Instance;

    [Header("게임 조작 모드")]
    [SerializeField] private ControlMode _currentControlMode = ControlMode.Keyboard;

    // ★ 외부에서 값을 읽거나 바꿀 때마다 자동으로 UI 업데이트가 실행되는 프로퍼티
    public ControlMode currentControlMode
    {
        get => _currentControlMode;
        set
        {
            if (_currentControlMode != value)
            {
                _currentControlMode = value;
                RefreshAllControlUI();
            }
        }
    }

    [Header("조작 아이콘 자동 변환 매핑 테이블")]
    [SerializeField] private List<ControlSpriteMapping> spriteMappings = new List<ControlSpriteMapping>();

    [Header("씬별 예외 매핑 (해당 씬에서만 위 전역 매핑보다 우선 적용)")]
    [SerializeField] private List<SceneSpriteOverride> sceneOverrides = new List<SceneSpriteOverride>();

    [Header("특정 오브젝트 아래에서만 다르게 바꾸는 매핑 (가장 우선 적용)")]
    [SerializeField] private List<ParentSpriteOverride> parentOverrides = new List<ParentSpriteOverride>();

    [Header("컨트롤러 결정 버튼")]
    // Xbox 계열 Windows 기준 X = 2번 버튼 (기종 / OS가 다르면 변경)
    [SerializeField] private int padConfirmButton = 2;

    private Button mainKeyBtn;
    private Button mainCtrlBtn;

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
        RefreshAllControlUI();
    }

    void Update()
    {
        // 키보드 입력 감지 (마우스 클릭 및 조이스틱 버튼 제외)
        if (Input.anyKeyDown && !IsAnyJoystickButtonDown() && !Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
        {
            if (currentControlMode != ControlMode.Keyboard)
            {
                currentControlMode = ControlMode.Keyboard;
            }
        }
        // 컨트롤러 버튼 입력 감지
        else if (IsAnyJoystickButtonDown())
        {
            if (currentControlMode != ControlMode.Console)
            {
                currentControlMode = ControlMode.Console;
            }
        }
    }

    private bool IsAnyJoystickButtonDown()
    {
        for (int i = (int)KeyCode.JoystickButton0; i <= (int)KeyCode.Joystick8Button19; i++)
        {
            if (Input.GetKeyDown((KeyCode)i)) return true;
        }
        return false;
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // ★ 플레이 중 인스펙터 창에서 드롭다운으로 모드를 직접 바꿀 때도 즉시 UI 갱신
    void OnValidate()
    {
        lookupCache = null;

        if (Application.isPlaying && Instance == this)
        {
            RefreshAllControlUI();
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 씬이 바뀔 때마다 이전 씬에서 기억해둔 원본 이미지 목록 초기화
        originalSprites.Clear();
        lookupCache = null;

        if (Global_ScoreManger.Instance != null && (Global_ScoreManger.Instance.isRedWin || Global_ScoreManger.Instance.isBlueWin))
        {
            if (scene.name == "Score")
            {
                Destroy(gameObject);
                return;
            }
        }

        RefreshAllControlUI();

        // Start()에서 스프라이트를 세팅하는 스크립트가 있어서 한 프레임 뒤 한 번 더 적용
        StartCoroutine(RefreshNextFrame());
    }

    IEnumerator RefreshNextFrame()
    {
        yield return null;
        RefreshAllControlUI();
    }

    // 실제로 연결된 순서를 반영한 조이스틱 번호(1부터)를 돌려줌
    // playerIndex: 0 = 1P(Blue), 1 = 2P(Red)
    // 연결된 컨트롤러를 앞에서부터 차례로 1P, 2P에 배정하고, 찾지 못하면 -1 (호출한 쪽이 playerIndex + 1을 기본값으로 사용)
    public int GetRealJoystickNumber(int playerIndex)
    {
        string[] names = Input.GetJoystickNames();
        if (names == null) return -1;

        int found = 0;
        for (int i = 0; i < names.Length; i++)
        {
            // 연결이 끊긴 슬롯은 이름이 빈 문자열
            if (string.IsNullOrEmpty(names[i])) continue;

            if (found == playerIndex) return i + 1;
            found++;
        }

        return -1;
    }

    // 컨트롤러의 X 버튼이 이번 프레임에 눌렸는지 (playerIndex: 0 = 1P Blue, 1 = 2P Red)
    public bool GetPadXButtonDown(int playerIndex)
    {
        int joyNum = GetRealJoystickNumber(playerIndex);
        if (joyNum == -1) joyNum = playerIndex + 1;

        KeyCode key = (KeyCode)((int)KeyCode.Joystick1Button0 + 20 * (joyNum - 1) + padConfirmButton);
        return Input.GetKeyDown(key);
    }

    // 버튼 OnClick 연결용 (0: 키보드, 1: 콘솔)
    public void SetControlModeByIndex(int modeIndex)
    {
        currentControlMode = (ControlMode)modeIndex;
        Debug.Log($"조작 모드 설정됨: {currentControlMode} ({modeIndex}번)");
    }

    // ★ 버튼 강조 효과 + 씬 내 스프라이트 일괄 교체를 한 번에 실행
    public void RefreshAllControlUI()
    {
        if (SceneManager.GetActiveScene().name == "MainMenuScene")
        {
            UpdateControlModeUI();
        }

        ApplySceneControlSprites();
    }

    // 현재 씬의 이미지 일괄 교체 (메인 씬의 QuestionPanel 내부는 제외)
    public void ApplySceneControlSprites()
    {
        Dictionary<Sprite, Sprite> lookup = GetLookup();
        bool isMainMenu = (SceneManager.GetActiveScene().name == "MainMenuScene");

        // 1. 씬 내 모든 UI Image 교체
        Image[] allUIImages = FindObjectsOfType<Image>(true);
        foreach (var img in allUIImages)
        {
            if (isMainMenu && IsChildOfQuestionPanel(img.transform))
                continue;

            if (img.sprite == null) continue;

            int id = img.GetInstanceID();
            if (!originalSprites.ContainsKey(id))
            {
                Sprite kbSprite = FindKeyboardSprite(img.transform, img.sprite);
                originalSprites[id] = kbSprite != null ? kbSprite : img.sprite;
            }

            Sprite baseSprite = originalSprites[id];
            if (_currentControlMode == ControlMode.Keyboard)
            {
                img.sprite = baseSprite;
            }
            else
            {
                Sprite newSprite = ResolveSprite(img.transform, baseSprite, lookup);
                if (newSprite != null) img.sprite = newSprite;
            }
        }

        // 2. 씬 내 모든 3D 공간 SpriteRenderer 교체
        SpriteRenderer[] all3DSprites = FindObjectsOfType<SpriteRenderer>(true);
        foreach (var sr in all3DSprites)
        {
            if (isMainMenu && IsChildOfQuestionPanel(sr.transform))
                continue;

            if (sr.sprite == null) continue;

            int id = sr.GetInstanceID();
            if (!originalSprites.ContainsKey(id))
            {
                Sprite kbSprite = FindKeyboardSprite(sr.transform, sr.sprite);
                originalSprites[id] = kbSprite != null ? kbSprite : sr.sprite;
            }

            Sprite baseSprite = originalSprites[id];
            if (_currentControlMode == ControlMode.Keyboard)
            {
                sr.sprite = baseSprite;
            }
            else
            {
                Sprite newSprite = ResolveSprite(sr.transform, baseSprite, lookup);
                if (newSprite != null) sr.sprite = newSprite;
            }
        }
    }

    // 바꿀 스프라이트를 찾음: 지정한 이름의 오브젝트 아래에 있으면 그 매핑을 먼저, 없으면 전역/씬 매핑
    private Sprite ResolveSprite(Transform target, Sprite current, Dictionary<Sprite, Sprite> baseLookup)
    {
        foreach (var pair in parentLookupCache)
        {
            if (HasAncestorNamed(target, pair.Key) && pair.Value.TryGetValue(current, out Sprite overridden))
            {
                return overridden;
            }
        }

        return baseLookup.TryGetValue(current, out Sprite normal) ? normal : null;
    }

    // 씬에 기본으로 콘솔 이미지가 배치되어 있을 때, 매핑 테이블에서 원래 키보드 이미지를 찾아냄
    private Sprite FindKeyboardSprite(Transform target, Sprite current)
    {
        string sceneName = SceneManager.GetActiveScene().name;

        if (parentOverrides != null)
        {
            foreach (var p in parentOverrides)
            {
                if (HasAncestorNamed(target, p.rootName) && p.mappings != null)
                {
                    foreach (var m in p.mappings)
                        if (m.consoleSprite == current && m.keyboardSprite != null) return m.keyboardSprite;
                }
            }
        }

        if (sceneOverrides != null)
        {
            foreach (var s in sceneOverrides)
            {
                if (s.sceneName == sceneName && s.mappings != null)
                {
                    foreach (var m in s.mappings)
                        if (m.consoleSprite == current && m.keyboardSprite != null) return m.keyboardSprite;
                }
            }
        }

        if (spriteMappings != null)
        {
            foreach (var m in spriteMappings)
                if (m.consoleSprite == current && m.keyboardSprite != null) return m.keyboardSprite;
        }

        return null;
    }

    private bool HasAncestorNamed(Transform target, string ancestorName)
    {
        if (string.IsNullOrEmpty(ancestorName)) return false;

        Transform current = target;
        while (current != null)
        {
            if (current.name == ancestorName) return true;
            current = current.parent;
        }
        return false;
    }

    #region 스프라이트 변환 (코드에서 런타임에 스프라이트를 넣는 곳에서 호출)
    private Dictionary<Sprite, Sprite> lookupCache;
    private string lookupScene;
    private readonly List<KeyValuePair<string, Dictionary<Sprite, Sprite>>> parentLookupCache = new List<KeyValuePair<string, Dictionary<Sprite, Sprite>>>();

    // 각 UI 오브젝트가 처음에 가지고 있던 원본(키보드) 스프라이트 저장소
    private readonly Dictionary<int, Sprite> originalSprites = new Dictionary<int, Sprite>();

    // 현재 씬 기준 변환 테이블 (항상 Keyboard -> Console 방향으로만 생성)
    private Dictionary<Sprite, Sprite> GetLookup()
    {
        string sceneName = SceneManager.GetActiveScene().name;

        if (lookupCache != null && lookupScene == sceneName)
            return lookupCache;

        lookupCache = new Dictionary<Sprite, Sprite>();
        lookupScene = sceneName;

        // 1) 전역 매핑
        AddMappings(spriteMappings, false);

        // 2) 현재 씬 예외 매핑 (같은 키보드 이미지면 덮어써서 우선 적용)
        if (sceneOverrides != null)
        {
            foreach (var over in sceneOverrides)
            {
                if (over.sceneName == sceneName)
                    AddMappings(over.mappings, true);
            }
        }

        // 3) 특정 오브젝트 아래에서만 쓰는 매핑
        parentLookupCache.Clear();
        if (parentOverrides != null)
        {
            foreach (var parentOverride in parentOverrides)
            {
                if (string.IsNullOrEmpty(parentOverride.rootName) || parentOverride.mappings == null) continue;

                Dictionary<Sprite, Sprite> dictionary = new Dictionary<Sprite, Sprite>();
                foreach (var map in parentOverride.mappings)
                {
                    if (map.keyboardSprite == null || map.consoleSprite == null) continue;
                    dictionary[map.keyboardSprite] = map.consoleSprite;
                }

                parentLookupCache.Add(new KeyValuePair<string, Dictionary<Sprite, Sprite>>(parentOverride.rootName, dictionary));
            }
        }

        return lookupCache;
    }

    private void AddMappings(List<ControlSpriteMapping> list, bool overwrite)
    {
        if (list == null) return;

        foreach (var map in list)
        {
            if (map.keyboardSprite == null || map.consoleSprite == null) continue;

            if (overwrite || !lookupCache.ContainsKey(map.keyboardSprite))
                lookupCache[map.keyboardSprite] = map.consoleSprite;
        }
    }

    // 스프라이트를 현재 조작 모드에 맞게 변환 (매핑에 없으면 그대로 반환)
    public Sprite ConvertSprite(Sprite sprite)
    {
        if (sprite == null) return null;
        if (_currentControlMode == ControlMode.Keyboard) return sprite;
        return GetLookup().TryGetValue(sprite, out Sprite converted) ? converted : sprite;
    }

    // 어느 곳에서든 null 걱정 없이 호출 (Global_Master가 없으면 원본 반환)
    public static Sprite ConvertControlSprite(Sprite sprite)
    {
        return Instance != null ? Instance.ConvertSprite(sprite) : sprite;
    }
    #endregion

    private bool IsChildOfQuestionPanel(Transform target)
    {
        Transform current = target;
        while (current != null)
        {
            if (current.name == "QuestionPanel")
                return true;
            current = current.parent;
        }
        return false;
    }

    public void UpdateControlModeUI()
    {
        if (mainKeyBtn == null || mainCtrlBtn == null)
        {
            GameObject inputSettingObj = GameObject.Find("InputSetting");
            if (inputSettingObj != null)
            {
                Transform keyTr = inputSettingObj.transform.Find("ChangeToKey");
                Transform ctrlTr = inputSettingObj.transform.Find("ChangeToCtrl");

                if (keyTr != null) mainKeyBtn = keyTr.GetComponent<Button>();
                if (ctrlTr != null) mainCtrlBtn = ctrlTr.GetComponent<Button>();
            }
        }

        bool isKeyboard = (_currentControlMode == ControlMode.Keyboard);

        ApplyButtonVisual(mainKeyBtn, isKeyboard);
        ApplyButtonVisual(mainCtrlBtn, !isKeyboard);
    }

    private void ApplyButtonVisual(Button btn, bool isSelected)
    {
        if (btn == null) return;

        CanvasGroup cg = btn.GetComponent<CanvasGroup>();
        if (cg == null) cg = btn.gameObject.AddComponent<CanvasGroup>();

        cg.DOKill();
        cg.DOFade(isSelected ? 1f : 0.5f, 0.2f);

        RectTransform rt = btn.GetComponent<RectTransform>();
        if (rt != null)
        {
            rt.DOKill();
            rt.DOScale(isSelected ? 1.1f : 1f, 0.2f).SetEase(Ease.OutBack);
        }
    }
}