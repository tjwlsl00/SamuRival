using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine.UI;

public class Map_UIManager : MonoBehaviour
{
    // 싱글톤 
    public static Map_UIManager Instance;

    // UI
    [SerializeField] private GameObject Title;
    [SerializeField] private RectTransform canvasRect;
    [SerializeField] private RectTransform viewport;
    [SerializeField] private RectTransform content;
    [SerializeField] private GameObject[] mapCards;
    [SerializeField] private float duration;                  // 슬롯 클립이 없을 때 쓰는 등속 회전 시간
    [SerializeField] private float decelTime = 1.2f;          // 소리가 끝난 뒤 감속해서 멈추는 시간
    [SerializeField] private int repeatCount = 8;             // 룰렛 줄에 깔리는 카드 세트 수 (많을수록 빠르게 돈다)
    [SerializeField] private float dimAlpha = 0.3f;           // 감속 중 선택되지 않은 카드가 어두워지는 정도
    [SerializeField] private Image fadeImage;   // 화면 전체를 덮는 흰색 Image (Canvas 직속 자식)
    private List<GameObject> spawnedCards = new List<GameObject>();

    // 스크립트 참조
    private Map_RouletteManager map_RouletteManager;
    private Map_SoundManager map_SoundManager;

    void Awake()
    {
        // 싱글톤 정의 
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }

        map_RouletteManager = GetComponent<Map_RouletteManager>();
        map_SoundManager = GetComponent<Map_SoundManager>();
    }

    void Start()
    {
        InitialSetting();
    }

    #region 초기 세팅
    private void InitialSetting()
    {
        // 타이틀 비활성화로 시작
        Title.gameObject.SetActive(false);

        // 타이틀 효과
        StartCoroutine(EffectMapTitle(Title));

        // 콘텐츠 안보이는 상태에서 시작 
        content.gameObject.SetActive(false);
    }

    IEnumerator EffectMapTitle(GameObject gameObject)
    {
        if (gameObject == null) yield break;

        RectTransform rectTransform = gameObject.GetComponent<RectTransform>();
        rectTransform.localScale = Vector3.zero;
        gameObject.SetActive(true);

        // 고무줄 효과
        rectTransform.DOScale(1f, 1f).SetEase(Ease.OutElastic);
    }
    #endregion

    #region 맵 로테이션 효과
    public IEnumerator PlayRoulette(int targetIndex)
    {
        // 과연? 사운드 효과
        map_SoundManager.PlayPredictClip();
        yield return new WaitForSeconds(1.5f);

        // 초기화 및 준비
        foreach (var card in spawnedCards) if (card != null) Destroy(card);
        spawnedCards.Clear();
        content.gameObject.SetActive(true);

        // 세트마다 순서를 섞어서 "랜덤으로 도는" 느낌
        int count = mapCards.Length;
        int sets = Mathf.Max(3, repeatCount);
        int targetSet = sets - 2;           // 멈출 때 오른쪽에도 카드가 남도록 뒤에서 두 번째 세트
        int prevLast = -1;
        int targetListIndex = -1;

        for (int s = 0; s < sets; s++)
        {
            int[] order = ShuffledOrder(count, prevLast);
            for (int k = 0; k < count; k++)
            {
                GameObject go = Instantiate(mapCards[order[k]], content);
                spawnedCards.Add(go);

                if (s == targetSet && order[k] == targetIndex)
                    targetListIndex = spawnedCards.Count - 1;
            }
            prevLast = order[count - 1];
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(content);

        RectTransform targetCard = spawnedCards[targetListIndex].GetComponent<RectTransform>();
        RectTransform firstCard = spawnedCards[0].GetComponent<RectTransform>();

        // 끝 위치: 뽑힌 카드가 viewport 정중앙에 오는 content의 X
        float p0 = content.anchoredPosition.x;
        float cardX = targetCard.TransformPoint(targetCard.rect.center).x;
        float viewCenterX = viewport.TransformPoint(viewport.rect.center).x;
        float endX = p0 + content.parent.InverseTransformVector(new Vector3(viewCenterX - cardX, 0f, 0f)).x;

        // 시작 위치: 첫 카드의 왼쪽 끝이 viewport 왼쪽 끝에 닿는 X (처음부터 화면이 카드로 가득 참)
        float viewLeftX = viewport.TransformPoint(new Vector3(viewport.rect.xMin, 0f, 0f)).x;
        float firstLeftX = firstCard.TransformPoint(new Vector3(firstCard.rect.xMin, 0f, 0f)).x;
        float startX = p0 + content.parent.InverseTransformVector(new Vector3(viewLeftX - firstLeftX, 0f, 0f)).x;

        float distance = endX - startX;     // 총 이동 거리 (양수)
        content.anchoredPosition = new Vector2(startX, 0f);

        // 1단계: 슬롯 소리 나는 동안 등속 / 2단계: 소리 끝나면 감속
        float spinTime = map_SoundManager.SlotClipLength > 0f ? map_SoundManager.SlotClipLength : duration;
        float slowTime = Mathf.Max(0.1f, decelTime);

        // OutCubic 감속의 시작 속도 = 3 * 감속거리 / 감속시간 → 등속 속도와 이어지도록 계산
        float v = distance / (spinTime + slowTime / 3f);
        float spinDist = v * spinTime;

        map_SoundManager.PlaySlotClip();

        content.DOKill();
        Sequence roll = DOTween.Sequence();
        roll.Append(content.DOAnchorPosX(startX + spinDist, spinTime).SetEase(Ease.Linear));   // 소리 나는 동안 등속
        roll.Append(content.DOAnchorPosX(endX, slowTime).SetEase(Ease.OutCubic));              // 소리 끝 -> 감속

        // 감속 구간 중반부터 선택되지 않은 카드가 서서히 어두워짐
        float dimStart = spinTime + slowTime * 0.3f;
        float dimDuration = slowTime * 0.7f;
        foreach (var go in spawnedCards)
        {
            if (go == null || go == targetCard.gameObject) continue;

            CanvasGroup cg = go.GetComponent<CanvasGroup>();
            if (cg == null) cg = go.AddComponent<CanvasGroup>();
            roll.Insert(dimStart, cg.DOFade(dimAlpha, dimDuration));
        }

        roll.OnComplete(() => StartCoroutine(LandOnTarget(targetCard, targetIndex)));
    }

    // 0..count-1을 섞음. 앞 세트의 마지막 카드와 같은 카드가 연달아 나오지 않게 보정
    private int[] ShuffledOrder(int count, int avoidFirst)
    {
        int[] arr = new int[count];
        for (int i = 0; i < count; i++) arr[i] = i;

        for (int i = count - 1; i > 0; i--)
        {
            int r = Random.Range(0, i + 1);
            (arr[i], arr[r]) = (arr[r], arr[i]);
        }

        if (count > 1 && arr[0] == avoidFirst)
            (arr[0], arr[1]) = (arr[1], arr[0]);

        return arr;
    }

    // 멈춘 카드를 그대로 결과 카드로 이어받기 (새로 만들지 않음)
    private IEnumerator LandOnTarget(RectTransform card, int targetIndex)
    {
        // 레이아웃이 다시 계산되어 카드가 밀리지 않도록 고정
        foreach (var lg in content.GetComponents<LayoutGroup>()) lg.enabled = false;
        var fitter = content.GetComponent<ContentSizeFitter>();
        if (fitter != null) fitter.enabled = false;

        // 뽑힌 카드는 캔버스로 꺼내고(월드 위치 유지), 맨 위에 표시
        Vector3 worldPos = card.position;
        card.SetParent(canvasRect, true);
        card.SetAsLastSibling();
        card.position = worldPos;

        // 나머지 카드는 페이드 아웃
        CanvasGroup contentGroup = content.GetComponent<CanvasGroup>();
        if (contentGroup == null) contentGroup = content.gameObject.AddComponent<CanvasGroup>();
        contentGroup.DOFade(0f, 0.25f).OnComplete(() => content.gameObject.SetActive(false));

        // 화면 중앙으로 이동 + 살짝 확대
        Vector3 center = canvasRect.TransformPoint(canvasRect.rect.center);
        Sequence land = DOTween.Sequence();
        land.Join(card.DOMove(center, 0.35f).SetEase(Ease.OutCubic));
        land.Join(card.DOScale(1.15f, 0.35f).SetEase(Ease.OutBack));
        yield return land.WaitForCompletion();

        // 사운드 + 당첨 느낌의 펀치
        map_SoundManager.PlaySelectedMapClip(targetIndex + 1);
        card.DOPunchScale(Vector3.one * 0.08f, 0.3f, 8, 0.6f);

        yield return StartCoroutine(FinalStep(card.gameObject));
    }

    IEnumerator FinalStep(GameObject selectedMapCard)
    {
        // 타이틀 오디오 시간 대기
        if (map_SoundManager.audioSource.isPlaying)
        {
            yield return new WaitForSeconds(map_SoundManager.audioSource.clip.length);
        }

        Transform t = selectedMapCard.transform;
        t.DOKill();

        // 로딩 씬 미리 로드 (전환은 페이드가 끝난 뒤)
        AsyncOperation op = SceneManager.LoadSceneAsync("Loading");
        op.allowSceneActivation = false;

        // 살짝 줄었다가(숨 고르기) 확대 + 화이트 페이드
        Sequence seq = DOTween.Sequence();
        seq.Append(t.DOScale(1.0f, 0.15f).SetEase(Ease.OutQuad));
        seq.Append(t.DOScale(Vector3.one * 30f, 0.8f).SetEase(Ease.InExpo));

        if (fadeImage != null)
        {
            fadeImage.transform.SetAsLastSibling();
            fadeImage.gameObject.SetActive(true);
            fadeImage.color = new Color(1f, 1f, 1f, 0f);
            seq.Insert(0.6f, fadeImage.DOFade(1f, 0.35f));
        }

        yield return seq.WaitForCompletion();

        // 로딩이 다 되었으면 씬 전환
        while (op.progress < 0.9f) yield return null;
        op.allowSceneActivation = true;
    }
    #endregion
}