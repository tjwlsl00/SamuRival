using UnityEngine;
using System.Collections;

public class Coin : MonoBehaviour
{
    private bool isFlipped = false;
    [SerializeField] float jumpHeight;
    [SerializeField] float flipDuration = 2.0f;
    private int DirectionNum = 0;

    [Header("자연스러운 움직임")]
    // 공중에서 도는 바퀴 수 (매번 달라짐, 앞/뒤 결과는 그대로 정확히 맞춰짐)
    [SerializeField] int minTurns = 4;
    [SerializeField] int maxTurns = 6;
    // 공중에서 동전이 살짝 기울며 흔들리는 정도(도) - 착지 직전에는 0으로 수렴
    [SerializeField] float wobbleAngle = 12f;
    [SerializeField] float wobbleSpeed = 2.5f;

    [Header("착지 연출")]
    // 착지 후 튕기고 떨리며 멈추는 시간
    [SerializeField] float landDuration = 0.7f;
    // 튕기는 횟수와 높이(점프 높이 대비 비율)
    [SerializeField] int bounceCount = 2;
    [SerializeField] float bounceHeightRatio = 0.12f;
    // 착지 후 평평하게 떨리다 멈추는 각도(도)
    [SerializeField] float rattleAngle = 10f;
    [SerializeField] float rattleSpeed = 5f;

    private AudioSource audioSource;
    [SerializeField] AudioClip coinClip;
    // 착지 소리 (비워 두면 재생하지 않음)
    [SerializeField] AudioClip landClip;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
    }

    void Start()
    {
        StartCoroutine(TossCoin());
    }

    IEnumerator TossCoin()
    {
        yield return new WaitForSeconds(2f);
        if (isFlipped) yield break;

        // 사운드 효과
        audioSource.clip = coinClip;
        audioSource.Play();

        bool isHeads = Random.value > 0.5f;

        StartCoroutine(FlipRoutine(isHeads));
    }

    IEnumerator FlipRoutine(bool isHeads)
    {
        isFlipped = true;

        // 처음 오브젝트 위치 값 저장.
        Vector3 startPos = transform.position;

        float elapsed = 0;

        // 공중에서 동전 회전 수: 정수 바퀴 + (뒷면이면 반 바퀴)
        // 정수 바퀴라서 착지할 때 앞면(0도) / 뒷면(180도)과 정확히 이어짐
        int turns = Random.Range(minTurns, maxTurns + 1);
        float totalRotation = turns * 360f + (isHeads ? 0f : 180f);

        // 흔들림 위상(매번 다르게)
        float wobblePhase = Random.Range(0f, Mathf.PI * 2f);

        while (elapsed < flipDuration)
        {
            elapsed += Time.deltaTime;
            float time = Mathf.Clamp01(elapsed / flipDuration);

            // y축(포물선): 올라갈 때 빠르고 꼭대기에서 느려지는 실제 던진 물체의 움직임
            // 0(바닥) -> 0.5(최고 높이) -> 1(바닥)
            float yOffset = 4f * time * (1f - time) * jumpHeight;
            transform.position = startPos + new Vector3(0, yOffset, 0);

            // 회전: 앞뒤로 도는 회전(X축)은 그대로 일정한 속도
            float spin = Mathf.Lerp(0, totalRotation, time);

            // 공중에서의 흔들림: 중간에 가장 크고 던질 때/착지 때는 0
            float wobbleAmount = Mathf.Sin(time * Mathf.PI) * wobbleAngle;
            float tiltZ = Mathf.Sin(time * wobbleSpeed * Mathf.PI * 2f + wobblePhase) * wobbleAmount;
            float yaw = Mathf.Cos(time * wobbleSpeed * Mathf.PI * 2f + wobblePhase) * wobbleAmount * 0.5f;

            transform.rotation = Quaternion.Euler(0f, yaw, tiltZ) * Quaternion.Euler(spin, 0, 0);

            yield return null;
        }

        // 최종 방향: 앞(0) / 뒤(180)
        Quaternion finalRot = isHeads ? Quaternion.Euler(0, 0, 0) : Quaternion.Euler(180, 0, 0);
        transform.position = startPos;
        transform.rotation = finalRot;

        // 착지 연출: 튕기고 떨리며 멈춤
        yield return StartCoroutine(LandingRoutine(startPos, finalRot));

        isFlipped = false;
        DetermineResult();
    }

    // 착지 직후 작게 튕기며 떨리다가 평평하게 멈춤
    IEnumerator LandingRoutine(Vector3 startPos, Quaternion finalRot)
    {
        if (landDuration <= 0f) yield break;

        // 착지 소리
        if (landClip != null && audioSource != null)
        {
            audioSource.PlayOneShot(landClip);
        }

        float elapsed = 0f;
        float rattlePhase = Random.Range(0f, Mathf.PI * 2f);

        while (elapsed < landDuration)
        {
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / landDuration);

            // 점점 약해지는 정도 (1 -> 0)
            float decay = (1f - u) * (1f - u);

            // 튕김: 매번 높이가 줄어드는 작은 점프
            float bounce = Mathf.Abs(Mathf.Sin(u * bounceCount * Mathf.PI)) * decay * jumpHeight * bounceHeightRatio;
            transform.position = startPos + new Vector3(0, bounce, 0);

            // 떨림: 평평하게 눕기 전에 좌우로 달각거림
            float rattle = Mathf.Sin(u * rattleSpeed * Mathf.PI * 2f + rattlePhase) * rattleAngle * decay;
            transform.rotation = Quaternion.Euler(0f, 0f, rattle) * finalRot;

            yield return null;
        }

        // 정확한 위치/방향으로 마무리 (판정은 이 값을 기준으로 함)
        transform.position = startPos;
        transform.rotation = finalRot;
    }

    void DetermineResult()
    {
        if (Vector3.Dot(transform.up, Vector3.up) > 0)
        {
            Debug.Log("앞면입니다.");
            DirectionNum = 0;
        }
        else
        {
            Debug.Log("뒷면입니다.");
            DirectionNum = 1;
        }

        // 선/후공 결과
        TurnManager.Instance.SetPlayerDirection(DirectionNum);
    }
}