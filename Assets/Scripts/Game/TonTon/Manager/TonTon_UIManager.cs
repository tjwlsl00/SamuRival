using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using System.Collections;

public class TonTon_UIManager : MonoBehaviour
{
    [Header("UI 참조")]
    [SerializeField] GameObject menuPanel;
    [SerializeField] TextMeshProUGUI menuRedScore;
    [SerializeField] TextMeshProUGUI menuBlueScore;
    [SerializeField] GameObject GameStartPanel;
    [SerializeField] GameObject GameOverPanel;
    [SerializeField] RectTransform RedScreen;
    [SerializeField] RectTransform BlueScreen;
    [SerializeField] GameObject RedFrost;
    [SerializeField] GameObject BlueFrost;
    [SerializeField] TextMeshProUGUI RedFronzenTimer;
    [SerializeField] TextMeshProUGUI BlueFronzenTimer;
    [SerializeField] TextMeshProUGUI RedGaze_Text;
    [SerializeField] TextMeshProUGUI BlueGaze_Text;
    [SerializeField] GameObject RedCommandPanel;
    [SerializeField] GameObject BlueCommandPanel;
    [SerializeField] GameObject RedHammer;
    [SerializeField] GameObject BlueHammer;
    [SerializeField] RectTransform RedComboPanel;
    [SerializeField] GameObject[] RedComboIndexs;
    [SerializeField] RectTransform BlueComboPanel;
    [SerializeField] GameObject[] BlueComboIndexs;

    [Header("얼음 아이템 UI (아이콘 + 수량 텍스트)")]
    [SerializeField] GameObject RedFreezeItem;        // 아이콘과 수량 텍스트가 들어 있는 루트
    [SerializeField] GameObject BlueFreezeItem;
    [SerializeField] TextMeshProUGUI RedFreezeItemCount;    // "x 1" 형식으로 표시
    [SerializeField] TextMeshProUGUI BlueFreezeItemCount;
    [SerializeField, Range(0f, 1f)] float emptyItemAlpha = 0.35f;   // 아이템이 없을 때 아이콘 투명도

    [Header("변수 참조")]
    [SerializeField] float FreezingTime;
    // 점수 격차가 이 값(%) 이상일 때, 뒤처진 쪽이 얼면 어는 시간이 줄어듦
    [SerializeField] float catchUpGapPercent = 30f;
    // 줄어든 어는 시간의 비율 (0.6 = 60%)
    [SerializeField, Range(0.2f, 1f)] float catchUpFreezeMultiplier = 0.6f;
    private float currentRedFreezingTime;
    private float currentBlueFreezingTime;
    private Vector3 redGazeInitialScale = Vector3.one;
    private Vector3 blueGazeInitialScale = Vector3.one;

    [Header("좌표 값 참조")]
    // 숨김, 표지 상태 RectTransform PosX 좌표 
    [SerializeField] float RCTargetPosX = 150f;
    [SerializeField] float RCHiddenPosX = -150f;
    [SerializeField] float BCTargetPosX = -150f;
    [SerializeField] float BCHiddenPosX = 150f;
    [SerializeField] float Animduration = 0.5f;

    // bool 
    public bool isRedFrost = false;
    public bool isBlueFrost = false;

    // 스크립트 참조 
    private TonTon_SoundManger tonTon_SoundManger;
    private TonTon_CommandManager tonTon_CommandManager;

    void Awake()
    {
        tonTon_SoundManger = GetComponent<TonTon_SoundManger>();
        tonTon_CommandManager = GetComponent<TonTon_CommandManager>();

        // 인스펙터에 세팅된 원래 스케일 저장
        if (RedGaze_Text != null) redGazeInitialScale = RedGaze_Text.transform.localScale;
        if (BlueGaze_Text != null) blueGazeInitialScale = BlueGaze_Text.transform.localScale;
    }

    void Start()
    {
        InitialUISetting();
    }

    void Update()
    {
        // 메뉴 패널 토글 
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            ToggleMenuPanel();
        }

        if (TonTon_GameManager.Instance.tonton_GameDirection == TonTon_GameManager.TonTon_GameDirection.End) return;

        InputWhileFrozen();
    }

    #region 게임 초기 세팅
    private void InitialUISetting()
    {
        // 초기 게이지 퍼센트 업데이트 
        UpdatePlayerBuildGazeUI(0);
        UpdatePlayerBuildGazeUI(1);

        // 얼음 아이템 수량 표시 초기화
        UpdateFreezeItemUI(0, false);
        UpdateFreezeItemUI(1, false);

        // UI 비활성화 
        menuPanel.SetActive(false);
        RedHammer.SetActive(false);
        RedFrost.SetActive(false);
        BlueHammer.SetActive(false);
        BlueFrost.SetActive(false);
        GameStartPanel.SetActive(false);
        GameOverPanel.SetActive(false);

        // 시작 시 콤보 패널 및 하위 1~5 콤보 이미지 모두 비활성화
        if (RedComboPanel != null) RedComboPanel.gameObject.SetActive(false);
        if (BlueComboPanel != null) BlueComboPanel.gameObject.SetActive(false);
        if (RedComboIndexs != null) foreach (var obj in RedComboIndexs) if (obj != null) obj.SetActive(false);
        if (BlueComboIndexs != null) foreach (var obj in BlueComboIndexs) if (obj != null) obj.SetActive(false);

        StartCoroutine(EffectGameStartPanel(GameStartPanel));
    }

    IEnumerator EffectGameStartPanel(GameObject gameObject)
    {
        if (gameObject == null) yield break;

        RectTransform rect = gameObject.GetComponent<RectTransform>();

        // 크기를 0으로 만들고 활성화
        rect.localScale = Vector3.zero;
        gameObject.SetActive(true);

        // 등장 애니메이션
        rect.DOScale(1f, 0.4f).SetEase(Ease.OutBack);

        // 잠시 대기
        yield return new WaitForSeconds(1.2f);

        // 퇴장 애니메이션
        rect.DOScale(0f, 0.2f).SetEase(Ease.InQuad).OnComplete(() =>
        {
            gameObject.SetActive(false);
        });
    }
    #endregion

    #region UI(게이지, 커맨드 쉐이크, 망치 질, 종료 패널)
    // 건설 완성도 퍼센트 텍스트 (원래 스케일 유지)
    public void UpdatePlayerBuildGazeUI(int PlayerNum)
    {
        float targetFill = (PlayerNum == 0)
            ? TonTon_GameManager.Instance.CurrentRedGaze / TonTon_GameManager.Instance.MaxGaze
            : TonTon_GameManager.Instance.CurrentBlueGaze / TonTon_GameManager.Instance.MaxGaze;

        TextMeshProUGUI targetText = (PlayerNum == 0) ? RedGaze_Text : BlueGaze_Text;
        Vector3 baseScale = (PlayerNum == 0) ? redGazeInitialScale : blueGazeInitialScale;

        if (targetText != null)
        {
            string newText = (targetFill * 100f).ToString("F0") + "%";
            if (targetText.text != newText)
            {
                targetText.text = newText;

                Transform t = targetText.transform;
                t.DOKill(false);
                t.localScale = baseScale;

                Sequence seq = DOTween.Sequence();
                seq.SetTarget(t);
                seq.Append(t.DOScale(baseScale * 1.25f, 0.1f).SetEase(Ease.OutQuad));
                seq.Append(t.DOScale(baseScale, 0.12f).SetEase(Ease.InOutQuad));
            }
        }
    }

    // 커맨드 입력 실패 시 패널 흔들기
    public void ShakeCommandPanel(int PlayerNum)
    {
        GameObject target = (PlayerNum == 0) ? RedCommandPanel : BlueCommandPanel;

        if (target != null)
        {
            RectTransform rectTransform = target.GetComponent<RectTransform>();
            rectTransform.DOKill(true);
            rectTransform.DOShakePosition(0.5f, 5f);
        }
    }

    // 콤보가 0이 되었을 때 패널 즉시 숨김
    public void HideComboPanel(int PlayerNum)
    {
        RectTransform targetComboPanel = (PlayerNum == 0) ? RedComboPanel : BlueComboPanel;
        if (targetComboPanel != null)
        {
            targetComboPanel.DOKill(false);
            targetComboPanel.gameObject.SetActive(false);
        }
    }

    public void SucessCommandPanel(int PlayerNum)
    {
        GameObject target = (PlayerNum == 0) ? RedCommandPanel : BlueCommandPanel;

        if (target != null)
        {
            RectTransform rectTransform = target.GetComponent<RectTransform>();

            rectTransform.DOKill(true);

            Sequence successSeq = DOTween.Sequence();

            // 크기 작아짐
            successSeq.Append(rectTransform.DOScale(0f, 0.25f).SetEase(Ease.InQuad));

            // 0.05초 대기 
            successSeq.AppendInterval(0.05f);

            // 다시 커짐(원 상태)
            successSeq.Append(rectTransform.DOScale(1f, 0.25f).SetEase(Ease.OutBack));
        }
    }

    // 망치 
    public void VisibleHammerUI(int PlayerNum)
    {
        if (PlayerNum == 0)
        {
            StartCoroutine(EffectHammerUI(RedHammer));
        }
        else
        {
            StartCoroutine(EffectHammerUI(BlueHammer));
        }
    }

    IEnumerator EffectHammerUI(GameObject panel)
    {
        if (panel == null) yield break;
        panel.SetActive(true);
        yield return new WaitForSeconds(1.5f);
        panel.SetActive(false);
    }

    // 콤보 패널 (playSound가 false면 상승 효과음 재생 안 함)
    public void ShowComboPanel(int PlayerNum, bool playSound = true)
    {
        RectTransform targetComboPanel = (PlayerNum == 0) ? RedComboPanel : BlueComboPanel;
        GameObject[] targetComboIndexs = (PlayerNum == 0) ? RedComboIndexs : BlueComboIndexs;

        if (targetComboPanel == null || targetComboIndexs == null) return;

        CanvasGroup canvasGroup = targetComboPanel.GetComponent<CanvasGroup>();
        int currentCombo = (PlayerNum == 0) ? tonTon_CommandManager.RedCurrentCombo : tonTon_CommandManager.BlueCurrentCombo;

        if (currentCombo > 0)
        {
            // 1. 패널 활성화 및 해당 콤보 단계 이미지만 켜기
            targetComboPanel.gameObject.SetActive(true);

            for (int i = 0; i < targetComboIndexs.Length; i++)
            {
                if (targetComboIndexs[i] != null)
                {
                    bool isActive = (i == currentCombo - 1);
                    if (targetComboIndexs[i].activeSelf != isActive)
                    {
                        targetComboIndexs[i].SetActive(isActive);
                    }
                }
            }

            // 2. 기존 실행 중인 트윈 중단 및 초기화
            targetComboPanel.DOKill(false);
            if (canvasGroup != null)
            {
                canvasGroup.DOKill(false);
                canvasGroup.alpha = 1f;
            }

            // 시작 상태: 크기를 줄이고 살짝 기울인 상태로 시작
            targetComboPanel.localScale = Vector3.one * 0.4f;
            float tiltAngle = (PlayerNum == 0) ? -6f : 6f;
            targetComboPanel.localRotation = Quaternion.Euler(0f, 0f, tiltAngle);

            // 3. 시퀀스 연출: 콤보 단계에 따라 크기와 흔들림 강도 차등 적용
            float peakScale = 1.1f;
            if (currentCombo == 3) peakScale = 1.18f;
            else if (currentCombo == 4) peakScale = 1.28f;
            else if (currentCombo >= 5) peakScale = 1.42f;

            Sequence comboSeq = DOTween.Sequence();
            comboSeq.SetTarget(targetComboPanel);
            comboSeq.Append(targetComboPanel.DOScale(peakScale, 0.16f).SetEase(Ease.OutBack));
            comboSeq.Join(targetComboPanel.DOLocalRotate(Vector3.zero, 0.16f).SetEase(Ease.OutBack));
            if (currentCombo >= 4)
            {
                float shakeStrength = (currentCombo >= 5) ? 14f : 7f;
                comboSeq.Join(targetComboPanel.DOShakeRotation(0.25f, new Vector3(0, 0, shakeStrength), 18));
            }
            comboSeq.Append(targetComboPanel.DOScale(1.0f, 0.08f));
            // 0.6초 유지 후 부드럽게 사라지고 비활성화
            comboSeq.AppendInterval(0.6f);
            if (canvasGroup != null)
            {
                comboSeq.Append(canvasGroup.DOFade(0f, 0.35f));
            }
            comboSeq.OnComplete(() =>
            {
                targetComboPanel.gameObject.SetActive(false);
            });
            // 4. 콤보 상승일 때만 사운드 재생 및 맥스 콤보 처리
            if (playSound)
            {
                tonTon_SoundManger.PlayComboClip(currentCombo);
                if (currentCombo >= tonTon_CommandManager.maxCombo)
                {
                    tonTon_CommandManager.AddFreezeItem(PlayerNum);
                    tonTon_CommandManager.ResetPlayerCombo(PlayerNum);
                }
            }
        }
    }
    // 게임 종료 UI처리
    public void EndGameUISetting()
    {
        RedCommandPanel.SetActive(false);
        BlueCommandPanel.SetActive(false);
        RedFrost.SetActive(false);
        BlueFrost.SetActive(false);
        if (RedFreezeItem != null) RedFreezeItem.SetActive(false);
        if (BlueFreezeItem != null) BlueFreezeItem.SetActive(false);
        HideComboPanel(0);
        HideComboPanel(1);
        StartCoroutine(EffectGameEndPanel(GameOverPanel));
    }
    IEnumerator EffectGameEndPanel(GameObject panel)
    {
        yield return null;
        if (panel != null)
        {
            RectTransform rect = panel.GetComponent<RectTransform>();
            rect.localScale = Vector3.zero;
            panel.SetActive(true);
            rect.DOScale(1f, 0.4f).SetEase(Ease.OutBack);
            yield return new WaitForSeconds(1.2f);
            rect.DOScale(0f, 0.2f).SetEase(Ease.InQuad).OnComplete(() =>
            {
                panel.SetActive(false);
            });
        }
    }
    #endregion

    #region 얼음 아이템 UI / 어는 시간 보정
    // 얼음 아이템 수량 표시 ("x 1"), 없으면 아이콘이 흐려짐
    public void UpdateFreezeItemUI(int PlayerNum, bool gained)
    {
        GameObject root = (PlayerNum == 0) ? RedFreezeItem : BlueFreezeItem;
        TextMeshProUGUI countText = (PlayerNum == 0) ? RedFreezeItemCount : BlueFreezeItemCount;
        int count = (PlayerNum == 0) ? tonTon_CommandManager.RedFreezeItems : tonTon_CommandManager.BlueFreezeItems;
        if (countText != null)
        {
            countText.text = "x" + count;
        }
        if (root == null) return;
        CanvasGroup group = root.GetComponent<CanvasGroup>();
        if (group == null) group = root.AddComponent<CanvasGroup>();
        group.alpha = count > 0 ? 1f : emptyItemAlpha;
        if (gained)
        {
            root.transform.DOKill(true);
            root.transform.localScale = Vector3.one;
            root.transform.DOPunchScale(Vector3.one * 0.35f, 0.4f, 6, 0.6f);
        }
    }

    // 아이템을 쓸 수 없을 때(없음 / 내가 얼어 있음 / 상대가 이미 얼어 있음) 살짝 흔들림
    public void ShakeFreezeItem(int PlayerNum)
    {
        GameObject root = (PlayerNum == 0) ? RedFreezeItem : BlueFreezeItem;
        if (root == null) return;
        RectTransform rect = root.GetComponent<RectTransform>();
        if (rect == null) return;
        rect.DOKill(true);
        rect.DOShakeAnchorPos(0.3f, 8f, 20);
    }

    // 점수 격차가 크고 얼리는 대상(victim)이 뒤처져 있으면 어는 시간을 줄임
    private float GetFreezeDuration(bool victimIsRed)
    {
        TonTon_GameManager gm = TonTon_GameManager.Instance;
        float victimGaze = victimIsRed ? gm.CurrentRedGaze : gm.CurrentBlueGaze;
        float otherGaze = victimIsRed ? gm.CurrentBlueGaze : gm.CurrentRedGaze;
        float gapPercent = (otherGaze - victimGaze) / gm.MaxGaze * 100f;
        if (gapPercent >= catchUpGapPercent)
        {
            return FreezingTime * catchUpFreezeMultiplier;
        }
        return FreezingTime;
    }
    #endregion
    #region 커맨드 입력효과 및 콤보 성공 성에 패널
    // 개별 커맨드 입력 성공 시 슬롯 타격 연출
    public void AnimateCommandHit(GameObject slotObj)
    {
        if (slotObj == null) return;
        RectTransform rect = slotObj.GetComponent<RectTransform>();
        if (rect == null) return;
        rect.DOKill(false);
        rect.localScale = Vector3.one;
        Sequence hitSeq = DOTween.Sequence();
        hitSeq.SetTarget(rect);
        hitSeq.Append(rect.DOScale(1.28f, 0.08f).SetEase(Ease.OutQuad));
        hitSeq.Append(rect.DOScale(0.9f, 0.1f).SetEase(Ease.InOutQuad));
    }

    // 현재 입력해야 할 슬롯 강조 (포커스)
        public void HighlightCurrentCommand(GameObject[] slots, int currentIndex)
    {
        if (slots == null) return;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null) continue;
            RectTransform rect = slots[i].GetComponent<RectTransform>();
            if (rect == null) continue;
            if (i == currentIndex)
            {
                rect.DOKill(false);
                rect.DOScale(1.12f, 0.12f).SetEase(Ease.OutBack);
            }
            else if (i > currentIndex)
            {
                rect.DOKill(false);
                rect.localScale = Vector3.one;
            }
        }
    }

    // 틀린 바로 그 슬롯 붉은 플래시 + 흔들림
        public void AnimateCommandMiss(GameObject slotObj)
    {
        if (slotObj == null) return;
        RectTransform rect = slotObj.GetComponent<RectTransform>();
        Image img = slotObj.GetComponent<Image>();
        if (rect != null)
        {
            rect.DOKill(true);
            rect.DOShakeAnchorPos(0.25f, new Vector2(10f, 0f), 25);
        }
        if (img != null)
        {
            img.DOKill(false);
            img.color = new Color(1f, 0.35f, 0.35f, 1f);
            img.DOColor(Color.white, 0.25f);
        }
    }

    public void PlayerCompleteCombo(int PlayerNum)
    {
        StartCoroutine(EffectCombo(PlayerNum));
    }
        IEnumerator EffectCombo(int PlayerNum)
    {
        if (PlayerNum == 0)
        {
            isBlueFrost = true;
            if (BlueFrost != null)
            {
                BlueFrost.SetActive(true);
                CanvasGroup canvasGroup = BlueFrost.GetComponent<CanvasGroup>();
                if (canvasGroup != null)
                    canvasGroup.alpha = 0;
                canvasGroup.DOFade(1f, 1f);
            }
            tonTon_SoundManger.PlayFreezingClip();
            float blueFreezeTime = GetFreezeDuration(false);
            tonTon_CommandManager.RumbleFrozen(1, blueFreezeTime);
            currentBlueFreezingTime = blueFreezeTime;
            while (currentBlueFreezingTime > 0)
            {
                currentBlueFreezingTime -= Time.deltaTime;
                UpdateFronzenTimerUI(BlueFronzenTimer, currentBlueFreezingTime);
                yield return null;
            }
            currentBlueFreezingTime = 0;
            isBlueFrost = false;
            if (BlueFrost != null)
            {
                if (BlueFrost.activeSelf)
                {
                    CanvasGroup canvasGroup = BlueFrost.GetComponent<CanvasGroup>();
                    if (canvasGroup != null)
                        canvasGroup.alpha = 1;
                    canvasGroup.DOFade(0f, 1f).OnComplete(() =>
                    {
                        BlueFrost.SetActive(false);
                    });
                }
            }
            tonTon_SoundManger.PlayBreakFreezingClip();
        }
        else
        {
            isRedFrost = true;
            if (RedFrost != null)
            {
                RedFrost.SetActive(true);
                CanvasGroup canvasGroup = RedFrost.GetComponent<CanvasGroup>();
                if (canvasGroup != null)
                    canvasGroup.alpha = 0;
                canvasGroup.DOFade(1f, 1f);
            }
            tonTon_SoundManger.PlayFreezingClip();
            float redFreezeTime = GetFreezeDuration(true);
            tonTon_CommandManager.RumbleFrozen(0, redFreezeTime);
            currentRedFreezingTime = redFreezeTime;
            while (currentRedFreezingTime > 0)
            {
                currentRedFreezingTime -= Time.deltaTime;
                UpdateFronzenTimerUI(RedFronzenTimer, currentRedFreezingTime);
                yield return null;
            }
            currentRedFreezingTime = 0;
            isRedFrost = false;
            if (RedFrost != null)
            {
                if (RedFrost.activeSelf)
                {
                    CanvasGroup canvasGroup = RedFrost.GetComponent<CanvasGroup>();
                    if (canvasGroup != null)
                        canvasGroup.alpha = 1;
                    canvasGroup.DOFade(0f, 1f).OnComplete(() =>
                    {
                        RedFrost.SetActive(false);
                    });
                }
            }
            tonTon_SoundManger.PlayBreakFreezingClip();
        }
        yield return new WaitForSeconds(0.5f);
    }

    #endregion
    #region 언상태(키 입력시 화면 흔들림 / 프로징 타이머)
    private void InputWhileFrozen()
    {
        if (isRedFrost)
        {
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) ||
            Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow) ||
            tonTon_CommandManager.PadAnyDown(0))
            {
                PanelShake(RedScreen);
            }
        }
        if (isBlueFrost)
        {
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.A) ||
            Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.D) ||
            tonTon_CommandManager.PadAnyDown(1))
            {
                PanelShake(BlueScreen);
            }
        }
    }
    private void PanelShake(RectTransform targetPanel)
    {
        if (targetPanel != null)
        {
            targetPanel.DOKill(true);
            targetPanel.DOShakePosition(0.2f, 2f);
        }
    }
    private void UpdateFronzenTimerUI(TextMeshProUGUI targetTimerUI, float remainingTime)
    {
        if (targetTimerUI != null)
            targetTimerUI.text = remainingTime.ToString("F1") + "秒";
    }
    #endregion
    #region 메뉴 패널 토글
    private void ToggleMenuPanel()
    {
        if (menuPanel != null)
        {
            bool isActive = !menuPanel.activeSelf;
            menuPanel.SetActive(isActive);
            if (!Global_DirectionManager.Instance.isIndivisual)
            {
                if (menuRedScore != null && menuBlueScore != null)
                {
                    menuRedScore.text = Global_ScoreManger.Instance.redGetScore.ToString();
                    menuBlueScore.text = Global_ScoreManger.Instance.blueGetScore.ToString();
                }
            }
            if (MouseEvent.Instance != null)
            {
                if (isActive)
                {
                    MouseEvent.Instance.ShowCursor();
                }
                else
                {
                    MouseEvent.Instance.HideCursor();
                }
            }
            else
            {
                Debug.LogWarning("MouseEvent Instance 없음");
            }
        }
    }
    #endregion
}