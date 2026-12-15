using System.Collections.Generic;
using UnityEngine;

// 혼자 하기 모드에서 SnowEscape_Player.Start()가 AI 진영에 자동으로 붙여 줍니다.
// 난이도: 쉬움
public class SnowEscape_AI : MonoBehaviour
{
    // ---- 난이도: 쉬움 ----
    const float thinkInterval = 0.12f;      // 판단 주기
    const float lookAheadTime = 0.9f;       // 속도 x 이 시간 = 앞을 보는 거리
    const float minLookAhead = 8f;
    const float maxLookAhead = 45f;
    const float treeClearance = 1.6f;       // 나무와 이 정도 이내(좌우)면 부딪힌다고 판단
    const float overlookChance = 0.12f;     // 나무를 처음 볼 때 놓칠 확률
    const float laneHalfWidth = 3.5f;       // 시작 위치 기준 좌우로 갈 수 있는 최대 폭
    const float candidateStep = 1f;         // 피할 위치 후보 간격
    const float steerDeadZone = 0.4f;       // 목표 위치와 이 이내면 직진
    const float snowballDanger = 30f;       // 눈덩이가 뒤에서 이 거리 안이면 계속 대쉬
    const float dashHoldMin = 1.5f;         // 대쉬 유지 시간
    const float dashHoldMax = 3.5f;
    const float dashRestMin = 0.6f;         // 대쉬 쉬는 시간
    const float dashRestMax = 1.6f;
    const float treeRefreshInterval = 0.25f;

    private SnowEscape_Player me;

    private Vector3 trackForward = Vector3.forward;
    private Vector3 trackRight = Vector3.right;
    private float homeLat;                  // 시작 위치의 좌우 좌표

    private float nextThink;
    private float nextTreeRefresh;
    private float targetLat;

    private Transform[] trees = new Transform[0];
    private readonly List<float> threats = new List<float>();
    private readonly HashSet<int> seenTrees = new HashSet<int>();
    private readonly HashSet<int> overlookedTrees = new HashSet<int>();
    private readonly HashSet<int> currentIds = new HashSet<int>();

    private SnowEscape_Snowball snowball;
    private float nextSnowballFind;

    private bool dashHolding = true;
    private float dashSwitchAt;

    private static readonly RaycastHit[] hitBuf = new RaycastHit[8];

    public void Init(SnowEscape_Player player)
    {
        me = player;

        // 시작 시점의 정면/오른쪽을 달리는 방향 기준으로 삼음
        trackForward = Flat(me.transform.forward).normalized;
        if (trackForward.sqrMagnitude < 0.01f) trackForward = Vector3.forward;
        trackRight = Vector3.Cross(Vector3.up, trackForward);

        homeLat = Vector3.Dot(me.transform.position, trackRight);
        targetLat = homeLat;
    }

    void Update()
    {
        if (me == null) return;

        SnowEscape_GameManager gm = SnowEscape_GameManager.Instance;
        if (gm == null || gm.gameDirection != SnowEscape_GameManager.GameDirection.Start)
        {
            me.aiSteer = 0f;
            me.aiDash = false;
            return;
        }

        // 나무 / 눈덩이 목록 갱신
        if (Time.time >= nextTreeRefresh)
        {
            nextTreeRefresh = Time.time + treeRefreshInterval;
            RefreshTrees();
        }
        if (snowball == null && Time.time >= nextSnowballFind)
        {
            nextSnowballFind = Time.time + 1f;
            snowball = FindFirstObjectByType<SnowEscape_Snowball>();
        }

        // 판단
        if (Time.time >= nextThink)
        {
            nextThink = Time.time + thinkInterval;
            ChooseTargetLat();
        }

        Steer();
        UpdateDash();
    }

    #region 조향
    private void Steer()
    {
        float myLat = Vector3.Dot(me.transform.position, trackRight);
        float err = targetLat - myLat;

        // +1이면 오른쪽, -1이면 왼쪽, 0이면 직진
        me.aiSteer = Mathf.Abs(err) > steerDeadZone ? Mathf.Sign(err) : 0f;
    }

    private void ChooseTargetLat()
    {
        // 궁극기 중에는 나무에 안 걸리므로 시작 위치로 복귀
        if (me.isUlting)
        {
            targetLat = homeLat;
            return;
        }

        Vector3 pos = me.transform.position;
        float myLat = Vector3.Dot(pos, trackRight);
        float lookAhead = Mathf.Clamp(me.velocitySpeed * lookAheadTime, minLookAhead, maxLookAhead);

        // 앞에 있는 나무들의 좌우 위치 모으기
        threats.Clear();
        foreach (Transform t in trees)
        {
            if (t == null) continue;
            if (overlookedTrees.Contains(t.gameObject.GetInstanceID())) continue;

            float ahead = Vector3.Dot(t.position - pos, trackForward);
            if (ahead < -1f || ahead > lookAhead) continue;

            threats.Add(Vector3.Dot(t.position, trackRight));
        }

        // 시작 위치가 비어 있으면 거기로, 지금 위치가 비어 있으면 그대로
        if (!IsBlocked(homeLat)) { targetLat = homeLat; return; }
        if (!IsBlocked(myLat)) { targetLat = myLat; return; }

        // 막혀 있으면: 바닥이 있고 막히지 않은 가장 가까운 후보로
        float best = float.MaxValue;
        float bestLat = myLat;
        bool found = false;

        for (float off = -laneHalfWidth; off <= laneHalfWidth + 0.01f; off += candidateStep)
        {
            float c = homeLat + off;
            if (IsBlocked(c) || !HasGroundAtLat(c)) continue;

            float cost = Mathf.Abs(c - myLat);
            if (cost < best)
            {
                best = cost;
                bestLat = c;
                found = true;
            }
        }

        // 다 막혀 있으면 가장 여유 있는 곳으로
        if (!found)
        {
            float bestClear = -1f;
            for (float off = -laneHalfWidth; off <= laneHalfWidth + 0.01f; off += candidateStep)
            {
                float c = homeLat + off;
                if (!HasGroundAtLat(c)) continue;

                float clear = MinThreatDistance(c);
                if (clear > bestClear)
                {
                    bestClear = clear;
                    bestLat = c;
                }
            }
        }

        targetLat = bestLat;
    }

    private bool IsBlocked(float lat)
    {
        foreach (float t in threats)
        {
            if (Mathf.Abs(t - lat) < treeClearance) return true;
        }
        return false;
    }

    private float MinThreatDistance(float lat)
    {
        float min = float.MaxValue;
        foreach (float t in threats) min = Mathf.Min(min, Mathf.Abs(t - lat));
        return min;
    }

    // 그 좌우 위치(현재 앞뒤 위치 기준)에 바닥이 있는지
    private bool HasGroundAtLat(float lat)
    {
        Vector3 pos = me.transform.position;
        float myLat = Vector3.Dot(pos, trackRight);
        Vector3 origin = pos + trackRight * (lat - myLat) + Vector3.up * 3f;

        int count = Physics.RaycastNonAlloc(origin, Vector3.down, hitBuf, 10f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (hitBuf[i].collider.GetComponentInParent<SnowEscape_Player>() != null) continue;
            return true;
        }
        return false;
    }
    #endregion

    #region 나무 목록
    private void RefreshTrees()
    {
        GameObject[] found = GameObject.FindGameObjectsWithTag("tree");
        trees = new Transform[found.Length];
        currentIds.Clear();

        for (int i = 0; i < found.Length; i++)
        {
            trees[i] = found[i].transform;

            int id = found[i].GetInstanceID();
            currentIds.Add(id);

            // 처음 본 나무: 가끔 놓침
            if (seenTrees.Add(id) && Random.value < overlookChance)
            {
                overlookedTrees.Add(id);
            }
        }

        // 사라진 나무 정보 정리 (풀에서 재사용될 때 다시 판정)
        seenTrees.RemoveWhere(id => !currentIds.Contains(id));
        overlookedTrees.RemoveWhere(id => !currentIds.Contains(id));
    }
    #endregion

    #region 대쉬
    private void UpdateDash()
    {
        // 눈덩이가 가까우면 계속 대쉬
        if (snowball != null)
        {
            float behind = Vector3.Dot(me.transform.position - snowball.transform.position, trackForward);
            if (behind > 0f && behind < snowballDanger)
            {
                me.aiDash = true;
                return;
            }
        }

        // 평소엔 대쉬를 켰다 껐다 (쉬움)
        if (Time.time >= dashSwitchAt)
        {
            dashHolding = !dashHolding;
            dashSwitchAt = Time.time + (dashHolding
                ? Random.Range(dashHoldMin, dashHoldMax)
                : Random.Range(dashRestMin, dashRestMax));
        }

        me.aiDash = dashHolding;
    }
    #endregion

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }
}