using UnityEngine;

public class ItemManager : MonoBehaviour
{
    // 싱글톤 
    public static ItemManager Instance;

    [Header("오브젝트 참조")]
    [SerializeField] GameObject[] players;
    [SerializeField] GameObject[] PlayerItemPanels;

    // bool
    public bool isRedItemGoActive = false;
    public bool isBlueItemGoActive = false;
    bool RedSelected = false;
    bool BlueSelected = false;
    public bool RedUseItem1 = false;
    public bool RedUseItem2 = false;
    public bool RedUseItem3 = false;
    public bool RedUseItem4 = false;
    public bool BlueUseItem1 = false;
    public bool BlueUseItem2 = false;
    public bool BlueUseItem3 = false;
    public bool BlueUseItem4 = false;

    // 스크립트 참조 
    private Player red;
    private Player blue;
    private PlayerState redState;
    private SnowballSocket redSnowballSocket;
    private SnowManHead redSMHead;
    private PlayerAudio redAudio;
    private PlayerState blueState;
    private SnowballSocket blueSnowballSocket;
    private SnowManHead blueSMHead;
    private PlayerAudio blueAudio;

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
        redState = players[0].GetComponent<PlayerState>();
        redSnowballSocket = players[0].GetComponent<SnowballSocket>();
        redSMHead = players[0].GetComponent<SnowManHead>();
        redAudio = players[0].GetComponent<PlayerAudio>();
        blueState = players[1].GetComponent<PlayerState>();
        blueSnowballSocket = players[1].
        GetComponent<SnowballSocket>();
        blueSMHead = players[1].GetComponent<SnowManHead>();
        blueAudio = players[1].GetComponent<PlayerAudio>();
    }

    void Update()
    {
        // 게임 일시정지
        if (GameManager.Instance.isPaused) return;

        if (GameManager.Instance.currentDirection == GameManager.GameDirection.Ready)
        {
            ToggleItemSocket();
            CheckActive();
        }
    }

    #region 아이템 소켓 토글
    void ToggleItemSocket()
    {
        if (!TurnManager.Instance.isRedReady && !red.isAI)
        {
            if (red.InputDown(KeyCode.RightControl, PadButton.ItemToggle))
            {
                isRedItemGoActive = !isRedItemGoActive;
                Debug.Log(isRedItemGoActive ? "레드 아이템 창 활성화" : "레드 아이템 창 비활성화");

                // 자기 턴에 맞는 아이템 목록만 표시 (공격 턴 = 공격 아이템, 방어 턴 = 방어 아이템)
                ShowItemListForTurn(0, red);

                // 아이템 패널 활성화 
                UIManager.Instance.UpdateStateItemPanel(0, isRedItemGoActive);
                UIManager.Instance.ScaleAnimItemPanel(PlayerItemPanels[0], isRedItemGoActive);

                // 활성화 효과음
                UIEffect.Instance.PlayItemActive();
            }
        }

        if (!TurnManager.Instance.isBlueReady && !blue.isAI)
        {
            if (blue.InputDown(KeyCode.LeftControl, PadButton.ItemToggle))
            {
                isBlueItemGoActive = !isBlueItemGoActive;
                Debug.Log(isBlueItemGoActive ? "블루 아이템 창 활성화" : "블루 아이템 창 비활성화");

                // 자기 턴에 맞는 아이템 목록만 표시 (공격 턴 = 공격 아이템, 방어 턴 = 방어 아이템)
                ShowItemListForTurn(1, blue);

                // 아이템 패널 활성화
                UIManager.Instance.UpdateStateItemPanel(1, isBlueItemGoActive);
                UIManager.Instance.ScaleAnimItemPanel(PlayerItemPanels[1], isBlueItemGoActive);

                // 활성화 효과음
                UIEffect.Instance.PlayItemActive();
            }
        }
    }

    // 자기 턴에 맞는 아이템 목록만 보이게 함
    // 공격 턴이면 "Attack" 목록만, 방어 턴이면 "Defense" 목록만 활성화
    void ShowItemListForTurn(int playerNum, Player player)
    {
        Transform attack = PlayerItemPanels[playerNum].transform.Find("Attack");
        Transform defense = PlayerItemPanels[playerNum].transform.Find("Defense");

        if (attack == null || defense == null) return;

        bool isAttackTurn = player.currentPlayerDirection == Player.PlayerDirection.Attack;

        // 이전에 흐리게 해 둔 값이 남지 않도록 알파는 항상 1로 복구
        CanvasGroup attackGroup = attack.GetComponent<CanvasGroup>();
        CanvasGroup defenseGroup = defense.GetComponent<CanvasGroup>();
        if (attackGroup != null) attackGroup.alpha = 1f;
        if (defenseGroup != null) defenseGroup.alpha = 1f;

        attack.gameObject.SetActive(isAttackTurn);
        defense.gameObject.SetActive(!isAttackTurn);
    }

    // 아이템 선택, 방향 동시 선택 방지(1프레임 대기)
    // 사용한 아이템이 사라지는 연출이 보이도록, 패널은 조금 더 열어 뒀다가 닫음
    // 사라지는 연출 + 남은 아이템이 앞 칸으로 이동하는 시간만큼 열어 둠
    [SerializeField] float usedItemCloseDelay = 0.55f;

    private System.Collections.IEnumerator ClosePanelAfterFrame(int playerIndex)
    {
        yield return null;

        // 선택 상태는 바로 해제 (방향 선택 입력과 겹치지 않게 하는 기존 동작 유지)
        if (playerIndex == 0) isRedItemGoActive = false;
        else isBlueItemGoActive = false;

        // 아이템이 사라지는 연출이 끝날 때까지 대기
        yield return new WaitForSeconds(usedItemCloseDelay);

        // 그 사이에 플레이어가 패널을 다시 열었다면 닫지 않음
        if (playerIndex == 0)
        {
            if (!isRedItemGoActive) UIManager.Instance.ScaleAnimItemPanel(PlayerItemPanels[0], false);
        }
        else
        {
            if (!isBlueItemGoActive) UIManager.Instance.ScaleAnimItemPanel(PlayerItemPanels[1], false);
        }
    }
    #endregion

    #region 활성화 체크 / 아이템 사용 
    void CheckActive()
    {
        if (isRedItemGoActive)
        {
            CanUseItem(0);
        }
        else if (isBlueItemGoActive)
        {
            CanUseItem(1);
        }
    }

    void CanUseItem(int playerNum)
    {
        if (playerNum == 0)
        {
            Player red = players[0].GetComponent<Player>();

            if (red != null)
            {
                if (!RedSelected)
                {
                    if (red.currentPlayerDirection == Player.PlayerDirection.Attack)
                    {
                        if (red.InputDown(KeyCode.UpArrow, PadButton.ItemUp) && !RedUseItem1)
                        {
                            // 아이템 복수 선택 방지 
                            RedSelected = true;

                            // 아이템 선택, 효과 
                            RedUseItem1 = true;
                            Debug.Log("레드 아이템 1");
                            redState.Item1Effect = true;

                            // 아이템 ui 비활성화
                            UIManager.Instance.UpdateRedItemImage(0);

                            // 파티클(소켓)
                            redSnowballSocket.ToggleSocketParticle();

                            // 아이템 창 비활성화
                            CloseItemPanel(0);

                        }
                        else if (red.InputDown(KeyCode.LeftArrow, PadButton.ItemLeft) && !RedUseItem2 && TurnManager.Instance.isBlueReady)
                        {
                            // 아이템 복수 선택 방지 
                            RedSelected = true;

                            // 아이템 선택, 효과 
                            RedUseItem2 = true;
                            Debug.Log("레드 아이템 2");
                            redState.Item2Effect = true;

                            // 아이템 ui 비활성화
                            UIManager.Instance.UpdateRedItemImage(1);

                            // 아이템 창 비활성화
                            CloseItemPanel(0);

                            // 힌트 패널 활성화
                            UIManager.Instance.VisibleHintPanel(0, TurnManager.Instance.BlueSelectedOption);
                        }
                    }
                    else
                    {
                        if (red.InputDown(KeyCode.DownArrow, PadButton.ItemDown) && !RedUseItem3)
                        {
                            // 아이템 복수 선택 방지 
                            RedSelected = true;

                            // 아이템 선택, 효과 
                            RedUseItem3 = true;
                            Debug.Log("레드 아이템 2");
                            redState.Item3Effect = true;

                            // 스노우맨 머리 활성화
                            redSMHead.ToggleSnowHead();

                            // 장착 효과음
                            redAudio.PlayWearSnowHead();

                            // 아이템 ui 비활성화
                            UIManager.Instance.UpdateRedItemImage(2);

                            // 아이템 창 비활성화
                            CloseItemPanel(0);

                        }
                        else if (red.InputDown(KeyCode.RightArrow, PadButton.ItemRight) && !RedUseItem4)
                        {
                            // 아이템 복수 선택 방지 
                            RedSelected = true;

                            // 아이템 선택, 효과 
                            RedUseItem4 = true;
                            Debug.Log("레드 아이템 3");

                            // 아이템 ui 비활성화
                            UIManager.Instance.UpdateRedItemImage(3);

                            // 턴 리셋
                            StartCoroutine(TurnManager.Instance.ResetTurn(true, false));

                            // 아이템 창 비활성화
                            CloseItemPanel(0);
                        }
                    }
                }
                else
                {
                    Debug.Log("레드-이미 아이템 선택함.");
                }
            }

        }
        else
        {
            Player blue = players[1].GetComponent<Player>();

            if (blue != null)
            {
                if (!BlueSelected)
                {
                    if (blue.currentPlayerDirection == Player.PlayerDirection.Attack)
                    {
                        if (blue.InputDown(KeyCode.W, PadButton.ItemUp) && !BlueUseItem1)
                        {
                            // 아이템 복수 선택 방지 
                            BlueSelected = true;

                            // 아이템 선택, 효과 
                            BlueUseItem1 = true;
                            Debug.Log("블루 아이템 1");
                            blueState.Item1Effect = true;

                            // 아이템 ui 비활성화
                            UIManager.Instance.UpdateBlueItemImage(0);

                            // 파티클(소켓)
                            blueSnowballSocket.ToggleSocketParticle();

                            // 아이템 창 비활성화
                            CloseItemPanel(1);

                        }
                        else if (blue.InputDown(KeyCode.A, PadButton.ItemLeft) && !BlueUseItem2 && TurnManager.Instance.isRedReady)
                        {
                            // 아이템 복수 선택 방지 
                            BlueSelected = true;

                            // 아이템 선택, 효과 
                            BlueUseItem2 = true;
                            Debug.Log("레드 아이템 2");
                            blueState.Item2Effect = true;

                            // 아이템 ui 비활성화
                            UIManager.Instance.UpdateBlueItemImage(1);

                            // 아이템 창 비활성화
                            CloseItemPanel(1);

                            // 힌트 패널 활성화
                            UIManager.Instance.VisibleHintPanel(1, TurnManager.Instance.RedSelectedOption);
                        }
                    }
                    else
                    {
                        if (blue.InputDown(KeyCode.S, PadButton.ItemDown) && !BlueUseItem3)
                        {
                            // 아이템 복수 선택 방지 
                            BlueSelected = true;

                            // 아이템 선택, 효과 
                            BlueUseItem3 = true;
                            Debug.Log("블루 아이템 2");
                            blueState.Item3Effect = true;

                            // 스노우맨 머리 활성화
                            blueSMHead.ToggleSnowHead();

                            // 장착 효과음
                            blueAudio.PlayWearSnowHead();

                            // 아이템 ui 비활성화
                            UIManager.Instance.UpdateBlueItemImage(2);

                            // 아이템 창 비활성화
                            CloseItemPanel(1);

                        }
                        else if (blue.InputDown(KeyCode.D, PadButton.ItemRight) && !BlueUseItem4)
                        {
                            // 아이템 복수 선택 방지 
                            BlueSelected = true;

                            // 아이템 선택, 효과 
                            BlueUseItem4 = true;
                            Debug.Log("블루 아이템 3");

                            // 아이템 ui 비활성화
                            UIManager.Instance.UpdateBlueItemImage(3);

                            // 턴 리셋
                            StartCoroutine(TurnManager.Instance.ResetTurn(true, false));

                            // 아이템 창 비활성화
                            CloseItemPanel(1);
                        }
                    }
                }
                else
                {
                    Debug.Log("블루-이미 아이템 선택함");
                }
            }
        }
    }

    void CloseItemPanel(int playerIndex)
    {
        StartCoroutine(ClosePanelAfterFrame(playerIndex));
    }

    // AI 전용 아이템 사용
    // playerNum: 0 = Red, 1 = Blue / itemNo: 1 = 2배 데미지, 2 = 힌트, 3 = 반사, 4 = 턴 변경
    public bool AIUseItem(int playerNum, int itemNo)
    {
        if (GameManager.Instance.currentDirection != GameManager.GameDirection.Ready) return false;

        bool isRed = (playerNum == 0);

        // 이번 턴에 이미 아이템을 골랐으면 불가
        if (isRed ? RedSelected : BlueSelected) return false;

        Player player = isRed ? red : blue;
        PlayerState state = isRed ? redState : blueState;
        bool isAttack = player.currentPlayerDirection == Player.PlayerDirection.Attack;

        switch (itemNo)
        {
            // 1번: 공격 턴, 2배 데미지
            case 1:
                {
                    if (!isAttack) return false;
                    if (isRed ? RedUseItem1 : BlueUseItem1) return false;

                    state.Item1Effect = true;

                    if (isRed)
                    {
                        RedSelected = true;
                        RedUseItem1 = true;
                        UIManager.Instance.UpdateRedItemImage(0);
                        redSnowballSocket.ToggleSocketParticle();
                    }
                    else
                    {
                        BlueSelected = true;
                        BlueUseItem1 = true;
                        UIManager.Instance.UpdateBlueItemImage(0);
                        blueSnowballSocket.ToggleSocketParticle();
                    }
                    return true;
                }

            // 2번: 공격 턴, 힌트 (상대가 이미 방향을 선택했을 때만 가능)
            case 2:
                {
                    if (!isAttack) return false;
                    if (isRed ? RedUseItem2 : BlueUseItem2) return false;
                    if (!(isRed ? TurnManager.Instance.isBlueReady : TurnManager.Instance.isRedReady)) return false;

                    state.Item2Effect = true;

                    if (isRed)
                    {
                        RedSelected = true;
                        RedUseItem2 = true;
                        UIManager.Instance.UpdateRedItemImage(1);
                        UIManager.Instance.VisibleHintPanel(0, TurnManager.Instance.BlueSelectedOption);
                    }
                    else
                    {
                        BlueSelected = true;
                        BlueUseItem2 = true;
                        UIManager.Instance.UpdateBlueItemImage(1);
                        UIManager.Instance.VisibleHintPanel(1, TurnManager.Instance.RedSelectedOption);
                    }
                    return true;
                }

            // 3번: 방어 턴, 반사(스노우맨 머리)
            case 3:
                {
                    if (isAttack) return false;
                    if (isRed ? RedUseItem3 : BlueUseItem3) return false;

                    state.Item3Effect = true;

                    if (isRed)
                    {
                        RedSelected = true;
                        RedUseItem3 = true;
                        redSMHead.ToggleSnowHead();
                        redAudio.PlayWearSnowHead();
                        UIManager.Instance.UpdateRedItemImage(2);
                    }
                    else
                    {
                        BlueSelected = true;
                        BlueUseItem3 = true;
                        blueSMHead.ToggleSnowHead();
                        blueAudio.PlayWearSnowHead();
                        UIManager.Instance.UpdateBlueItemImage(2);
                    }
                    return true;
                }

            // 4번: 방어 턴, 턴 변경
            case 4:
                {
                    if (isAttack) return false;
                    if (isRed ? RedUseItem4 : BlueUseItem4) return false;

                    if (isRed)
                    {
                        RedSelected = true;
                        RedUseItem4 = true;
                        UIManager.Instance.UpdateRedItemImage(3);
                    }
                    else
                    {
                        BlueSelected = true;
                        BlueUseItem4 = true;
                        UIManager.Instance.UpdateBlueItemImage(3);
                    }

                    StartCoroutine(TurnManager.Instance.ResetTurn(true, false));
                    return true;
                }
        }

        return false;
    }
    #endregion

    #region 아이템 선택 상태 리셋
    public void ResetSelected()
    {
        RedSelected = false;
        BlueSelected = false;
    }
    #endregion

    #region 아이템 효과 제거 
    // playSound: 스노우맨 머리를 벗을 때 효과음 재생 여부 (게임 종료 시에는 재생하지 않음)
    public void DeleteItemEffect(bool playSound = true)
    {
        Debug.Log("모든 아이템 효과 제거");

        // 레드 플레이어 (독립적인 if문 사용)
        if (redState.Item1Effect)
        {
            redSnowballSocket.ToggleSocketParticle();
            redState.Item1Effect = false; // 처리 후 즉시 초기화
        }

        if (redState.Item2Effect)
        {
            UIManager.Instance.UnvisibleHintPanel(0);
            redState.Item2Effect = false;
        }

        if (redState.Item3Effect)
        {
            // 스노우맨 머리 비활성화 (토글 방식이므로 다시 호출하면 꺼짐)
            redSMHead.ToggleSnowHead();
            if (playSound) redAudio.PlayWearSnowHead();
            redState.Item3Effect = false;
        }

        // 블루 플레이어
        if (blueState.Item1Effect)
        {
            blueSnowballSocket.ToggleSocketParticle();
            blueState.Item1Effect = false;
        }

        if (blueState.Item2Effect)
        {
            UIManager.Instance.UnvisibleHintPanel(1);
            blueState.Item2Effect = false;
        }

        if (blueState.Item3Effect)
        {
            blueSMHead.ToggleSnowHead();
            if (playSound) blueAudio.PlayWearSnowHead();
            blueState.Item3Effect = false;
        }
    }

    // 게임 승부가 났을 때: 사용 중이던 아이템의 시각 효과(소켓 파티클, 눈사람 머리, 힌트 패널)를 모두 제거
    public void ClearItemEffectsOnGameEnd()
    {
        // 열려 있던 아이템 패널은 닫음 (이후 아이템 입력도 막힘)
        if (isRedItemGoActive)
        {
            isRedItemGoActive = false;
            UIManager.Instance.ScaleAnimItemPanel(PlayerItemPanels[0], false);
        }

        if (isBlueItemGoActive)
        {
            isBlueItemGoActive = false;
            UIManager.Instance.ScaleAnimItemPanel(PlayerItemPanels[1], false);
        }

        // 효과음 없이 효과만 제거
        DeleteItemEffect(false);
    }
    #endregion
}