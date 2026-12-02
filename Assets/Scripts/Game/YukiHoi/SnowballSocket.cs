using UnityEngine;

public class SnowballSocket : MonoBehaviour
{
    [Header("오브젝트 참조")]
    [SerializeField] GameObject snowballPrefab;
    [SerializeField] GameObject SocketParticle;
    [SerializeField] Transform Socket;
    private Snowball snowball;
    private GameObject currentSnowball;

    // 한 방향(왼쪽 / 오른쪽) 던질 때의 궤적 설정
    // 위치 값은 "던지는 사람 기준" : x = 던지는 사람의 오른쪽, y = 위, z = 앞(상대 방향)
    [System.Serializable]
    public class ThrowTrajectory
    {
        [Tooltip("던진 뒤 도착까지 걸리는 시간(초). 턴 판정 시간(Turn Play Time)보다 충분히 짧아야 함")]
        public float flightTime = 0.7f;
        [Tooltip("포물선의 높이(m)")]
        public float arcHeight = 1.2f;
        [Tooltip("곡선이 옆으로 휘는 정도(m). + = 던지는 사람의 오른쪽, - = 왼쪽")]
        public float lateralBend = 0f;
        [Tooltip("맞을 때: 상대 머리 위치에서 얼마나 떨어진 곳에 도착할지 (보통 0)")]
        public Vector3 hitOffset = Vector3.zero;
        [Tooltip("빗나갈 때: 상대 몸 중심(높이는 머리)에서 얼마나 떨어진 곳에 도착할지")]
        public Vector3 missOffset = new Vector3(-1.5f, 0f, 1f);
    }

    [Header("선택으로 판정 (같은 키면 맞음) - 연출용 궤적 설정")]
    // 맞음 / 빗나감 처리를 던진 뒤 몇 초 뒤에 할지. 0이면 선택한 방향의 Flight Time에 맞춤(기본)
    [SerializeField] float hitDelayOverride = 0f;
    [SerializeField] GameObject enemyObject;     // 상대 플레이어 오브젝트
    [SerializeField] Transform enemyHead;        // 상대 머리 위치 (머리 뼈대 또는 빈 오브젝트). 비우면 아래 Fallback Head Height 사용
    [SerializeField] float fallbackHeadHeight = 1.5f;   // Enemy Head를 비웠을 때: 상대 발 위치에서 머리까지의 높이(m)
    [SerializeField] ThrowTrajectory leftThrow = new ThrowTrajectory { lateralBend = -0.4f, missOffset = new Vector3(-1.5f, 0f, 1f) };
    [SerializeField] ThrowTrajectory rightThrow = new ThrowTrajectory { lateralBend = 0.4f, missOffset = new Vector3(1.5f, 0f, 1f) };
    private PlayerState enemyState;

    // 스크립트 참조 
    private Player player;
    private PlayerState playerState;

    void Awake()
    {
        player = GetComponent<Player>();
        playerState = GetComponent<PlayerState>();

        if (enemyObject != null)
        {
            enemyState = enemyObject.GetComponent<PlayerState>();

        }
    }

    // 상대 머리의 월드 위치 (Enemy Head가 있으면 그 위치, 없으면 상대 위치에서 위로 Fallback Head Height)
    private Vector3 GetEnemyHeadPosition()
    {
        if (enemyHead != null) return enemyHead.position;
        if (enemyObject != null) return enemyObject.transform.position + Vector3.up * fallbackHeadHeight;
        return transform.position;
    }

    // 던지는 사람 기준 오프셋(x 오른쪽, y 위, z 앞)을 월드 방향으로 변환
    private Vector3 ToWorld(Vector3 local)
    {
        return transform.right * local.x + Vector3.up * local.y + transform.forward * local.z;
    }

    // 던진 뒤 delay초 후에 맞음 / 빗나감을 처리 (눈덩이 위치와는 무관하게 선택 결과로만 결정)
    private System.Collections.IEnumerator ResolveHitAfterDelay(float delay, bool isHit, PlayerType attackerType,
                                                                int damage, GameObject crashEffect, Vector3 hitOffset)
    {
        yield return new WaitForSeconds(delay);

        // 이미 승부가 났다면 처리하지 않음
        if (GameManager.Instance != null && GameManager.Instance.currentDirection == GameManager.GameDirection.GameEnd) yield break;

        if (isHit)
        {
            // 타격 효과는 상대 머리 위치에서
            if (crashEffect != null)
            {
                Instantiate(crashEffect, GetEnemyHeadPosition() + ToWorld(hitOffset), Quaternion.identity);
            }

            // 데미지 (2배 데미지 / 반사 아이템은 PlayerState에서 처리)
            enemyState.TakeDamage(damage);
        }
        else
        {
            // 빗나감: 기존 벽 충돌과 같이 공격한 쪽의 역공 카운트 증가
            CountAttackManager.Instance.AddCount(attackerType);
        }
    }

    // 에디터에서 이 오브젝트를 선택하면 궤적이 선으로 보임
    // 초록 = 맞을 때, 빨강 = 빗나갈 때 / 위쪽 = 왼쪽 던지기 설정, 같은 색의 다른 곡선 = 오른쪽 설정
    void OnDrawGizmosSelected()
    {
        if (enemyObject == null) return;

        Vector3 headPosition = enemyHead != null ? enemyHead.position : enemyObject.transform.position + Vector3.up * fallbackHeadHeight;
        Vector3 start = Socket != null ? Socket.position : transform.position;

        DrawTrajectoryGizmo(leftThrow, start, headPosition, true);
        DrawTrajectoryGizmo(rightThrow, start, headPosition, false);
    }

    private void DrawTrajectoryGizmo(ThrowTrajectory traj, Vector3 start, Vector3 headPosition, bool isLeft)
    {
        Vector3 hitEnd = headPosition + ToWorld(traj.hitOffset);
        Vector3 missBase = new Vector3(enemyObject.transform.position.x, headPosition.y, enemyObject.transform.position.z);
        Vector3 missEnd = missBase + ToWorld(traj.missOffset);

        Gizmos.color = isLeft ? new Color(0.2f, 1f, 0.4f) : new Color(0.4f, 1f, 0.2f);
        DrawCurve(start, hitEnd, traj);
        Gizmos.DrawWireSphere(hitEnd, 0.15f);

        Gizmos.color = isLeft ? new Color(1f, 0.3f, 0.3f) : new Color(1f, 0.55f, 0.2f);
        DrawCurve(start, missEnd, traj);
        Gizmos.DrawWireSphere(missEnd, 0.15f);
    }

    private void DrawCurve(Vector3 start, Vector3 end, ThrowTrajectory traj)
    {
        Vector3 control = (start + end) * 0.5f + Vector3.up * (traj.arcHeight * 2f) + transform.right * (traj.lateralBend * 2f);

        Vector3 previous = start;
        const int segments = 24;
        for (int i = 1; i <= segments; i++)
        {
            float t = i / (float)segments;
            float u = 1f - t;
            Vector3 point = u * u * start + 2f * u * t * control + t * t * end;
            Gizmos.DrawLine(previous, point);
            previous = point;
        }
    }

    #region 소켓 파티클 토글
    public void ToggleSocketParticle()
    {   
        Debug.Log("소켓 파티클 토글 ");

        SocketParticle.SetActive(!SocketParticle.activeSelf);
    }
    #endregion
    
    #region 눈덩이 생성 / 삭제 
    public void OnCreateSnowball()
    {
        currentSnowball = Instantiate(snowballPrefab, Socket.position, Socket.rotation);

        // 부모 설정
        currentSnowball.transform.SetParent(Socket);

        Rigidbody rigidbody = currentSnowball.GetComponent<Rigidbody>();
        if (rigidbody != null)
        {
            rigidbody.isKinematic = true;
        }

        // 파티클(눈덩이)
        snowball = currentSnowball.GetComponent<Snowball>();
        if (snowball != null)
        {
            if (playerState.Item1Effect)
            {
                snowball.ToggleSnowballParticle();
            }
        }
    }

    public void OnReleaseSnowball()
    {
        if (currentSnowball == null) return;

        // 부모 해제 
        currentSnowball.transform.SetParent(null);

        snowball = currentSnowball.GetComponent<Snowball>();

        // 필수 연결 확인 (상대 Enemy Object, TurnManager)
        if (snowball == null || enemyState == null || TurnManager.Instance == null)
        {
            Debug.LogWarning("SnowballSocket: Enemy Object(상대 플레이어)가 연결되어 있는지 확인해 주세요.");
            Destroy(currentSnowball);
            currentSnowball = null;
            player.sideAngle = 0;
            return;
        }

        bool isLeft = player.sideAngle == 0;
        ThrowTrajectory traj = isLeft ? leftThrow : rightThrow;

        // 맞음 / 빗나감은 선택(같은 키)으로만 결정 - 눈덩이 궤적과는 무관
        bool isHit = TurnManager.Instance.IsAttackHit();

        Vector3 start = currentSnowball.transform.position;

        // 연출용 도착 위치: 맞을 때는 상대 머리를 따라가고, 빗나갈 때는 던지는 순간 정해진 위치
        System.Func<Vector3> getEnd;
        if (isHit)
        {
            getEnd = () => GetEnemyHeadPosition() + ToWorld(traj.hitOffset);
        }
        else
        {
            Vector3 missBase = new Vector3(enemyObject.transform.position.x, GetEnemyHeadPosition().y, enemyObject.transform.position.z);
            Vector3 missEnd = missBase + ToWorld(traj.missOffset);
            getEnd = () => missEnd;
        }

        // 눈덩이는 곡선으로 날아가는 모습만 보여줌
        snowball.PlayVisualPath(start, getEnd, traj.arcHeight, transform.right * traj.lateralBend, traj.flightTime);

        // 타격 처리는 정해진 시간(Flight Time에 맞춤)에 따로 실행
        PlayerType attackerType = player.teamSide == Player.TeamSide.Red ? PlayerType.Red : PlayerType.Blue;
        float delay = hitDelayOverride > 0f ? hitDelayOverride : traj.flightTime;

        StartCoroutine(ResolveHitAfterDelay(delay, isHit, attackerType, snowball.SnowDamage, snowball.CrashEffectPrefab, traj.hitOffset));

        // 파티클 토글 (2배 데미지 아이템 사용 중이면 눈덩이에 파티클)
        if (playerState.Item1Effect)
        {
            snowball.ToggleSnowballParticle();
        }

        // 안전장치: 혹시 남아 있으면 삭제 (눈덩이는 도착하면 스스로 사라짐)
        Destroy(currentSnowball, Mathf.Max(3f, traj.flightTime + 1f));

        currentSnowball = null;
        player.sideAngle = 0;
    }
        #endregion
}