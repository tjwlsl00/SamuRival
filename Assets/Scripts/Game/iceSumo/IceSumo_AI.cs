using UnityEngine;

// 혼자 하기 모드에서 IceSumo_Player.Start()가 AI 진영에 자동으로 붙여 줍니다.
// 난이도: 쉬움
public class IceSumo_AI : MonoBehaviour
{
    // ---- 난이도: 쉬움 ----
    const float startDelay = 0.8f;            // 게임 시작(Play) 후 움직이기 전 대기
    const float thinkInterval = 0.15f;        // 판단 주기
    const float aimOffsetRange = 1.2f;        // 상대 위치 추정 오차(m)
    const float approachScale = 0.8f;         // 접근 속도 배율
    const float attackDistMin = 3.5f;         // 공격 시작 거리(최소)
    const float attackDistMax = 6f;           // (최대)
    const float attackCooldownMin = 1.4f;     // 공격 후 다음 공격까지(최소)
    const float attackCooldownMax = 2.6f;     // (최대)
    const float facingAngle = 35f;            // 이 각도 이내로 상대를 보고 있어야 공격
    const float ratioNoise = 0.12f;           // 차징량 오차
    const float dodgeChance = 0.25f;          // 상대 돌진을 피할 확률
    const float dodgeTime = 0.45f;            // 피하는 시간
    const float lookAhead = 2f;               // 이동 방향 앞 바닥 확인 거리
    const float roamRadius = 3f;              // 배회 반경(중앙 기준)
    const float roamScale = 0.5f;             // 배회 이동 속도 배율
    const float engageLead = 0.8f;            // 쿨타임 끝나기 이만큼 전부터 접근 시작
    const float keepAwayDist = 2.5f;          // 공격 준비 전엔 이 거리 안으로 안 붙음
    const float maxChaseTime = 4f;            // 이 시간 쫓아도 공격 못 하면 포기

    // 돌진 거리 추정: 차징 100%일 때 이동 거리 (Player의 dashSpeed/dashDuration 기준 추정값)
    const float dashDistPerRatio = 8f;

    private enum State { Approach, Charge, Dodge }
    private State state = State.Approach;

    private IceSumo_Player me;
    private IceSumo_Player enemy;

    private bool started = false;
    private bool groundCheckBroken = false;
    private float startAt;
    private float nextThink;
    private float nextAttackTime;
    private float attackDist;
    private float chargeTargetTime;
    private float dodgeEnd;
    private Vector3 center;
    private Vector3 aimOffset;
    private bool enemyWasDashing = false;

    // 배회 / 추격
    private float chaseStart = -1f;
    private float roamUntil;
    private bool roamIdle;
    private Vector3 roamTarget;

    private static readonly RaycastHit[] hitBuf = new RaycastHit[8];

    public void Init(IceSumo_Player player)
    {
        me = player;
    }

    void Update()
    {
        if (me == null) return;

        if (enemy == null)
        {
            FindEnemy();
            if (enemy == null) return;
        }

        // 중심 / 바닥 감지 확인 (플레이어가 움직이기 전에 한 번)
        if (!started)
        {
            started = true;
            center = (me.transform.position + enemy.transform.position) * 0.5f;
            center.y = me.transform.position.y;

            if (!HasGroundRaw(me.transform.position))
            {
                groundCheckBroken = true;
                Debug.LogWarning("[IceSumo AI] 발밑 바닥을 감지하지 못해 낙사 방지 기능을 끕니다. 바닥 Collider를 확인하세요.");
            }
        }

        IceSumo_GameManager gm = IceSumo_GameManager.Instance;
        if (gm == null || gm.isPaused || gm.gameDirection != IceSumo_GameManager.GameDirection.Play)
        {
            me.aiMoveInput = Vector3.zero;
            startAt = Time.time + startDelay;
            nextAttackTime = startAt + Random.Range(0.5f, 1.5f);   // 시작하자마자 달려들지 않게
            return;
        }

        if (Time.time < startAt) return;

        // 낙사 / 돌진 중에는 입력 없음
        if (me.isFalling || enemy.isFalling)
        {
            me.aiMoveInput = Vector3.zero;
            return;
        }
        if (me.isDashing)
        {
            me.aiMoveInput = Vector3.zero;
            state = State.Approach;
            return;
        }

        // 상대 돌진 회피 판단 (돌진을 시작하는 순간 한 번)
        bool enemyDash = enemy.isDashing;
        if (enemyDash && !enemyWasDashing && state == State.Approach)
        {
            float d = Flat(enemy.transform.position - me.transform.position).magnitude;
            if (d < 7f && Random.value < dodgeChance) StartDodge();
        }
        enemyWasDashing = enemyDash;

        switch (state)
        {
            case State.Approach: UpdateApproach(); break;
            case State.Charge: UpdateCharge(); break;
            case State.Dodge: UpdateDodge(); break;
        }
    }

    #region 상태별 동작
    private void UpdateApproach()
    {
        if (Time.time < nextThink) return;
        nextThink = Time.time + thinkInterval;

        Vector3 toEnemy = Flat(enemy.transform.position - me.transform.position);
        float dist = toEnemy.magnitude;
        if (dist < 0.01f) return;
        Vector3 dirEnemy = toEnemy / dist;

        // 상대가 벼랑 쪽에 있으면 쿨타임 무시하고 공격 기회
        bool enemyNearEdge = !HasGround(enemy.transform.position + dirEnemy * 3f);
        bool ready = Time.time >= nextAttackTime || enemyNearEdge;

        // 아직 공격할 때가 아니면 쫓지 않고 배회
        if (!ready && Time.time < nextAttackTime - engageLead)
        {
            chaseStart = -1f;
            Roam(dirEnemy, dist);
            return;
        }

        // 너무 오래 쫓았는데도 공격을 못 했으면 포기하고 잠깐 쉼
        if (chaseStart < 0f) chaseStart = Time.time;
        if (Time.time - chaseStart > maxChaseTime)
        {
            chaseStart = -1f;
            nextAttackTime = Time.time + Random.Range(1.2f, 2.2f);
            return;
        }

        // 상대 위치 추정 오차 (가끔 갱신)
        if (Random.value < 0.2f)
            aimOffset = new Vector3(Random.Range(-aimOffsetRange, aimOffsetRange), 0f, Random.Range(-aimOffsetRange, aimOffsetRange));

        Vector3 aimPoint = enemy.transform.position + aimOffset;
        Vector3 desired = Flat(aimPoint - me.transform.position).normalized;
        me.aiMoveInput = SafeDirection(desired) * approachScale;

        float currentAttackDist = attackDist > 0f ? attackDist : (attackDist = Random.Range(attackDistMin, attackDistMax));
        if (enemyNearEdge) currentAttackDist = attackDistMax;

        if (!ready || dist > currentAttackDist) return;

        float angle = Vector3.Angle(me.transform.forward, dirEnemy);
        if (angle > facingAngle) return;

        chaseStart = -1f;
        TryStartCharge(dist);
    }

    // 공격 준비 전: 중앙 근처를 어슬렁거리거나 가만히 서 있음
    private void Roam(Vector3 dirEnemy, float dist)
    {
        Vector3 pos = me.transform.position;

        // 상대가 너무 가까우면 뒤로 물러남
        if (dist < keepAwayDist)
        {
            me.aiMoveInput = SafeDirection(-dirEnemy) * roamScale;
            return;
        }

        bool arrived = !roamIdle && Flat(roamTarget - pos).magnitude < 0.6f;
        if (Time.time >= roamUntil || arrived) PickRoam();

        if (roamIdle)
        {
            me.aiMoveInput = Vector3.zero;
            return;
        }

        me.aiMoveInput = SafeDirection(Flat(roamTarget - pos).normalized) * roamScale;
    }

    private void PickRoam()
    {
        roamUntil = Time.time + Random.Range(1f, 2.2f);
        roamIdle = Random.value < 0.35f;   // 가끔 가만히 서 있음

        Vector2 c = Random.insideUnitCircle * roamRadius;
        roamTarget = center + new Vector3(c.x, 0f, c.y);
        if (!HasGround(roamTarget)) roamTarget = center;
    }

    private void TryStartCharge(float dist)
    {
        // 거리에 맞는 차징량 (+오차)
        float ratio = Mathf.Clamp((dist + 1f) / dashDistPerRatio, 0.35f, 1f);
        ratio = Mathf.Clamp(ratio + Random.Range(-ratioNoise, ratioNoise), 0.3f, 1f);

        // 돌진하다가 내가 떨어지지 않는지 확인 (상대까지 + 조금만 더 간다고 가정)
        float travel = Mathf.Min(ratio * dashDistPerRatio, dist + 1.2f);
        Vector3 fwd = me.transform.forward;
        Vector3 pos = me.transform.position;
        if (!HasGround(pos + fwd * travel * 0.5f) || !HasGround(pos + fwd * travel))
        {
            nextAttackTime = Time.time + 0.5f;
            return;
        }

        chargeTargetTime = ratio * me.maxChargeTime;
        me.AIStartCharge();
        state = State.Charge;
    }

    private void UpdateCharge()
    {
        // 차징이 끊겼다면(밀림 등) 접근으로 복귀
        if (!me.isCharging)
        {
            state = State.Approach;
            return;
        }

        Vector3 toEnemy = Flat(enemy.transform.position - me.transform.position);
        float dist = toEnemy.magnitude;

        // 상대를 계속 바라봄 (차징 중 이동은 절반 속도)
        if (dist > 0.01f) me.aiMoveInput = (toEnemy / dist) * 0.6f;

        // 너무 멀어졌거나 앞이 낭떠러지면 취소
        bool unsafeAhead = Time.time >= nextThink && !HasGround(me.transform.position + me.transform.forward * Mathf.Min(dist, 3f));
        if (Time.time >= nextThink) nextThink = Time.time + thinkInterval;

        if (dist > attackDistMax + 3f || unsafeAhead)
        {
            me.AICancelCharge();
            nextAttackTime = Time.time + 0.4f;
            attackDist = 0f;
            state = State.Approach;
            return;
        }

        // 목표 차징량에 도달하면 발사
        if (me.currentChargeTime >= chargeTargetTime)
        {
            me.AIReleaseCharge();
            nextAttackTime = Time.time + Random.Range(attackCooldownMin, attackCooldownMax);
            attackDist = 0f;
            state = State.Approach;
        }
    }

    private void StartDodge()
    {
        Vector3 side = Vector3.Cross(Vector3.up, enemy.transform.forward).normalized;
        if (Random.value < 0.5f) side = -side;

        // 바닥이 없는 쪽이면 반대로
        if (!HasGround(me.transform.position + side * 3f)) side = -side;

        me.aiMoveInput = side;
        dodgeEnd = Time.time + dodgeTime;
        state = State.Dodge;
    }

    private void UpdateDodge()
    {
        if (Time.time >= dodgeEnd)
        {
            me.aiMoveInput = Vector3.zero;
            state = State.Approach;
        }
    }
    #endregion

    #region 바닥 / 방향 판단
    // 가고 싶은 방향 앞에 바닥이 없으면 다른 방향 선택
    private Vector3 SafeDirection(Vector3 desired)
    {
        Vector3 pos = me.transform.position;
        if (HasGround(pos + desired * lookAhead)) return desired;

        float[] angles = { 30f, -30f, 60f, -60f, 90f, -90f, 135f, -135f };
        foreach (float a in angles)
        {
            Vector3 d = Quaternion.AngleAxis(a, Vector3.up) * desired;
            if (HasGround(pos + d * lookAhead)) return d;
        }

        // 어디도 안전하지 않으면 중앙으로
        return Flat(center - pos).normalized;
    }

    private bool HasGround(Vector3 p)
    {
        if (groundCheckBroken) return true;
        return HasGroundRaw(p);
    }

    // p 아래에 바닥(트리거/플레이어 제외)이 있는지
    private bool HasGroundRaw(Vector3 p)
    {
        Vector3 origin = new Vector3(p.x, me.transform.position.y + 1f, p.z);
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, hitBuf, 4f, ~0, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Collider c = hitBuf[i].collider;
            if (c.GetComponentInParent<IceSumo_Player>() != null) continue;
            return true;
        }
        return false;
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    private void FindEnemy()
    {
        IceSumo_Player[] players = FindObjectsByType<IceSumo_Player>(FindObjectsSortMode.None);
        foreach (IceSumo_Player p in players)
        {
            if (p != me)
            {
                enemy = p;
                return;
            }
        }
    }
    #endregion
}