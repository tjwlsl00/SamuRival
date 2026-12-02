using UnityEngine;
using System;

public class Snowball : MonoBehaviour
{
    [Header("변수 참조")]
    [SerializeField] int snowDamage = 20;

    [Header("파티클 참조")]
    [SerializeField] GameObject snowParticle;
    [SerializeField] GameObject crashEffectPrefab;

    [Header("궤적 효과 (날아가는 동안 뒤에 남는 꼬리)")]
    [SerializeField] bool useTrail = true;
    // 꼬리 재질: 프리팹에 TrailRenderer가 이미 있으면 그것을 그대로 사용 / 없으면 자동으로 만들고 이 재질을 사용
    // (비워 두면 Sprites/Default 셰이더로 임시 재질을 만듦. 원하는 모양이 있으면 URP Particles/Unlit 재질을 연결)
    [SerializeField] Material trailMaterial;
    [SerializeField] float trailTime = 0.35f;        // 꼬리가 남아 있는 시간(초)
    [SerializeField] float trailWidth = 0.25f;       // 꼬리의 굵은 쪽 두께(m)
    [SerializeField] Gradient trailColor = DefaultTrailGradient();
    private TrailRenderer trail;

    private static Gradient DefaultTrailGradient()
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 0.9f, 1f), 1f) },
            new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
        return gradient;
    }

    // 연출 전용: 눈덩이는 곡선으로 날아가 보이기만 하고, 맞음 / 빗나감 처리는 하지 않음
    // (타격 처리는 SnowballSocket이 정해진 시간에 따로 실행하므로 콜라이더 / 태그가 필요 없음)
    private bool isScripted = false;
    private Vector3 pathStart;
    private Func<Vector3> endGetter;
    private float arcHeight;
    private Vector3 sideBend;
    private float flightTime;
    private float elapsed;

    // 데미지 / 타격 효과 값은 SnowballSocket이 읽어서 사용
    public int SnowDamage => snowDamage;
    public GameObject CrashEffectPrefab => crashEffectPrefab;

    // 시작 -> 도착까지 곡선(포물선 + 옆으로 휘어짐)으로 날아가고, 도착하면 사라짐
    public void PlayVisualPath(Vector3 start, Func<Vector3> getEnd, float arcHeight, Vector3 sideBend, float flightTime)
    {
        this.pathStart = start;
        this.endGetter = getEnd;
        this.arcHeight = arcHeight;
        this.sideBend = sideBend;
        this.flightTime = Mathf.Max(0.05f, flightTime);

        elapsed = 0f;
        isScripted = true;

        // 날아가는 동안 꼬리 효과 시작
        if (useTrail) StartTrail();

        // 직접 위치를 움직이므로 물리는 끔
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }
    }

    void Update()
    {
        if (!isScripted) return;

        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / flightTime);

        // 2차 베지어 곡선: 중간 지점을 위로(포물선) + 옆으로(휘어짐) 띄운 제어점
        Vector3 end = endGetter();
        Vector3 control = (pathStart + end) * 0.5f + Vector3.up * (arcHeight * 2f) + sideBend * 2f;

        float u = 1f - t;
        transform.position = u * u * pathStart + 2f * u * t * control + t * t * end;

        if (t >= 1f)
        {
            FinishFlight();
        }
    }

    // 도착: 눈덩이는 바로 사라지고, 꼬리는 자연스럽게 사라질 때까지 남겨 둠
    private void FinishFlight()
    {
        isScripted = false;

        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r is TrailRenderer) continue;
            r.enabled = false;
        }

        foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>())
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        if (trail != null) trail.emitting = false;

        Destroy(gameObject, trail != null ? trailTime + 0.1f : 0f);
    }

    // 꼬리(TrailRenderer) 준비: 프리팹에 있으면 사용, 없으면 만들어서 붙임
    private void StartTrail()
    {
        trail = GetComponentInChildren<TrailRenderer>();

        if (trail == null)
        {
            trail = gameObject.AddComponent<TrailRenderer>();

            Material material = trailMaterial;
            if (material == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader != null) material = new Material(shader);
            }
            if (material != null) trail.material = material;

            trail.time = trailTime;
            trail.minVertexDistance = 0.05f;
            trail.startWidth = trailWidth;
            trail.endWidth = 0f;
            trail.colorGradient = trailColor;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.alignment = LineAlignment.View;
        }

        // 손에 붙어 있을 때의 이동 흔적이 남지 않도록 비우고 시작
        trail.Clear();
        trail.emitting = true;
    }

    #region 파티클 토글
    public void ToggleSnowballParticle()
    {
        Debug.Log("스노우 볼 파티클 토글");

        snowParticle.SetActive(!snowParticle.activeSelf);
    }
    #endregion
}