using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using TMPro;
using System.Collections;

public class Menu_UIManager : MonoBehaviour
{
    [Header("UI 참조")]
    [SerializeField] GameObject BlinkRedPanel;
    [SerializeField] GameObject RedReady;
    [SerializeField] GameObject BlinkBluePanel;
    [SerializeField] GameObject BlueReady;
    [SerializeField] Image FadeOutPanel;
    [SerializeField] GameObject QuestionPanel;
    [SerializeField] GameObject[] GameDescriptionPanels;
    public GameObject modSelectPanel;
    [SerializeField] Button[] modButtons;
    [SerializeField] GameObject gameSelectPanel;
    [SerializeField] Button[] gameButtons;

    [Header("조작 방법 패널 확장 연출")]
    [SerializeField] RectTransform blueControlPanel;      // 1P(파랑) 패널
    [SerializeField] RectTransform redControlPanel;       // 2P(빨강) 패널
    [SerializeField] Button keyboardModeBtn;              // 키보드 조작 버튼
    [SerializeField] Button consoleModeBtn;               // 컨트롤러 조작 버튼
    [SerializeField] CanvasGroup blueKeyboardInfo;        // 1P 키보드 조작 안내 이미지
    [SerializeField] CanvasGroup blueConsoleInfo;         // 1P 컨트롤러 조작 안내 이미지
    [SerializeField] CanvasGroup redKeyboardInfo;         // 2P 키보드 조작 안내 이미지
    [SerializeField] CanvasGroup redConsoleInfo;          // 2P 컨트롤러 조작 안내 이미지
    [SerializeField] float collapsedWidth = 145f;         // 기본 가로 너비
    [SerializeField] float expandedWidth = 400f;          // 확장 시 목표 가로 너비

    [Header("상단 탭 이동 좌표 설정")]
    [SerializeField] Vector2 keyboardTabPos = new Vector2(-180f, 220f); // 펼쳐졌을 때 키보드 버튼 위치
    [SerializeField] Vector2 consoleTabPos = new Vector2(180f, 220f);   // 펼쳐졌을 때 컨트롤러 버튼 위치
    [SerializeField] float topTabScale = 0.65f;                         // 상단 탭 축소 비율

    // 조작 패널 상태 저장용
    private Vector2 initialKeyboardBtnPos;
    private Vector2 initialConsoleBtnPos;
    private bool isControlPanelExpanded = false;

    // 변수 참조 
    private int panelIndex = 0;
    private int currentModIndex = 0;
    private int currentGameIndex = 0;
    [SerializeField] Color normalColor = Color.white;
    [SerializeField] Color selectedColor = Color.black;

    // bool
    private bool isRedReadyTriggered = false;
    private bool isBlueReadyTriggered = false;
    [SerializeField] private bool isBlinking = false;
    public bool isQuestionPanelOpened = false;
    private bool isFadeOutStarted = false;

    // 모드 선택
    public bool isModSelected = false;
    public bool isGameSelected = false;
    public bool isLeftSelected = false;

    // 스크립트 참조
    private Menu_SceneManager menu_SceneManager;
    private Menu_SoundManager menu_SoundManager;

    // 패드 좌우 이동 연속 입력 방지용 쿨타임
    private float padInputCooldown = 0.25f;
    private float lastPadInputTime = 0f;

    [Header("게임 설정 패널")]
    [SerializeField] GameObject gameSettingPanel;
    public bool isGameSettingOpened = false;
    [SerializeField] Button toKoButton;
    [SerializeField] Button toJpButton;
    [SerializeField] Button toUsButton;

    [Header("혼자 하기 - 캐릭터 선택")]
    [SerializeField] GameObject charSelectPanel;
    [SerializeField] Button[] charButtons;   // 화면에 보이는 왼쪽->오른쪽 순서로 연결
    [SerializeField] MenuSide[] charSides = { MenuSide.Red, MenuSide.Blue }; // charButtons와 같은 순서
    private int currentCharIndex = 0;
    public bool isCharSelectOpened = false;
    private float lastCharPadInputTime = 0f;
    private bool isCharBackLTTriggered = false;

    [Header("메인 로고 연출")]
    [SerializeField] TMP_Text logoText;                      // 로고 TMP 텍스트
    [SerializeField] RectTransform[] logoSnowflakes;         // 양옆 눈결정 Image 오브젝트
    [SerializeField] float logoIntroStaggerDelay = 0.07f;    // 글자별 등장 간격
    [SerializeField] float logoIdleInterval = 3.5f;          // 대기 상태에서 파도타기 주기

    private Vector2[] logoCharScale = new Vector2[0];
    private float[] logoCharRot = new float[0];
    private bool logoIntroStarted = false;
    private bool logoAnimating = false;
    private Sequence logoIntroSeq;
    private Sequence logoIdleSeq;

    [Header("마우스 호버 효과")]
    [SerializeField] Button[] hoverScaleButtons;    // 호버 시 커질 버튼들 (인스펙터에서 연결)
    [SerializeField] float hoverScale = 1.1f;       // 호버 시 배율
    [SerializeField] float hoverDuration = 0.15f;   // 애니메이션 시간
    private System.Collections.Generic.Dictionary<Button, Tween> hoverTweens = new System.Collections.Generic.Dictionary<Button, Tween>();
    private System.Collections.Generic.Dictionary<Button, Vector3> hoverOriginScales = new System.Collections.Generic.Dictionary<Button, Vector3>();

    [Header("출처 안내 (? 버튼 호버)")]
    [SerializeField] Button creditsHintBtn;          // 우측 상단 "?" 버튼
    [SerializeField] GameObject creditsPanel;        // 호버하는 동안만 보일 출처 패널
    [SerializeField] float creditsFadeDuration = 0.15f;
    private CanvasGroup creditsGroup;
    private Tween creditsTween;
    private bool isCreditsShown = false;

    void Awake()
    {
        menu_SceneManager = GetComponent<Menu_SceneManager>();
        menu_SoundManager = GetComponent<Menu_SoundManager>();

        // 초기 두 버튼의 중앙 위치 각각 기억
        if (keyboardModeBtn != null)
            initialKeyboardBtnPos = keyboardModeBtn.GetComponent<RectTransform>().anchoredPosition;
        if (consoleModeBtn != null)
            initialConsoleBtnPos = consoleModeBtn.GetComponent<RectTransform>().anchoredPosition;
    }

    void Start()
    {
        // 초기 UI 세팅
        InitalUISetting();

        isBlinking = true;

        // 블링크 패널 깜빡임 
        VisibleBlinkPanel();

        if (toKoButton != null) toKoButton.onClick.AddListener(() => ChangeLanguage("ko-KR"));
        if (toJpButton != null) toJpButton.onClick.AddListener(() => ChangeLanguage("ja-JP"));
        if (toUsButton != null) toUsButton.onClick.AddListener(() => ChangeLanguage("en-US"));

        // 마우스 호버 효과 등록
        SetupHoverScale();

        // 출처 안내(? 버튼) 등록
        SetupCreditsHint();
    }

    #region 출처 안내 (? 버튼 호버 -> 패널 표시)
    private void SetupCreditsHint()
    {
        if (creditsPanel != null)
        {
            // 패널이 마우스 이벤트를 가로채면 Exit/Enter가 반복되어 깜빡이므로 레이캐스트 차단
            creditsGroup = creditsPanel.GetComponent<CanvasGroup>();
            if (creditsGroup == null) creditsGroup = creditsPanel.AddComponent<CanvasGroup>();
            creditsGroup.blocksRaycasts = false;
            creditsGroup.interactable = false;
            creditsGroup.alpha = 0f;

            creditsPanel.SetActive(false);
        }

        if (creditsHintBtn == null || creditsPanel == null) return;

        UnityEngine.EventSystems.EventTrigger trigger = creditsHintBtn.GetComponent<UnityEngine.EventSystems.EventTrigger>();
        if (trigger == null) trigger = creditsHintBtn.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();

        var enter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
        enter.callback.AddListener((data) => ShowCredits());
        trigger.triggers.Add(enter);

        var exit = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
        exit.callback.AddListener((data) => HideCredits());
        trigger.triggers.Add(exit);
    }

    // 다른 패널이 열려 있거나 커서가 숨겨진 상태에서는 표시하지 않음
    private bool IsCreditsBlocked()
    {
        return isQuestionPanelOpened || isGameSettingOpened || isCharSelectOpened || !Cursor.visible;
    }

    private void ShowCredits()
    {
        if (creditsPanel == null || creditsGroup == null) return;
        if (IsCreditsBlocked()) return;

        isCreditsShown = true;

        if (creditsTween != null) creditsTween.Kill();
        creditsPanel.SetActive(true);
        creditsTween = creditsGroup.DOFade(1f, creditsFadeDuration).SetUpdate(true);
    }

    private void HideCredits()
    {
        if (creditsPanel == null || creditsGroup == null) return;

        isCreditsShown = false;

        if (creditsTween != null) creditsTween.Kill();
        creditsTween = creditsGroup.DOFade(0f, creditsFadeDuration)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                // 페이드 중에 다시 호버했다면 끄지 않음
                if (!isCreditsShown && creditsPanel != null) creditsPanel.SetActive(false);
            });
    }

    // 호버 중에 다른 패널이 열리거나 커서가 숨겨지면(PointerExit가 안 올 수 있음) 즉시 닫음
    private void UpdateCreditsHint()
    {
        if (!isCreditsShown) return;
        if (IsCreditsBlocked()) HideCredits();
    }
    #endregion

    #region 마우스 호버 효과 (살짝 커짐)
    private void SetupHoverScale()
    {
        if (hoverScaleButtons == null) return;

        foreach (Button btn in hoverScaleButtons)
        {
            if (btn == null) continue;

            hoverOriginScales[btn] = btn.transform.localScale;

            UnityEngine.EventSystems.EventTrigger trigger = btn.GetComponent<UnityEngine.EventSystems.EventTrigger>();
            if (trigger == null) trigger = btn.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();

            Button target = btn; // 클로저용 복사

            // 마우스 올림
            var enter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
            enter.callback.AddListener((data) => PlayHoverScale(target, true));
            trigger.triggers.Add(enter);

            // 마우스 벗어남
            var exit = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
            exit.callback.AddListener((data) => PlayHoverScale(target, false));
            trigger.triggers.Add(exit);
        }
    }

    private void PlayHoverScale(Button btn, bool isHover)
    {
        if (btn == null || !btn.interactable) return;

        // 이 효과가 만든 트윈만 정리 (다른 연출의 트윈은 건드리지 않음)
        if (hoverTweens.TryGetValue(btn, out Tween old) && old != null) old.Kill();

        Vector3 origin = hoverOriginScales.ContainsKey(btn) ? hoverOriginScales[btn] : Vector3.one;
        Vector3 target = isHover ? origin * hoverScale : origin;

        hoverTweens[btn] = btn.transform.DOScale(target, hoverDuration)
                              .SetEase(isHover ? Ease.OutBack : Ease.OutQuad)
                              .SetUpdate(true);
    }
    #endregion

    void Update()
    {
        UpdateMenuPlayerState();
        HandleGameSettingInput();
        UpdateCreditsHint();
    }

    void LateUpdate()
    {
        UpdateLogo();
    }

    void OnDestroy()
    {
        if (logoIntroSeq != null) logoIntroSeq.Kill();
        if (logoIdleSeq != null) logoIdleSeq.Kill();
        if (creditsTween != null) creditsTween.Kill();

        if (logoSnowflakes != null)
        {
            foreach (var flake in logoSnowflakes)
            {
                if (flake != null) flake.DOKill();
            }
        }
    }

    #region 메인 로고 연출
    private void UpdateLogo()
    {
        if (logoText == null) return;

        // 로컬라이제이션 등으로 텍스트가 늦게 들어와도, 글자가 생기는 순간 연출 시작
        if (!logoIntroStarted)
        {
            logoText.ForceMeshUpdate();
            int count = logoText.textInfo.characterCount;
            if (count <= 0) return;

            logoIntroStarted = true;
            ResizeLogoArrays(count);
            PlayLogoIntro(count);
        }

        if (!logoAnimating) return;
        ApplyLogoVertices();
    }

    // 글자 수가 바뀌면(언어 전환 등) 배열 크기를 맞춤 (새 글자는 기본 상태)
    private void ResizeLogoArrays(int count)
    {
        Vector2[] newScale = new Vector2[count];
        float[] newRot = new float[count];

        for (int i = 0; i < count; i++)
        {
            newScale[i] = i < logoCharScale.Length ? logoCharScale[i] : Vector2.one;
            newRot[i] = i < logoCharRot.Length ? logoCharRot[i] : 0f;
        }

        logoCharScale = newScale;
        logoCharRot = newRot;
    }

    private Vector2 GetLogoScale(int i) { return i < logoCharScale.Length ? logoCharScale[i] : Vector2.one; }
    private void SetLogoScale(int i, Vector2 v) { if (i < logoCharScale.Length) logoCharScale[i] = v; }
    private float GetLogoRot(int i) { return i < logoCharRot.Length ? logoCharRot[i] : 0f; }
    private void SetLogoRot(int i, float v) { if (i < logoCharRot.Length) logoCharRot[i] = v; }

    private void PlayLogoIntro(int charCount)
    {
        logoAnimating = true;
        logoIntroSeq = DOTween.Sequence();

        // 1. 글자 하나씩 쫀득하게 등장
        for (int i = 0; i < charCount; i++)
        {
            int index = i;
            logoCharScale[index] = Vector2.zero;
            logoCharRot[index] = Random.Range(-15f, 15f);

            float delay = index * logoIntroStaggerDelay;

            logoIntroSeq.Insert(delay, DOTween.To(
                () => GetLogoScale(index),
                x => SetLogoScale(index, x),
                Vector2.one,
                0.45f
            ).SetEase(Ease.OutBack));

            logoIntroSeq.Insert(delay, DOTween.To(
                () => GetLogoRot(index),
                x => SetLogoRot(index, x),
                0f,
                0.45f
            ).SetEase(Ease.OutBack));
        }

        // 2. 글자가 다 뜰 때쯤 양옆 눈결정 이미지가 '팝!' 하고 등장 + 무한 회전
        float flakeAppearTime = charCount * logoIntroStaggerDelay + 0.05f;
        if (logoSnowflakes != null)
        {
            for (int i = 0; i < logoSnowflakes.Length; i++)
            {
                if (logoSnowflakes[i] == null) continue;

                RectTransform flake = logoSnowflakes[i];
                flake.localScale = Vector3.zero;

                // 팝! 하고 커지기
                logoIntroSeq.Insert(flakeAppearTime, flake.DOScale(1f, 0.4f).SetEase(Ease.OutBack));

                // 왼쪽(짝수)은 시계 방향, 오른쪽(홀수)은 반시계 방향으로 천천히 회전
                float dir = (i % 2 == 0) ? -360f : 360f;
                float rotDuration = (i % 2 == 0) ? 16f : 20f;

                flake.DORotate(new Vector3(0, 0, dir), rotDuration, RotateMode.FastBeyond360)
                    .SetEase(Ease.Linear)
                    .SetLoops(-1, LoopType.Restart);
            }
        }

        // 3. 등장 완료 후 대기(Idle) 루프 시작
        logoIntroSeq.OnComplete(() => StartLogoIdleLoop(charCount));
    }

    private void StartLogoIdleLoop(int charCount)
    {
        logoIdleSeq = DOTween.Sequence();
        logoIdleSeq.AppendInterval(logoIdleInterval);

        for (int i = 0; i < charCount; i++)
        {
            int index = i;
            float delay = logoIdleInterval + (index * 0.05f);

            logoIdleSeq.Insert(delay, DOTween.To(
                () => GetLogoScale(index),
                x => SetLogoScale(index, x),
                new Vector2(1.18f, 0.85f),
                0.12f
            ).SetEase(Ease.OutQuad));

            logoIdleSeq.Insert(delay + 0.12f, DOTween.To(
                () => GetLogoScale(index),
                x => SetLogoScale(index, x),
                Vector2.one,
                0.35f
            ).SetEase(Ease.OutElastic));
        }

        // 파도타기 끝날 때 눈결정도 살짝 펌핑
        if (logoSnowflakes != null)
        {
            for (int i = 0; i < logoSnowflakes.Length; i++)
            {
                if (logoSnowflakes[i] == null) continue;
                float flakeDelay = logoIdleInterval + (charCount * 0.05f);
                logoIdleSeq.Insert(flakeDelay, logoSnowflakes[i].DOPunchScale(new Vector3(0.2f, 0.2f, 0f), 0.35f, 4, 0.5f));
            }
        }

        logoIdleSeq.SetLoops(-1);
    }

    private void ApplyLogoVertices()
    {
        logoText.ForceMeshUpdate();
        TMP_TextInfo textInfo = logoText.textInfo;

        // 언어 전환 등으로 글자 수가 달라졌으면 배열 크기 맞춤
        if (textInfo.characterCount != logoCharScale.Length)
            ResizeLogoArrays(textInfo.characterCount);

        for (int i = 0; i < textInfo.characterCount; i++)
        {
            TMP_CharacterInfo charInfo = textInfo.characterInfo[i];
            if (!charInfo.isVisible) continue;

            int materialIndex = charInfo.materialReferenceIndex;
            int vertexIndex = charInfo.vertexIndex;

            Vector3[] vertices = textInfo.meshInfo[materialIndex].vertices;
            Vector3 charMidBaseline = (vertices[vertexIndex + 0] + vertices[vertexIndex + 2]) / 2f;

            Matrix4x4 matrix = Matrix4x4.TRS(
                Vector3.zero,
                Quaternion.Euler(0, 0, logoCharRot[i]),
                new Vector3(logoCharScale[i].x, logoCharScale[i].y, 1f)
            );

            for (int j = 0; j < 4; j++)
            {
                Vector3 offset = vertices[vertexIndex + j] - charMidBaseline;
                vertices[vertexIndex + j] = matrix.MultiplyPoint3x4(offset) + charMidBaseline;
            }
        }

        logoText.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
    }
    #endregion

    #region 초기 UI 세팅
    private void InitalUISetting()
    {
        if (charSelectPanel != null) charSelectPanel.SetActive(false);
        if (gameSettingPanel != null) gameSettingPanel.SetActive(false);

        // 각 플레이어 레디 아이콘 비활성화 
        RedReady.gameObject.SetActive(false);
        BlueReady.gameObject.SetActive(false);

        // 비활성화(질문/페이드 아웃)
        QuestionPanel.SetActive(false);
        FadeOutPanel.gameObject.SetActive(false);
    }
    #endregion

    #region 블링크 패널 깜박임
    void VisibleBlinkPanel()
    {
        if (!isBlinking || (menu_SceneManager.isRedReady && menu_SceneManager.isBlueReady))
            return;

        // 이미 Ready 상태가 아닌 플레이어의 패널만 켜줌
        if (!menu_SceneManager.isRedReady) BlinkRedPanel.SetActive(true);
        if (!menu_SceneManager.isBlueReady) BlinkBluePanel.SetActive(true);

        StartCoroutine(UnvisibleBlinkPanel());
    }

    IEnumerator UnvisibleBlinkPanel()
    {
        yield return new WaitForSeconds(1f);

        // 꺼줄 때도 안전하게 세팅
        BlinkRedPanel.SetActive(false);
        BlinkBluePanel.SetActive(false);

        yield return new WaitForSeconds(1f);

        // 다시 조건 체크 후 재귀 호출
        if (isBlinking && !(menu_SceneManager.isRedReady && menu_SceneManager.isBlueReady))
        {
            VisibleBlinkPanel();
        }
    }
    #endregion

    #region 업데이트 
    void UpdateMenuPlayerState()
    {
        if (menu_SceneManager.isRedReady && !isRedReadyTriggered)
        {
            isRedReadyTriggered = true; // 플래그 잠금

            // 블링크 패널 비활성화
            BlinkRedPanel.SetActive(false);

            // 레디 아이콘 활성화
            if (RedReady != null)
            {
                RectTransform rectTransform = RedReady.GetComponent<RectTransform>();
                if (rectTransform != null)
                {
                    rectTransform.localScale = Vector3.zero;

                    // 활성화 
                    RedReady.gameObject.SetActive(true);

                    // 애니메이션 
                    rectTransform.DOScale(1f, 0.8f).SetEase(Ease.OutBack);
                }
            }

            // 사운드 재생
            menu_SoundManager.PlayReadyClip(0);
        }

        if (menu_SceneManager.isBlueReady && !isBlueReadyTriggered)
        {
            isBlueReadyTriggered = true; // 플래그 잠금

            // 블링크 패널 비활성화
            BlinkBluePanel.SetActive(false);

            // 레디 아이콘 활성화
            if (BlueReady != null)
            {
                RectTransform rectTransform = BlueReady.GetComponent<RectTransform>();
                if (rectTransform != null)
                {
                    rectTransform.localScale = Vector3.zero;

                    // 활성화 
                    BlueReady.gameObject.SetActive(true);

                    // 애니메이션 
                    rectTransform.DOScale(1f, 0.8f).SetEase(Ease.OutBack);
                }
            }

            // 사운드 재생
            menu_SoundManager.PlayReadyClip(1);
        }
    }
    #endregion

    #region 질문 패널 
    public void ToggleQuestionPanel()
    {
        if (QuestionPanel != null)
        {
            QuestionPanel.SetActive(!QuestionPanel.activeSelf);

            isQuestionPanelOpened = QuestionPanel.activeSelf;
        }

        if (QuestionPanel.activeSelf)
        {
            panelIndex = 0;

            for (int i = 0; i < GameDescriptionPanels.Length; i++)
            {
                if (GameDescriptionPanels[i] != null)
                {
                    GameDescriptionPanels[i].SetActive(i == 0);
                }
            }

            // ★ 패널 열 때마다 조작 안내 패널도 145px 초기 상태로 리셋
            ResetControlGuidePanel();
        }

        // 효과음
        menu_SoundManager.PlayBtnClip();
    }

    public void NextPanel()
    {
        int nextIndex = (panelIndex + 1) % GameDescriptionPanels.Length;
        SwitchPanel(nextIndex);

        // 효과음
        menu_SoundManager.PlayBtnClip();
    }

    public void PrevPanel()
    {
        int prevIndex = (panelIndex - 1 + GameDescriptionPanels.Length) % GameDescriptionPanels.Length;
        SwitchPanel(prevIndex);

        // 효과음
        menu_SoundManager.PlayBtnClip();
    }

    public void SwitchPanel(int newIndex)
    {
        // [기존 일반 전환]
        GameDescriptionPanels[panelIndex].SetActive(false);
        panelIndex = newIndex;
        GameObject targetObj = GameDescriptionPanels[panelIndex];
        targetObj.SetActive(true);

        // 페이지 넘어갈 때마다 조작 패널 상태 초기화
        ResetControlGuidePanel();
    }
    #endregion

    #region 게임 설정 패널
    // GameSetting 버튼 OnClick 연결용
    public void OpenGameSetting()
    {
        if (gameSettingPanel == null || isGameSettingOpened) return;
        if (isQuestionPanelOpened || isCharSelectOpened) return;

        isGameSettingOpened = true;
        gameSettingPanel.SetActive(true);

        // 켠 뒤에 호출해야 InputSetting을 Find로 찾아 강조 표시가 적용됨
        if (Global_Master.Instance != null) Global_Master.Instance.UpdateControlModeUI();

        menu_SoundManager.PlayBtnClip();
    }

    // 닫기 버튼 OnClick 연결용 (Esc / LT로도 닫힘)
    public void CloseGameSetting()
    {
        if (gameSettingPanel == null || !isGameSettingOpened) return;

        isGameSettingOpened = false;
        gameSettingPanel.SetActive(false);

        menu_SoundManager.PlayBtnClip();
    }

    private bool isSettingLTTriggered = false;

    private void HandleGameSettingInput()
    {
        if (!isGameSettingOpened) return;

        bool back = Input.GetKeyDown(KeyCode.Escape);

        float blueLT = Input.GetAxisRaw("LT_Blue_Pad");
        float redLT = Input.GetAxisRaw("LT_Red_Pad");
        if ((blueLT > 0.5f || redLT > 0.5f) && !isSettingLTTriggered)
        {
            isSettingLTTriggered = true;
            back = true;
        }
        else if (blueLT <= 0.1f && redLT <= 0.1f)
        {
            isSettingLTTriggered = false;
        }

        if (back) CloseGameSetting();
    }

    private void ChangeLanguage(string code)
    {
        if (Global_LanguageManager.Instance != null)
            Global_LanguageManager.Instance.OnClickChangeLanguage(code);
        menu_SoundManager.PlayBtnClip();
    }
    #endregion

    #region 조작 방법 패널 연출 (145 -> 400 확장 및 상단 탭 전환)
    // [키보드 조작] 버튼 OnClick 연결용
    public void OnClickKeyboardControlBtn()
    {
        if (Global_Master.Instance != null)
            Global_Master.Instance.SetControlModeByIndex(0);

        menu_SoundManager.PlayBtnClip();
        SelectControlModeUI(isKeyboard: true);
    }

    // [컨트롤러 조작] 버튼 OnClick 연결용
    public void OnClickConsoleControlBtn()
    {
        if (Global_Master.Instance != null)
            Global_Master.Instance.SetControlModeByIndex(1);

        menu_SoundManager.PlayBtnClip();
        SelectControlModeUI(isKeyboard: false);
    }

    private void SelectControlModeUI(bool isKeyboard)
    {
        // 1. 선택된 탭은 100% 선명, 반대 탭은 50% 반투명
        UpdateControlTabVisual(isKeyboard);

        // 2. 이미 펼쳐진 상태라면 패널은 유지하고 내부 조작법 이미지만 즉시 전환
        if (isControlPanelExpanded)
        {
            SwitchControlInfoContent(isKeyboard);
            return;
        }

        isControlPanelExpanded = true;

        // 4. 두 버튼을 각각 상단 좌/우 탭 위치로 이동 및 축소
        MoveButtonToTab(keyboardModeBtn, keyboardTabPos);
        MoveButtonToTab(consoleModeBtn, consoleTabPos);

        // 5. 양옆 1P(파랑), 2P(빨강) 패널 가로 145 -> 400 확장
        HideAllControlInfos();

        if (blueControlPanel != null)
        {
            blueControlPanel.DOKill();
            blueControlPanel.DOSizeDelta(new Vector2(expandedWidth, blueControlPanel.sizeDelta.y), 0.4f).SetEase(Ease.OutQuart);
        }

        if (redControlPanel != null)
        {
            redControlPanel.DOKill();
            redControlPanel.DOSizeDelta(new Vector2(expandedWidth, redControlPanel.sizeDelta.y), 0.4f).SetEase(Ease.OutQuart)
                .OnComplete(() =>
                {
                    // 확장이 끝나면 선택된 모드의 조작법 이미지 페이드 인
                    SwitchControlInfoContent(isKeyboard);
                });
        }
    }

    private void MoveButtonToTab(Button btn, Vector2 targetPos)
    {
        if (btn == null) return;
        RectTransform rt = btn.GetComponent<RectTransform>();
        if (rt != null)
        {
            rt.DOKill();
            rt.DOAnchorPos(targetPos, 0.35f).SetEase(Ease.OutQuart);
            rt.DOScale(topTabScale, 0.35f).SetEase(Ease.OutQuart);
        }
    }
    private void SwitchControlInfoContent(bool isKeyboard)
    {
        HideAllControlInfos();
        if (isKeyboard)
        {
            FadeInInfo(blueKeyboardInfo);
            FadeInInfo(redKeyboardInfo);
        }
        else
        {
            FadeInInfo(blueConsoleInfo);
            FadeInInfo(redConsoleInfo);
        }
    }
    private void UpdateControlTabVisual(bool isKeyboard)
    {
        SetButtonAlpha(keyboardModeBtn, isKeyboard ? 1f : 0.5f);
        SetButtonAlpha(consoleModeBtn, isKeyboard ? 0.5f : 1f);
    }
    private void SetButtonAlpha(Button btn, float alpha)
    {
        if (btn == null) return;
        CanvasGroup cg = btn.GetComponent<CanvasGroup>();
        if (cg == null) cg = btn.gameObject.AddComponent<CanvasGroup>();
        cg.DOKill();
        cg.DOFade(alpha, 0.2f);
    }
    private void FadeInInfo(CanvasGroup target)
    {
        if (target == null) return;
        target.gameObject.SetActive(true);
        target.alpha = 0f;
        target.DOFade(1f, 0.25f);
    }
    private void HideAllControlInfos()
    {
        CanvasGroup[] infos = { blueKeyboardInfo, blueConsoleInfo, redKeyboardInfo, redConsoleInfo };
        foreach (var info in infos)
        {
            if (info != null)
            {
                info.DOKill();
                info.alpha = 0f;
                info.gameObject.SetActive(false);
            }
        }
    }
    public void ResetControlGuidePanel()
    {
        isControlPanelExpanded = false;
        HideAllControlInfos();
        // 패널 가로 너비 145로 복구
        if (blueControlPanel != null)
        {
            blueControlPanel.DOKill();
            blueControlPanel.sizeDelta = new Vector2(collapsedWidth, blueControlPanel.sizeDelta.y);
        }
        if (redControlPanel != null)
        {
            redControlPanel.DOKill();
            redControlPanel.sizeDelta = new Vector2(collapsedWidth, redControlPanel.sizeDelta.y);
        }
        // 두 버튼을 원래 중앙 위치와 크기(1.0)로 복구
        if (keyboardModeBtn != null)
        {
            RectTransform rt = keyboardModeBtn.GetComponent<RectTransform>();
            rt.DOKill();
            rt.anchoredPosition = initialKeyboardBtnPos;
            rt.localScale = Vector3.one;
        }
        if (consoleModeBtn != null)
        {
            RectTransform rt = consoleModeBtn.GetComponent<RectTransform>();
            rt.DOKill();
            rt.anchoredPosition = initialConsoleBtnPos;
            rt.localScale = Vector3.one;
        }
        // 버튼 투명도 100%로 복구
        SetButtonAlpha(keyboardModeBtn, 1f);
        SetButtonAlpha(consoleModeBtn, 1f);
    }
    #endregion
    #region 선택(모드/게임)
    public void VisibleModSelectPanel()
    {
        Debug.Log("모드 선택 창이 열렸습니다.");
        modSelectPanel.SetActive(true);
        MouseEvent.Instance.HideCursor();
        // 첫 진입 0번째 선택된 상태로
        SelectedEffect(true, 0);
    }
    private void VisibleGameSelectPanel()
    {
        modSelectPanel.SetActive(false);
        gameSelectPanel.SetActive(true);
        // 게임 기본 선택 상태
        SelectedEffect(false, 2);
    }
    public void BackToModSelect()
    {
        // 페이드 중에는 모드 선택창으로 되돌아가지 않음
        if (isFadeOutStarted) return;

        Debug.Log("게임 선택 취소 -> 모드 선택 창으로");
        // 플래그 초기화
        isModSelected = false;
        // 패널 온오프 구조 변경
        gameSelectPanel.SetActive(false);
        modSelectPanel.SetActive(true);
        // 기존 게임 버튼 선택 이펙트 초기화
        DeselectAllModButtons(false);
        // 모든 선택 창 0번째 포커스
        SelectedEffect(true, 0);
    }
    private void SelectedEffect(bool isMod, int selectedIndex)
    {
        // 기존 포커스 해제
        if (UnityEngine.EventSystems.EventSystem.current != null)
        {
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }
        Button[] targetButtons = isMod ? modButtons : gameButtons;
        int currentIndex = Mathf.Clamp(selectedIndex, 0, targetButtons.Length - 1);
        if (isMod) currentModIndex = currentIndex;
        else currentGameIndex = currentIndex;
        for (int i = 0; i < targetButtons.Length; i++)
        {
            if (targetButtons[i] == null) continue;
            bool isSelected = (i == currentIndex);
            // 1. CanvasGroup을 이용한 버튼 전체(배경 + 텍스트 + 자식 이미지) 투명도 조절
            CanvasGroup canvasGroup = targetButtons[i].GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = targetButtons[i].gameObject.AddComponent<CanvasGroup>();
            }
            canvasGroup.DOKill();
            float targetAlpha = isSelected ? 1f : 0.5f;
            canvasGroup.DOFade(targetAlpha, 0.2f);
            // 2. 크기 애니메이션 (선택: 1.2배, 비선택: 1.0배)
            RectTransform rectTransform = targetButtons[i].GetComponent<RectTransform>();

            if (rectTransform != null)
            {
                rectTransform.DOKill();
                float targetScale = isSelected ? 1.2f : 1f;
                rectTransform.DOScale(targetScale, 0.2f).SetEase(Ease.OutBack);
            }
            if (isSelected)
            {
                targetButtons[i].Select();
            }
        }
    }
    public void InputToSelectMod(bool isMod)
    {
        // 모드/게임 확정 후 페이드 중에는 추가 입력 무시 (isIndivisual 값이 바뀌는 것 방지)
        if (isFadeOutStarted) return;

        bool isConsoleMode = (Global_Master.Instance != null && Global_Master.Instance.currentControlMode == ControlMode.Console);
        bool leftInput = false;
        bool rightInput = false;
        bool submitInput = false;
        if (isConsoleMode)
        {
            // 1. 패드 좌/우 축 입력 확인 (1P 블루 + 2P 레드 통합)
            float blueH = Input.GetAxisRaw("Horizontal_Blue_Pad");
            float redH = Input.GetAxisRaw("Horizontal_Red_Pad");
            // 쿨타임이 지났을 때만 스틱 입력 인정 (광속 이동 방지)
            if (Time.time - lastPadInputTime >= padInputCooldown)
            {
                if (blueH < -0.5f || redH < -0.5f)
                {
                    leftInput = true;
                    lastPadInputTime = Time.time;
                }
                else if (blueH > 0.5f || redH > 0.5f)
                {
                    rightInput = true;
                    lastPadInputTime = Time.time;
                }
            }
            // 스틱을 중립(0)으로 되돌리면 즉시 다음 입력 가능하게 초기화
            if (Mathf.Abs(blueH) < 0.2f && Mathf.Abs(redH) < 0.2f)
            {
                lastPadInputTime = 0f;
            }
            // 2. 연결 순서가 보정된 1P, 2P의 X버튼 입력 확인
            if (Global_Master.Instance != null)
            {
                submitInput = Global_Master.Instance.GetPadXButtonDown(0) || Global_Master.Instance.GetPadXButtonDown(1);
            }
        }
        else
        {
            // 기존 키보드 입력
            leftInput = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
            rightInput = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);
            submitInput = Input.GetKeyDown(KeyCode.Return);
        }
        // 왼
        if (leftInput)
        {
            if (isMod)
            {
                int nextIndex = currentModIndex - 1;
                if (nextIndex < 0) nextIndex = modButtons.Length - 1;
                SelectedEffect(true, nextIndex);
            }
            else
            {
                int nextIndex = currentGameIndex - 1;
                if (nextIndex < 0) nextIndex = gameButtons.Length - 1;
                SelectedEffect(false, nextIndex);
            }
            menu_SoundManager.PlayBtnClip();
        }
        // 오
        if (rightInput)
        {
            if (isMod)
            {
                int nextIndex = currentModIndex + 1;
                if (nextIndex >= modButtons.Length) nextIndex = 0;
                SelectedEffect(true, nextIndex);
            }
            else
            {
                int nextIndex = currentGameIndex + 1;
                if (nextIndex >= gameButtons.Length) nextIndex = 0;
                SelectedEffect(false, nextIndex);
            }
            menu_SoundManager.PlayBtnClip();
        }
        // 확정
        if (submitInput)
        {
            if (isMod) // 1단계: 모드 선택창에서 확인을 눌렀을 때
            {
                DeselectAllModButtons(true);
                if (currentModIndex == 0) // [개별 모드]
                {
                    Debug.Log("개별 모드 선택 완료 -> 게임 선택 패널 오픈");
                    isModSelected = true;
                    modSelectPanel.SetActive(false);
                    gameSelectPanel.SetActive(true);
                    SelectedEffect(false, 0);
                }
                else if (currentModIndex == 1) // [랜덤 모드]
                {
                    Debug.Log("랜덤 모드 선택 완료 -> 페이드 후 바로 Map으로 전환");
                    isModSelected = true;
                    modSelectPanel.SetActive(false);
                    Global_DirectionManager.Instance.isIndivisual = false;
                    StartCoroutine(FadeOutAndStart(true, 0.5f, 1));
                }
                else // [협동 모드]
                {
                    Debug.Log("협력 모드 선택 완료 -> 페이드 후 바로 Map으로 전환");
                    isModSelected = true;
                    modSelectPanel.SetActive(false);
                    StartCoroutine(FadeOutAndStart(true, 0.5f, 2));
                }
                menu_SoundManager.PlayBtnClip();
            }
            else // 2단계: 게임(맵) 선택창에서 확인을 눌렀을 때
            {
                Debug.Log($"게임 확정: {currentGameIndex}번 선택됨. 페이드 후 로딩씬 이동");
                isGameSelected = true;
                gameSelectPanel.SetActive(false);
                Global_DirectionManager.Instance.isIndivisual = true;
                StartCoroutine(FadeOutAndStart(false, 0.5f, currentGameIndex));
                menu_SoundManager.PlayGameNameClip(currentGameIndex);
            }
        }
    }
    private void DeselectAllModButtons(bool isMod)
    {
        if (UnityEngine.EventSystems.EventSystem.current != null)
        {
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }
        Button[] targetButtons = isMod ? modButtons : gameButtons;
        for (int i = 0; i < targetButtons.Length; i++)
        {
            if (targetButtons[i] == null) continue;
            CanvasGroup canvasGroup = targetButtons[i].GetComponent<CanvasGroup>();
            if (canvasGroup != null)
            {
                canvasGroup.DOKill();
                canvasGroup.alpha = 1f;
            }
            RectTransform rectTransform = targetButtons[i].GetComponent<RectTransform>();
            if (rectTransform != null)
            {
                rectTransform.DOKill();
                rectTransform.localScale = Vector3.one;
            }
        }
    }
    #endregion

    #region 혼자 하기 - 캐릭터 선택
    public void OpenCharacterSelect()
    {
        Debug.Log("혼자 하기 선택 -> 캐릭터 선택 패널 오픈");

        isCharSelectOpened = true;
        charSelectPanel.SetActive(true);

        if (MouseEvent.Instance != null) MouseEvent.Instance.HideCursor();

        SelectedCharEffect(0);
        menu_SoundManager.PlayBtnClip();

        // "플레이할 캐릭터를 선택해" 안내 음성
        menu_SoundManager.PlayCharSelectVoiceClip();
    }

    private void CloseCharacterSelect()
    {
        isCharSelectOpened = false;
        charSelectPanel.SetActive(false);
    }

    public void InputToSelectCharacter()
    {
        bool isConsoleMode = (Global_Master.Instance != null && Global_Master.Instance.currentControlMode == ControlMode.Console);
        bool leftInput = false, rightInput = false, submitInput = false, backInput = false;

        if (isConsoleMode)
        {
            float blueH = Input.GetAxisRaw("Horizontal_Blue_Pad");
            float redH = Input.GetAxisRaw("Horizontal_Red_Pad");

            if (Time.time - lastCharPadInputTime >= padInputCooldown)
            {
                if (blueH < -0.5f || redH < -0.5f) { leftInput = true; lastCharPadInputTime = Time.time; }
                else if (blueH > 0.5f || redH > 0.5f) { rightInput = true; lastCharPadInputTime = Time.time; }
            }
            if (Mathf.Abs(blueH) < 0.2f && Mathf.Abs(redH) < 0.2f) lastCharPadInputTime = 0f;

            if (Global_Master.Instance != null)
            {
                submitInput = Global_Master.Instance.GetPadXButtonDown(0) || Global_Master.Instance.GetPadXButtonDown(1);
            }

            // LT로 뒤로 가기 (한 번만 인식)
            float blueLT = Input.GetAxisRaw("LT_Blue_Pad");
            float redLT = Input.GetAxisRaw("LT_Red_Pad");
            if ((blueLT > 0.5f || redLT > 0.5f) && !isCharBackLTTriggered)
            {
                isCharBackLTTriggered = true;
                backInput = true;
            }
            else if (blueLT <= 0.1f && redLT <= 0.1f)
            {
                isCharBackLTTriggered = false;
            }
        }
        else
        {
            leftInput = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
            rightInput = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);
            submitInput = Input.GetKeyDown(KeyCode.Return);
            backInput = Input.GetKeyDown(KeyCode.Escape);
        }

        // 뒤로 가기 -> 레디 대기 화면으로
        if (backInput)
        {
            DeselectAllCharButtons();
            CloseCharacterSelect();
            menu_SoundManager.PlayBtnClip();

            // 캐릭터 선택창을 열 때 숨긴 마우스 포인터를 메인 화면으로 돌아오면서 다시 표시
            if (MouseEvent.Instance != null) MouseEvent.Instance.ShowCursor();
            return;
        }

        if (leftInput)
        {
            int next = currentCharIndex - 1;
            if (next < 0) next = charButtons.Length - 1;
            SelectedCharEffect(next);
            menu_SoundManager.PlayBtnClip();
        }
        if (rightInput)
        {
            int next = currentCharIndex + 1;
            if (next >= charButtons.Length) next = 0;
            SelectedCharEffect(next);
            menu_SoundManager.PlayBtnClip();
        }

        // 확정 -> 혼자 하기 시작
        if (submitInput)
        {
            MenuSide chosen = charSides[currentCharIndex];
            Debug.Log("캐릭터 선택: " + chosen);

            DeselectAllCharButtons();
            CloseCharacterSelect();
            menu_SoundManager.PlayBtnClip();

            menu_SceneManager.StartSinglePlay(chosen);
        }
    }

    private void SelectedCharEffect(int selectedIndex)
    {
        if (UnityEngine.EventSystems.EventSystem.current != null)
        {
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }

        currentCharIndex = Mathf.Clamp(selectedIndex, 0, charButtons.Length - 1);

        for (int i = 0; i < charButtons.Length; i++)
        {
            if (charButtons[i] == null) continue;
            bool isSelected = (i == currentCharIndex);

            CanvasGroup cg = charButtons[i].GetComponent<CanvasGroup>();
            if (cg == null) cg = charButtons[i].gameObject.AddComponent<CanvasGroup>();
            cg.DOKill();
            cg.DOFade(isSelected ? 1f : 0.5f, 0.2f);

            RectTransform rt = charButtons[i].GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.DOKill();
                rt.DOScale(isSelected ? 1.2f : 1f, 0.2f).SetEase(Ease.OutBack);
            }

            if (isSelected) charButtons[i].Select();
        }
    }

    private void DeselectAllCharButtons()
    {
        if (UnityEngine.EventSystems.EventSystem.current != null)
        {
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }
        for (int i = 0; i < charButtons.Length; i++)
        {
            if (charButtons[i] == null) continue;
            CanvasGroup cg = charButtons[i].GetComponent<CanvasGroup>();
            if (cg != null) { cg.DOKill(); cg.alpha = 1f; }
            RectTransform rt = charButtons[i].GetComponent<RectTransform>();
            if (rt != null) { rt.DOKill(); rt.localScale = Vector3.one; }
        }
    }
    #endregion

    // 페이드 아웃 효과
    public IEnumerator FadeOutAndStart(bool isMod, float waitTime, int index)
    {
        if (isFadeOutStarted) yield break;
        isFadeOutStarted = true;
        // 레디 아이콘 업데이트 기달
        yield return new WaitForSeconds(waitTime);
        FadeOutPanel.gameObject.SetActive(true);
        FadeOutPanel.color = new Color(0, 0, 0, 0);
        FadeOutPanel.DOFade(1, 1f)
        .OnComplete(() =>
        {
            FadeOutPanel.gameObject.SetActive(false);
            // 효과 이후 게임 시작
            menu_SceneManager.StartGame(isMod, index);
        });
    }
}