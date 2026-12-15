using UnityEngine;

// 혼자 하기 모드에서 TonTon_CommandManager.Start()가 AI 진영 쪽에 자동으로 붙여 줍니다.
// 난이도: 쉬움
public class TonTon_AI : MonoBehaviour
{
    [Header("난이도: 쉬움")]
    [SerializeField] float startDelay = 2f;               // 게임 시작 후 움직이기 전 대기
    [SerializeField] float minKeyInterval = 0.17f;
    [SerializeField] float maxKeyInterval = 0.28f;
    [SerializeField, Range(0f, 1f)] float mistakeChance = 0.04f;
    [SerializeField] float afterLineDelay = 0.4f;         // 한 줄 완성 직후 멈칫하는 시간
    [SerializeField] float afterMistakeDelay = 0.5f;      // 틀린 직후 당황하는 시간
    [SerializeField] float afterThawDelay = 0.5f;         // 얼음이 풀린 직후 반응 시간
    [SerializeField] float itemReactMin = 0.4f;           // 아이템 사용 결정 후 실제 사용까지 지연(최소)
    [SerializeField] float itemReactMax = 1.2f;           // (최대)

    private int teamIndex;      // 0 = Red, 1 = Blue
    private TonTon_CommandManager commandManager;
    private TonTon_UIManager uiManager;

    private float startTime;
    private float nextKeyTime;
    private bool wasFrozen = false;
    private bool itemScheduled = false;
    private float itemUseTime = 0f;

    // TonTon_CommandManager가 AddComponent 직후 호출
    public void Init(int team)
    {
        teamIndex = team;
    }

    void Start()
    {
        commandManager = GetComponent<TonTon_CommandManager>();
        uiManager = GetComponent<TonTon_UIManager>();

        startTime = Time.time + startDelay;
        nextKeyTime = startTime;
    }

    void Update()
    {
        TonTon_GameManager gm = TonTon_GameManager.Instance;
        if (gm == null) return;
        if (gm.isPaused) return;
        if (gm.tonton_GameDirection == TonTon_GameManager.TonTon_GameDirection.End) return;
        if (Time.time < startTime) return;

        // 얼어 있는 동안은 입력하지 못함, 풀린 직후엔 잠깐 반응 지연
        if (IsFrozen())
        {
            wasFrozen = true;
            return;
        }
        if (wasFrozen)
        {
            wasFrozen = false;
            nextKeyTime = Time.time + afterThawDelay;
        }

        // 얼음 아이템 사용 판단
        UpdateFreezeItem();

        // 커맨드 입력
        if (Time.time < nextKeyTime) return;
        TypeNextKey();
    }

    private bool IsFrozen()
    {
        return teamIndex == 0 ? uiManager.isRedFrost : uiManager.isBlueFrost;
    }

    #region 커맨드 입력
    private void TypeNextKey()
    {
        TonTon_CommandManager.CommandType next = commandManager.GetNextCommand(teamIndex);
        TonTon_CommandManager.CommandType input = next;

        // 쉬움 난이도: 가끔 일부러 틀림
        bool mistake = Random.value < mistakeChance;
        if (mistake)
        {
            do
            {
                input = (TonTon_CommandManager.CommandType)Random.Range(0, 4);
            }
            while (input == next);
        }

        commandManager.AIInput(teamIndex, input);

        // 다음 입력까지의 간격
        float delay = Random.Range(minKeyInterval, maxKeyInterval);

        if (mistake)
        {
            delay += afterMistakeDelay;
        }
        else if (commandManager.GetCommandIndex(teamIndex) == 0)
        {
            // 올바르게 눌렀는데 인덱스가 0이면 한 줄을 완성한 것
            delay += afterLineDelay;
        }

        nextKeyTime = Time.time + delay;
    }
    #endregion

    #region 얼음 아이템
    private void UpdateFreezeItem()
    {
        int stock = (teamIndex == 0) ? commandManager.RedFreezeItems : commandManager.BlueFreezeItems;

        // 아이템이 없거나 누군가 이미 얼어 있으면 사용 불가
        if (stock <= 0 || uiManager.isRedFrost || uiManager.isBlueFrost)
        {
            itemScheduled = false;
            return;
        }

        if (!itemScheduled)
        {
            if (!ShouldUseFreeze(stock)) return;

            itemScheduled = true;
            itemUseTime = Time.time + Random.Range(itemReactMin, itemReactMax);
            return;
        }

        if (Time.time < itemUseTime) return;

        itemScheduled = false;

        // 반응 지연 동안 상황이 바뀌었을 수 있으니 다시 확인
        if (ShouldUseFreeze(stock))
        {
            commandManager.TryUseFreezeItem(teamIndex);
        }
    }

    // 지금 얼음을 쓰는 게 유리한지 판단
    private bool ShouldUseFreeze(int stock)
    {
        TonTon_GameManager gm = TonTon_GameManager.Instance;

        float myGaze = (teamIndex == 0) ? gm.CurrentRedGaze : gm.CurrentBlueGaze;
        float enemyGaze = (teamIndex == 0) ? gm.CurrentBlueGaze : gm.CurrentRedGaze;
        float gap = enemyGaze - myGaze;     // 양수면 상대가 앞서 있음

        // 가득 차서 더 얻으면 낭비
        if (stock >= commandManager.MaxFreezeItems) return true;

        // 상대가 결승선 근처이고, 내가 크게 앞서 있지 않을 때
        if (enemyGaze >= 70f && gap >= -10f) return true;

        // 상대가 확실히 앞서 있을 때 (격차가 클 때 뒤처진 쪽이 어는 시간이 줄어드는 규칙 때문에,
        // 앞선 상대를 얼리는 건 항상 전체 시간 적용)
        if (gap >= 15f && enemyGaze >= 40f) return true;

        // 내가 결승 직전이고 상대가 바짝 따라오고 있을 때 (격차 30% 미만이어야 어는 시간이 줄지 않음)
        if (myGaze >= 80f && enemyGaze >= 40f && (myGaze - enemyGaze) < 30f) return true;

        return false;
    }
    #endregion
}