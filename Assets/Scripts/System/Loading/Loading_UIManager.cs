using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using DG.Tweening;
using System.Collections;

public class Loading_UIManager : MonoBehaviour
{
    [Header("UI 연결")]
    [SerializeField] GameObject[] DescriptionSets;
    [SerializeField] GameObject loadingScreen;
    [SerializeField] Slider loadingSlider;

    [Header("슬라이드 연출 설정")]
    [SerializeField] float slideOffset = 2000f;          // 화면 밖 좌/우 대기 거리
    [SerializeField] float slideDuration = 0.45f;        // 슬라이드 이동 시간
    [SerializeField] Image[] pageDots;                   // (선택) 하단 진행 점 3개 ● ○ ○
    [SerializeField] Color activeDotColor = Color.white;
    [SerializeField] Color inactiveDotColor = new Color(1f, 1f, 1f, 0.35f);

    [Header("영상 배속 설정")]
    [SerializeField, Range(0.5f, 3f)] float videoPlaybackSpeed = 1.25f; // 1.25 또는 1.5로 조절

    [Header("공용 RenderTexture 3개 (1, 2, 3번 칸 공용)")]
    [SerializeField] RenderTexture[] sharedRenderTextures = new RenderTexture[3];

    [Header("미니게임별 룰 설명 영상 (각 3개씩)")]
    [SerializeField] VideoClip[] YukiHoiVideos;
    [SerializeField] VideoClip[] TonTonVideos;
    [SerializeField] VideoClip[] ArcheringVideos;
    [SerializeField] VideoClip[] IceSumoVideos;
    [SerializeField] VideoClip[] SnowEscapeVideos;
    [SerializeField] VideoClip[] SyncIceVideos;

    private Coroutine ruleCoroutine;

    // 스크립트 참조  
    private Loading_SceneManager loading_SceneManager;
    private Loading_SoundManager loading_SoundManager;

    void Awake()
    {
        loading_SceneManager = GetComponent<Loading_SceneManager>();
        loading_SoundManager = GetComponent<Loading_SoundManager>();
    }

    IEnumerator Start()
    {
        ruleCoroutine = StartCoroutine(PlayRuleSlideSequence());
        yield return ruleCoroutine;
        ruleCoroutine = null;
    }

    private VideoClip[] GetVideoArray(int mapIndex)
    {
        switch (mapIndex)
        {
            case 0: return YukiHoiVideos;
            case 1: return TonTonVideos;
            case 2: return ArcheringVideos;
            case 3: return IceSumoVideos;
            case 4: return SnowEscapeVideos;
            case 5: return SyncIceVideos;
            default: return null;
        }
    }

    private void ClearRenderTextures()
    {
        if (sharedRenderTextures == null) return;

        RenderTexture prevActive = RenderTexture.active;
        foreach (var rt in sharedRenderTextures)
        {
            if (rt != null)
            {
                RenderTexture.active = rt;
                GL.Clear(true, true, Color.clear);
            }
        }
        RenderTexture.active = prevActive;
    }

    private void UpdatePageDots(int currentIndex)
    {
        if (pageDots == null || pageDots.Length == 0) return;

        for (int i = 0; i < pageDots.Length; i++)
        {
            if (pageDots[i] == null) continue;
            bool isActive = (i == currentIndex);

            pageDots[i].DOKill();
            pageDots[i].DOColor(isActive ? activeDotColor : inactiveDotColor, 0.25f);
            pageDots[i].transform.DOKill();
            pageDots[i].transform.DOScale(isActive ? 1.25f : 0.9f, 0.25f).SetEase(Ease.OutBack);
        }
    }

    private IEnumerator PlayRuleSlideSequence()
    {
        ClearRenderTextures();

        int targetIndex = Global_DirectionManager.Instance.SelectedMapIndex;
        loading_SceneManager.PreloadMap(targetIndex);

        foreach (var set in DescriptionSets)
        {
            set.SetActive(false);
        }

        GameObject activePanel = DescriptionSets[targetIndex];
        activePanel.SetActive(true);

        AudioClip[] currentNarrationArray = loading_SoundManager.GetNarrationArray(targetIndex);
        VideoClip[] currentVideoArray = GetVideoArray(targetIndex);

        int childCount = Mathf.Min(3, activePanel.transform.childCount);
        RectTransform[] cards = new RectTransform[childCount];
        CanvasGroup[] cardGroups = new CanvasGroup[childCount];
        VideoPlayer[] cardVideos = new VideoPlayer[childCount];
        Vector2[] centerPositions = new Vector2[childCount];

        // 1. 각 카드를 중앙 위치 기억 후, 오른쪽 화면 밖으로 초기 배치
        for (int i = 0; i < childCount; i++)
        {
            Transform child = activePanel.transform.GetChild(i);
            cards[i] = child.GetComponent<RectTransform>();
            cardVideos[i] = child.GetComponentInChildren<VideoPlayer>(true);

            if (cards[i] != null)
            {
                centerPositions[i] = cards[i].anchoredPosition;
                cards[i].anchoredPosition = centerPositions[i] + new Vector2(slideOffset, 0f);
                cards[i].localScale = Vector3.one;
                cards[i].gameObject.SetActive(false);

                cardGroups[i] = cards[i].GetComponent<CanvasGroup>();
                if (cardGroups[i] == null) cardGroups[i] = cards[i].gameObject.AddComponent<CanvasGroup>();
                cardGroups[i].alpha = 0f;
            }

            if (cardVideos[i] != null)
            {
                if (sharedRenderTextures != null && i < sharedRenderTextures.Length && sharedRenderTextures[i] != null)
                {
                    cardVideos[i].renderMode = VideoRenderMode.RenderTexture;
                    cardVideos[i].targetTexture = sharedRenderTextures[i];

                    RawImage rawImg = cardVideos[i].GetComponent<RawImage>();
                    if (rawImg != null) rawImg.texture = sharedRenderTextures[i];
                }

                if (currentVideoArray != null && i < currentVideoArray.Length && currentVideoArray[i] != null)
                {
                    cardVideos[i].clip = currentVideoArray[i];
                    cardVideos[i].isLooping = false;
                    cardVideos[i].audioOutputMode = VideoAudioOutputMode.None;
                    if (cardVideos[i].canSetPlaybackSpeed)
                    {
                        cardVideos[i].playbackSpeed = videoPlaybackSpeed;
                    }
                    cardVideos[i].Prepare();
                }
                else
                {
                    cardVideos[i].clip = null;
                }
            }
        }

        yield return new WaitForSeconds(0.4f);

        // 2. 순차 슬라이드 등장 -> (영상 카드 = 영상 길이 기준 / 일반 카드 = 나레이션 길이 기준) 대기 -> 퇴장
        for (int i = 0; i < childCount; i++)
        {
            UpdatePageDots(i);

            if (cards[i] != null)
            {
                cards[i].gameObject.SetActive(true);
                cards[i].anchoredPosition = centerPositions[i] + new Vector2(slideOffset, 0f);
                cardGroups[i].alpha = 0f;

                cards[i].DOKill();
                cardGroups[i].DOKill();
                cards[i].DOAnchorPos(centerPositions[i], slideDuration).SetEase(Ease.OutQuart);
                cardGroups[i].DOFade(1f, slideDuration * 0.7f);
            }

            bool hasVideo = (cardVideos[i] != null && cardVideos[i].clip != null);
            if (hasVideo)
            {
                if (cardVideos[i].canSetPlaybackSpeed)
                {
                    cardVideos[i].playbackSpeed = videoPlaybackSpeed;
                }
                cardVideos[i].Play();
            }

            if (currentNarrationArray != null && i < currentNarrationArray.Length)
            {
                AudioClip currentClip = currentNarrationArray[i];
                if (currentClip != null)
                {
                    loading_SoundManager.audioSource.clip = currentClip;
                    loading_SoundManager.audioSource.Play();
                }
            }

            yield return null;

            if (hasVideo)
            {
                // 영상이 첨부된 경우: 영상 재생이 시작될 때까지 잠깐 대기 후, 영상(및 나레이션)이 모두 끝날 때까지 대기
                float prepareTimeout = 1f;
                while (!cardVideos[i].isPlaying && prepareTimeout > 0f)
                {
                    prepareTimeout -= Time.deltaTime;
                    yield return null;
                }

                while (cardVideos[i].isPlaying || loading_SoundManager.audioSource.isPlaying)
                {
                    yield return null;
                }
            }
            else
            {
                // 영상이 없는 일반 UI 패널: 나레이션이 끝날 때까지 대기 (없으면 최소 2초)
                if (loading_SoundManager.audioSource.isPlaying)
                {
                    while (loading_SoundManager.audioSource.isPlaying)
                    {
                        yield return null;
                    }
                }
                else
                {
                    yield return new WaitForSeconds(2f);
                }
            }

            yield return new WaitForSeconds(0.25f);

            // 마지막 카드가 아니라면 왼쪽으로 슬라이드 퇴장
            if (i < childCount - 1 && cards[i] != null)
            {
                int exitIdx = i;
                cards[exitIdx].DOKill();
                cardGroups[exitIdx].DOKill();
                cards[exitIdx].DOAnchorPos(centerPositions[exitIdx] + new Vector2(-slideOffset, 0f), slideDuration).SetEase(Ease.InQuart);
                cardGroups[exitIdx].DOFade(0f, slideDuration * 0.7f).OnComplete(() =>
                {
                    if (cardVideos[exitIdx] != null && cardVideos[exitIdx].isPlaying)
                        cardVideos[exitIdx].Stop();
                    cards[exitIdx].gameObject.SetActive(false);
                });

                yield return new WaitForSeconds(slideDuration * 0.6f);
            }
        }

        // 모든 설명이 끝나면 자동으로 맵 전환 실행
        loading_SceneManager.StartMoveToMap();
    }

    // 스킵o
    public void VisibleLoadingScreen()
    {
        if (ruleCoroutine != null)
        {
            StopCoroutine(ruleCoroutine);
            ruleCoroutine = null;
        }

        if (loading_SoundManager != null && loading_SoundManager.audioSource != null)
        {
            loading_SoundManager.audioSource.Stop();
        }

        foreach (var vp in FindObjectsOfType<VideoPlayer>())
        {
            if (vp.isPlaying) vp.Stop();
        }

        if (loadingScreen != null)
        {
            loadingScreen.SetActive(true);
        }

        if (loadingSlider != null)
        {
            loadingSlider.value = 0f;
            StartCoroutine(FillSlider());
        }
    }

    private IEnumerator FillSlider()
    {
        float timer = 0f;
        const float loadingDuration = 1f;
        while (timer < loadingDuration)
        {
            timer += Time.deltaTime;
            loadingSlider.value = Mathf.Clamp01(timer / loadingDuration);
            yield return null;
        }
        loadingSlider.value = 1f;
        loading_SceneManager.ExecuteMapChange();
    }
}