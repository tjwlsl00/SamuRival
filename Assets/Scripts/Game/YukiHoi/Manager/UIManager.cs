using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using DG.Tweening;
using TMPro;

public class UIManager : MonoBehaviour
{
    // 싱글톤 
    public static UIManager Instance;

    [Header("플레이어 연결")]
    [SerializeField] GameObject[] players;
    private Player red;
    private Player blue;

    [Header("레디 패널 좌표 수치")]
    [SerializeField] float RRtargetPosX = 150f;
    [SerializeField] float RRhiddenPosX = -150f;
    [SerializeField] float BRtargetPosX = -150f;
    [SerializeField] float BRhiddenPosX = 150f;
    [SerializeField] float Animduration = 0.5f;

    [Header("UI")]
    // 레디 패널 
    [SerializeField] RectTransform RedReady;
    [SerializeField] RectTransform BlueReady;
    // 선공, 키보드 입력
    [SerializeField] GameObject MenuPanel;
    [SerializeField] TextMeshProUGUI menuRedScore;
    [SerializeField] TextMeshProUGUI menuBlueScore;
    [SerializeField] GameObject PauseKeyPanel;
    [SerializeField] GameObject DiscriptionPanel;
    [SerializeField] GameObject[] playerDiscriptionPanels;
    [SerializeField] GameObject FirstAttackPanel;
    [SerializeField] GameObject RedFirstPanel;
    [SerializeField] GameObject BlueFirstPanel;
    // 캐릭터 체력
    [SerializeField] GameObject RedHealthBar;
    [SerializeField] GameObject BlueHealthBar;
    // 카운터 게이지 
    [SerializeField] GameObject CounterPanel;
    [SerializeField] GameObject[] C_APanels;
    [SerializeField] GameObject[] RedC_ACount;
    [SerializeField] GameObject[] BlueC_ACount;
    // 각 아이템 패널, ui
    [SerializeField] GameObject ItemPanel;
    [SerializeField] GameObject[] RedActiveStateItemPanel;
    [SerializeField] GameObject[] BlueActiveStateItemPanel;
    [SerializeField] GameObject RedItemPanel;
    [SerializeField] GameObject BlueItemPanel;
    [SerializeField] Image[] RedItems;
    [SerializeField] Image[] BlueItems;
    // 한번 더 패널(공격)
    [SerializeField] GameObject R_OneMoreAttackPanel;
    [SerializeField] GameObject B_OneMoreAttackPanel;
    // 턴 체인지, 공격 찬스 패널
    [SerializeField] GameObject TurnChangePanel;
    [SerializeField] GameObject[] RedHintPanels;
    [SerializeField] GameObject[] BlueHintPanels;
    [SerializeField] GameObject AttackChancePanel;

    // 역할 안내(눈사람): 위 원 = Blue, 아래 원 = Red
    // 각 원의 좌/우 화살표와 키 이미지 색이 "이번 턴 공격 / 방어"에 따라 바뀜
    [System.Serializable]
    public class RoleGuideUI
    {
        public Graphic[] arrows;   // 좌/우 화살표 (공격 = 빨강, 방어 = 파랑 계열로 변경)
        public Image[] keyIcons;   // 화살표 옆 키 이미지 (같은 색으로 살짝 물듦)
    }

    [Header("역할 안내 (눈사람)")]
    [SerializeField] GameObject roleGuideRoot;   // 코인 화면과 종료 화면에서는 숨김
    [SerializeField] RoleGuideUI redGuide;       // 아래 원 (Red)
    [SerializeField] RoleGuideUI blueGuide;      // 위 원 (Blue)
    [SerializeField] Color attackColor = new Color(1f, 0.30f, 0.25f, 1f);   // 공격 (아이템 패널의 공격 색과 동일 계열)
    [SerializeField] Color defenseColor = new Color(0.30f, 0.55f, 1f, 1f);  // 방어
    [SerializeField, Range(0f, 1f)] float keyTintStrength = 0.35f;          // 키 이미지가 물드는 정도
    private readonly bool[] lastRoleIsAttack = new bool[2];
    private bool roleGuideInitialized = false;

    [Header("아이템 패널 열기/닫기 연출")]
    // 열 때: 아래에서 떠오르며 페이드 인 + 아이템이 차례로 통통 튀며 등장
    [SerializeField] float itemPanelOpenDuration = 0.25f;
    [SerializeField] float itemPanelRise = 30f;                    // 시작 위치가 아래로 얼마나 떨어져 있는지(픽셀)
    [SerializeField] float itemStagger = 0.07f;                    // 아이템 사이 등장 간격
    [SerializeField] float itemRiseDistance = 24f;                 // 아이템이 아래에서 올라오는 거리(픽셀)
    [SerializeField] float itemRiseDuration = 0.3f;                // 아이템 하나가 올라오는 시간
    private readonly System.Collections.Generic.Dictionary<RectTransform, Vector2> itemBasePos = new System.Collections.Generic.Dictionary<RectTransform, Vector2>();
    // 닫을 때: 짧고 빠르게
    [SerializeField] float itemPanelCloseDuration = 0.12f;
    // 아이템을 사용하면 사라지는 연출
    [SerializeField] float itemUsedPopScale = 1.3f;
    [SerializeField] float itemUsedPopDuration = 0.12f;
    [SerializeField] float itemUsedVanishDuration = 0.2f;
    // 아이템 패널을 다시 열 때, 남은 아이템을 한쪽으로 모아서 배치
    // Red = 오른쪽으로 모음, Blue = 왼쪽으로 모음 (화면에서 각 패널이 놓인 바깥쪽 방향 기준으로 바꿔도 됨)
    [SerializeField] bool redPackRight = true;
    [SerializeField] bool bluePackRight = false;
    // 한 목록(공격 / 방어)에 들어 있는 아이템 수: 1~2번이 공격 목록, 3~4번이 방어 목록
    [SerializeField] int itemsPerList = 2;
    // 위치가 기대와 다를 때 켜서 콘솔 로그로 확인
    [SerializeField] bool logItemLayout = true;

    [Header("아이템 카드 연결 (1~4번 순서: 공격1, 공격2, 방어3, 방어4)")]
    // 각 아이템 카드의 RectTransform을 직접 연결하면 이름이나 구조와 상관없이 동작
    // 비워 두면 RedItems / BlueItems 이미지에서 자동으로 찾음
    [SerializeField] RectTransform[] redItemRects;
    [SerializeField] RectTransform[] blueItemRects;

    // 목록(Attack/Defense)별 아이템과 원래 칸 위치 (처음 한 번 기록)
    private class ItemGroup
    {
        public Transform list;      // 묶음의 첫 아이템의 부모 (참고용)
        public bool isRed;
        public bool packRight;
        public System.Collections.Generic.List<Transform> items = new System.Collections.Generic.List<Transform>();
        public System.Collections.Generic.List<Vector2> slots = new System.Collections.Generic.List<Vector2>();
    }
    private readonly System.Collections.Generic.Dictionary<string, ItemGroup> itemGroups = new System.Collections.Generic.Dictionary<string, ItemGroup>();
    private bool redGroupsBuilt = false;
    private bool blueGroupsBuilt = false;
    // 사용한 아이템(카드)들: 다음에 패널을 열어도 보이지 않게 함
    private readonly System.Collections.Generic.HashSet<GameObject> usedItemObjects = new System.Collections.Generic.HashSet<GameObject>();
    private readonly System.Collections.Generic.Dictionary<RectTransform, Vector2> itemPanelBasePos = new System.Collections.Generic.Dictionary<RectTransform, Vector2>();

    // 코루틴 
    private Coroutine BlueBlinkCoroutine;
    private Coroutine RedBlinkCoroutine;

    // bool 
    private bool isRedArrowPanelBlink = false;
    private bool isBlueArrowPanelBlink = false;
    private bool isRedUIShown = false;
    private bool isBlueUIShown = false;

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

        red = players[0].GetComponent<Player>();
        blue = players[1].GetComponent<Player>();
    }

    void Start()
    {
        // 게임 UI 비활성화 상태로 시작 
        UnvisibleUI();
    }

    #region 시작 UI 비활성화
    private void UnvisibleUI()
    {
        // 캐릭터 체력바 패널 비활성화 
        RedHealthBar.SetActive(false);
        BlueHealthBar.SetActive(false);
        // 카운터 패널 비활성화
        CounterPanel.SetActive(false);
        // 카운터 초기화 
        UpdateCounterAttack(PlayerType.Red, 0);
        UpdateCounterAttack(PlayerType.Blue, 0);
        // 메뉴 비활성화 
        MenuPanel.gameObject.SetActive(false);
        // PauseKeyPanel.gameObject.SetActive(false);
        // 설명 패널 비활성화
        DiscriptionPanel.gameObject.SetActive(false);
        // 힌트 패널 비활성화 
        for (int i = 0; i < RedHintPanels.Length; i++)
        {
            RedHintPanels[i].SetActive(false);
        }
        for (int i = 0; i < BlueHintPanels.Length; i++)
        {
            BlueHintPanels[i].SetActive(false);
        }
        // 아이템 패널 비활성화
        ItemPanel.SetActive(false);
        UpdateStateItemPanel(0, false);
        UpdateStateItemPanel(1, false);
        // 시작할 때 레드/블루 패널 모두 비활성 상태(0.5f)로 초기화
        ScaleAnimItemPanel(RedItemPanel, false);
        ScaleAnimItemPanel(BlueItemPanel, false);
        // 공격 성공 패널 비활성화
        R_OneMoreAttackPanel.SetActive(false);
        B_OneMoreAttackPanel.SetActive(false);
        // 턴체인지, 공격 찬스 패널 비활성화
        TurnChangePanel.SetActive(false);
        AttackChancePanel.SetActive(false);
        // 역할 안내 비활성화(코인 결정 이후 표시)
        SetRoleGuidesVisible(false);
    }
    #endregion

    void Update()
    {
        if (GameManager.Instance.currentDirection != GameManager.GameDirection.GameEnd)
        {
            // 메뉴 토글 가능 
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                ToggleMenuPanel();
            }

            // 코인(선공결정) 이후 아이템 패널 활성화
            if (GameManager.Instance.currentDirection != GameManager.GameDirection.Coin)
            {
                // 캐릭터 체력바 패널 활성화 
                RedHealthBar.SetActive(true);
                BlueHealthBar.SetActive(true);

                // 카운터 패널 활성화
                CounterPanel.SetActive(true);

                // 퍼즈 버튼 패널 활성화
                // PauseKeyPanel.SetActive(true);

                // 경우에 따른 카운터 패널 배치(레드: 공격일때 레드 카운터 패널 그외 블루 카운터 패널 배치)
                if (CounterPanel.activeSelf && red.currentPlayerDirection == Player.PlayerDirection.Attack)
                {
                    C_APanels[0].SetActive(true);
                    C_APanels[1].SetActive(false);
                }
                else
                {
                    C_APanels[0].SetActive(false);
                    C_APanels[1].SetActive(true);
                }

                // 역할 안내 표시 / 턴이 바뀌면 갱신
                UpdateRoleGuides();

                // 설명 패널 활성화
                DiscriptionPanel.SetActive(true);
                // 아이템 패널 활성화
                ItemPanel.SetActive(true);

                // 플레이별 설명 패널 효과(깜빡임)
                if (!TurnManager.Instance.isRedReady && !ItemManager.Instance.isRedItemGoActive)
                {
                    if (!isRedArrowPanelBlink)
                    {
                        isRedArrowPanelBlink = true;
                        RedBlinkCoroutine = StartCoroutine(Blink(playerDiscriptionPanels[0], 0));
                    }
                }
                else
                {
                    isRedArrowPanelBlink = false;
                    if (RedBlinkCoroutine != null)
                    {
                        StopCoroutine(RedBlinkCoroutine);
                        RedBlinkCoroutine = null;
                    }
                    playerDiscriptionPanels[0].SetActive(false);
                }

                if (!TurnManager.Instance.isBlueReady && !ItemManager.Instance.isBlueItemGoActive)
                {
                    if (!isBlueArrowPanelBlink)
                    {
                        isBlueArrowPanelBlink = true;
                        BlueBlinkCoroutine = StartCoroutine(Blink(playerDiscriptionPanels[1], 1));
                    }
                }
                else
                {
                    isBlueArrowPanelBlink = false;
                    if (BlueBlinkCoroutine != null)
                    {
                        StopCoroutine(BlueBlinkCoroutine);
                        BlueBlinkCoroutine = null;
                    }
                    playerDiscriptionPanels[1].SetActive(false);
                }
            }
        }
        else
        {
            // 퍼즈 버튼 패널 비활성화
            // PauseKeyPanel.SetActive(false);
            // 캐릭터 체력바 패널 비활성화 
            RedHealthBar.SetActive(false);
            BlueHealthBar.SetActive(false);
            // 게이지 패널 비활성화
            CounterPanel.SetActive(false);
            // 설명 패널 비활성화
            DiscriptionPanel.SetActive(false);
            // 아이템 패널 비활성화
            ItemPanel.SetActive(false);
            // 역할 안내 비활성화
            SetRoleGuidesVisible(false);
        }
    }

    #region 역할 안내 (눈사람: 화살표 색 = 이번 턴 공격 / 방어)
    private void SetRoleGuidesVisible(bool visible)
    {
        if (roleGuideRoot != null && roleGuideRoot.activeSelf != visible)
        {
            roleGuideRoot.SetActive(visible);
        }
    }

    // 매 프레임 호출: 처음 표시할 때와 공격/방어가 바뀔 때만 색을 갱신
    private void UpdateRoleGuides()
    {
        if (roleGuideRoot == null) return;

        SetRoleGuidesVisible(true);

        bool redAttack = red.currentPlayerDirection == Player.PlayerDirection.Attack;
        bool blueAttack = blue.currentPlayerDirection == Player.PlayerDirection.Attack;

        if (!roleGuideInitialized || lastRoleIsAttack[0] != redAttack)
        {
            ApplyRoleGuide(redGuide, redAttack, roleGuideInitialized);
            lastRoleIsAttack[0] = redAttack;
        }

        if (!roleGuideInitialized || lastRoleIsAttack[1] != blueAttack)
        {
            ApplyRoleGuide(blueGuide, blueAttack, roleGuideInitialized);
            lastRoleIsAttack[1] = blueAttack;
        }

        roleGuideInitialized = true;
    }

    private void ApplyRoleGuide(RoleGuideUI guide, bool isAttack, bool animate)
    {
        if (guide == null) return;

        Color roleColor = isAttack ? attackColor : defenseColor;
        Color keyColor = Color.Lerp(Color.white, roleColor, keyTintStrength);

        if (guide.arrows != null)
        {
            foreach (Graphic arrow in guide.arrows)
            {
                if (arrow == null) continue;
                TintGuide(arrow, roleColor, animate);
            }
        }

        if (guide.keyIcons != null)
        {
            foreach (Image key in guide.keyIcons)
            {
                if (key == null) continue;
                TintGuide(key, keyColor, animate);
            }
        }
    }

    private void TintGuide(Graphic target, Color color, bool animate)
    {
        DOTween.Kill(target);
        DOTween.Kill(target.transform);
        target.transform.localScale = Vector3.one;

        if (!animate)
        {
            target.color = color;
            return;
        }

        // 색이 부드럽게 바뀌고, 바뀌는 순간 살짝 튀어서 눈에 띄게
        target.DOColor(color, 0.25f);
        target.transform.DOPunchScale(Vector3.one * 0.25f, 0.35f, 6, 0.6f);
    }
    #endregion

    #region 선공 패널 UI 페이드 효과
    public void VisibleFirstAttackPanel(int Direction)
    {
        if (FirstAttackPanel == null || RedFirstPanel == null || BlueFirstPanel == null) return;

        if (Direction == 0)
        {
            RedFirstPanel.gameObject.SetActive(true);
            StartCoroutine(UnvisibleFirstAttackPanel(RedFirstPanel));
        }
        else
        {
            BlueFirstPanel.gameObject.SetActive(true);
            StartCoroutine(UnvisibleFirstAttackPanel(BlueFirstPanel));
        }
    }

    IEnumerator UnvisibleFirstAttackPanel(GameObject panel)
    {
        panel.SetActive(true);
        yield return new WaitForSeconds(2f);
        panel.SetActive(false);
        FirstAttackPanel.gameObject.SetActive(false);
    }
    #endregion

    #region 방향키 선택 시각적 효과(블링크)
    IEnumerator Blink(GameObject panel, int type)
    {
        while (true)
        {
            panel.SetActive(false);
            yield return new WaitForSeconds(1f);
            panel.SetActive(true);
            yield return new WaitForSeconds(1f);
        }
    }
    #endregion

    #region 레디 패널 효과
    public void ShowReadyUI()
    {
        if (TurnManager.Instance.isRedReady && !isRedUIShown)
        {
            isRedUIShown = true;
            RedReady.anchoredPosition = new Vector3(RRhiddenPosX, RedReady.anchoredPosition.y);
            RedReady.DOAnchorPosX(RRtargetPosX, Animduration).SetEase(Ease.OutBack);
        }

        if (TurnManager.Instance.isBlueReady && !isBlueUIShown)
        {
            isBlueUIShown = true;
            BlueReady.anchoredPosition = new Vector3(BRhiddenPosX, BlueReady.anchoredPosition.y);
            BlueReady.DOAnchorPosX(BRtargetPosX, Animduration).SetEase(Ease.OutBack);
        }
    }

    public void HideReadyUI()
    {
        RedReady.DOAnchorPosX(RRhiddenPosX, Animduration).SetEase(Ease.InBack);
        BlueReady.DOAnchorPosX(BRhiddenPosX, Animduration).SetEase(Ease.InBack);

        isRedUIShown = false;
        isBlueUIShown = false;
    }
    #endregion

    #region 공격 성공 효과
    public void SuccessAttack(int SuccessPlayerNum)
    {
        GameObject targetPanel = (SuccessPlayerNum == 0) ? R_OneMoreAttackPanel : B_OneMoreAttackPanel;

        Player targetPlayer = (SuccessPlayerNum == 0) ? red : blue;

        CanvasGroup canvasGroup = targetPanel.GetComponent<CanvasGroup>();
        if (canvasGroup == null) return;

        targetPanel.SetActive(true);
        canvasGroup.alpha = 1f;
        targetPanel.transform.DOKill();
        targetPanel.transform.localScale = Vector3.one * 0.5f;

        PlayerAudio playerAudio = targetPlayer.GetComponent<PlayerAudio>();
        playerAudio?.PlaySuccessAttack();

        Sequence turnSequence = DOTween.Sequence();
        turnSequence
            // 더 빠르게 팝업 (0.3s -> 0.15s)
            .Append(targetPanel.transform.DOScale(1.2f, 0.15f).SetEase(Ease.OutBack))
            // 머무르는 시간 단축 (0.5s -> 0.2s)
            .AppendInterval(0.2f)
            // 사라지는 속도 조절
            .Append(targetPanel.transform.DOScale(0.8f, 0.3f).SetEase(Ease.InBack))
            .Join(canvasGroup.DOFade(0f, 0.3f))
            .OnComplete(() =>
            {
                targetPanel.SetActive(false);
                targetPanel.transform.localScale = Vector3.one;
            });

    }
    #endregion

    #region 스노우 카운트 패널 업데이트(역공)
    public void UpdateCounterAttack(PlayerType playerType, int count)
    {
        // 코드 중복 방지
        GameObject[] targetArray = (playerType == PlayerType.Red) ? RedC_ACount : BlueC_ACount;

        for (int i = 0; i < targetArray.Length; i++)
        {
            bool shouldBeActive = i < count;
            GameObject obj = targetArray[i].gameObject;

            if (shouldBeActive && !obj.activeSelf)
            {
                obj.SetActive(true);
                obj.transform.localScale = Vector3.zero;

                obj.transform.DOScale(1f, 0.5f).SetEase(Ease.OutBack);

                // 눈덩이 추가 효과음
                UIEffect.Instance.PlaySnowball();
            }
            else if (!shouldBeActive && obj.activeSelf)
            {
                obj.SetActive(false);
                obj.transform.localScale = Vector3.one;
            }
        }
    }
    #endregion

    #region 아이템 패널 시각 효과
    // 아이템 패널 활성화 상태 업데이트
    public void UpdateStateItemPanel(int PlayerNum, bool active)
    {
        GameObject[] targetStatusPanels = (PlayerNum == 0) ? RedActiveStateItemPanel : BlueActiveStateItemPanel;

        if (targetStatusPanels != null && targetStatusPanels.Length >= 2)
        {
            int showIndex = active ? 1 : 0;
            int hideIndex = active ? 0 : 1;

            targetStatusPanels[hideIndex].SetActive(false);

            targetStatusPanels[showIndex].SetActive(true);
            targetStatusPanels[showIndex].transform.localScale = Vector3.zero; // 0에서 시작

            // 애니메이션
            targetStatusPanels[showIndex].transform.DOScale(1f, 0.25f).SetEase(Ease.OutBack);
        }
    }

    // 아이템 패널 열기/닫기
    // 열기: 아래에서 떠오르며 페이드 인 -> 아이템이 차례로 통통 튀며 등장
    // 닫기: 빠르게 페이드 아웃
    public void ScaleAnimItemPanel(GameObject panel, bool active)
    {
        RectTransform rt = panel.GetComponent<RectTransform>();
        CanvasGroup group = panel.GetComponent<CanvasGroup>();
        if (group == null) group = panel.AddComponent<CanvasGroup>();

        // 처음 한 번 원래 위치를 기억
        if (!itemPanelBasePos.ContainsKey(rt))
        {
            itemPanelBasePos[rt] = rt.anchoredPosition;
        }
        Vector2 basePos = itemPanelBasePos[rt];

        // 진행 중인 연출 정리 (패널 + 아이템)
        KillItemPanelTweens(panel, rt, group);

        if (active)
        {
            panel.SetActive(true);

            // 캔버스 / 앵커 계산을 확정한 뒤, 이 패널 아이템들의 원래 칸 위치를 처음 한 번만 기록
            // (아이템은 패널을 연 뒤에만 쓸 수 있으므로, 처음 열 때가 항상 원래 위치)
            Canvas.ForceUpdateCanvases();
            BuildItemGroupsFor(panel);

            // 시작 상태: 약간 아래, 투명 (크기 변화 없이 떠오르기만)
            group.alpha = 0f;
            rt.anchoredPosition = basePos + new Vector2(0f, -itemPanelRise);
            rt.localScale = Vector3.one;

            group.DOFade(1f, itemPanelOpenDuration).SetEase(Ease.OutQuad);
            rt.DOAnchorPos(basePos, itemPanelOpenDuration).SetEase(Ease.OutCubic);

            // 남은 아이템을 한쪽으로 모아서 배치한 뒤, 아이템이 차례로 등장
            ArrangeItemsForOpen(panel);
            PopItems(panel, itemPanelOpenDuration * 0.5f);
        }
        else
        {
            group.DOFade(0f, itemPanelCloseDuration).SetEase(Ease.InQuad);
            rt.DOAnchorPos(basePos + new Vector2(0f, -itemPanelRise * 0.3f), itemPanelCloseDuration).SetEase(Ease.InQuad)
              .OnComplete(() =>
              {
                  panel.SetActive(false);

                  // 다음에 열 때를 위해 원래 상태로 복구
                  group.alpha = 1f;
                  rt.anchoredPosition = basePos;
                  rt.localScale = Vector3.one;
              });
        }
    }

    // 패널 안에서 지금 보이는 아이템을 순서대로 아래에서 위로 올라오게 함
    // (크기 변화나 튀는 연출 없이, 위로 떠오르며 또렷해지기만 함)
    private void PopItems(GameObject panel, float startDelay)
    {
        // 레이아웃 그룹이 있으면 위치를 먼저 확정해서 올바른 기준 위치를 읽음
        foreach (ItemGroup group in itemGroups.Values)
        {
            if (group.list == null || group.items.Count == 0 || group.items[0] == null
                || !group.items[0].IsChildOf(panel.transform) || !group.list.gameObject.activeInHierarchy) continue;

            if (group.list.GetComponent<LayoutGroup>() != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(group.list as RectTransform);
            }
        }

        System.Collections.Generic.List<Transform> items = GetVisibleItems(panel);

        for (int i = 0; i < items.Count; i++)
        {
            RectTransform itemRt = items[i] as RectTransform;
            if (itemRt == null) continue;

            CanvasGroup itemGroup = itemRt.GetComponent<CanvasGroup>();
            if (itemGroup == null) itemGroup = itemRt.gameObject.AddComponent<CanvasGroup>();

            // 기준 위치: 레이아웃 그룹이 있으면 방금 확정된 위치, 없으면 기억해 둔 위치
            bool hasLayout = itemRt.parent.GetComponent<LayoutGroup>() != null;
            if (hasLayout || !itemBasePos.ContainsKey(itemRt))
            {
                itemBasePos[itemRt] = (Vector2)itemRt.localPosition;
            }
            Vector2 basePos = itemBasePos[itemRt];

            // 시작 상태: 아래에서 투명하게
            itemRt.localScale = Vector3.one;
            itemRt.localPosition = new Vector3(basePos.x, basePos.y - itemRiseDistance, itemRt.localPosition.z);
            itemGroup.alpha = 0f;

            float delay = startDelay + itemStagger * i;

            itemRt.DOLocalMove(new Vector3(basePos.x, basePos.y, itemRt.localPosition.z), itemRiseDuration).SetDelay(delay).SetEase(Ease.OutCubic);
            itemGroup.DOFade(1f, itemRiseDuration * 0.8f).SetDelay(delay).SetEase(Ease.OutQuad);
        }
    }

    // 지금 화면에 보이는(켜져 있고, 사용하지 않은) 이 패널의 아이템들
    private System.Collections.Generic.List<Transform> GetVisibleItems(GameObject panel)
    {
        System.Collections.Generic.List<Transform> items = new System.Collections.Generic.List<Transform>();

        foreach (ItemGroup group in itemGroups.Values)
        {
            if (group.items.Count == 0 || group.items[0] == null || !group.items[0].IsChildOf(panel.transform)) continue;

            foreach (Transform item in group.items)
            {
                if (item == null || usedItemObjects.Contains(item.gameObject)) continue;
                if (item.gameObject.activeInHierarchy) items.Add(item);
            }
        }

        return items;
    }

    private void KillItemPanelTweens(GameObject panel, RectTransform rt, CanvasGroup group)
    {
        DOTween.Kill(rt);
        DOTween.Kill(group);

        foreach (ItemGroup itemGroup in itemGroups.Values)
        {
            if (itemGroup.items.Count == 0 || itemGroup.items[0] == null || !itemGroup.items[0].IsChildOf(panel.transform)) continue;

            bool hasLayout = itemGroup.list != null && itemGroup.list.GetComponent<LayoutGroup>() != null;

            foreach (Transform item in itemGroup.items)
            {
                if (item == null) continue;

                DOTween.Kill(item);

                CanvasGroup cg = item.GetComponent<CanvasGroup>();
                if (cg != null) DOTween.Kill(cg);

                // 이미 사용한 아이템은 연출이 중간에 끊겨도 숨긴 채로 유지
                if (usedItemObjects.Contains(item.gameObject))
                {
                    item.gameObject.SetActive(false);
                    continue;
                }

                // 연출이 중간에 끊겨도 원래 상태로 복구
                item.localScale = Vector3.one;
                if (cg != null) cg.alpha = 1f;

                RectTransform itemRt = item as RectTransform;
                if (itemRt != null && !hasLayout && itemBasePos.TryGetValue(itemRt, out Vector2 saved))
                {
                    itemRt.localPosition = new Vector3(saved.x, saved.y, itemRt.localPosition.z);
                }
            }
        }
    }

    // 아이템 사용 효과: 살짝 커졌다가 작아지며 사라짐 -> 이후 패널을 열어도 보이지 않음
    public void UpdateRedItemImage(int num)
    {
        PlayItemUsedEffect(GetItemRoot(true, num));
    }

    public void UpdateBlueItemImage(int num)
    {
        PlayItemUsedEffect(GetItemRoot(false, num));
    }

    // ---------- 아이템 카드 찾기 / 목록별 정리 ----------
    // 연결한 RectTransform이 있으면 그것을, 없으면 이미지에서 카드를 찾음
    private Transform GetItemRoot(bool isRed, int num)
    {
        RectTransform[] rects = isRed ? redItemRects : blueItemRects;
        if (rects != null && num >= 0 && num < rects.Length && rects[num] != null)
        {
            return rects[num];
        }

        Image[] images = isRed ? RedItems : BlueItems;
        if (images != null && num >= 0 && num < images.Length && images[num] != null)
        {
            return FindItemRoot(images[num]);
        }

        return null;
    }

    // 아이콘 이미지가 카드 안쪽에 있어도 목록(Attack/Defense)의 바로 아래 카드 전체를 찾음
    private Transform FindItemRoot(Image itemImage)
    {
        Transform t = itemImage.transform;

        while (t != null && t.parent != null)
        {
            if (t.parent.name == "Attack" || t.parent.name == "Defense") return t;
            t = t.parent;
        }

        return itemImage.transform;
    }

    // 열려는 패널에 속한 팀(Red / Blue)의 아이템 묶음을 처음 한 번만 만든다
    private void BuildItemGroupsFor(GameObject panel)
    {
        if (!redGroupsBuilt)
        {
            Transform first = GetItemRoot(true, 0);
            if (first != null && first.IsChildOf(panel.transform))
            {
                redGroupsBuilt = true;
                AddItemsToGroups(true);
            }
        }

        if (!blueGroupsBuilt)
        {
            Transform first = GetItemRoot(false, 0);
            if (first != null && first.IsChildOf(panel.transform))
            {
                blueGroupsBuilt = true;
                AddItemsToGroups(false);
            }
        }
    }

    // 카드의 중심 위치를 부모 기준 좌표로 계산 (앵커 프리셋이나 피벗이 달라도 같은 기준으로 비교 가능)
    private Vector2 CenterInParent(RectTransform rt)
    {
        Vector3 worldCenter = rt.TransformPoint(rt.rect.center);
        return (Vector2)rt.parent.InverseTransformPoint(worldCenter);
    }

    // 아이템을 번호 순서대로 묶음 (itemsPerList개씩): 1~2번 = 공격 목록, 3~4번 = 방어 목록
    // 카드가 어떤 부모 아래에 있든 상관없이 번호로 묶기 때문에 구조가 달라도 동작함
    private void AddItemsToGroups(bool isRed)
    {
        int redCount = Mathf.Max(redItemRects != null ? redItemRects.Length : 0, RedItems != null ? RedItems.Length : 0);
        int blueCount = Mathf.Max(blueItemRects != null ? blueItemRects.Length : 0, BlueItems != null ? BlueItems.Length : 0);
        int count = isRed ? redCount : blueCount;
        int perList = Mathf.Max(1, itemsPerList);

        for (int num = 0; num < count; num++)
        {
            Transform root = GetItemRoot(isRed, num);
            RectTransform rootRt = root as RectTransform;
            if (rootRt == null || root.parent == null) continue;

            string key = (isRed ? "Red_" : "Blue_") + (num / perList);

            if (!itemGroups.TryGetValue(key, out ItemGroup group))
            {
                group = new ItemGroup();
                group.list = root.parent;
                group.isRed = isRed;
                group.packRight = isRed ? redPackRight : bluePackRight;
                itemGroups[key] = group;
            }

            group.items.Add(root);
            group.slots.Add(CenterInParent(rootRt));   // 카드의 중심 위치 (앵커 / 피벗이 달라도 비교 가능)
        }

        if (logItemLayout)
        {
            foreach (var pair in itemGroups)
            {
                if (pair.Value.isRed != isRed) continue;

                string slotText = "";
                foreach (Vector2 slot in pair.Value.slots) slotText += slot + " ";
                Debug.Log($"[아이템 묶음] {pair.Key}: 아이템 {pair.Value.items.Count}개, 칸 위치 {slotText}");
            }
        }
    }

    // 패널을 다시 열 때: 사용하지 않은 아이템을 정해진 방향(Red = 오른쪽, Blue = 왼쪽)의 칸으로 모음
    // 원래 칸 위치는 처음 기록해 둔 값을 쓰고, 남은 아이템들의 좌우 순서는 유지함
    private void ArrangeItemsForOpen(GameObject panel)
    {
        foreach (ItemGroup group in itemGroups.Values)
        {
            if (group.items.Count == 0 || group.items[0] == null || !group.items[0].IsChildOf(panel.transform)) continue;

            // 레이아웃 그룹이 있으면 위치를 직접 옮기지 않고, 정렬 방향(Child Alignment)만 Red = 오른쪽 / Blue = 왼쪽으로 맞춤
            // 위아래 정렬(Upper / Middle / Lower)은 원래 설정을 유지
            LayoutGroup layoutGroup = group.list != null ? group.list.GetComponent<LayoutGroup>() : null;
            if (layoutGroup != null)
            {
                int anchor = (int)layoutGroup.childAlignment;
                int row = anchor / 3;                       // 0 위, 1 가운데, 2 아래
                int column = group.packRight ? 2 : 0;       // 0 왼쪽, 2 오른쪽
                layoutGroup.childAlignment = (TextAnchor)(row * 3 + column);

                if (logItemLayout)
                {
                    Debug.Log($"[아이템 배치] {group.list.name}: Layout Group 정렬을 {layoutGroup.childAlignment}로 변경 ({(group.isRed ? "Red" : "Blue")})");
                }
                continue;
            }

            int total = group.items.Count;

            // 아직 사용하지 않은 아이템 (원래 칸의 왼쪽 -> 오른쪽 순서)
            System.Collections.Generic.List<int> remaining = new System.Collections.Generic.List<int>();
            for (int i = 0; i < total; i++)
            {
                if (group.items[i] == null || usedItemObjects.Contains(group.items[i].gameObject)) continue;
                remaining.Add(i);
            }
            remaining.Sort((a, b) => group.slots[a].x.CompareTo(group.slots[b].x));

            // 칸 위치도 왼쪽 -> 오른쪽 순서로 정렬
            System.Collections.Generic.List<Vector2> sortedSlots = new System.Collections.Generic.List<Vector2>(group.slots);
            sortedSlots.Sort((a, b) => a.x.CompareTo(b.x));

            // 모을 방향: 오른쪽이면 맨 오른쪽 칸들, 왼쪽이면 맨 왼쪽 칸들
            int startSlot = group.packRight ? sortedSlots.Count - remaining.Count : 0;

            if (logItemLayout)
            {
                string slotText = "";
                foreach (Vector2 slot in sortedSlots) slotText += slot + " ";
                Debug.Log($"[아이템 배치] {(group.isRed ? "Red" : "Blue")} 남은 {remaining.Count}/{total}개, 모으는 방향 {(group.packRight ? "오른쪽" : "왼쪽")}, 시작 칸 {startSlot}, 칸 위치(왼쪽->오른쪽) {slotText}");
            }

            for (int k = 0; k < remaining.Count; k++)
            {
                RectTransform itemRt = group.items[remaining[k]] as RectTransform;
                if (itemRt == null) continue;

                Vector2 targetCenter = sortedSlots[startSlot + k];

                // 카드의 중심을 목표 칸의 중심에 맞춤 (앵커 / 피벗 / 크기가 카드마다 달라도 정확히 맞음)
                Vector2 currentCenter = CenterInParent(itemRt);
                Vector3 newLocal = itemRt.localPosition + (Vector3)(targetCenter - currentCenter);

                // 패널이 열리는 연출의 기준 위치도 같이 갱신
                itemBasePos[itemRt] = (Vector2)newLocal;
                DOTween.Kill(itemRt);
                itemRt.localPosition = newLocal;
            }
        }
    }

    private void PlayItemUsedEffect(Transform root)
    {
        if (root == null) return;

        GameObject go = root.gameObject;

        // 사용한 아이템으로 기록 (패널을 다시 열 때 숨김 유지)
        usedItemObjects.Add(go);

        CanvasGroup group = go.GetComponent<CanvasGroup>();
        if (group == null) group = go.AddComponent<CanvasGroup>();

        DOTween.Kill(root);
        DOTween.Kill(group);

        group.alpha = 1f;
        root.localScale = Vector3.one;

        Sequence seq = DOTween.Sequence();
        seq.Append(root.DOScale(itemUsedPopScale, itemUsedPopDuration).SetEase(Ease.OutQuad));
        seq.Append(root.DOScale(0f, itemUsedVanishDuration).SetEase(Ease.InBack));
        seq.Join(group.DOFade(0f, itemUsedVanishDuration));

        seq.OnComplete(() =>
        {
            go.SetActive(false);

            // 상태는 깨끗하게
            group.alpha = 1f;
            root.localScale = Vector3.one;
        });
    }
    #endregion

    #region 힌트 패널 시각효과 
    public void VisibleHintPanel(int PlayerNum, int SelectIndex)
    {
        GameObject[] targetPanels = (PlayerNum == 0) ? BlueHintPanels : RedHintPanels;

        if (SelectIndex >= 0 && SelectIndex < targetPanels.Length)
        {
            GameObject activePanel = targetPanels[SelectIndex];

            // 크기 애니메이션
            activePanel.transform.DOKill();
            activePanel.SetActive(true);
            activePanel.transform.localScale = Vector3.zero;
            activePanel.transform.DOScale(Vector3.one, 0.3f).SetEase(Ease.OutBack);
        }
    }

    public void UnvisibleHintPanel(int PlayerNum)
    {
        GameObject[] targetPanels = (PlayerNum == 0) ? BlueHintPanels : RedHintPanels;

        for (int i = 0; i < targetPanels.Length; i++)
        {
            if (targetPanels[i] != null)
            {
                targetPanels[i].SetActive(false);
            }
        }
    }
    #endregion

    #region 턴 체인지, 공격 찬스 패널 효과(페이드, 통통 효과)
    public void VisibleTurnChangePanel()
    {
        CanvasGroup canvasGroup = TurnChangePanel.GetComponent<CanvasGroup>();

        if (canvasGroup != null)
        {
            TurnChangePanel.SetActive(true);
            canvasGroup.alpha = 1f;

            TurnChangePanel.transform.DOKill();
            TurnChangePanel.transform.localScale = Vector3.one * 0.8f;

            Sequence turnSequence = DOTween.Sequence();
            turnSequence.Append(TurnChangePanel.transform.DOScale(1.1f, 0.3f).SetEase(Ease.OutBack)).AppendInterval(0.5f).Append(TurnChangePanel.transform.DOScale(0.5f, 0.5f).SetEase(Ease.InBack)).Join(canvasGroup.DOFade(0f, 0.5f)).OnComplete(() =>
            {
                TurnChangePanel.SetActive(false);
                TurnChangePanel.transform.localScale = Vector3.one;
            });
        }
    }

    public void VisibleAttackChancePanel()
    {
        CanvasGroup canvasGroup = AttackChancePanel.GetComponent<CanvasGroup>();

        if (canvasGroup != null)
        {
            AttackChancePanel.SetActive(true);
            canvasGroup.alpha = 1f;

            AttackChancePanel.transform.DOKill();
            AttackChancePanel.transform.localScale = Vector3.one * 0.8f;

            Sequence turnSequence = DOTween.Sequence();
            turnSequence.Append(AttackChancePanel.transform.DOScale(1.1f, 0.3f).SetEase(Ease.OutBack)).AppendInterval(0.5f).Append(AttackChancePanel.transform.DOScale(0.5f, 0.5f).SetEase(Ease.InBack)).Join(canvasGroup.DOFade(0f, 0.5f)).OnComplete(() =>
            {
                AttackChancePanel.SetActive(false);
                AttackChancePanel.transform.localScale = Vector3.one;
            });
        }
    }
    #endregion

    #region 메뉴 패널 토글
    void ToggleMenuPanel()
    {
        if (MenuPanel != null)
        {
            bool isActive = !MenuPanel.activeSelf;
            MenuPanel.SetActive(isActive);

            // 스코어 값 가져오기 
            if (!Global_DirectionManager.Instance.isIndivisual)
                if (menuRedScore != null && menuBlueScore != null)
                {
                    menuRedScore.text = Global_ScoreManger.Instance.redGetScore.ToString();

                    menuBlueScore.text = Global_ScoreManger.Instance.blueGetScore.ToString();
                }

            // 마우스 포인트 관련 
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