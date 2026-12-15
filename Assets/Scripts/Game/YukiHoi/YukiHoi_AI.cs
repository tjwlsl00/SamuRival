using UnityEngine;

// 혼자 하기 모드에서 AI 진영의 Player 오브젝트에 Player.Start()가 자동으로 붙여 줍니다.
// 난이도: 쉬움
public class YukiHoi_AI : MonoBehaviour
{
    [Header("난이도: 쉬움")]
    [SerializeField] float minThinkTime = 1.5f;   // 선택까지 걸리는 최소 시간(초)
    [SerializeField] float maxThinkTime = 3.5f;   // 선택까지 걸리는 최대 시간(초)
    // 직전 선택을 반복하려는 경향 (높을수록 예측하기 쉬움)
    [SerializeField, Range(0f, 1f)] float repeatBias = 0.4f;
    // 힌트 아이템을 보고 올바르게 고를 확률 (낮을수록 실수가 잦음)
    [SerializeField, Range(0f, 1f)] float hintFollowChance = 0.85f;
    // 힌트를 쓰려고 상대 선택을 기다리는 최대 시간(초)
    [SerializeField] float hintWaitTime = 3f;

    private Player player;
    private PlayerState myState;
    private PlayerState enemyState;
    private int teamIndex;          // 0 = Red, 1 = Blue

    private bool isScheduled = false;
    private float decideTime = 0f;
    private float hintDeadline = 0f;
    private bool wantHint = false;
    private int lastOption = -1;

    void Awake()
    {
        player = GetComponent<Player>();
    }

    void Start()
    {
        teamIndex = (player.teamSide == Player.TeamSide.Red) ? 0 : 1;

        myState = GetComponent<PlayerState>();
        Player enemy = (teamIndex == 0) ? TurnManager.Instance.blue : TurnManager.Instance.red;
        enemyState = enemy.GetComponent<PlayerState>();
    }

    void Update()
    {
        if (GameManager.Instance == null || TurnManager.Instance == null) return;
        if (GameManager.Instance.isPaused) return;

        // 선택 가능한 때(Ready)가 아니거나 스턴 중이면 대기
        bool isStunned = TurnManager.Instance.isRedStun || TurnManager.Instance.isBlueStun;
        if (GameManager.Instance.currentDirection != GameManager.GameDirection.Ready || isStunned)
        {
            isScheduled = false;
            return;
        }

        // 이미 이번 턴에 선택했으면 다음 턴까지 대기
        if (IsMyReady())
        {
            isScheduled = false;
            return;
        }

        // 새 턴이 시작되면 생각하는 시간을 예약
        if (!isScheduled)
        {
            isScheduled = true;
            decideTime = Time.time + Random.Range(minThinkTime, maxThinkTime);
            hintDeadline = decideTime + hintWaitTime;

            // 공격 턴이고 힌트 아이템이 남아 있으면, 상황에 따라 쓸지 미리 마음먹음
            wantHint = IsAttack() && !IsItemUsed(2) && Random.value < HintChance();
            return;
        }

        if (Time.time < decideTime) return;

        // 힌트를 쓰고 싶으면 상대가 고를 때까지 조금 더 기다림
        if (wantHint && !IsEnemyReady() && Time.time < hintDeadline) return;

        DecideAndSelect();
    }

    #region 상태 확인
    private bool IsAttack()
    {
        return player.currentPlayerDirection == Player.PlayerDirection.Attack;
    }

    private bool IsMyReady()
    {
        return teamIndex == 0 ? TurnManager.Instance.isRedReady : TurnManager.Instance.isBlueReady;
    }

    private bool IsEnemyReady()
    {
        return teamIndex == 0 ? TurnManager.Instance.isBlueReady : TurnManager.Instance.isRedReady;
    }

    private int EnemyOption()
    {
        return teamIndex == 0 ? TurnManager.Instance.BlueSelectedOption : TurnManager.Instance.RedSelectedOption;
    }

    // 해당 번호 아이템을 이미 썼는지
    private bool IsItemUsed(int itemNo)
    {
        ItemManager im = ItemManager.Instance;

        if (teamIndex == 0)
        {
            switch (itemNo)
            {
                case 1: return im.RedUseItem1;
                case 2: return im.RedUseItem2;
                case 3: return im.RedUseItem3;
                default: return im.RedUseItem4;
            }
        }
        else
        {
            switch (itemNo)
            {
                case 1: return im.BlueUseItem1;
                case 2: return im.BlueUseItem2;
                case 3: return im.BlueUseItem3;
                default: return im.BlueUseItem4;
            }
        }
    }
    #endregion

    #region 판단: 선택 실행
    private void DecideAndSelect()
    {
        isScheduled = false;

        bool hintUsed = false;

        if (IsAttack())
        {
            hintUsed = UseAttackItems();
        }
        else
        {
            // 턴 변경(4번)을 썼다면 역할이 바뀌었으므로 이번 선택은 하지 않음
            if (UseDefenseItems()) return;
        }

        int option = hintUsed ? PickByHint() : PickNormal();
        lastOption = option;

        Debug.Log($"[YukiHoi AI] {player.teamSide} 선택: {(option == 0 ? "왼쪽" : "오른쪽")}");
        player.AISelectOption(option);
    }

    // 힌트 없이 고를 때: 직전 선택을 반복하는 경향
    private int PickNormal()
    {
        if (lastOption >= 0 && Random.value < repeatBias) return lastOption;
        return Random.Range(0, 2);
    }

    // 힌트를 썼을 때: 상대 선택을 알고 있음
    private int PickByHint()
    {
        int enemyOption = EnemyOption();

        // 상대가 반사 중이면 맞추면 오히려 손해 -> 피해서 고름
        int target = enemyState.Item3Effect ? 1 - enemyOption : enemyOption;

        // 쉬움 난이도: 가끔 실수
        return (Random.value < hintFollowChance) ? target : 1 - target;
    }
    #endregion

    #region 판단: 아이템
    // 공격 턴 아이템. 힌트(2번)를 썼으면 true
    private bool UseAttackItems()
    {
        ItemManager im = ItemManager.Instance;
        if (im == null) return false;

        // 힌트: 상대가 이미 방향을 골랐을 때만 가능
        if (wantHint && IsEnemyReady() && im.AIUseItem(teamIndex, 2))
        {
            return true;
        }

        // 2배 데미지: 상대가 반사 중이면 의미 없음
        if (!IsItemUsed(1) && !enemyState.Item3Effect && Random.value < DoubleDamageChance())
        {
            im.AIUseItem(teamIndex, 1);
        }

        return false;
    }

    // 방어 턴 아이템. 턴 변경(4번)을 썼으면 true
    private bool UseDefenseItems()
    {
        ItemManager im = ItemManager.Instance;
        if (im == null) return false;

        // 상대가 2배 아이템을 켰으면 한 방 데미지가 2
        int incomingDamage = enemyState.Item1Effect ? 2 : 1;
        bool inDanger = myState.currentHP <= incomingDamage;     // 맞으면 쓰러지는 상태
        bool reflectKills = enemyState.currentHP <= 1;            // 반사로 상대가 쓰러지는 상태

        // 반사(3번)
        if (!IsItemUsed(3))
        {
            float chance;
            if (inDanger || reflectKills) chance = 0.9f;
            else if (enemyState.Item1Effect) chance = 0.7f;
            else chance = 0.2f;

            if (Random.value < chance && im.AIUseItem(teamIndex, 3))
            {
                return false;   // 방향 선택은 계속 진행
            }
        }

        // 턴 변경(4번)
        if (!IsItemUsed(4))
        {
            float chance;
            if (inDanger) chance = 0.8f;
            else if (myState.currentHP <= 3) chance = 0.3f;
            else chance = 0.1f;

            if (Random.value < chance && im.AIUseItem(teamIndex, 4))
            {
                return true;
            }
        }

        return false;
    }

    // 2배 데미지 사용 확률: 상대 체력이 낮을수록 높음
    private float DoubleDamageChance()
    {
        int enemyHP = enemyState.currentHP;
        if (enemyHP <= 2) return 0.9f;   // 한 방에 쓰러뜨릴 수 있음
        if (enemyHP <= 3) return 0.5f;
        return 0.25f;
    }

    // 힌트 사용 의향: 위급한 상황일수록 높음
    private float HintChance()
    {
        bool urgent = enemyState.currentHP <= 2 || myState.currentHP <= 2;
        return urgent ? 0.8f : 0.3f;
    }
    #endregion
}