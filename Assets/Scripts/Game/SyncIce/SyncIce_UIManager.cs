using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using System.Collections;
using DG.Tweening;

public class SyncIce_UIManager : MonoBehaviour
{
    public static SyncIce_UIManager Instance;

    [Header("메인 게임 참조")]
    public GridBlockTest gameController;

    [Header("2D UI & 도안 박스 연결")]
    public GameObject doingGameUI;
    public GameObject endGameUI;
    public RectTransform gridPanel2D;
    public RectTransform leftBlueprintBox;
    public RectTransform rightBlueprintBox;
    public GameObject blueprintCellPrefab;
    public GameObject menuPanel;

    [Header("플레이어 패널 전체 (턴 시각 피드백)")]
    public GameObject p1Panel;
    public GameObject p2Panel;
    [Range(0f, 1f)] public float inactiveAlpha = 0.35f;

    [Header("UI 안내 & 결과 텍스트 (TMP)")]
    public TextMeshProUGUI p1LeftText;
    public TextMeshProUGUI p1RightText;
    public TextMeshProUGUI p1DownText;
    public TextMeshProUGUI p2LeftText;
    public TextMeshProUGUI p2RightText;
    public TextMeshProUGUI p2DownText;
    public TextMeshProUGUI selectText;
    public TextMeshProUGUI resultText;
    public TextMeshProUGUI remainingTimeText;
    public string tableName = "MyGameLabels";

    [Header("결과 버튼 패널 & 버튼 연결")]
    public RectTransform resultButtonPanel;
    public GameObject nextStageButton;
    public GameObject retryButton;
    public GameObject quitButton;
    public TextMeshProUGUI nextStageBtnText;
    public TextMeshProUGUI retryBtnText;
    public TextMeshProUGUI quitBtnText;
    public TextMeshProUGUI timeOverNoticeText;

    [Header("스페이스바 UI 강조 연출")]
    public RectTransform spaceKeyUI;

    private Vector3 timerBaseScale = Vector3.one;
    private Color timerBaseColor = Color.white;

    private bool isResultDisplayed = false;
    private bool lastIsClear = false;
    private int lastFinalPercent = 0;
    private bool isFinalStageClear = false;

    private bool isResultPanelReady = false;
    private int selectedButtonIndex = 0;

    private bool isUrgentLoopStarted = false;
    private float scoreTickTimer = 0f;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    }

    void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }

    void OnLocaleChanged(Locale newLocale)
    {
        StartCoroutine(RefreshLocalizedUIRoutine());
    }

    void Start()
    {
        if (remainingTimeText != null)
        {
            timerBaseScale = remainingTimeText.transform.localScale;
            timerBaseColor = remainingTimeText.color;
        }

        if (doingGameUI != null) doingGameUI.SetActive(true);
        if (endGameUI != null) endGameUI.SetActive(false);
        if (menuPanel != null) menuPanel.SetActive(false);
        if (resultButtonPanel != null) resultButtonPanel.gameObject.SetActive(false);
        if (timeOverNoticeText != null) timeOverNoticeText.gameObject.SetActive(false);

        StartCoroutine(RefreshLocalizedUIRoutine());
    }

    void Update()
    {
        if (isResultPanelReady)
        {
            HandleResultPanelKeyboardInput();
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (endGameUI.activeInHierarchy) return;
            ToggleMenuPanel();
        }
    }

    #region 1. 초기화 및 도안 그리기
    public void InitGridBackground()
    {
        if (gridPanel2D == null) return;
        Image gridBg = gridPanel2D.GetComponent<Image>();
        if (gridBg != null) gridBg.color = new Color(0.09f, 0.11f, 0.15f, 1f);
    }

    public void DrawAllBlueprints(int[,] targetBlueprint, int gridSize)
    {
        DrawBlueprintToBox(leftBlueprintBox, targetBlueprint, gridSize);
        DrawBlueprintToBox(rightBlueprintBox, targetBlueprint, gridSize);
    }

    void DrawBlueprintToBox(RectTransform targetBox, int[,] targetBlueprint, int gridSize)
    {
        if (targetBox == null || blueprintCellPrefab == null) return;

        foreach (Transform child in targetBox) Destroy(child.gameObject);

        var oldGen = targetBox.GetComponent<GridTextureGenerator>();
        if (oldGen != null) Destroy(oldGen);

        GridLayoutGroup grid = targetBox.GetComponent<GridLayoutGroup>();
        if (grid == null) grid = targetBox.gameObject.AddComponent<GridLayoutGroup>();

        float spacing = 2f;
        float padding = 4f;
        float availW = targetBox.rect.width - (padding * 2f) - (spacing * (gridSize - 1));
        float availH = targetBox.rect.height - (padding * 2f) - (spacing * (gridSize - 1));

        grid.padding = new RectOffset((int)padding, (int)padding, (int)padding, (int)padding);
        grid.spacing = new Vector2(spacing, spacing);
        grid.cellSize = new Vector2(availW / gridSize, availH / gridSize);
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = gridSize;

        Image boxBg = targetBox.GetComponent<Image>();
        if (boxBg != null) boxBg.color = new Color(0.09f, 0.11f, 0.15f, 1f);

        for (int y = gridSize - 1; y >= 0; y--)
        {
            for (int x = 0; x < gridSize; x++)
            {
                GameObject cell = Instantiate(blueprintCellPrefab, targetBox);
                Image img = cell.GetComponent<Image>();
                if (img != null)
                {
                    img.color = (targetBlueprint[x, y] == 1)
                        ? new Color(0.95f, 0.98f, 1f, 1f)
                        : new Color(0.18f, 0.20f, 0.27f, 1f);
                }
            }
        }
    }
    #endregion

    #region 2. 인게임 실시간 UI 갱신
    public void UpdateCharacterTurnVisual(GridBlockTest.BlockOwner owner)
    {
        bool isP1Active = (owner == GridBlockTest.BlockOwner.Player1_Blue || owner == GridBlockTest.BlockOwner.Coop_Purple);
        bool isP2Active = (owner == GridBlockTest.BlockOwner.Player2_Red || owner == GridBlockTest.BlockOwner.Coop_Purple);

        SetPanelAlpha(p1Panel, isP1Active ? 1f : inactiveAlpha);
        SetPanelAlpha(p2Panel, isP2Active ? 1f : inactiveAlpha);
    }

    private void SetPanelAlpha(GameObject panelObj, float targetAlpha)
    {
        if (panelObj == null) return;

        CanvasGroup cg = panelObj.GetComponent<CanvasGroup>();
        if (cg == null) cg = panelObj.AddComponent<CanvasGroup>();

        cg.DOKill();
        cg.DOFade(targetAlpha, 0.2f);
    }

    public void UpdateRemainingTimeUI(float remainingTime, float urgentThreshold)
    {
        if (remainingTimeText == null) return;
        int displaySec = Mathf.CeilToInt(remainingTime);
        string formatStr = GetLocalized("KEY_REMAINING_TIME", "残り時間: {0}秒");
        remainingTimeText.text = string.Format(formatStr, displaySec);

        if (remainingTime <= urgentThreshold && remainingTime > 0f)
        {
            remainingTimeText.color = new Color(1f, 0.25f, 0.25f, 1f);
            float subSec = remainingTime - Mathf.Floor(remainingTime);
            float beat = Mathf.Sin(subSec * Mathf.PI);
            remainingTimeText.transform.localScale = timerBaseScale * (1f + beat * 0.2f);

            // 10초 이하 진입 시 루프 시작
            if (!isUrgentLoopStarted)
            {
                isUrgentLoopStarted = true;
                SyncIce_SoundManager.Instance?.StartUrgentLoop();
            }
        }
        else
        {
            // 0초가 되거나 10초 초과 상태면 똑딱똑딱 루프 즉시 정지
            if (isUrgentLoopStarted)
            {
                isUrgentLoopStarted = false;
                SyncIce_SoundManager.Instance?.StopUrgentLoop();
            }
            remainingTimeText.color = timerBaseColor;
            remainingTimeText.transform.localScale = timerBaseScale;
        }
    }

    public void UpdateSpaceKeyVisual(bool isPressed)
    {
        if (spaceKeyUI == null) return;
        if (isPressed)
        {
            spaceKeyUI.localScale = Vector3.one * 0.9f;
        }
        else
        {
            float pulse = 1.0f + (Mathf.Sin(Time.time * 4f) + 1f) * 0.015f;
            spaceKeyUI.localScale = Vector3.one * pulse;
        }
    }
    #endregion

    #region 3. 로컬라이제이션 처리
    IEnumerator RefreshLocalizedUIRoutine()
    {
        yield return LocalizationSettings.InitializationOperation;
        UpdateControlGuideUI();
        UpdateResultButtonTexts();
        if (isResultDisplayed) UpdateResultTextUI(lastIsClear, lastFinalPercent, isFinalStageClear);
    }

    string GetLocalized(string key, string fallback)
    {
        if (!LocalizationSettings.HasSettings || !LocalizationSettings.InitializationOperation.IsDone)
        {
            return fallback;
        }

        try
        {
            string res = LocalizationSettings.StringDatabase.GetLocalizedString(tableName, key);
            if (!string.IsNullOrEmpty(res) && !res.Contains("No translation found"))
            {
                return res;
            }
            Debug.LogWarning($"[번역 누락] 테이블: {tableName}, 키: {key}");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[로컬라이제이션 오류] 키: {key} / 에러내용: {e.Message}");
        }

        return fallback;
    }

    void UpdateControlGuideUI()
    {
        string leftStr = GetLocalized("KEY_UI_LEFT", "左");
        string rightStr = GetLocalized("KEY_UI_RIGHT", "右");
        string downStr = GetLocalized("KEY_UI_DOWN", "下");
        string selectStr = GetLocalized("KEY_UI_SELECT", "設置");

        if (p1LeftText != null) p1LeftText.text = leftStr;
        if (p1RightText != null) p1RightText.text = rightStr;
        if (p1DownText != null) p1DownText.text = downStr;
        if (p2LeftText != null) p2LeftText.text = leftStr;
        if (p2RightText != null) p2RightText.text = rightStr;
        if (p2DownText != null) p2DownText.text = downStr;
        if (selectText != null) selectText.text = selectStr;
    }

    void UpdateResultTextUI(bool isClear, int percent, bool isFinal)
    {
        if (resultText == null) return;
        string resultFormat;
        if (isClear)
        {
            resultFormat = isFinal
                ? GetLocalized("KEY_RESULT_ALL_CLEAR", "オールクリア！ ({0}%)")
                : GetLocalized("KEY_RESULT_CLEAR", "クリア！ ({0}%)");
        }
        else
        {
            resultFormat = GetLocalized("KEY_RESULT_FAILED", "失敗 ({0}%)");
        }
        resultText.text = string.Format(resultFormat, percent);
    }

    void UpdateResultButtonTexts()
    {
        if (nextStageBtnText != null) nextStageBtnText.text = GetLocalized("KEY_BTN_NEXT", "次のステージ");
        if (retryBtnText != null) retryBtnText.text = GetLocalized("KEY_BTN_RETRY", "リトライ");
        if (quitBtnText != null) quitBtnText.text = GetLocalized("KEY_BTN_QUIT", "終了");
    }
    #endregion

    #region 4. 게임 종료 & 결과 패널 연출 (DOTween 적용)
    public void SwitchToEndUI(bool isTimeOver = false)
    {
        if (doingGameUI != null) doingGameUI.SetActive(false);
        if (endGameUI != null) endGameUI.SetActive(true);
        if (resultButtonPanel != null) resultButtonPanel.gameObject.SetActive(false);
    }

    // [추가] 게임 종료 직후 채점 전 화면 중앙 알림 연출 코루틴
    public IEnumerator PlayFinishNoticeRoutine(bool isTimeOver)
    {
        isUrgentLoopStarted = false;
        SyncIce_SoundManager.Instance?.StopUrgentLoop(); // 똑딱똑딱 루프 즉시 정지

        if (isTimeOver)
        {
            SyncIce_SoundManager.Instance?.PlayTimeOver(); // '띠리링!' 1회 재생
        }

        if (timeOverNoticeText != null)
        {
            timeOverNoticeText.gameObject.SetActive(true);
            timeOverNoticeText.transform.SetAsLastSibling();

            if (isTimeOver)
            {
                timeOverNoticeText.text = GetLocalized("KEY_NOTICE_TIMEOVER", "時間切れ");
                timeOverNoticeText.color = new Color(1f, 0.35f, 0.35f, 1f); // 붉은색 강조
            }
            else
            {
                timeOverNoticeText.text = GetLocalized("KEY_NOTICE_COMPLETE", "完成！");
                timeOverNoticeText.color = new Color(0.35f, 1f, 0.45f, 1f); // 초록빛 강조
            }

            // DOTween 팝업 바운스 연출
            timeOverNoticeText.transform.DOKill();
            timeOverNoticeText.transform.localScale = Vector3.one * 0.4f;
            timeOverNoticeText.transform.DOScale(Vector3.one, 0.35f).SetEase(Ease.OutBack);

            yield return new WaitForSeconds(1.3f); // 1.3초 동안 플레이어가 확인

            // 작아지면서 사라짐
            timeOverNoticeText.transform.DOScale(Vector3.zero, 0.2f).SetEase(Ease.InBack);
            yield return new WaitForSeconds(0.2f);

            timeOverNoticeText.gameObject.SetActive(false);
        }
        else
        {
            yield return new WaitForSeconds(0.8f);
        }
    }

    public IEnumerator PlayScoreCountUpRoutine(float targetAccuracy, bool isClear, bool isFinal)
    {
        Vector3 baseScale = resultText != null ? resultText.transform.localScale : Vector3.one;
        if (resultText != null)
        {
            resultText.gameObject.SetActive(true);
            resultText.color = Color.white;
        }
        yield return new WaitForSeconds(0.3f);
        float countDuration = 1.2f;
        float elapsed = 0f;
        scoreTickTimer = 0f;
        while (elapsed < countDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / countDuration);
            float easedProgress = 1f - Mathf.Pow(1f - progress, 3f);
            if (resultText != null)
            {
                float currentPercent = Mathf.Lerp(0f, targetAccuracy, easedProgress);
                resultText.text = $"{currentPercent:F0}%";
            }
            scoreTickTimer += Time.deltaTime;
            if (scoreTickTimer >= 0.06f)
            {
                scoreTickTimer = 0f;
                SyncIce_SoundManager.Instance?.PlayScoreTick();
            }
            yield return null;
        }
        int finalPercent = Mathf.RoundToInt(targetAccuracy);
        isResultDisplayed = true;
        lastIsClear = isClear;
        lastFinalPercent = finalPercent;
        isFinalStageClear = isClear && isFinal;
        if (resultText != null)
        {
            UpdateResultTextUI(isClear, finalPercent, isFinalStageClear);
            resultText.color = isClear ? new Color(1f, 0.85f, 0.2f, 1f) : new Color(1f, 0.35f, 0.35f, 1f);
            if (isClear) SyncIce_SoundManager.Instance?.PlayStageClear();
            else SyncIce_SoundManager.Instance?.PlayStageFail();
            resultText.transform.DOKill();
            resultText.transform.localScale = baseScale * 0.7f;
            resultText.transform.DOScale(baseScale, 0.35f).SetEase(Ease.OutBack);
        }
    }
    public void ShowResultButtonPanel()
    {
        if (resultButtonPanel == null) return;
        UpdateResultButtonTexts();
        if (nextStageButton != null) nextStageButton.SetActive(lastIsClear && !isFinalStageClear);
        if (retryButton != null) retryButton.SetActive(!lastIsClear);
        if (quitButton != null) quitButton.SetActive(true);
        CanvasGroup cg = resultButtonPanel.GetComponent<CanvasGroup>();
        if (cg == null) cg = resultButtonPanel.gameObject.AddComponent<CanvasGroup>();
        resultButtonPanel.gameObject.SetActive(true);
        cg.alpha = 0f;
        resultButtonPanel.localScale = Vector3.one * 0.7f;
        resultButtonPanel.DOKill();
        cg.DOKill();
        resultButtonPanel.DOScale(Vector3.one, 0.35f).SetEase(Ease.OutBack);
        cg.DOFade(1f, 0.25f).OnComplete(() =>
        {
            selectedButtonIndex = isFinalStageClear ? 1 : 0;
            isResultPanelReady = true;
            UpdateResultButtonHighlight();
        });
    }
    private int resultNavState = 0;
    private int resultNavDown = 0;
    void PollResultNavStick()
    {
        float h1 = Input.GetAxisRaw("Horizontal_Blue_Pad");
        float h2 = Input.GetAxisRaw("Horizontal_Red_Pad");
        float h = Mathf.Abs(h1) >= Mathf.Abs(h2) ? h1 : h2;
        int prev = resultNavState;
        if (resultNavState == 0)
        {
            if (h <= -0.6f) resultNavState = -1;
            else if (h >= 0.6f) resultNavState = 1;
        }
        else if (resultNavState == -1)
        {
            if (h > -0.35f) resultNavState = 0;
        }
        else
        {
            if (h < 0.35f) resultNavState = 0;
        }
        resultNavDown = (resultNavState != 0 && resultNavState != prev) ? resultNavState : 0;
    }
    bool IsPadConfirmDown()
    {
        if (Global_Master.Instance != null)
        {
            return Global_Master.Instance.GetPadXButtonDown(0) || Global_Master.Instance.GetPadXButtonDown(1);
        }
        return Input.GetKeyDown(KeyCode.Joystick1Button2) || Input.GetKeyDown(KeyCode.Joystick2Button2);
    }
    void HandleResultPanelKeyboardInput()
    {
        PollResultNavStick();
        if (!isFinalStageClear)
        {
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow) || resultNavDown == -1)
            {
                if (selectedButtonIndex != 0) SyncIce_SoundManager.Instance?.PlayUINav();
                selectedButtonIndex = 0;
                UpdateResultButtonHighlight();
            }
            else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow) || resultNavDown == 1)
            {
                if (selectedButtonIndex != 1) SyncIce_SoundManager.Instance?.PlayUINav();
                selectedButtonIndex = 1;
                UpdateResultButtonHighlight();
            }
        }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || IsPadConfirmDown())
        {
            SyncIce_SoundManager.Instance?.PlayUIClick();
            isResultPanelReady = false;
            if (selectedButtonIndex == 0 && !isFinalStageClear)
            {
                if (lastIsClear) gameController?.OnClickNextStage();
                else gameController?.OnClickRetry();
            }
            else
            {
                gameController?.OnClickQuit();
            }
        }
    }
    void UpdateResultButtonHighlight()
    {
        GameObject firstBtn = lastIsClear ? nextStageButton : retryButton;
        if (firstBtn != null)
        {
            firstBtn.transform.DOKill();
            firstBtn.transform.DOScale((selectedButtonIndex == 0) ? 1.12f : 1f, 0.15f);
            Image img = firstBtn.GetComponent<Image>();
            if (img != null) img.color = (selectedButtonIndex == 0) ? new Color(1f, 0.92f, 0.4f, 1f) : Color.white;
        }
        if (quitButton != null)
        {
            quitButton.transform.DOKill();
            quitButton.transform.DOScale((selectedButtonIndex == 1) ? 1.12f : 1f, 0.15f);
            Image img = quitButton.GetComponent<Image>();
            if (img != null) img.color = (selectedButtonIndex == 1) ? new Color(1f, 0.92f, 0.4f, 1f) : Color.white;
        }
    }
    #endregion

    public void ToggleMenuPanel()
    {
        if (menuPanel == null) return;
        bool isActive = !menuPanel.activeSelf;
        menuPanel.SetActive(isActive);
        Time.timeScale = isActive ? 0f : 1f;
        if (MouseEvent.Instance != null)
        {
            if (isActive) MouseEvent.Instance.ShowCursor();
            else MouseEvent.Instance.HideCursor();
        }
    }
}