using UnityEngine;
using TMPro;
using System.Collections;

public class GameCountdown : MonoBehaviour
{
    [Header("연결 설정")]
    public GridBlockTest gameController;   // 기존 메인 게임 스크립트
    public TextMeshProUGUI countdownText;  // 화면 중앙 카운트다운 TMP 텍스트

    [Header("카운트 시간 설정")]
    public int startCount = 5;             // 시작 숫자 (5초)
    public float stepInterval = 1.0f;      // 숫자 1개당 머무는 시간 (1.0 = 정속 1초, 늘리면 더 느려짐)
    public float initialDelay = 0.2f;      // 5가 뜨기 전 씬 안정화 대기 시간

    void Start()
    {
        StartCoroutine(CountdownRoutine());
    }

    // 5, 4, 3, 2, 1, GO! 카운트다운 실행 후 메인 게임 시작 신호 전달
    IEnumerator CountdownRoutine()
    {
        // 첫 프레임 deltaTime 튐 방지 및 씬 로딩 안정화
        yield return null;
        if (initialDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(initialDelay);
        }

        if (countdownText != null)
        {
            countdownText.gameObject.SetActive(true);
            countdownText.transform.SetAsLastSibling();

            // 5, 4, 3, 2, 1 통파일 사운드 1회 재생
            SyncIce_SoundManager.Instance?.PlayCountdown5To1();

            float animDuration = stepInterval * 0.85f;
            float waitDuration = stepInterval * 0.15f;

            for (int i = startCount; i >= 1; i--)
            {
                countdownText.text = i.ToString();
                if (i <= 3)
                    SetVerticalGradient(countdownText, new Color(1f, 0.85f, 0.2f, 1f)); // 3, 2, 1 위: 황금빛 / 아래: 흰색
                else
                    SetPlainWhite(countdownText);                                      // 5, 4 흰색

                yield return StartCoroutine(PopTextEffect(animDuration));
                yield return new WaitForSecondsRealtime(waitDuration);
            }

            countdownText.text = "GO!";
            SetVerticalGradient(countdownText, new Color(0.35f, 1f, 0.45f, 1f));   // GO! 위: 초록 / 아래: 흰색

            // GO! 사운드 1회 재생
            SyncIce_SoundManager.Instance?.PlayCountdownGo();

            // GO! 에서 컨트롤러 진동 한 번
            if (gameController != null)
            {
                gameController.RumbleGo();
            }
            yield return StartCoroutine(PopTextEffect(0.55f));

            countdownText.gameObject.SetActive(false);
        }
        else
        {
            yield return new WaitForSecondsRealtime(startCount * stepInterval);
        }

        // 카운트다운이 끝나면 메인 게임 시작 함수 호출
        if (gameController != null)
        {
            gameController.StartGameAfterCountdown();
        }
    }

    // TMP 세로 그라데이션: 위쪽은 지정한 색, 아래쪽은 흰색
    static void SetVerticalGradient(TMP_Text text, Color top)
    {
        if (text == null) return;

        text.color = Color.white;   // 그라데이션이 지정한 색 그대로 보이도록 기본 색은 흰색
        text.enableVertexGradient = true;
        text.colorGradient = new VertexGradient(top, top, Color.white, Color.white);
    }

    // 그라데이션 없이 단색 흰색
    static void SetPlainWhite(TMP_Text text)
    {
        if (text == null) return;

        text.enableVertexGradient = false;
        text.color = Color.white;
    }

    // 숫자가 크게 나타났다가 원래 크기로 안착하는 애니메이션
    IEnumerator PopTextEffect(float duration)
    {
        if (countdownText == null) yield break;

        Vector3 startScale = Vector3.one * 1.45f;
        Vector3 endScale = Vector3.one;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            // 프레임 드랍 영향을 받지 않도록 unscaledDeltaTime 사용
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float easeOut = 1f - Mathf.Pow(1f - t, 3f);
            countdownText.transform.localScale = Vector3.Lerp(startScale, endScale, easeOut);
            yield return null;
        }

        countdownText.transform.localScale = endScale;
    }
}