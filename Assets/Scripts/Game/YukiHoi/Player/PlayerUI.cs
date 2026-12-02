using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

public class PlayerUI : MonoBehaviour
{
    [Header("UI 참조")]
    [SerializeField] Image[] hpHearts;
    [SerializeField] private Sprite fullHeartSprite;
    [SerializeField] private Sprite emptyHeartSprite;   // 이제 사용하지 않음 (잃은 하트는 숨김)
    // 켜면 숨긴 하트의 자리를 비워 둠(남은 하트 위치가 그대로)
    // 끄면 하트 오브젝트를 꺼서, Layout Group 안에 있을 경우 남은 하트가 모임
    [SerializeField] bool keepLayoutSpace = true;

    [Header("변수 참조")]
    private int lastHp;

    // 스크립트 참조 
    private PlayerState playerState;

    void Awake()
    {
        playerState = GetComponent<PlayerState>();
    }

    void Start()
    {
        if (playerState != null)
        {
            lastHp = playerState.currentHP;
        }

        UpdateGaze(true);
    }

    void Update()
    {
        if (playerState != null && playerState.currentHP != lastHp)
        {
            lastHp = playerState.currentHP;
            UpdateGaze(false);
        }
    }

    #region 체력 상태 업데이트 
    // 현재 체력만큼의 하트만 보이고, 잃은 하트는 사라짐
    public void UpdateGaze(bool isInit)
    {
        if (playerState == null) return;

        for (int i = 0; i < hpHearts.Length; i++)
        {
            Image heart = hpHearts[i];
            if (heart == null) continue;

            RectTransform rt = heart.rectTransform;

            // 진행 중인 연출은 끝내고 시작 (연속으로 맞아도 꼬이지 않게)
            rt.DOKill(true);
            heart.DOKill(true);

            bool shouldShow = i < playerState.currentHP;

            if (shouldShow)
            {
                bool wasHidden = IsHeartHidden(heart);

                ShowHeart(heart);
                if (heart.sprite != fullHeartSprite) heart.sprite = fullHeartSprite;

                // 숨겨져 있다가 다시 나타나면 살짝 튀게
                if (!isInit && wasHidden)
                {
                    rt.DOPunchScale(Vector3.one * 0.2f, 0.25f, 5, 0.5f);
                }
            }
            else
            {
                if (IsHeartHidden(heart)) continue;

                if (isInit)
                {
                    HideHeart(heart);
                }
                else
                {
                    VanishHeart(heart);
                }
            }
        }
    }

    private bool IsHeartHidden(Image heart)
    {
        return !heart.gameObject.activeSelf || !heart.enabled;
    }

    private void ShowHeart(Image heart)
    {
        heart.gameObject.SetActive(true);
        heart.enabled = true;
        heart.rectTransform.localScale = Vector3.one;

        Color color = heart.color;
        color.a = 1f;
        heart.color = color;
    }

    private void HideHeart(Image heart)
    {
        if (keepLayoutSpace)
        {
            heart.enabled = false;          // 자리는 그대로 두고 그림만 숨김
        }
        else
        {
            heart.gameObject.SetActive(false);
        }
    }

    // 잃은 하트: 살짝 커졌다가 작아지며 사라짐
    private void VanishHeart(Image heart)
    {
        RectTransform rt = heart.rectTransform;
        rt.localScale = Vector3.one;

        Sequence seq = DOTween.Sequence();
        seq.SetTarget(rt);   // rt.DOKill()로 이 연출도 끝낼 수 있게 함
        seq.Append(rt.DOScale(1.25f, 0.08f).SetEase(Ease.OutQuad));
        seq.Append(rt.DOScale(0f, 0.2f).SetEase(Ease.InBack));
        seq.Join(heart.DOFade(0f, 0.2f));
        seq.OnComplete(() =>
        {
            HideHeart(heart);

            // 다음에 다시 보일 때를 대비해 상태 복구
            rt.localScale = Vector3.one;
            Color color = heart.color;
            color.a = 1f;
            heart.color = color;
        });
    }
    #endregion
}